using UnityEngine;

namespace NV
{
    /// <summary>
    /// Temporary (Task 3): fills the quad with an R8 checkerboard — the same single-channel
    /// texture format the camera's luma frames will use — so head-locking and the 1:1 size can
    /// be checked on the headset before the camera is wired in (Task 4 replaces this).
    /// </summary>
    [RequireComponent(typeof(Renderer))]
    public class NvTestPattern : MonoBehaviour
    {
        public int width = 1920, height = 1080, squarePx = 120;

        void Start()
        {
            var tex = new Texture2D(width, height, TextureFormat.R8, mipChain: false, linear: true)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            var px = new byte[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    px[y * width + x] = (byte)((((x / squarePx) + (y / squarePx)) & 1) == 0 ? 230 : 25);
            tex.SetPixelData(px, 0);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            GetComponent<Renderer>().material.mainTexture = tex;
        }
    }
}
