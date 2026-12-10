using NUnit.Framework;
using NV;
using UnityEngine;

namespace NV.Tests
{
    /// <summary>
    /// 1:1 rule: a quad at distance d covers exactly the camera's field of view when it is
    /// 2·d·tan(hFov/2) wide and 2·d·tan(vFov/2) tall. Defaults are the 16 mm C-mount lens
    /// on the IMX585 (38.52° × 22.35°, calculated from the 11.18 × 6.32 mm active area).
    /// </summary>
    public class FovQuadTests
    {
        const float Tol = 1e-3f;

        [Test]
        public void SizeAtOneMetreMatchesLensFov()
        {
            Vector2 s = FovQuad.Size(38.52f, 22.35f, 1f);
            Assert.AreEqual(0.6989f, s.x, Tol);
            Assert.AreEqual(0.3951f, s.y, Tol);
        }

        [Test]
        public void SizeScalesLinearlyWithDistance()
        {
            Vector2 s = FovQuad.Size(38.52f, 22.35f, 2f);
            Assert.AreEqual(1.3978f, s.x, Tol);
            Assert.AreEqual(0.7902f, s.y, Tol);
        }

        [Test]
        public void ZeroFovGivesZeroWidth()
        {
            Assert.AreEqual(0f, FovQuad.Size(0f, 10f, 1f).x);
        }
    }
}
