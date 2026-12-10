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

        // Finer gain resolution: ~1% of the range per press, never below the camera's own step.
        [Test] public void GainStepIsOnePercentOfRange() => Assert.AreEqual(10, NvControlsLogic.GainStepSize(0, 1000, 1));
        [Test] public void GainStepNeverBelowCameraResolution() => Assert.AreEqual(4, NvControlsLogic.GainStepSize(0, 100, 4));
        [Test] public void GainStepAtLeastOne() => Assert.AreEqual(1, NvControlsLogic.GainStepSize(0, 50, 0));

        // X button: 1080p MJPEG ⇄ 720p YUY2.
        [Test] public void VideoModeMjpegIs1080p() => Assert.AreEqual((1920, 1080, "MJPEG"), NvControlsLogic.VideoMode(false));
        // Passthrough opacity: 0.1 steps, clamped 0..1; toggle remembers the last value.
        [Test] public void PassthroughStepsUp() => Assert.AreEqual(0.6f, NvControlsLogic.StepPassthrough(0.5f, +1), 1e-5f);
        [Test] public void PassthroughClampsAtZero() => Assert.AreEqual(0f, NvControlsLogic.StepPassthrough(0.05f, -1));
        [Test] public void PassthroughClampsAtOne() => Assert.AreEqual(1f, NvControlsLogic.StepPassthrough(1f, +1));
        [Test] public void PassthroughToggleOff() => Assert.AreEqual(0f, NvControlsLogic.TogglePassthrough(0.7f, 0.7f));
        [Test] public void PassthroughToggleBackToLast() => Assert.AreEqual(0.4f, NvControlsLogic.TogglePassthrough(0f, 0.4f));
        [Test] public void PassthroughToggleFullWhenNoLast() => Assert.AreEqual(1f, NvControlsLogic.TogglePassthrough(0f, 0f));

        [Test] public void VideoModeYuy2Is720p() => Assert.AreEqual((1280, 720, "YUY2"), NvControlsLogic.VideoMode(true));
    }
}
