using UnityEngine;

namespace NV
{
    /// <summary>
    /// Touch controller mapping (plan Task 5 + add-nv-auto-gain design D7):
    ///
    /// Everything needed to fly is on the RIGHT controller; the left one can stay switched off.
    ///
    ///   right stick ↑/↓, ←/→       picture size, passthrough opacity (0 = off … 1)
    ///   right stick CLICK          black background / back to the last passthrough opacity
    ///   right stick HOLD 0.8 s     reset the picture: position, size, rotation, gain; 60 fps MJPEG
    ///   B  start/stop recording (also while locked)
    ///   A  HUD on/off = controls unlocked/locked
    ///   right GRIP + stick         move the image (0.1°, ±180° / ±90°); + CLICK = back to centre
    ///   right GRIP + B             video mode 480p YUY2 ⇄ 480p MJPEG (restarts the stream)
    ///   right TRIGGER + stick      MAN: ↑/↓ sensor gain, ←/→ exposure   AUTO: ↑/↓ brightness target
    ///   right TRIGGER + CLICK      frame rate 60 → 30 → 20 → 10 fps (restarts the stream)
    ///   right TRIGGER + B          auto gain on/off
    ///   right GRIP + TRIGGER + stick  ↑/↓ digital gain, ←/→ picture width only (16:9 or 4:3)
    ///   right GRIP + TRIGGER + CLICK  rotate the picture 180°
    ///
    /// Optional extras on the left controller:
    ///   left stick ↑/↓, ←/→        digital gain, gamma (shader); CLICK = low-light compensation
    ///   left TRIGGER + stick       ↑/↓ gain limit, ←/→ exposure limit
    ///   X  video mode   Y  noise filter (2x2 binning, shader)   Menu  save
    ///
    /// Buttons are read as RAW buttons on purpose: with only the right controller on, OVRInput's
    /// virtual mapping turns it into the "primary" one, so its stick would act as the left stick.
    ///
    /// Lock: with the HUD hidden every control is ignored except A (show HUD = unlock), B (record)
    /// and Menu (save), so a stray bump in the dark can't change the picture.
    ///
    /// Holding a stick repeats: first step at once, then after 0.4 s every 0.08 s.
    /// Everything persists via <see cref="NvSettings"/>; also saved when the app pauses.
    /// </summary>
    public class NvControls : MonoBehaviour
    {
        public NvCameraBridge bridge;
        public NvQuadSizer sizer;
        public Renderer quadRenderer;
        public NvHud hud;
        public NvFeedRenderer feed;
        [Tooltip("Quest passthrough behind the picture; added at runtime if not set")]
        public NvPassthrough passthrough;
        [Tooltip("Parent of the quad + HUD at the eye; rotated by the calibration offset")]
        public Transform pivot;

        /// <summary>All tunable values (shader, FOV, offset, auto gain, limits, dim, fps).</summary>
        public NvSettings S { get; } = new NvSettings();

        const float StickOn = 0.6f, FirstRepeat = 0.4f, Repeat = 0.08f;
        const float WidthTrimDeg = 0.5f;
        static readonly int GainId = Shader.PropertyToID("_Gain");
        static readonly int GammaId = Shader.PropertyToID("_Gamma");
        static readonly int InvertId = Shader.PropertyToID("_Invert");
        static readonly int BinId = Shader.PropertyToID("_Bin");

        readonly StickRepeat rightY = new(), rightX = new(), leftY = new(), leftX = new();
        readonly TapHold rightStick = new();
        readonly NvAutoGain autoGain = new();

        // Camera facts, refreshed when streaming starts and after dim/fps changes (JNI is slow-ish).
        int camGainMin, camGainMax, camGainStep = 1, hardMaxExp = 333, oneFrameExp = 333;
        bool streaming, appliedToCamera;
        float nextStatePoll;
        bool displayRateSet;
        int lastFeedFrame;

