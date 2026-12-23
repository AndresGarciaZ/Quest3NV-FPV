using System;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Android;

namespace NV
{
    /// <summary>
    /// C# side of the nvuvc AAR (Kotlin class com.nv.uvc.NvCamera).
    ///
    /// Frame path, per frame, with zero allocations:
    ///   NvFeedRenderer gives us the texture's own CPU memory (NativeArray) once → we wrap it
    ///   in a Java *direct* ByteBuffer (same memory, no copy) → each frame Kotlin's
    ///   readLatest(ByteBuffer) copies the newest camera frame straight into the texture.
    ///
    /// Why raw AndroidJNI calls instead of AndroidJavaObject.Call(...): Call(...) boxes its
    /// arguments into a new object[] every time. With the method ID looked up once and a reused
    /// jvalue[], the per-frame call produces no garbage, so no GC hitches in the headset.
    /// Rare calls (start, exposure, gain, status) use the convenient AndroidJavaObject API.
    /// </summary>
    public class NvCameraBridge : MonoBehaviour
    {
        const string CameraClass = "com.nv.uvc.NvCamera";
        // Both are runtime permissions on Horizon OS; without USB_CAMERA the USB dialog
        // is denied silently. User can also grant them under Settings → Privacy & Safety →
        // App Permissions → Connected Cameras.
        static readonly string[] RuntimePermissions =
            { "android.permission.CAMERA", "horizonos.permission.USB_CAMERA" };

        AndroidJavaObject cam;
        IntPtr camRef;                       // raw jobject inside `cam` (owned by it)
        IntPtr midReadLatest, midWidth, midHeight;
        readonly jvalue[] readArgs = new jvalue[1];
        readonly jvalue[] noArgs = new jvalue[0];
        IntPtr bufferRef;                    // global ref to the direct ByteBuffer
        bool wantRunning;

        static bool OnAndroid => Application.platform == RuntimePlatform.Android;

        // ---- Status (rare calls, fine to allocate)
        public string State => cam != null ? cam.Call<string>("stateName") : "NO_PLUGIN";
        public string Stats => cam != null ? cam.Call<string>("stats") : "";
        public string Message => cam != null ? cam.Call<string>("getMessage") : "";

        // ---- Per-frame calls (no allocation)
        public int ModeWidth => cam != null ? AndroidJNI.CallIntMethod(camRef, midWidth, noArgs) : 0;
        public int ModeHeight => cam != null ? AndroidJNI.CallIntMethod(camRef, midHeight, noArgs) : 0;

        public bool StartCamera()
        {
            wantRunning = true;
            if (!OnAndroid) return false;
            if (cam == null)
            {
                cam = new AndroidJavaObject(CameraClass, AndroidApplication.currentActivity);
                camRef = cam.GetRawObject();
                IntPtr cls = cam.GetRawClass();
                midReadLatest = AndroidJNI.GetMethodID(cls, "readLatest", "(Ljava/nio/ByteBuffer;)J");
                midWidth = AndroidJNI.GetMethodID(cls, "activeWidth", "()I");
                midHeight = AndroidJNI.GetMethodID(cls, "activeHeight", "()I");
            }

            var missing = Array.FindAll(RuntimePermissions, p => !Permission.HasUserAuthorizedPermission(p));
            if (missing.Length > 0)
            {
                // NvCamera reports NO_PERMISSION until granted; start() again once it is.
                var cb = new PermissionCallbacks();
                cb.PermissionGranted += _ => { if (wantRunning) cam.Call<bool>("start"); };
                Permission.RequestUserPermissions(missing, cb);
            }
            return cam.Call<bool>("start");
        }

        public void StopCamera()
        {
            wantRunning = false;
            cam?.Call("stop");
        }

        /// <summary>
        /// Point Kotlin at the memory to fill (the texture's NativeArray). Call again whenever
        /// the texture is recreated; the old ByteBuffer is released.
        /// </summary>
        public void SetFrameBuffer(NativeArray<byte> pixels)
        {
            ReleaseBuffer();
            if (!OnAndroid) return;
            IntPtr local = AndroidJNI.NewDirectByteBuffer(pixels);
            bufferRef = AndroidJNI.NewGlobalRef(local);   // survives across frames
            AndroidJNI.DeleteLocalRef(local);
            readArgs[0] = new jvalue { l = bufferRef };
        }

