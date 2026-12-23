using UnityEngine;

namespace NV
{
    /// <summary>
    /// Three lines of dim red text just below the camera quad:
    ///   1. app version, camera state, measured fps, exposure (ms), gain
    ///   2. shader settings, FOV, last control used
    ///   3. AUTO/MAN + target, gain/exposure limits, DIM, frame rate, calibration offset
    /// Red and dim so it doesn't spoil dark adaptation. Head-locked like the quad
    /// (child of CenterEyeAnchor), repositioned when the quad's FOV/distance changes.
    /// </summary>
    public class NvHud : MonoBehaviour
    {
        public NvCameraBridge bridge;
        public NvQuadSizer sizer;
        public NvControls controls;
        public bool visible = true;
        public Color color = new Color(0.55f, 0.08f, 0.08f);

        TextMesh text;
        MeshRenderer textRenderer;
        float nextUpdate;
        bool recording;

        void Awake()
        {
            textRenderer = GetComponent<MeshRenderer>();
            if (textRenderer == null) textRenderer = gameObject.AddComponent<MeshRenderer>();
            text = GetComponent<TextMesh>();
            if (text == null) text = gameObject.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.font = font;
            text.fontSize = 48;
            text.characterSize = 0.006f;        // ≈ 2.5 cm line height at 2 m: small but legible
            text.anchor = TextAnchor.UpperCenter;
            text.alignment = TextAlignment.Center;
            text.color = color;
            textRenderer.sharedMaterial = font.material;
        }

        /// <summary>"PT 0.7", "PT off", or "PT n/a" when the headset/runtime can't do passthrough.</summary>
        string PassthroughLabel(float opacity)
        {
            var pt = controls != null ? controls.passthrough : null;
            if (pt != null && !pt.Supported) return "PT n/a";
            return (opacity <= 0f ? "PT off" : $"PT {opacity:F1}")
                + (pt != null && pt.BoundaryHidden ? "  boundary off" : "  boundary on");
        }

        void LateUpdate()
        {
            // Hidden HUD: still show the one-line REC status while a recording is running.
            textRenderer.enabled = visible || recording;
            if (sizer != null)
            {
                // Just under the quad's lower edge, at the same distance.
                Vector2 s = FovQuad.Size(sizer.hFovDeg, sizer.vFovDeg, sizer.distanceM);
                transform.localPosition = new Vector3(0f, -s.y * 0.5f - 0.02f, sizer.distanceM);
                transform.localRotation = Quaternion.identity;
            }
            if (bridge == null || Time.unscaledTime < nextUpdate) return;
            nextUpdate = Time.unscaledTime + 0.25f;   // 4 Hz: plenty for a status line
            recording = bridge.IsRecording;
            string rec = bridge.RecordingInfo;
            if (!visible) { text.text = rec; return; }

            string state = bridge.State;
            string line1 = "v" + NvVersion.Current + "  " + (state == "STREAMING"
                ? $"{bridge.Stats}  exp {bridge.Exposure100us / 10f:F1} ms  gain {bridge.Gain}"
                : state == "NO_DEVICE" ? "NO CAMERA - plug in the capture card" : $"{state}: {bridge.Message}");
            string line2 = "", line3 = "";
            if (controls != null && sizer != null)
            {
                var s = controls.S;
                line2 = $"dgain x{s.digitalGain:F2}  gamma {s.gamma:F2}  {NvControlsLogic.VideoModeLabel(s.yuy2)}{(s.bin ? "  BIN" : "")}  {PassthroughLabel(s.passthrough)}  fov {sizer.hFovDeg:F1}x{sizer.vFovDeg:F1}  {controls.LastAction}";
                // What was asked for and the mode the capture card really opened in. Line 1 has the
                // measured rate, so a card that announces 60 but delivers 30 shows up here.
                string fpsNote = $"  set {s.fps}fps" + (controls.IsStreaming ? $" card {bridge.ActiveFps}fps" : "");
                line3 = (s.auto ? $"AUTO tgt {s.target:F2}" : "MAN")
                    + $"  lim gain {controls.GainLimitNow} exp {controls.ExpLimitNow / 10f:F1} ms"
                    + (s.dim ? "  DIM" : "") + fpsNote
                    + $"  off {s.offX:+0.0;-0.0;0.0},{s.offY:+0.0;-0.0;0.0} deg";
            }
            text.text = (rec == "" ? "" : rec + "\n") + line1 + "\n" + line2 + "\n" + line3;
        }
    }
}