        public string LastAction { get; private set; } = "";
        public bool IsStreaming => streaming;
        /// <summary>Controls are locked while the HUD is hidden (A toggles both).</summary>
        public bool Locked => hud != null && !hud.visible;
        /// <summary>Gain ceiling in force: the wearer's limit, or the camera maximum if unset.</summary>
        public int GainLimitNow => S.gainLimit <= 0 ? camGainMax : Mathf.Clamp(S.gainLimit, camGainMin, camGainMax);
        /// <summary>Exposure ceiling in force (100 µs): wearer's limit, never above the hard limit.</summary>
        public int ExpLimitNow => NvControlsLogic.ClampExposureLimit(S.expLimit, hardMaxExp);

        void Start()
        {
            S.Load();
            autoGain.Target = S.target;
            if (sizer != null) { sizer.hFovDeg = S.hFov; sizer.vFovDeg = S.vFov; }
            if (feed != null) feed.SetRotate180(S.rotate180);
            if (passthrough == null) passthrough = gameObject.AddComponent<NvPassthrough>();
            passthrough.SetOpacity(S.passthrough);
            ApplyShader();
        }

        void Update()
        {
            // After (re)connecting, the camera opens with its defaults: push our saved values.
            if (Time.unscaledTime >= nextStatePoll)
            {
                nextStatePoll = Time.unscaledTime + 0.5f;
                if (!displayRateSet) displayRateSet = SetDisplayRate();
                streaming = bridge != null && bridge.State == "STREAMING";
                if (streaming && !appliedToCamera) appliedToCamera = ApplyToCamera();
                if (!streaming) appliedToCamera = false;
            }

            HandleInput();
            if (S.auto && streaming && appliedToCamera) RunAutoGain();
            if (pivot != null) pivot.localRotation = Quaternion.Euler(-S.offY, S.offX, 0f);
        }

        /// <summary>
        /// Run the display at 120 Hz: each 60 fps camera frame then shows for exactly two
        /// refreshes. At the default 72 Hz they alternate between one and two, which judders.
        /// False = OVRManager isn't ready yet, try again.
        /// </summary>
        static bool SetDisplayRate()
        {
            var display = OVRManager.display;
            var rates = display?.displayFrequenciesAvailable;
            if (rates == null || rates.Length == 0) return false;
            if (System.Array.IndexOf(rates, 120f) >= 0) display.displayFrequency = 120f;
            Debug.Log($"[NV] display {display.displayFrequency} Hz (offered: {string.Join(", ", rates)})");
            return true;
        }

        // ---------------------------------------------------------------- input

