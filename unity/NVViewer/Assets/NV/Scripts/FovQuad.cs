using UnityEngine;

namespace NV
{
    /// <summary>
    /// The 1:1 rule. A camera with horizontal FOV h sees, at distance d, a strip of the world
    /// 2·d·tan(h/2) wide (half the angle each side of the optical axis). A quad of exactly that
    /// size at that distance therefore covers the same angle in the headset as the scene covers
    /// for the camera, so things look life-size: no zoom, no shrink.
    ///
    ///        camera            quad at distance d
    ///          /|              ┌──────────────┐
    ///         / | h/2          │              │  width = 2·d·tan(h/2)
    ///   eye  <──┼──── d ───────┤              │
    ///         \ | h/2          │              │
    ///          \|              └──────────────┘
    ///
    /// The distance itself doesn't change the apparent size (twice as far, twice as big). It
    /// only sets where your eyes focus and converge: 2 m is comfortable on Quest 3.
    /// </summary>
    public static class FovQuad
    {
        /// <returns>Quad (width, height) in metres for the given FOV (degrees) and distance (metres).</returns>
        public static Vector2 Size(float hFovDeg, float vFovDeg, float distanceM)
        {
            float w = 2f * distanceM * Mathf.Tan(0.5f * hFovDeg * Mathf.Deg2Rad);
            float h = 2f * distanceM * Mathf.Tan(0.5f * vFovDeg * Mathf.Deg2Rad);
            return new Vector2(w, h);
        }
    }
}
