using System;

namespace NV
{
    /// <summary>
    /// Auto gain (add-nv-auto-gain, design D3). Keeps the image near <see cref="Target"/> by
    /// moving sensor exposure and gain, inside the wearer's limits.
    ///
    /// Everything is counted in photographic STOPS (one stop = twice the light). Error =
    /// log2(target / measured). Thinking in stops makes the loop behave the same in moonlight
    /// and in a lit room; a fixed step in raw units would be huge in one and tiny in the other.
    ///
    /// Each update (every <see cref="Cadence"/> frames, so the camera has applied the last
    /// change; UVC controls land 1–2 frames later):
    ///   1. |error| below <see cref="DeadBandStops"/> (±10 %) → do nothing. No pumping.
    ///   2. Otherwise move half the error, at most <see cref="MaxStepStops"/>. Half-steps
    ///      approach the target without overshoot even if the gain curve isn't what we assume.
    ///   3. Brighter: spend the step on EXPOSURE first (blur only, no noise) up to the exposure
    ///      limit, then on GAIN. Darker: take GAIN away first, then exposure.
    ///   4. Clipping guard: more than 5 % blown-out samples → darken at least half a stop,
    ///      so walking into light recovers fast even if the mean looks fine.
    ///
    /// Gain model: camera gain units are mapped to stops with log2(1 + 15·x), x = position in
    /// the range (0 … 1), i.e. 0 … 4 stops. An assumption (task 1.3 checks it on the headset);
    /// the closed loop only needs "more gain = brighter".
    ///
    /// Pure C#, no Unity calls: unit-tested in EditMode against a simulated camera.
    /// </summary>
    public sealed class NvAutoGain
    {
        public const float DeadBandStops = 0.15f;
        public const float LoopGain = 0.5f;
        public const float MaxStepStops = 0.5f;
        public const float ClipFraction = 0.05f;
        public const float MaxGainStops = 4f;
        public const int Cadence = 3;

        /// <summary>Wanted mean brightness, 0 … 1.</summary>
        public float Target = 0.35f;

        /// <summary>Exposure in 100 µs units, kept fractional so small steps accumulate.</summary>
        public float Exposure { get; private set; } = 1f;
        /// <summary>Gain above the camera minimum, in stops (0 … <see cref="MaxGainStops"/>).</summary>
        public float GainStops { get; private set; }

        public int ExposureValue => Math.Max(1, (int)Math.Round(Exposure));
        public int GainValue => GainFromStops(GainStops);

        int gainMin, gainMax;
        int framesSince = Cadence;     // allow a change on the first eligible frame
        int lastE = -1, lastG = -1;

        /// <summary>Start from what the camera has now (when auto turns on or after reconnect).</summary>
        public void Sync(int exposure100us, int gain, int camGainMin, int camGainMax)
        {
            gainMin = camGainMin;
            gainMax = camGainMax;
            Exposure = Math.Max(1, exposure100us);
            GainStops = StopsFromGain(gain);
            lastE = ExposureValue;
            lastG = GainValue;
            framesSince = Cadence;
        }

        /// <summary>
        /// Call once per NEW camera frame. Returns true when <see cref="ExposureValue"/> or
        /// <see cref="GainValue"/> changed and should be sent to the camera.
        /// </summary>
        /// <param name="mean">Measured brightness 0 … 1.</param>
        /// <param name="clipped">Fraction of blown-out samples 0 … 1.</param>
        /// <param name="expLimit">Highest exposure allowed now (wearer limit ∩ hard limit).</param>
        /// <param name="gainLimit">Highest gain allowed (wearer limit).</param>
        public bool Update(float mean, float clipped, int expLimit, int gainLimit)
        {
            framesSince++;
            float eMax = Math.Max(1, expLimit);
            float gsMax = Math.Min(MaxGainStops, StopsFromGain(gainLimit));

            // Limits apply at once, on every frame, regardless of the cadence.
            if (Exposure > eMax) Exposure = eMax;
            if (GainStops > gsMax) GainStops = gsMax;

            if (framesSince >= Cadence)
            {
                float err = (float)Math.Log(Target / Math.Max(mean, 1f / 255f), 2);
                if (clipped > ClipFraction) err = Math.Min(err, -MaxStepStops);
                if (Math.Abs(err) >= DeadBandStops)
                {
                    float step = Math.Clamp(err * LoopGain, -MaxStepStops, MaxStepStops);
                    if (step > 0) Brighten(step, eMax, gsMax);
                    else Darken(step);
                    framesSince = 0;
                }
            }

            int e = ExposureValue, g = GainValue;
            bool changed = e != lastE || g != lastG;
            lastE = e; lastG = g;
            return changed;
        }

        void Brighten(float stops, float eMax, float gsMax)
        {
            float e2 = Math.Min(Exposure * (float)Math.Pow(2, stops), eMax);
            float used = (float)Math.Log(e2 / Exposure, 2);
            Exposure = e2;
            float rest = stops - used;                        // what exposure couldn't give
            if (rest > 1e-4f) GainStops = Math.Min(GainStops + rest, gsMax);
        }

        void Darken(float stops)                              // stops < 0
        {
            float g2 = Math.Max(GainStops + stops, 0f);
            float rest = stops - (g2 - GainStops);            // what gain couldn't take away
            GainStops = g2;
            if (rest < -1e-4f) Exposure = Math.Max(1f, Exposure * (float)Math.Pow(2, rest));
        }

        float StopsFromGain(int g)
        {
            if (gainMax <= gainMin) return 0f;
            float x = Math.Clamp((g - gainMin) / (float)(gainMax - gainMin), 0f, 1f);
            return (float)Math.Log(1 + 15 * x, 2);
        }

        int GainFromStops(float s)
        {
            if (gainMax <= gainMin) return gainMin;
            float x = ((float)Math.Pow(2, s) - 1) / 15f;
            return gainMin + (int)Math.Round(x * (gainMax - gainMin));
        }
    }
}
