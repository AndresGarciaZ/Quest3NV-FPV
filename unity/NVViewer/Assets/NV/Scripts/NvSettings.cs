using UnityEngine;

namespace NV
{
    /// <summary>
    /// Everything the wearer tunes, saved in PlayerPrefs (Android SharedPreferences on Quest).
    /// Missing keys (first launch, or a build older than the key) fall back to the defaults
    /// below, which are the spec's defaults: auto gain OFF, low-light compensation OFF, 60 fps, 720x480 MJPEG.
    /// The prefix lets tests use their own keys without touching the real settings.
    /// </summary>
    public sealed class NvSettings
    {
        readonly string k;
        public NvSettings(string prefix = "nv.") { k = prefix; }

        // Camera values last set by hand or by auto gain (0 = use the camera's default).
        public int exposure100us, gain;
        // Shader (display) settings.
        public float digitalGain = 1f, gamma = 1f;
        public bool yuy2;          // video mode: true = 720x480 YUY2, false = 720x480 MJPEG (X button)
        public bool bin;           // shader noise filter (software 2x2 binning)
        public bool rotate180;     // only for a camera mounted upside down
        public float passthrough = 1f;     // Quest passthrough opacity around the picture, 0 = off
        public float passthroughLast = 1f; // opacity to return to when toggled back on
        // Picture size, 16:9 (FOV trim) and mount calibration offset, degrees.
        public float hFov = 60f, vFov = 35.98f, offX, offY;
        // add-nv-auto-gain.
        public bool auto;
        public float target = 0.35f;
        public int gainLimit;      // 0 = camera maximum
        public int expLimit;       // 0 = one frame time
        public bool dim;
        public int fps = 60;

        /// <summary>Picture back to the app's defaults: position, size, rotation, digital
        /// gain, gamma, noise filter. Keeps the video mode, the background (passthrough) and the camera's own exposure and gain.</summary>
        public void ResetPicture()
        {
            var d = new NvSettings();
            offX = d.offX; offY = d.offY; hFov = d.hFov; vFov = d.vFov; rotate180 = d.rotate180;
            digitalGain = d.digitalGain; gamma = d.gamma; bin = d.bin;
        }

        public void Load()
        {
            exposure100us = PlayerPrefs.GetInt(k + "exposure100us", 0);
            gain = PlayerPrefs.GetInt(k + "gain", 0);
            digitalGain = PlayerPrefs.GetFloat(k + "digitalGain", digitalGain);
            gamma = PlayerPrefs.GetFloat(k + "gamma", gamma);
            yuy2 = PlayerPrefs.GetInt(k + "yuy2", 0) == 1;
            bin = PlayerPrefs.GetInt(k + "bin", 0) == 1;
            rotate180 = PlayerPrefs.GetInt(k + "rotate180", 0) == 1;
            passthrough = PlayerPrefs.GetFloat(k + "passthrough", 1f);
            passthroughLast = PlayerPrefs.GetFloat(k + "passthroughLast", 1f);
            hFov = PlayerPrefs.GetFloat(k + "hFov", hFov);
            vFov = PlayerPrefs.GetFloat(k + "vFov", vFov);
            offX = PlayerPrefs.GetFloat(k + "offX", 0f);
            offY = PlayerPrefs.GetFloat(k + "offY", 0f);
            auto = PlayerPrefs.GetInt(k + "auto", 0) == 1;
            target = PlayerPrefs.GetFloat(k + "target", target);
            gainLimit = PlayerPrefs.GetInt(k + "gainLimit", 0);
            expLimit = PlayerPrefs.GetInt(k + "expLimit", 0);
            dim = PlayerPrefs.GetInt(k + "dim", 0) == 1;
            // "fps" (without 2) is ignored: 0.6.0 could save 30 there from a stray stick click.
            fps = PlayerPrefs.GetInt(k + "fps2", 60);
        }

        public void Save()
        {
            PlayerPrefs.SetInt(k + "exposure100us", exposure100us);
            PlayerPrefs.SetInt(k + "gain", gain);
            PlayerPrefs.SetFloat(k + "digitalGain", digitalGain);
            PlayerPrefs.SetFloat(k + "gamma", gamma);
            PlayerPrefs.SetInt(k + "yuy2", yuy2 ? 1 : 0);
            PlayerPrefs.SetInt(k + "bin", bin ? 1 : 0);
            PlayerPrefs.SetInt(k + "rotate180", rotate180 ? 1 : 0);
            PlayerPrefs.SetFloat(k + "passthrough", passthrough);
            PlayerPrefs.SetFloat(k + "passthroughLast", passthroughLast);
            PlayerPrefs.SetFloat(k + "hFov", hFov);
            PlayerPrefs.SetFloat(k + "vFov", vFov);
            PlayerPrefs.SetFloat(k + "offX", offX);
            PlayerPrefs.SetFloat(k + "offY", offY);
            PlayerPrefs.SetInt(k + "auto", auto ? 1 : 0);
            PlayerPrefs.SetFloat(k + "target", target);
            PlayerPrefs.SetInt(k + "gainLimit", gainLimit);
            PlayerPrefs.SetInt(k + "expLimit", expLimit);
            PlayerPrefs.SetInt(k + "dim", dim ? 1 : 0);
            PlayerPrefs.SetInt(k + "fps2", fps);
            PlayerPrefs.Save();
        }

        /// <summary>Remove every key with this prefix (tests clean up after themselves).</summary>
        public void DeleteAll()
        {
            foreach (var name in new[] { "exposure100us", "gain", "digitalGain", "gamma", "yuy2", "bin", "rotate180", "passthrough", "passthroughLast", "hFov", "vFov",
                         "offX", "offY", "auto", "target", "gainLimit", "expLimit", "dim", "fps", "fps2" })
                PlayerPrefs.DeleteKey(k + name);
        }
    }
}