        void HandleInput()
        {
            Vector2 r = OVRInput.Get(OVRInput.RawAxis2D.RThumbstick);
            Vector2 l = OVRInput.Get(OVRInput.RawAxis2D.LThumbstick);
            bool leftTrigger = OVRInput.Get(OVRInput.RawAxis1D.LIndexTrigger) > 0.5f;
            bool rightGrip = OVRInput.Get(OVRInput.RawAxis1D.RHandTrigger) > 0.5f;
            bool rightTrigger = OVRInput.Get(OVRInput.RawAxis1D.RIndexTrigger) > 0.5f;
            bool rightClick = OVRInput.GetDown(OVRInput.RawButton.RThumbstick);
            bool b = OVRInput.GetDown(OVRInput.RawButton.B);
            float now = Time.unscaledTime;
            int d;

            // ---- A: HUD on/off, which is also the controls lock (works while locked).
            if (OVRInput.GetDown(OVRInput.RawButton.A) && hud != null)
            {
                hud.visible = !hud.visible;
                LastAction = hud.visible ? "unlocked" : "locked";
            }
            if (OVRInput.GetDown(OVRInput.RawButton.Start)) { Save(); LastAction = "saved"; }                  // menu
            // ---- B: record. Works while locked, so the HUD can stay hidden in flight.
            if (b && (Locked || (!rightGrip && !rightTrigger))) ToggleRecording();
            if (Locked)
            {
                // Forget held sticks so nothing repeats from a push made while locked.
                rightX.Step(0f, now); rightY.Step(0f, now); leftX.Step(0f, now); leftY.Step(0f, now);
                rightStick.Cancel();
                return;
            }

            // ---- Right controller: one set of meanings per modifier.
            int x = rightX.Step(r.x, now), y = rightY.Step(r.y, now);
            if (rightGrip || rightTrigger) rightStick.Cancel();
            if (rightGrip && rightTrigger)
            {
                if (y != 0) StepDigitalGain(y);
                if (x != 0 && sizer != null) { sizer.hFovDeg = S.hFov = NvControlsLogic.StepFov(sizer.hFovDeg, x * WidthTrimDeg); LastAction = "width"; }
                if (rightClick) ToggleRotate180();
            }
            else if (rightGrip)
            {
                if (x != 0) { S.offX = NvControlsLogic.StepOffset(S.offX, x, NvControlsLogic.OffsetMaxXDeg); LastAction = "offset"; }
                if (y != 0) { S.offY = NvControlsLogic.StepOffset(S.offY, y, NvControlsLogic.OffsetMaxYDeg); LastAction = "offset"; }
                if (rightClick) { S.offX = 0f; S.offY = 0f; LastAction = "offset reset"; }
                if (b) ToggleVideoMode();
            }
            else if (rightTrigger)
            {
                if (S.auto)
                {
                    if (y != 0) { S.target = autoGain.Target = NvControlsLogic.StepTarget(S.target, y); LastAction = "target"; }
                }
                else
                {
                    if (y != 0) StepSensorGain(y);
                    if (x != 0 && bridge != null)
                    {
                        bridge.StepExposure(x);
                        if (bridge.Exposure100us > ExpLimitNow) bridge.SetExposure100us(ExpLimitNow);
                        LastAction = "exposure";
                    }
                }
                if (rightClick) CycleFrameRate();
                if (b) ToggleAuto();
            }
            else
            {
                bool pressed = OVRInput.Get(OVRInput.RawButton.RThumbstick);
                if (pressed) x = y = 0;      // tilting the stick while pressing it must not resize
                if (y != 0 && sizer != null)
                {
                    (S.hFov, S.vFov) = NvControlsLogic.StepSize(sizer.hFovDeg, sizer.vFovDeg, y);
                    sizer.hFovDeg = S.hFov; sizer.vFovDeg = S.vFov;
                    LastAction = "size";
                }
                if (x != 0) SetPassthrough(NvControlsLogic.StepPassthrough(S.passthrough, x));
                switch (rightStick.Step(rightClick, pressed, now))
                {
                    case TapHold.Result.Tap: TogglePassthrough(); break;
                    case TapHold.Result.Hold: ResetPicture(); break;
                }
            }

            // ---- Left controller: optional extras.
            if (leftTrigger)
            {
                if ((d = leftY.Step(l.y, now)) != 0) StepGainLimit(d);
                if ((d = leftX.Step(l.x, now)) != 0)
                {
                    S.expLimit = NvControlsLogic.StepExposureLimit(ExpLimitNow, d, hardMaxExp);
                    EnforceLimits();
                    LastAction = "exposure limit";
                }
            }
            else
            {
                if ((d = leftY.Step(l.y, now)) != 0) StepDigitalGain(d);
                if ((d = leftX.Step(l.x, now)) != 0) { S.gamma = Mathf.Clamp(S.gamma - d * 0.05f, 0.2f, 3f); ApplyShader(); LastAction = "gamma"; }
            }
            if (OVRInput.GetDown(OVRInput.RawButton.LThumbstick)) ToggleDim();
            if (OVRInput.GetDown(OVRInput.RawButton.X)) ToggleVideoMode();
            if (OVRInput.GetDown(OVRInput.RawButton.Y)) { S.bin = !S.bin; ApplyShader(); LastAction = S.bin ? "noise filter ON" : "noise filter OFF"; }
        }

        void StepDigitalGain(int dir)
        {
            S.digitalGain = Mathf.Clamp(S.digitalGain * (dir > 0 ? 1.1f : 1f / 1.1f), 1f, 16f);
            ApplyShader();
            LastAction = "digital gain";
        }

        /// <summary>Changing mode or fps restarts the stream, which would cut a recording short.</summary>
        bool BlockedByRecording()
        {
            if (bridge == null || !bridge.IsRecording) return false;
            LastAction = "stop recording first (B)";
            return true;
        }

