using NUnit.Framework;

namespace NV.Tests
{
    /// <summary>Controller stepping rules: always clamped, never wrapping.</summary>
    public class NvControlsTests
    {
        [Test] public void GainStepClampsAtMax() => Assert.AreEqual(255, NvControlsLogic.StepGain(255, +1, 0, 255, 8));
        [Test] public void GainStepClampsAtMin() => Assert.AreEqual(0, NvControlsLogic.StepGain(3, -1, 0, 100, 8));
        [Test] public void GainStepMovesByStep() => Assert.AreEqual(58, NvControlsLogic.StepGain(50, +1, 0, 100, 8));

        [Test] public void FovClampsAt110() => Assert.AreEqual(110f, NvControlsLogic.StepFov(109.5f, +1f));
        [Test] public void FovTrimsByHalfDegree() => Assert.AreEqual(38f, NvControlsLogic.StepFov(38.5f, -0.5f));
        [Test] public void FovClampsAt10() => Assert.AreEqual(10f, NvControlsLogic.StepFov(10.2f, -1f));

        [Test]
        public void ShortPressIsATapOnRelease()
        {
            var p = new TapHold();
            Assert.AreEqual(TapHold.Result.None, p.Step(true, true, 1f));
            Assert.AreEqual(TapHold.Result.Tap, p.Step(false, false, 1.2f));
            Assert.AreEqual(TapHold.Result.None, p.Step(false, false, 1.3f));
        }

        [Test]
        public void LongPressIsOneHoldAndNoTap()
        {
            var p = new TapHold();
            p.Step(true, true, 1f);
            Assert.AreEqual(TapHold.Result.Hold, p.Step(false, true, 1.9f));
            Assert.AreEqual(TapHold.Result.None, p.Step(false, true, 3f));
            Assert.AreEqual(TapHold.Result.None, p.Step(false, false, 3.1f));
        }

        [Test]
        public void CancelledPressDoesNothing()
        {
            var p = new TapHold();
            p.Step(true, true, 1f);
            p.Cancel();
            Assert.AreEqual(TapHold.Result.None, p.Step(false, false, 1.1f));
        }

        [Test]
        public void ResetPictureRestoresPositionAndSize()
        {
            var s = new NvSettings { offX = 12f, offY = -5f, hFov = 90f, vFov = 50f, rotate180 = true, digitalGain = 4f, passthrough = 0f };
            s.ResetPicture();
            Assert.AreEqual((0f, 0f, 60f, 35.98f), (s.offX, s.offY, s.hFov, s.vFov));
            Assert.IsFalse(s.rotate180);
            Assert.AreEqual(1f, s.digitalGain);
            Assert.AreEqual(0f, s.passthrough);   // the background is the wearer's choice
        }

        [Test]
        public void SizeStepKeepsProportions()
        {
            var (h, v) = (60f, 35.98f);
            var before = FovQuad.Size(h, v, 2f);
            for (int i = 0; i < 20; i++) (h, v) = NvControlsLogic.StepSize(h, v, -1);
            var after = FovQuad.Size(h, v, 2f);
            Assert.AreEqual(40f, h, 1e-3f);
            Assert.AreEqual(before.x / before.y, after.x / after.y, 1e-3f);
        }
        [Test] public void SizeStepStopsAtTheLimit() => Assert.AreEqual(110f, NvControlsLogic.StepSize(110f, 80f, +1).h);

        // Finer gain resolution: ~1% of the range per press, never below the camera's own step.
        [Test] public void GainStepIsOnePercentOfRange() => Assert.AreEqual(10, NvControlsLogic.GainStepSize(0, 1000, 1));
        [Test] public void GainStepNeverBelowCameraResolution() => Assert.AreEqual(4, NvControlsLogic.GainStepSize(0, 100, 4));
        [Test] public void GainStepAtLeastOne() => Assert.AreEqual(1, NvControlsLogic.GainStepSize(0, 50, 0));

        // X button: 480p YUY2 ⇄ 480p MJPEG.
        [Test] public void VideoModeMjpegIs480p() => Assert.AreEqual((720, 480, "MJPEG"), NvControlsLogic.VideoMode(false));
        // Passthrough opacity: 0.1 steps, clamped 0..1; toggle remembers the last value.
        [Test] public void PassthroughStepsUp() => Assert.AreEqual(0.6f, NvControlsLogic.StepPassthrough(0.5f, +1), 1e-5f);
        [Test] public void PassthroughClampsAtZero() => Assert.AreEqual(0f, NvControlsLogic.StepPassthrough(0.05f, -1));
        [Test] public void PassthroughClampsAtOne() => Assert.AreEqual(1f, NvControlsLogic.StepPassthrough(1f, +1));
        [Test] public void PassthroughToggleOff() => Assert.AreEqual(0f, NvControlsLogic.TogglePassthrough(0.7f, 0.7f));
        [Test] public void PassthroughToggleBackToLast() => Assert.AreEqual(0.4f, NvControlsLogic.TogglePassthrough(0f, 0.4f));
        [Test] public void PassthroughToggleFullWhenNoLast() => Assert.AreEqual(1f, NvControlsLogic.TogglePassthrough(0f, 0f));

        [Test] public void VideoModeYuy2Is480p() => Assert.AreEqual((720, 480, "YUY2"), NvControlsLogic.VideoMode(true));
    }
}
