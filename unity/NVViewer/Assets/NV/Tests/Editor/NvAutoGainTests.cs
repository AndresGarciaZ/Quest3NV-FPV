using System;
using NUnit.Framework;
using Unity.Collections;

namespace NV.Tests
{
    /// <summary>
    /// add-nv-auto-gain task group 3: metering + the auto-gain loop, tested against a simulated
    /// camera whose image brightness = scene × exposure × gain factor (the loop's own model).
    /// </summary>
    public class NvAutoGainTests
    {
        // ---------------------------------------------------------------- metering

        static NativeArray<byte> Image(int w, int h, Func<int, int, byte> px)
        {
            var a = new NativeArray<byte>(w * h, Allocator.Temp);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++) a[y * w + x] = px(x, y);
            return a;
        }

        [Test]
        public void FlatImageMeasuresItsValueAndNoClipping()
        {
            using var img = Image(192, 108, (x, y) => 128);
            NvMetering.Measure(img, 192, 108, out float mean, out float clipped);
            Assert.AreEqual(128f / 255f, mean, 1e-4f);
            Assert.AreEqual(0f, clipped);
        }

        [Test]
        public void CentreCountsDouble()
        {
            // Only the centre third (1/9 of the area) is white. Unweighted mean ≈ 0.11;
            // with the centre counted twice it is 2/10 = 0.2.
            using var img = Image(192, 108, (x, y) => (byte)(x >= 64 && x < 128 && y >= 36 && y < 72 ? 255 : 0));
            NvMetering.Measure(img, 192, 108, out float mean, out _);
            Assert.AreEqual(0.2f, mean, 0.03f);
        }

        [Test]
        public void ClippedFractionCountsSamplesAt250OrMore()
        {
            // Grid columns sample x = (i + 0.5) * 3; x < 12 hits 4 of 64 columns = 6.25%.
            using var img = Image(192, 108, (x, y) => (byte)(x < 12 ? 255 : 10));
            NvMetering.Measure(img, 192, 108, out _, out float clipped);
            Assert.AreEqual(4f / 64f, clipped, 1e-4f);
        }

        // ---------------------------------------------------------------- auto gain

        const int GMin = 0, GMax = 100;

        /// <summary>Simulated camera: brightness = scene × exposure × 2^gainStops, clipped at 1.</summary>
        static float Mean(NvAutoGain ag, float scene) =>
            Math.Min(1f, scene * ag.Exposure * (float)Math.Pow(2, ag.GainStops));

        static NvAutoGain Make(int exposure, int gain)
        {
            var ag = new NvAutoGain();
            ag.Sync(exposure, gain, GMin, GMax);
            return ag;
        }

        /// <summary>One controller update = Cadence frames.</summary>
        static bool Tick(NvAutoGain ag, float mean, float clipped, int expLimit, int gainLimit)
        {
            bool changed = false;
            for (int i = 0; i < NvAutoGain.Cadence; i++) changed |= ag.Update(mean, clipped, expLimit, gainLimit);
            return changed;
        }

        [Test]
        public void DarkSceneRaisesExposureToItsLimitBeforeGain()
        {
            var ag = Make(10, GMin);
            for (int i = 0; i < 60; i++)
            {
                Tick(ag, Mean(ag, 1e-5f), 0f, 333, GMax);
                if (ag.GainValue > GMin) Assert.AreEqual(333, ag.ExposureValue, "gain rose before exposure hit its limit");
            }
            Assert.AreEqual(333, ag.ExposureValue);
            Assert.Greater(ag.GainValue, GMin);
        }

        [Test]
        public void BrightSceneLowersGainBeforeExposure()
        {
            var ag = Make(333, GMax);
            for (int i = 0; i < 60; i++)
            {
                float m = Mean(ag, 1f);
                Tick(ag, m, m >= 1f ? 0.5f : 0f, 333, GMax);
                if (ag.ExposureValue < 333) Assert.AreEqual(GMin, ag.GainValue, "exposure fell before gain hit minimum");
            }
            Assert.Less(ag.ExposureValue, 333);
        }

