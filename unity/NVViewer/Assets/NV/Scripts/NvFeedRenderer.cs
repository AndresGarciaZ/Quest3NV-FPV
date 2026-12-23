using Unity.Collections;
using UnityEngine;

namespace NV
{
    /// <summary>
    /// Shows the camera feed on this quad. Owns an RGBA32 texture (4 bytes per pixel, sRGB)
    /// whose CPU memory is handed to <see cref="NvCameraBridge"/> once; each
    /// frame Kotlin writes the newest camera frame straight into it and we upload it to the GPU.
    /// Quad size/position is NvQuadSizer's job (1:1 FOV), not this class's.
    /// </summary>
    [RequireComponent(typeof(Renderer))]
    public class NvFeedRenderer : MonoBehaviour
    {
        public NvCameraBridge bridge;
        [Tooltip("Write fps/state to logcat every N seconds (0 = off)")]
        public float logEverySeconds = 2f;
        [Tooltip("Rotate the image 180° (only for a camera mounted upside down)")]
        public bool rotate180 = false;

        Texture2D tex;
        NativeArray<byte> pixels;      // the texture's own CPU memory (not a copy)
        int texW, texH;
        int uploads;
        float nextLog;

        /// <summary>Counts uploaded camera frames; changes when <see cref="Pixels"/> holds a new one.</summary>
        public int FrameCounter { get; private set; }
        /// <summary>The newest frame (RGBA, row-major), for metering. Valid while streaming.</summary>
        public NativeArray<byte> Pixels => pixels;
        public int Width => texW;
        public int Height => texH;

        public const int BytesPerPixel = 4;
        /// <summary>Bytes in one RGBA frame: four bytes per pixel, no row padding.</summary>
        public static int ExpectedBytes(int w, int h) => w * h * BytesPerPixel;

        /// <summary>
        /// Upload only when the camera's current mode exactly fills the texture buffer. After a
        /// mode change the texture must be recreated first; until then, skip.
        /// </summary>
        public static bool CanUpload(int modeW, int modeH, int bufferBytes) =>
            modeW > 0 && modeH > 0 && bufferBytes > 0 && bufferBytes == ExpectedBytes(modeW, modeH);

        /// <summary>
        /// Material tiling (uv * scale + offset) that orients the camera frame on the quad.
        /// Camera rows run top→bottom, Unity textures bottom→top, so upright = flip V.
        /// 180° = flip U and V on top of that; the two V flips cancel, leaving a U flip.
        /// Done on the GPU so the zero-copy frame upload is untouched.
        /// </summary>
        public static void FeedTiling(bool rotate180, out Vector2 scale, out Vector2 offset)
        {
            scale = rotate180 ? new Vector2(-1f, 1f) : new Vector2(1f, -1f);
            offset = rotate180 ? new Vector2(1f, 0f) : new Vector2(0f, 1f);
        }

        void Start()
        {
            if (bridge == null) bridge = GetComponent<NvCameraBridge>();
            if (bridge != null) bridge.StartCamera();
        }

        void Update()
        {
            if (bridge == null) return;

            // Two cheap JNI int calls per frame: follow mode changes immediately.
            int w = bridge.ModeWidth, h = bridge.ModeHeight;
            if (w > 0 && (w != texW || h != texH)) CreateTexture(w, h);

            if (CanUpload(w, h, tex != null ? pixels.Length : 0) && bridge.ReadLatest() >= 0)
            {
                tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);   // CPU → GPU
                uploads++;
                FrameCounter++;
            }

            if (logEverySeconds > 0 && Time.unscaledTime >= nextLog)
            {
                Debug.Log($"[NV] {bridge.State} uploads/s={uploads / logEverySeconds:F1} {bridge.Stats}");
                uploads = 0;
                nextLog = Time.unscaledTime + logEverySeconds;
            }
        }

        void CreateTexture(int w, int h)
        {
            if (tex != null) Destroy(tex);
            tex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false, linear: false)
            {
                name = "NvCameraRgba",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            pixels = tex.GetPixelData<byte>(0);   // valid until the texture is destroyed
            bridge.SetFrameBuffer(pixels);
            texW = w; texH = h;

            var mat = GetComponent<Renderer>().material;
            mat.mainTexture = tex;
            ApplyOrientation();
            Debug.Log($"[NV] feed texture {w}x{h} RGBA rotate180={rotate180}");
        }

        /// <summary>Turn the picture 180° (or back) at runtime; also used for the saved setting.</summary>
        public void SetRotate180(bool on)
        {
            rotate180 = on;
            ApplyOrientation();
        }

        void ApplyOrientation()
        {
            var mat = GetComponent<Renderer>().material;
            FeedTiling(rotate180, out var scale, out var offset);
            mat.mainTextureScale = scale;
            mat.mainTextureOffset = offset;
        }

        void OnDestroy()
        {
            if (tex != null) Destroy(tex);
        }
    }
}
