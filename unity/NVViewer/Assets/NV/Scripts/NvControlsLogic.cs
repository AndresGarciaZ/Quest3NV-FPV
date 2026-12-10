using System;

namespace NV
{
    /// <summary>
    /// Pure stepping rules for the controller (unit-tested without a headset).
    /// Every control clamps at its ends: holding a stick never wraps from max to min,
    /// which in the dark would mean a sudden flash or blackout.
    /// </summary>
    public static class NvControlsLogic
    {
        public const float FovMin = 10f, FovMax = 110f;

        /// <summary>Gain after one press: current ± step, kept inside [min, max].</summary>
        public static int StepGain(int current, int dir, int min, int max, int step) =>
            Math.Clamp(current + Math.Sign(dir) * step, min, max);

        /// <summary>FOV (degrees) after a trim of dirDeg, kept inside 10–110°.</summary>
        public static float StepFov(float current, float dirDeg) =>
            Math.Clamp(current + dirDeg, FovMin, FovMax);

        /// <summary>
        /// Gain change per press: ~1% of the camera's range (100 presses end to end), but
        /// never finer than the camera accepts (UVC GET_RES) and never 0.
        /// </summary>
        public static int GainStepSize(int min, int max, int cameraRes)
        {
            int onePercent = (int)Math.Round((max - min) / 100.0);
            return Math.Max(1, Math.Max(cameraRes, onePercent));
        }

        // ---- add-nv-auto-gain

        /// <summary>
        /// Image position limits (degrees). Free placement anywhere in the visual field:
        /// yaw up to ±180° (all the way round), pitch up to ±90° (straight up/down; past that
        /// the image would flip over).
        /// </summary>
        public const float OffsetMaxXDeg = 180f, OffsetMaxYDeg = 90f, OffsetStepDeg = 0.1f;

        /// <summary>Image position (degrees) after one step, kept inside ±<paramref name="maxDeg"/>.</summary>
        public static float StepOffset(float current, int dir, float maxDeg) =>
            Math.Clamp((float)Math.Round((current + Math.Sign(dir) * OffsetStepDeg) * 10f) / 10f, -maxDeg, maxDeg);

        /// <summary>
        /// The two video modes the X button switches between, both at the chosen frame rate:
        /// 1920x1080 MJPEG (sharper, JPEG decode costs CPU/latency) or 1280x720 YUY2
        /// (uncompressed, no decode). 1080p60 YUY2 doesn't fit the Quest's USB bandwidth cap.
        /// </summary>
        public static (int w, int h, string format) VideoMode(bool yuy2) =>
            yuy2 ? (1280, 720, "YUY2") : (1920, 1080, "MJPEG");

        /// <summary>Short HUD label, e.g. "1080p MJPEG" / "720p YUY2".</summary>
        public static string VideoModeLabel(bool yuy2) => yuy2 ? "720p YUY2" : "1080p MJPEG";

        public const float PassthroughStep = 0.1f;

        /// <summary>Passthrough opacity after one step: 0 (off) … 1 in 0.1 steps, clamped.</summary>
        public static float StepPassthrough(float current, int dir) =>
            Math.Clamp((float)Math.Round((current + Math.Sign(dir) * PassthroughStep) * 10f) / 10f, 0f, 1f);

        /// <summary>Off when on; when off, back to the last opacity used (full if none).</summary>
        public static float TogglePassthrough(float current, float last) =>
            current > 0f ? 0f : (last > 0f ? last : 1f);

        /// <summary>Frame rates the left stick click cycles through, in order.</summary>
        public static readonly int[] FrameRates = { 30, 20, 10 };

        /// <summary>Next frame rate in the cycle 30 → 20 → 10 → 30. Anything else restarts at 30.</summary>
        public static int NextFrameRate(int fps)
        {
            int i = Array.IndexOf(FrameRates, fps);
            return FrameRates[(i + 1) % FrameRates.Length];
        }

        /// <summary>
        /// Rungs for the exposure LIMIT (100 µs units): 1 ms … 200 ms, same as the camera's
        /// ladder (500 = one frame at 20 fps; above 333/500 only with low-light compensation).
        /// </summary>
        static readonly int[] ExposureLimitRungs = { 10, 20, 40, 80, 166, 333, 500, 666, 1000, 2000 };

        /// <summary>Next exposure limit, never above <paramref name="hardMax"/> (one frame, or 200 ms when dim).</summary>
        public static int StepExposureLimit(int current, int dir, int hardMax)
        {
            int c = ClampExposureLimit(current, hardMax);
            if (dir > 0)
            {
                foreach (int r in ExposureLimitRungs) if (r > c && r <= hardMax) return r;
                return Math.Max(c, hardMax);
            }
            for (int i = ExposureLimitRungs.Length - 1; i >= 0; i--)
                if (ExposureLimitRungs[i] < c) return ExposureLimitRungs[i];
            return ExposureLimitRungs[0];
        }

        /// <summary>The limit actually in force: 0 (unset) means one frame; never above hardMax.</summary>
        public static int ClampExposureLimit(int limit, int hardMax) =>
            limit <= 0 ? hardMax : Math.Min(limit, hardMax);

        public const float TargetMin = 0.10f, TargetMax = 0.80f, TargetStep = 0.05f;

        /// <summary>Auto-gain brightness target after one step, 0.10 … 0.80.</summary>
        public static float StepTarget(float current, int dir) =>
            Math.Clamp((float)Math.Round((current + Math.Sign(dir) * TargetStep) * 100f) / 100f, TargetMin, TargetMax);
    }
}