        [Test]
        public void InsideDeadBandNothingChanges()
        {
            var ag = Make(100, 50);
            for (int i = 0; i < 20; i++)
                Assert.IsFalse(Tick(ag, ag.Target * 1.05f, 0f, 333, GMax));
            Assert.AreEqual(100, ag.ExposureValue);
            Assert.AreEqual(50, ag.GainValue);
        }

        [Test]
        public void LimitsAreNeverExceeded()
        {
            var ag = Make(10, GMin);
            for (int i = 0; i < 100; i++)
            {
                Tick(ag, 0f, 0f, 200, 40);
                Assert.LessOrEqual(ag.ExposureValue, 200);
                Assert.LessOrEqual(ag.GainValue, 40);
            }
            Assert.AreEqual(200, ag.ExposureValue);
            Assert.AreEqual(40, ag.GainValue);
        }

        [Test]
        public void LoweringALimitPullsTheValueDownAtOnce()
        {
            var ag = Make(333, 90);
            Assert.IsTrue(ag.Update(ag.Target, 0f, 100, 30));   // first frame, before the cadence
            Assert.AreEqual(100, ag.ExposureValue);
            Assert.AreEqual(30, ag.GainValue);
        }

        [Test]
        public void ClippingForcesDarkeningEvenAtTarget()
        {
            var ag = Make(100, GMin);
            Tick(ag, ag.Target, 0.10f, 333, GMax);
            Assert.Less(ag.ExposureValue, 100);
        }

        [Test]
        public void ChangesAtMostEveryCadenceFrames()
        {
            var ag = Make(10, GMin);
            int changes = 0;
            for (int f = 0; f < NvAutoGain.Cadence * 5; f++)
                if (ag.Update(0f, 0f, 333, GMax)) changes++;
            Assert.LessOrEqual(changes, 5);
            Assert.GreaterOrEqual(changes, 4);
        }

