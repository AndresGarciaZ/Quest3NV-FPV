using UnityEngine;

namespace NV
{
    /// <summary>
    /// Touch controller mapping (plan Task 5 + add-nv-auto-gain design D7):
    ///
    ///   right stick ↑/↓            MAN: sensor gain        AUTO: brightness target
    ///   right stick ←/→            MAN: exposure ladder    AUTO: (nothing)
    ///   right GRIP + right stick   move the image (mount calibration, 0.1°, ±180° / ±90°);
    ///                              + right stick CLICK = reset to centre
    ///   right TRIGGER + right stick  ↑/↓ gain limit, ←/→ exposure limit
    ///   left stick ↑/↓, ←/→        digital gain, gamma (shader)
    ///   left GRIP + left stick     FOV trim (1:1 size)
    ///   left stick CLICK           frame rate 30 → 20 → 10 fps (restarts the stream)
    ///   left GRIP + left stick CLICK  rotate the picture 180° (saved; default on)
    ///   left TRIGGER + left stick ↑/↓ passthrough opacity (0 = off … 1), around the picture
    ///   left TRIGGER + left stick CLICK passthrough off / back to the last opacity
    ///   right stick CLICK          low-light compensation on/off
    ///   X  video mode 1080p MJPEG ⇄ 720p YUY2 (same fps; restarts the stream)
    ///   B  auto gain on/off
    ///   A  HUD on/off = controls unlocked/locked   Y  noise filter (2x2 binning, shader)   Menu  save
    ///
    /// Lock: with the HUD hidden every control is ignored except A (show HUD = unlock) and
    /// Menu (save), so a stray bump in the dark can't change the picture.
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
        const float FovTrimDeg = 0.1f;
        static readonly int GainId = Shader.PropertyToID("_Gain");
        static readonly int GammaId = Shader.PropertyToID("_Gamma");
        static readonly int InvertId = Shader.PropertyToID("_Invert");
        static readonly int BinId = Shader.PropertyToID("_Bin");

        readonly StickRepeat rightY = new(), rightX = new(), leftY = new(), leftX = new();
        readonly NvAutoGain autoGain = new();