        void StepSensorGain(int dir)
        {
            if (bridge == null || camGainMax <= camGainMin) return;
            int step = NvControlsLogic.GainStepSize(camGainMin, camGainMax, camGainStep);
            bridge.SetGain(NvControlsLogic.StepGain(bridge.Gain, dir, camGainMin, GainLimitNow, step));
            LastAction = "gain";
        }

        void StepGainLimit(int dir)
        {
            if (camGainMax <= camGainMin) return;
            // 5 % of the range per press: 20 presses end to end.
            int step = Mathf.Max(NvControlsLogic.GainStepSize(camGainMin, camGainMax, camGainStep), (camGainMax - camGainMin) / 20);
            S.gainLimit = NvControlsLogic.StepGain(GainLimitNow, dir, camGainMin, camGainMax, step);
            EnforceLimits();
            LastAction = "gain limit";
        }

        void ToggleRecording()
        {
            if (bridge == null) return;
            if (bridge.IsRecording) { bridge.StopRecording(); LastAction = "recording stopped"; }
            else LastAction = bridge.StartRecording() ? "recording" : "can't record: no picture";
        }

        void ToggleAuto()
        {
            S.auto = !S.auto;
            if (S.auto) SyncAutoGain();       // continue from the current picture, no jump
            LastAction = S.auto ? "auto gain ON" : "auto gain OFF";
        }

        void ToggleDim()
        {
            S.dim = !S.dim;
            if (bridge != null) bridge.SetDimCompensation(S.dim);
            RefreshCameraFacts();
            // Off: the limit (and the exposure, in Kotlin) fall back to one frame at once.
            if (!S.dim) S.expLimit = NvControlsLogic.ClampExposureLimit(S.expLimit, hardMaxExp);
            EnforceLimits();
            LastAction = S.dim ? "low-light comp ON" : "low-light comp OFF";
        }

        void ToggleVideoMode()
        {
            if (BlockedByRecording()) return;
            S.yuy2 = !S.yuy2;
            var (w, h, format) = NvControlsLogic.VideoMode(S.yuy2);
            if (bridge != null) bridge.SetVideoMode(w, h, S.fps, format);
            appliedToCamera = false;          // re-push exposure/gain/dim after the restart
            LastAction = NvControlsLogic.VideoModeLabel(S.yuy2);
        }

        void SetPassthrough(float opacity)
        {
            if (S.passthrough > 0f) S.passthroughLast = S.passthrough;
            S.passthrough = opacity;
            if (passthrough != null) passthrough.SetOpacity(opacity);
            LastAction = opacity <= 0f ? "passthrough OFF" : $"passthrough {opacity:F1}";
        }

        void TogglePassthrough() =>
            SetPassthrough(NvControlsLogic.TogglePassthrough(S.passthrough, S.passthroughLast));

        void ToggleRotate180()
        {
            S.rotate180 = !S.rotate180;
            if (feed != null) feed.SetRotate180(S.rotate180);
            LastAction = S.rotate180 ? "rotated 180" : "upright";
        }

        void ResetPicture()
        {
            S.ResetPicture();
            if (sizer != null) { sizer.hFovDeg = S.hFov; sizer.vFovDeg = S.vFov; }
            if (feed != null) feed.SetRotate180(S.rotate180);
            ApplyShader();
            bool recordingNow = bridge != null && bridge.IsRecording;   // a restart would cut the file
            if (!recordingNow && (S.yuy2 || S.fps != 60))
            {
                S.yuy2 = false;
                S.fps = 60;
                var (w, h, format) = NvControlsLogic.VideoMode(S.yuy2);
                if (bridge != null) bridge.SetVideoMode(w, h, S.fps, format);
                appliedToCamera = false;
            }
            LastAction = "picture reset";
        }

        void CycleFrameRate()
        {
            if (BlockedByRecording()) return;
            int oldOneFrame = oneFrameExp;
            S.fps = NvControlsLogic.NextFrameRate(S.fps);
            // A limit sitting at "one frame" follows the new frame time (33.3 / 50 / 100 ms).
            if (S.expLimit == oldOneFrame) S.expLimit = 10000 / S.fps;
            if (bridge != null) bridge.SetFrameRate(S.fps);
            appliedToCamera = false;          // re-push exposure/gain/dim after the restart
            LastAction = $"{S.fps} fps";
        }