        [Test]
        public void ConvergesWithoutOscillating()
        {
            // Scene where the target needs exposure ~333 plus about 1.5 stops of gain.
            var ag = Make(10, GMin);
            float scene = ag.Target / (333f * (float)Math.Pow(2, 1.5));
            int converged = -1;
            for (int i = 0; i < 60; i++)
            {
                bool changed = Tick(ag, Mean(ag, scene), 0f, 333, GMax);
                float err = Math.Abs((float)Math.Log(Mean(ag, scene) / ag.Target, 2));
                if (converged < 0 && err < NvAutoGain.DeadBandStops) converged = i;
                if (converged >= 0 && i > converged) Assert.IsFalse(changed, "changed again after converging (pumping)");
            }
            Assert.GreaterOrEqual(converged, 0, "never converged");
            Assert.LessOrEqual(converged, 30);
        }
    }

    /// <summary>add-nv-auto-gain task group 4: limit/target/offset stepping, settings, version.</summary>
    public class NvAutoGainControlsTests
    {
        [Test]
        public void OffsetStepsFreelyAndClampsAtItsMax()
        {
            const float X = NvControlsLogic.OffsetMaxXDeg, Y = NvControlsLogic.OffsetMaxYDeg;
            Assert.AreEqual(0.1f, NvControlsLogic.StepOffset(0f, +1, X), 1e-5f);
            Assert.AreEqual(-0.1f, NvControlsLogic.StepOffset(0f, -1, X), 1e-5f);
            Assert.AreEqual(10.1f, NvControlsLogic.StepOffset(10f, +1, X), 1e-4f);      // old ±10° limit is gone
            Assert.AreEqual(-45.1f, NvControlsLogic.StepOffset(-45f, -1, Y), 1e-4f);
            Assert.AreEqual(180f, NvControlsLogic.StepOffset(180f, +1, X), 1e-5f);
            Assert.AreEqual(-90f, NvControlsLogic.StepOffset(-90f, -1, Y), 1e-5f);
        }

        [Test]
        public void FrameRateCyclesThirtyTwentyTen()
        {
            Assert.AreEqual(30, NvControlsLogic.NextFrameRate(60));
            Assert.AreEqual(20, NvControlsLogic.NextFrameRate(30));
            Assert.AreEqual(10, NvControlsLogic.NextFrameRate(20));
            Assert.AreEqual(60, NvControlsLogic.NextFrameRate(10));
            Assert.AreEqual(60, NvControlsLogic.NextFrameRate(15));   // unknown saved value
        }

        [Test]
        public void ExposureLimitStepsOnTheLadderUpToTheHardMax()
        {
            Assert.AreEqual(333, NvControlsLogic.StepExposureLimit(166, +1, 333));
            Assert.AreEqual(333, NvControlsLogic.StepExposureLimit(333, +1, 333));    // dim off @30
            Assert.AreEqual(500, NvControlsLogic.StepExposureLimit(333, +1, 2000));   // dim on
            Assert.AreEqual(166, NvControlsLogic.StepExposureLimit(333, -1, 333));
            Assert.AreEqual(10, NvControlsLogic.StepExposureLimit(10, -1, 333));      // 1 ms floor
        }

        [Test]
        public void ExposureLimitIsClampedWhenDimTurnsOff()
        {
            Assert.AreEqual(333, NvControlsLogic.ClampExposureLimit(1000, 333));
            Assert.AreEqual(500, NvControlsLogic.ClampExposureLimit(1000, 500));
            Assert.AreEqual(166, NvControlsLogic.ClampExposureLimit(166, 333));
            Assert.AreEqual(333, NvControlsLogic.ClampExposureLimit(0, 333));        // 0 = unset → one frame
        }

        [Test]
        public void TargetStepsAndClamps()
        {
            Assert.AreEqual(0.40f, NvControlsLogic.StepTarget(0.35f, +1), 1e-5f);
            Assert.AreEqual(0.80f, NvControlsLogic.StepTarget(0.80f, +1), 1e-5f);
            Assert.AreEqual(0.10f, NvControlsLogic.StepTarget(0.10f, -1), 1e-5f);
        }

        [Test]
        public void SettingsRoundTripThroughPlayerPrefs()
        {
            const string prefix = "nvtest.";
            var s = new NvSettings(prefix)
            {
                auto = true, target = 0.45f, gainLimit = 77, expLimit = 500, dim = true,
                fps = 20, offX = 1.3f, offY = -0.7f, hFov = 40f, vFov = 23f, bin = true, rotate180 = true,
            };
            s.Save();
            var r = new NvSettings(prefix);
            r.Load();
            Assert.IsTrue(r.auto);
            Assert.AreEqual(0.45f, r.target, 1e-5f);
            Assert.AreEqual(77, r.gainLimit);
            Assert.AreEqual(500, r.expLimit);
            Assert.IsTrue(r.dim);
            Assert.AreEqual(20, r.fps);
            Assert.IsTrue(r.bin);
            Assert.IsTrue(r.rotate180);
            Assert.AreEqual(1.3f, r.offX, 1e-5f);
            Assert.AreEqual(-0.7f, r.offY, 1e-5f);
            r.DeleteAll();
        }

        [Test]
        public void FreshSettingsHaveSpecDefaults()
        {
            var s = new NvSettings("nvtest.fresh.");
            s.DeleteAll();
            s.Load();
            Assert.IsFalse(s.auto);
            Assert.IsFalse(s.dim);
            Assert.AreEqual(60, s.fps);
            Assert.IsFalse(s.rotate180);       // a capture card's picture is already upright
            Assert.AreEqual(0, s.gainLimit);   // 0 = camera maximum
            Assert.AreEqual(0, s.expLimit);    // 0 = one frame
            Assert.AreEqual(0f, s.offX);
        }

        [Test]
        public void VersionCodeGrowsWithVersion()
        {
            Assert.AreEqual(100, NvVersion.Code("0.1.0"));
            Assert.AreEqual(10203, NvVersion.Code("1.2.3"));
            Assert.Greater(NvVersion.Code("0.1.1"), NvVersion.Code("0.1.0"));
        }
    }
}