        /// <summary>
        /// Copy the newest camera frame into the buffer given to SetFrameBuffer.
        /// Returns its timestamp (ns, CLOCK_MONOTONIC) or -1 if there is no new frame.
        /// </summary>
        public long ReadLatest()
        {
            if (cam == null || bufferRef == IntPtr.Zero) return -1;
            long ts = AndroidJNI.CallLongMethod(camRef, midReadLatest, readArgs);
            // A Java exception (e.g. buffer too small) must be cleared, or the next JNI call aborts.
            IntPtr ex = AndroidJNI.ExceptionOccurred();
            if (ex != IntPtr.Zero)
            {
                AndroidJNI.ExceptionDescribe();
                AndroidJNI.ExceptionClear();
                AndroidJNI.DeleteLocalRef(ex);
                return -1;
            }
            return ts;
        }

        // ---- UVC controls (rare calls). Kotlin clamps exposure to one frame time.
        public bool SetExposure100us(int v) => cam != null && cam.Call<bool>("setExposure100us", v);
        /// <summary>One step on the exposure ladder (+1 longer, -1 shorter).</summary>
        public bool StepExposure(int dir) => cam != null && cam.Call<bool>("stepExposure", dir);
        public int Exposure100us => cam != null ? cam.Call<int>("getExposure100us") : 0;
        public int MaxExposure100us => cam != null ? cam.Call<int>("maxExposure100us") : 0;
        public int Gain => cam != null ? cam.Call<int>("getGain") : 0;
        /// <summary>Smallest gain change the camera accepts (UVC GET_RES).</summary>
        public int CameraGainStep => cam != null ? cam.Call<int>("gainStep") : 1;
        public bool SetGain(int v) => cam != null && cam.Call<bool>("setGain", v);
        public bool SetAutoExposure(bool on) => cam != null && cam.Call<bool>("setAutoExposure", on);

        // ---- add-nv-auto-gain
        /// <summary>Low-light compensation (UVC AE priority). Off = constant frame rate.</summary>
        public bool SetDimCompensation(bool on) => cam != null && cam.Call<bool>("setDimCompensation", on);
        /// <summary>Restart the stream at this frame rate (same size and format). ~1 s.</summary>
        public bool SetFrameRate(int fps) => cam != null && cam.Call<bool>("setFrameRate", fps);
        /// <summary>Restart the stream in another size/fps/format ("MJPEG" or "YUY2"). ~1 s.</summary>
        public bool SetVideoMode(int w, int h, int fps, string format) =>
            cam != null && cam.Call<bool>("setVideoMode", w, h, fps, format);
        /// <summary>Format asked for / actually streaming ("" when closed).</summary>
        public string RequestedFormat => cam != null ? cam.Call<string>("requestedFormat") : "";
        public string ActiveFormat => cam != null ? cam.Call<string>("activeFormat") : "";
        public int RequestedWidth => cam != null ? cam.Call<int>("requestedWidth") : 0;
        public int ActiveFps => cam != null ? cam.Call<int>("activeFps") : 0;
        public int RequestedFps => cam != null ? cam.Call<int>("requestedFps") : 0;
        /// <summary>True when the camera doesn't offer the requested rate (e.g. no 1080p20).</summary>
        public bool RequestedFpsUnavailable => cam != null && cam.Call<bool>("requestedFpsUnavailable");

        // ---- Recording (camera picture only, to Movies/QuestFPV on the headset)
        public bool StartRecording() => cam != null && cam.Call<bool>("startRecording");
        public void StopRecording() => cam?.Call("stopRecording");
        /// <summary>True until the file is closed, so also for a moment after StopRecording.</summary>
        public bool IsRecording => cam != null && cam.Call<bool>("isRecording");
        /// <summary>"REC 01:23", "SAVED 01:23", "REC ERROR: ..." or "".</summary>
        public string RecordingInfo => cam != null ? cam.Call<string>("recordingInfo") : "";

        public RangeInt GainRange
        {
            get
            {
                if (cam == null) return new RangeInt(0, 0);
                using var r = cam.Call<AndroidJavaObject>("gainRange");   // Kotlin IntRange
                int first = r.Call<int>("getFirst"), last = r.Call<int>("getLast");
                return new RangeInt(first, Math.Max(0, last - first));
            }
        }

        // ---- Lifecycle: release the camera when the app is paused (headset off, menu).
        void OnApplicationPause(bool paused)
        {
            if (cam == null) return;
            if (paused) cam.Call("stop");
            else if (wantRunning) cam.Call<bool>("start");
        }

        void OnApplicationQuit() => StopCamera();

        void OnDestroy()
        {
            StopCamera();
            ReleaseBuffer();
            cam?.Dispose();
            cam = null;
        }

        void ReleaseBuffer()
        {
            if (bufferRef == IntPtr.Zero) return;
            AndroidJNI.DeleteGlobalRef(bufferRef);
            bufferRef = IntPtr.Zero;
            readArgs[0] = default;
        }
    }
}
