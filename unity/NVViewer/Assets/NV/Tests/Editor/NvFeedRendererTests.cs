using NUnit.Framework;

namespace NV.Tests
{
    /// <summary>
    /// The texture buffer is sized for one camera mode. If the camera switches mode (replug,
    /// fallback), uploading before the texture is recreated would read/write the wrong number
    /// of bytes. These pin the size math and the guard (Review Focus 5, Unity side).
    /// </summary>
    public class NvFeedRendererTests
    {
        [Test]
        public void ExpectedBytesIsFourBytesPerPixel()
        {
            // RGBA: exactly four bytes per pixel, no row padding.
            Assert.AreEqual(1920 * 1080 * 4, NvFeedRenderer.ExpectedBytes(1920, 1080));
            Assert.AreEqual(1280 * 720 * 4, NvFeedRenderer.ExpectedBytes(1280, 720));
        }

        [Test]
        public void RejectsWrongBufferSize()
        {
            int buffer1080 = NvFeedRenderer.ExpectedBytes(1920, 1080);
            Assert.IsFalse(NvFeedRenderer.CanUpload(1280, 720, buffer1080), "mode changed: smaller frame");
            Assert.IsFalse(NvFeedRenderer.CanUpload(3840, 2160, buffer1080), "mode changed: larger frame");
            Assert.IsTrue(NvFeedRenderer.CanUpload(1920, 1080, buffer1080));
        }

        /// <summary>Where camera pixel (u,v) (row 0 = top) lands after the material tiling.</summary>
        static UnityEngine.Vector2 Map(bool rotate180, float u, float v)
        {
            NvFeedRenderer.FeedTiling(rotate180, out var s, out var o);
            return new UnityEngine.Vector2(u * s.x + o.x, v * s.y + o.y);
        }

        [Test]
        public void UprightTilingOnlyFlipsRows()
        {
            // Camera row 0 is the top of the image; Unity's v=1 is the top of the quad.
            Assert.AreEqual(new UnityEngine.Vector2(0f, 1f), Map(false, 0f, 0f));
            Assert.AreEqual(new UnityEngine.Vector2(1f, 0f), Map(false, 1f, 1f));
        }

        [Test]
        public void Rotate180SwapsOppositeCorners()
        {
            // Quest 3 mount: the camera sits upside down, so every corner moves to its opposite.
            Assert.AreEqual(Map(false, 1f, 1f), Map(true, 0f, 0f));
            Assert.AreEqual(Map(false, 0f, 0f), Map(true, 1f, 1f));
            Assert.AreEqual(Map(false, 0f, 1f), Map(true, 1f, 0f));
            Assert.AreEqual(Map(false, 0.5f, 0.5f), Map(true, 0.5f, 0.5f), "centre stays put");
        }

        [Test]
        public void RejectsNoModeOrNoBuffer()
        {
            Assert.IsFalse(NvFeedRenderer.CanUpload(0, 0, 0), "not streaming, no texture yet");
            Assert.IsFalse(NvFeedRenderer.CanUpload(1920, 1080, 0), "streaming, texture not created yet");
        }
    }
}
