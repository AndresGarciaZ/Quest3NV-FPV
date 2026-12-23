namespace NV
{
    /// <summary>
    /// App version. Bump <see cref="Current"/> for every APK that goes to the headset: it is
    /// part of the app's name in the Quest library ("NV Viewer 0.2.0"), the APK file name and
    /// the HUD, so you can always tell which build is installed.
    /// </summary>
    public static class NvVersion
    {
        public const string Current = "0.6.3";

        /// <summary>Android versionCode: major·10000 + minor·100 + patch (0.1.0 → 100).</summary>
        public static int Code(string v)
        {
            var p = v.Split('.');
            int Part(int i) => i < p.Length && int.TryParse(p[i], out int n) ? n : 0;
            return Part(0) * 10000 + Part(1) * 100 + Part(2);
        }
    }
}