        // ---------------------------------------------------------------- auto gain

        void RunAutoGain()
        {
            if (feed == null || feed.FrameCounter == lastFeedFrame) return;   // one update per NEW frame
            lastFeedFrame = feed.FrameCounter;
            NvMetering.Measure(feed.Pixels, feed.Width, feed.Height, out float mean, out float clipped,
                               NvFeedRenderer.BytesPerPixel, channel: 1);
            if (autoGain.Update(mean, clipped, ExpLimitNow, GainLimitNow))
            {
                bridge.SetExposure100us(autoGain.ExposureValue);
                bridge.SetGain(autoGain.GainValue);
            }
        }

        void SyncAutoGain()
        {
            if (bridge == null || !streaming) return;
            autoGain.Target = S.target;
            autoGain.Sync(bridge.Exposure100us, bridge.Gain, camGainMin, camGainMax);
        }

        /// <summary>A lowered limit applies immediately to the camera too (manual mode).</summary>
        void EnforceLimits()
        {
            if (bridge == null || !streaming) return;
            if (bridge.Exposure100us > ExpLimitNow) bridge.SetExposure100us(ExpLimitNow);
            if (camGainMax > camGainMin && bridge.Gain > GainLimitNow) bridge.SetGain(GainLimitNow);
            if (S.auto) SyncAutoGain();
        }

        // ---------------------------------------------------------------- camera state

        void RefreshCameraFacts()
        {
            if (bridge == null) return;
            RangeInt range = bridge.GainRange;
            camGainMin = range.start;
            camGainMax = range.end;
            camGainStep = bridge.CameraGainStep;
            hardMaxExp = Mathf.Max(1, bridge.MaxExposure100us);
            oneFrameExp = 10000 / Mathf.Max(1, bridge.ActiveFps);
        }

        /// <summary>Push saved settings after the camera (re)opened. False = try again later.</summary>
        bool ApplyToCamera()
        {
            var (w, h, format) = NvControlsLogic.VideoMode(S.yuy2);
            if (bridge.RequestedFps != S.fps || bridge.RequestedFormat != format || bridge.RequestedWidth != w)
            {
                bridge.SetVideoMode(w, h, S.fps, format);
                return false;
            }
            bridge.SetDimCompensation(S.dim);
            RefreshCameraFacts();
            if (S.expLimit <= 0) S.expLimit = oneFrameExp;     // first launch: one frame
            if (S.exposure100us > 0) bridge.SetExposure100us(Mathf.Min(S.exposure100us, ExpLimitNow));
            if (S.gain > 0) bridge.SetGain(Mathf.Min(S.gain, GainLimitNow));
            EnforceLimits();
            if (S.auto) SyncAutoGain();
            return true;
        }

        void ApplyShader()
        {
            if (quadRenderer == null) return;
            var m = quadRenderer.material;
            m.SetFloat(GainId, S.digitalGain);
            m.SetFloat(GammaId, S.gamma);
            m.SetFloat(InvertId, 0f);         // invert was dropped from the controls (X = video mode)
            m.SetFloat(BinId, S.bin ? 1f : 0f);
        }

        public void Save()
        {
            if (bridge != null && streaming)
            {
                S.exposure100us = bridge.Exposure100us;
                S.gain = bridge.Gain;
            }
            if (sizer != null) { S.hFov = sizer.hFovDeg; S.vFov = sizer.vFovDeg; }
            S.Save();
        }

        // Taking the headset off pauses the app: keep what was tuned.
        void OnApplicationPause(bool paused) { if (paused) Save(); }

        /// <summary>Turns a stick axis into discrete steps with hold-to-repeat.</summary>
        sealed class StickRepeat
        {
            int heldDir;
            float nextAt;

            public int Step(float axis, float now)
            {
                int dir = axis > StickOn ? 1 : axis < -StickOn ? -1 : 0;
                if (dir == 0) { heldDir = 0; return 0; }
                if (dir != heldDir) { heldDir = dir; nextAt = now + FirstRepeat; return dir; }
                if (now >= nextAt) { nextAt = now + Repeat; return dir; }
                return 0;
            }
        }
    }
}