        // Camera facts, refreshed when streaming starts and after dim/fps changes (JNI is slow-ish).
        int camGainMin, camGainMax, camGainStep = 1, hardMaxExp = 333, oneFrameExp = 333;
        bool streaming, appliedToCamera;
        float nextStatePoll;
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
                streaming = bridge != null && bridge.State == "STREAMING";
                if (streaming && !appliedToCamera) appliedToCamera = ApplyToCamera();
                if (!streaming) appliedToCamera = false;
            }

            HandleInput();
            if (S.auto && streaming && appliedToCamera) RunAutoGain();
            if (pivot != null) pivot.localRotation = Quaternion.Euler(-S.offY, S.offX, 0f);
        }

        // ---------------------------------------------------------------- input

        void HandleInput()
        {
            Vector2 r = OVRInput.Get(OVRInput.Axis2D.SecondaryThumbstick);
            Vector2 l = OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick);
            bool leftGrip = OVRInput.Get(OVRInput.Axis1D.PrimaryHandTrigger) > 0.5f;
            bool leftTrigger = OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger) > 0.5f;
            bool rightGrip = OVRInput.Get(OVRInput.Axis1D.SecondaryHandTrigger) > 0.5f;
            bool rightTrigger = OVRInput.Get(OVRInput.Axis1D.SecondaryIndexTrigger) > 0.5f;
            float now = Time.unscaledTime;
            int d;

            // ---- A: HUD on/off, which is also the controls lock (works while locked).
            if (OVRInput.GetDown(OVRInput.Button.One) && hud != null)
            {
                hud.visible = !hud.visible;
                LastAction = hud.visible ? "unlocked" : "locked";
            }
            if (OVRInput.GetDown(OVRInput.Button.Start)) { Save(); LastAction = "saved"; }                  // menu
            if (Locked)
            {
                // Forget held sticks so nothing repeats from a push made while locked.
                rightX.Step(0f, now); rightY.Step(0f, now); leftX.Step(0f, now); leftY.Step(0f, now);
                return;
            }

            // ---- Right stick: one meaning per modifier, grip first.
            if (rightGrip)
            {
                if ((d = rightX.Step(r.x, now)) != 0) { S.offX = NvControlsLogic.StepOffset(S.offX, d, NvControlsLogic.OffsetMaxXDeg); LastAction = "offset"; }
                if ((d = rightY.Step(r.y, now)) != 0) { S.offY = NvControlsLogic.StepOffset(S.offY, d, NvControlsLogic.OffsetMaxYDeg); LastAction = "offset"; }
                if (OVRInput.GetDown(OVRInput.Button.SecondaryThumbstick)) { S.offX = 0f; S.offY = 0f; LastAction = "offset reset"; }
            }
            else if (rightTrigger)
            {
                if ((d = rightY.Step(r.y, now)) != 0) StepGainLimit(d);
                if ((d = rightX.Step(r.x, now)) != 0)
                {
                    S.expLimit = NvControlsLogic.StepExposureLimit(ExpLimitNow, d, hardMaxExp);
                    EnforceLimits();
                    LastAction = "exposure limit";
                }
            }
            else if (S.auto)
            {
                if ((d = rightY.Step(r.y, now)) != 0) { S.target = autoGain.Target = NvControlsLogic.StepTarget(S.target, d); LastAction = "target"; }
                rightX.Step(r.x, now);   // keep the repeat timer in step; no action in AUTO
            }
            else
            {
                if ((d = rightY.Step(r.y, now)) != 0) StepSensorGain(d);
                if ((d = rightX.Step(r.x, now)) != 0 && bridge != null)
                {
                    bridge.StepExposure(d);
                    if (bridge.Exposure100us > ExpLimitNow) bridge.SetExposure100us(ExpLimitNow);
                    LastAction = "exposure";
                }
            }

            // ---- Left stick: FOV trim with grip, passthrough with trigger, otherwise shader gain/gamma.
            if (leftTrigger && !leftGrip)
            {
                if ((d = leftY.Step(l.y, now)) != 0) SetPassthrough(NvControlsLogic.StepPassthrough(S.passthrough, d));
                leftX.Step(l.x, now);   // keep the repeat timer in step; no action
            }
            else if (leftGrip && sizer != null)
            {
                if ((d = leftX.Step(l.x, now)) != 0) { sizer.hFovDeg = S.hFov = NvControlsLogic.StepFov(sizer.hFovDeg, d * FovTrimDeg); LastAction = "fov"; }
                if ((d = leftY.Step(l.y, now)) != 0) { sizer.vFovDeg = S.vFov = NvControlsLogic.StepFov(sizer.vFovDeg, d * FovTrimDeg); LastAction = "fov"; }
            }
            else
            {
                if ((d = leftY.Step(l.y, now)) != 0) { S.digitalGain = Mathf.Clamp(S.digitalGain * (d > 0 ? 1.1f : 1f / 1.1f), 1f, 16f); ApplyShader(); LastAction = "digital gain"; }
                if ((d = leftX.Step(l.x, now)) != 0) { S.gamma = Mathf.Clamp(S.gamma - d * 0.05f, 0.2f, 3f); ApplyShader(); LastAction = "gamma"; }
            }

            // ---- Buttons.
            // Right stick click alone = low-light comp; with right grip it is the offset reset (above).
            if (!rightGrip && OVRInput.GetDown(OVRInput.Button.SecondaryThumbstick)) ToggleDim();         // right stick click
            if (OVRInput.GetDown(OVRInput.Button.PrimaryThumbstick))                                         // left stick click
            {
                if (leftGrip) ToggleRotate180();      // + left grip: turn the picture 180°
                else if (leftTrigger) TogglePassthrough();   // + left trigger: passthrough off/on
                else CycleFrameRate();
            }
            if (OVRInput.GetDown(OVRInput.Button.Three)) ToggleVideoMode();                                  // X
            if (OVRInput.GetDown(OVRInput.Button.Two)) ToggleAuto();                                         // B
            if (OVRInput.GetDown(OVRInput.Button.Four)) { S.bin = !S.bin; ApplyShader(); LastAction = S.bin ? "noise filter ON" : "noise filter OFF"; } // Y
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

        void CycleFrameRate()
        {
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
            NvMetering.Measure(feed.Pixels, feed.Width, feed.Height, out float mean, out float clipped);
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
