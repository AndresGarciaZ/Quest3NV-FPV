package com.nv.uvc

/**
 * The C functions in `src/main/cpp/nvuvc_jni.c` (libuvc underneath).
 *
 * `handle` is an opaque pointer to the native camera state; 0 means "none".
 * Functions returning Int return 0 on success or a negative libuvc error code
 * (see [errorName]).
 *
 * The library is loaded the first time this object is touched, never by the JVM
 * unit tests, which only use pure-Kotlin classes.
 */
internal object NvUvcNative {
    init {
        System.loadLibrary("nvuvc")
    }

    const val FORMAT_YUY2 = 0
    const val FORMAT_MJPEG = 1

    /** UVC auto-exposure modes (bitmap values from the UVC spec). */
    const val AE_MANUAL = 1
    const val AE_AUTO = 2
    const val AE_APERTURE_PRIORITY = 8

    /** Wrap an fd from `UsbDeviceConnection.getFileDescriptor()`. Handle, or a libuvc error
     *  code -1..-99. The handle is a tagged pointer and may be NEGATIVE: test with
     *  NvCamera.isOpenError, never with `h <= 0`. */
    @JvmStatic external fun open(fd: Int): Long

    /** Flattened `[width, height, fps, format, ...]`. */
    @JvmStatic external fun listModes(handle: Long): IntArray

    /** Start streaming; native code then calls `sink.onNativeFrame(tsNs, dropped)` per frame. */
    @JvmStatic external fun start(handle: Long, width: Int, height: Int, fps: Int, format: Int, sink: NvCamera): Int

    /** Only valid *inside* `onNativeFrame`: writes that frame as RGBA (`width*height*4` bytes) into [dst]. */
    @JvmStatic external fun copyRgba(handle: Long, dst: ByteArray): Boolean

    /** Recorder: RGBA (direct buffer) to the encoder's YUV 4:2:0 planes. False = unusable buffers. */
    @JvmStatic external fun rgbaToYuv(
        rgba: java.nio.ByteBuffer, width: Int, height: Int,
        y: java.nio.ByteBuffer, yStride: Int,
        u: java.nio.ByteBuffer, v: java.nio.ByteBuffer, uvStride: Int, uvPixelStride: Int,
    ): Boolean

    /** Blocks until the frame thread has stopped. Never call it from `onNativeFrame`. */
    @JvmStatic external fun stop(handle: Long)

    /** Stops if needed and frees the handle. */
    @JvmStatic external fun close(handle: Long)

    @JvmStatic external fun setAeMode(handle: Long, mode: Int): Int
    /** UVC AE priority: 0 = frame rate must stay constant, 1 = camera may lower it for longer
     *  exposures. Windows/OBS call this "Low light compensation". */
    @JvmStatic external fun setAePriority(handle: Long, priority: Int): Int
    @JvmStatic external fun setExposureAbs(handle: Long, value100us: Int): Int
    @JvmStatic external fun setGain(handle: Long, value: Int): Int
    @JvmStatic external fun setBacklightComp(handle: Long, value: Int): Int
    /** [min, max, resolution] of the UVC gain control, or null if unsupported. */
    @JvmStatic external fun gainRange(handle: Long): IntArray?
    @JvmStatic external fun errorName(code: Int): String
}
