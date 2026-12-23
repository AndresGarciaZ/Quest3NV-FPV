using Unity.Collections;

namespace NV
{
    /// <summary>
    /// How bright is the camera image? Reads the frame already sitting in the texture's CPU
    /// memory (no copy, no GPU readback) on a coarse 64 × 36 grid: 2304 bytes per frame, about
    /// 0.05 ms. The centre third of the image counts double, because that is where the wearer
    /// looks; a lamp in a corner then can't darken the whole picture on its own.
    ///
    /// It measures raw sensor brightness, before the shader's digital gain, gamma and invert,
    /// so those display settings never confuse auto gain.
    /// </summary>
    public static class NvMetering
    {
        public const int GridW = 64, GridH = 36;
        /// <summary>Samples at or above this count as clipped (blown-out white).</summary>
        public const byte ClipLevel = 250;

        /// <param name="mean">Centre-weighted mean brightness, 0 (black) … 1 (white).</param>
        /// <param name="clipped">Fraction of samples ≥ <see cref="ClipLevel"/>, 0 … 1 (unweighted).</param>
        /// <param name="bytesPerPixel">1 for R8, 4 for RGBA.</param>
        /// <param name="channel">Byte within the pixel to read (1 = green in RGBA).</param>
        public static void Measure(NativeArray<byte> px, int w, int h, out float mean, out float clipped,
                                   int bytesPerPixel = 1, int channel = 0)
        {
            mean = 0f; clipped = 0f;
            if (w <= 0 || h <= 0 || px.Length < w * h * bytesPerPixel) return;

            int x0 = w / 3, x1 = 2 * w / 3, y0 = h / 3, y1 = 2 * h / 3;
            long sum = 0, weights = 0;
            int clip = 0;
            for (int gy = 0; gy < GridH; gy++)
            {
                int y = (int)((gy + 0.5f) * h / GridH);     // centre of each grid cell
                int row = y * w;
                bool midY = y >= y0 && y < y1;
                for (int gx = 0; gx < GridW; gx++)
                {
                    int x = (int)((gx + 0.5f) * w / GridW);
                    byte v = px[(row + x) * bytesPerPixel + channel];
                    int wt = midY && x >= x0 && x < x1 ? 2 : 1;
                    sum += v * wt;
                    weights += wt;
                    if (v >= ClipLevel) clip++;
                }
            }
            mean = sum / (255f * weights);
            clipped = clip / (float)(GridW * GridH);
        }
    }
}
