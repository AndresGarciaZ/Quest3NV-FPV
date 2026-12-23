/*
 * JNI glue between libuvc (C) and NvCamera (Kotlin).
 *
 * Frame path, per camera frame (all on libuvc's callback thread):
 *
 *   libusb  -> libuvc assembles a whole frame from USB packets
 *           -> on_frame()      : reject incomplete frames, decode MJPEG if needed
 *           -> NvCamera.onNativeFrame(ts, dropped)       [C calls Kotlin]
 *                -> FrameSlot.write { buf -> copyRgba(buf) }
 *                     -> NvUvcNative.copyRgba()          [Kotlin calls C]
 *                        writes RGBA pixels straight into FrameSlot's back buffer
 *
 * Why the round trip: FrameSlot (Kotlin) owns the buffers, but converting the pixels
 * is much faster in C than in a Kotlin loop, and every millisecond here is added
 * latency. The YUY2 conversion lives in yuy2_rgba.h.
 *
 * Kotlin holds a native "handle": the nv_cam pointer cast to a Java long.
 */
#include <jni.h>
#include <android/imagedecoder.h>
#include <android/log.h>
#include <pthread.h>
#include <stdint.h>
#include <stdlib.h>
#include <string.h>

#include <libusb.h>
#include <libuvc/libuvc.h>

#include "yuy2_rgba.h"
#include "rgba_yuv.h"

#define TAG "nvuvc"
#define LOGI(...) __android_log_print(ANDROID_LOG_INFO, TAG, __VA_ARGS__)
#define LOGW(...) __android_log_print(ANDROID_LOG_WARN, TAG, __VA_ARGS__)

/* Must match NvUvcNative.FORMAT_* in Kotlin. */
enum { FMT_YUY2 = 0, FMT_MJPEG = 1 };

typedef struct {
    uvc_context_t *ctx;
    uvc_device_handle_t *devh;
    int streaming;

    /* Set by start(). */
    jobject sink;               /* global ref to the NvCamera instance */
    jmethodID on_frame;         /* NvCamera.onNativeFrame(long, long) */
    int format, width, height;

    /* The frame being delivered. Valid only while onNativeFrame runs, so
     * copyRgba() may read it; NULL otherwise. Only the callback thread touches it. */
    const uvc_frame_t *cur;

    /* MJPEG only: frame decoded to RGBA, reused every frame. */
    uint8_t *rgba;
    size_t rgba_size, rgba_stride;

    /* Frames lost: gaps in libuvc's sequence numbers (we were too slow) plus
     * frames we rejected (incomplete or undecodable). */
    uint32_t last_seq;
    int have_seq;
    jlong dropped;
    uint32_t seen;          /* frames received from libuvc, for the health log below */
} nv_cam;

static JavaVM *g_vm;
static pthread_key_t g_detach_key;

/* libuvc's callback thread is a plain pthread, unknown to the JVM. Before it can
 * call Kotlin it must be "attached"; this destructor detaches it when the thread
 * exits (on stop), otherwise the JVM would keep a dangling thread record. */
static void detach_thread(void *unused) {
    (void) unused;
    (*g_vm)->DetachCurrentThread(g_vm);
}

JNIEXPORT jint JNI_OnLoad(JavaVM *vm, void *reserved) {
    (void) reserved;
    g_vm = vm;
    pthread_key_create(&g_detach_key, detach_thread);
    return JNI_VERSION_1_6;
}

static JNIEnv *env_for_this_thread(void) {
    JNIEnv *env = NULL;
    if ((*g_vm)->GetEnv(g_vm, (void **) &env, JNI_VERSION_1_6) == JNI_OK) return env;
    if ((*g_vm)->AttachCurrentThread(g_vm, &env, NULL) != JNI_OK) return NULL;
    pthread_setspecific(g_detach_key, (void *) 1);  /* non-NULL so the destructor runs */
    return env;
}

/* Decode one MJPEG frame into cam->rgba. Returns 1 on success. Slow path
 * (~10-20 ms at 1080p): used only when the link cannot carry raw YUY2. */
static int decode_mjpeg(nv_cam *cam, const uvc_frame_t *f) {
    AImageDecoder *dec = NULL;
    if (AImageDecoder_createFromBuffer(f->data, f->data_bytes, &dec) != ANDROID_IMAGE_DECODER_SUCCESS)
        return 0;
    const AImageDecoderHeaderInfo *info = AImageDecoder_getHeaderInfo(dec);
    int ok = AImageDecoderHeaderInfo_getWidth(info) == cam->width &&
             AImageDecoderHeaderInfo_getHeight(info) == cam->height;
    if (ok) {
        size_t stride = AImageDecoder_getMinimumStride(dec);
        size_t size = stride * (size_t) cam->height;
        if (cam->rgba_size < size) {
            free(cam->rgba);
            cam->rgba = malloc(size);
            cam->rgba_size = cam->rgba ? size : 0;
        }
        ok = cam->rgba != NULL &&
             AImageDecoder_decodeImage(dec, cam->rgba, stride, size) == ANDROID_IMAGE_DECODER_SUCCESS;
        cam->rgba_stride = stride;
    }
    AImageDecoder_delete(dec);
    return ok;
}

/* libuvc calls this on its callback thread once per completed frame. */
static void on_frame(uvc_frame_t *f, void *user) {
    nv_cam *cam = user;

    /* Health log: the first 5 frames, then one every 300 (5 s at 60 fps). Frames this
     * function rejects never reach Kotlin, so this is the only place that shows WHY
     * fps is 0 (e.g. YUY2 frames arriving with a few KB instead of 4 MB). */
    if (cam->seen < 5 || cam->seen % 300 == 0)
        LOGI("frame #%u seq=%u %ux%u fmt=%d bytes=%zu step=%zu want %dx%d fmt=%d dropped=%lld",
             cam->seen, f->sequence, f->width, f->height, (int) f->frame_format,
             f->data_bytes, f->step, cam->width, cam->height, cam->format, (long long) cam->dropped);
    cam->seen++;

    if (cam->have_seq && f->sequence > cam->last_seq + 1)
        cam->dropped += f->sequence - cam->last_seq - 1;
    cam->last_seq = f->sequence;
    cam->have_seq = 1;

    if ((int) f->width != cam->width || (int) f->height != cam->height) {
        cam->dropped++;
        return;
    }
    if (cam->format == FMT_YUY2) {
        /* A frame cut short by lost USB packets would show stale rows: drop it. */
        size_t need = f->step * (f->height - 1) + f->width * 2;
        if (f->frame_format != UVC_FRAME_FORMAT_YUYV || f->data_bytes < need) {
            cam->dropped++;
            return;
        }
    } else if (!decode_mjpeg(cam, f)) {
        cam->dropped++;
        return;
    }

    JNIEnv *env = env_for_this_thread();
    if (!env) return;

    /* libuvc stamps frames with CLOCK_MONOTONIC, the same clock as System.nanoTime(). */
    jlong ts = (jlong) f->capture_time_finished.tv_sec * 1000000000LL + f->capture_time_finished.tv_nsec;

    cam->cur = f;
    (*env)->CallVoidMethod(env, cam->sink, cam->on_frame, ts, cam->dropped);
    cam->cur = NULL;

    if ((*env)->ExceptionCheck(env)) {   /* never let a Kotlin exception kill this thread */
        (*env)->ExceptionDescribe(env);
        (*env)->ExceptionClear(env);
    }
}

#define CAM(h) ((nv_cam *) (intptr_t) (h))

/* ---- JNI functions, declared in NvUvcNative.kt ------------------------------------ */

/* Open the camera from the file descriptor of an Android UsbDeviceConnection.
 * Returns a handle (> 0) or a negative uvc_error_t. */
JNIEXPORT jlong JNICALL
Java_com_nv_uvc_NvUvcNative_open(JNIEnv *env, jclass clazz, jint fd) {
    (void) env; (void) clazz;
    /* An unrooted app may not scan /dev/bus/usb itself; Android already opened the
     * device for us and libusb just wraps that fd. Must be set before libusb_init. */
    libusb_set_option(NULL, LIBUSB_OPTION_NO_DEVICE_DISCOVERY);

    nv_cam *cam = calloc(1, sizeof *cam);
    if (!cam) return UVC_ERROR_NO_MEM;
    uvc_error_t r = uvc_init(&cam->ctx, NULL);
    if (r < 0) { free(cam); return r; }
    r = uvc_wrap(fd, cam->ctx, &cam->devh);
    if (r < 0) {
        LOGW("uvc_wrap failed: %s", uvc_strerror(r));
        uvc_exit(cam->ctx);
        free(cam);
        return r;
    }
    /* Which controls the camera advertises (UVC 1.5 bitmaps). Camera terminal bit 1 =
     * auto-exposure mode, bit 2 = AE priority ("low-light / dim compensation"),
     * bit 3 = exposure time. Processing unit bit 0 = brightness, bit 9 = gain,
     * bit 8 = backlight compensation. Logged once for the controls work. */
    const uvc_input_terminal_t *ct = uvc_get_camera_terminal(cam->devh);
    const uvc_processing_unit_t *pu = uvc_get_processing_units(cam->devh);
    LOGI("controls: camera-terminal=0x%llx processing-unit=0x%llx",
         ct ? (unsigned long long) ct->bmControls : 0ULL,
         pu ? (unsigned long long) pu->bmControls : 0ULL);
    return (jlong) (intptr_t) cam;
}

/* Every mode the camera offers, flattened as [width, height, fps, format, ...]. */
JNIEXPORT jintArray JNICALL
Java_com_nv_uvc_NvUvcNative_listModes(JNIEnv *env, jclass clazz, jlong h) {
    (void) clazz;
    enum { MAX_MODES = 256 };
    jint out[MAX_MODES * 4];
    int n = 0;

    for (const uvc_format_desc_t *fmt = uvc_get_format_descs(CAM(h)->devh); fmt; fmt = fmt->next) {
        int code;
        if (fmt->bDescriptorSubtype == UVC_VS_FORMAT_MJPEG) code = FMT_MJPEG;
        else if (fmt->bDescriptorSubtype == UVC_VS_FORMAT_UNCOMPRESSED &&
                 memcmp(fmt->fourccFormat, "YUY2", 4) == 0) code = FMT_YUY2;
        else continue;

        for (const uvc_frame_desc_t *fr = fmt->frame_descs; fr; fr = fr->next) {
            /* Frame intervals are in 100 ns units: 166666 -> 60 fps. */
            if (fr->intervals) {
                for (const uint32_t *iv = fr->intervals; *iv && n < MAX_MODES; iv++, n++) {
                    out[n * 4] = fr->wWidth; out[n * 4 + 1] = fr->wHeight;
                    out[n * 4 + 2] = (jint) ((10000000u + *iv / 2) / *iv); out[n * 4 + 3] = code;
                }
            } else if (fr->dwMinFrameInterval && n < MAX_MODES) {   /* continuous range */
                out[n * 4] = fr->wWidth; out[n * 4 + 1] = fr->wHeight;
                out[n * 4 + 2] = (jint) (10000000u / fr->dwMinFrameInterval); out[n * 4 + 3] = code;
                n++;
            }
        }
    }
    jintArray arr = (*env)->NewIntArray(env, n * 4);
    if (arr) (*env)->SetIntArrayRegion(env, arr, 0, n * 4, out);
    return arr;
}

/* Negotiate the mode and start streaming. Frames go to sink.onNativeFrame().
 * Returns 0 or a negative uvc_error_t. */
JNIEXPORT jint JNICALL
Java_com_nv_uvc_NvUvcNative_start(JNIEnv *env, jclass clazz, jlong h, jint width, jint height,
                                  jint fps, jint format, jobject sink) {
    (void) clazz;
    nv_cam *cam = CAM(h);
    if (cam->streaming) return UVC_ERROR_BUSY;

    uvc_stream_ctrl_t ctrl;
    enum uvc_frame_format ff = format == FMT_MJPEG ? UVC_FRAME_FORMAT_MJPEG : UVC_FRAME_FORMAT_YUYV;
    uvc_error_t r = uvc_get_stream_ctrl_format_size(cam->devh, &ctrl, ff, width, height, fps);
    if (r < 0) return r;

    jclass cls = (*env)->GetObjectClass(env, sink);
    cam->on_frame = (*env)->GetMethodID(env, cls, "onNativeFrame", "(JJ)V");
    if (!cam->on_frame) { (*env)->ExceptionClear(env); return UVC_ERROR_OTHER; }
    cam->sink = (*env)->NewGlobalRef(env, sink);
    cam->width = width; cam->height = height; cam->format = format;
    cam->have_seq = 0; cam->dropped = 0;

    r = uvc_start_streaming(cam->devh, &ctrl, on_frame, cam, 0);
    if (r < 0) {
        (*env)->DeleteGlobalRef(env, cam->sink);
        cam->sink = NULL;
        return r;
    }
    cam->streaming = 1;
    LOGI("streaming %dx%d@%d %s", width, height, fps, format == FMT_MJPEG ? "MJPEG" : "YUY2");
    return 0;
}

/* Called from inside onNativeFrame: write the current frame as RGBA into dst. */
JNIEXPORT jboolean JNICALL
Java_com_nv_uvc_NvUvcNative_copyRgba(JNIEnv *env, jclass clazz, jlong h, jbyteArray dst) {
    (void) clazz;
    nv_cam *cam = CAM(h);
    const uvc_frame_t *f = cam->cur;
    const int w = cam->width, ht = cam->height;
    if (!f || (*env)->GetArrayLength(env, dst) < w * ht * 4) return JNI_FALSE;

    /* "Critical" = direct access to the Java array without a copy. Keep it short
     * and make no other JNI calls until it is released. */
    uint8_t *d = (*env)->GetPrimitiveArrayCritical(env, dst, NULL);
    if (!d) return JNI_FALSE;
    if (cam->format == FMT_YUY2) {
        yuy2_to_rgba(f->data, f->step, w, ht, d);
    } else {                                    /* MJPEG: already decoded to RGBA */
        for (int y = 0; y < ht; y++)
            memcpy(d + (size_t) y * w * 4, cam->rgba + (size_t) y * cam->rgba_stride, (size_t) w * 4);
    }
    (*env)->ReleasePrimitiveArrayCritical(env, dst, d, 0);
    return JNI_TRUE;
}

/* Recorder thread: convert a direct RGBA buffer into the encoder's input planes. */
JNIEXPORT jboolean JNICALL
Java_com_nv_uvc_NvUvcNative_rgbaToYuv(JNIEnv *env, jclass clazz, jobject rgba, jint w, jint h,
                                      jobject yb, jint y_stride, jobject ub, jobject vb,
                                      jint uv_stride, jint uv_pixel_stride) {
    (void) clazz;
    const uint8_t *src = (*env)->GetDirectBufferAddress(env, rgba);
    uint8_t *y = (*env)->GetDirectBufferAddress(env, yb);
    uint8_t *u = (*env)->GetDirectBufferAddress(env, ub);
    uint8_t *v = (*env)->GetDirectBufferAddress(env, vb);
    if (!src || !y || !u || !v || w <= 0 || h <= 0 || (w & 1) || (h & 1)) return JNI_FALSE;
    /* The last chroma row may end right after its last sample. */
    const jlong uv_need = (jlong) uv_stride * (h / 2 - 1) + (jlong) uv_pixel_stride * (w / 2 - 1) + 1;
    if ((*env)->GetDirectBufferCapacity(env, rgba) < (jlong) w * h * 4 ||
        (*env)->GetDirectBufferCapacity(env, yb) < (jlong) y_stride * (h - 1) + w ||
        (*env)->GetDirectBufferCapacity(env, ub) < uv_need ||
        (*env)->GetDirectBufferCapacity(env, vb) < uv_need) return JNI_FALSE;
    rgba_to_yuv420(src, w, h, y, y_stride, u, v, uv_stride, uv_pixel_stride);
    return JNI_TRUE;
}

/* Stop streaming. Blocks until the callback thread has finished its last frame,
 * so it must never be called from inside onNativeFrame. */
JNIEXPORT void JNICALL
Java_com_nv_uvc_NvUvcNative_stop(JNIEnv *env, jclass clazz, jlong h) {
    (void) clazz;
    nv_cam *cam = CAM(h);
    if (!cam->streaming) return;
    uvc_stop_streaming(cam->devh);
    cam->streaming = 0;
    (*env)->DeleteGlobalRef(env, cam->sink);
    cam->sink = NULL;
}

/* Stop (if needed) and free everything. The handle is invalid afterwards. */
JNIEXPORT void JNICALL
Java_com_nv_uvc_NvUvcNative_close(JNIEnv *env, jclass clazz, jlong h) {
    nv_cam *cam = CAM(h);
    Java_com_nv_uvc_NvUvcNative_stop(env, clazz, h);
    uvc_close(cam->devh);
    uvc_exit(cam->ctx);
    free(cam->rgba);
    free(cam);
}

/* ---- UVC controls. Each returns 0 or a negative uvc_error_t. ---------------------- */

/* UVC AE mode bitmap: 1 = manual, 2 = auto, 4 = shutter priority, 8 = aperture priority. */
JNIEXPORT jint JNICALL
Java_com_nv_uvc_NvUvcNative_setAeMode(JNIEnv *env, jclass clazz, jlong h, jint mode) {
    (void) env; (void) clazz;
    return uvc_set_ae_mode(CAM(h)->devh, (uint8_t) mode);
}

/* UVC CT_AE_PRIORITY_CONTROL: 0 = keep the frame rate, 1 = frame rate may drop so the
 * exposure can be longer than one frame ("low-light compensation" in Windows/OBS). */
JNIEXPORT jint JNICALL
Java_com_nv_uvc_NvUvcNative_setAePriority(JNIEnv *env, jclass clazz, jlong h, jint priority) {
    (void) env; (void) clazz;
    return uvc_set_ae_priority(CAM(h)->devh, (uint8_t) priority);
}

JNIEXPORT jint JNICALL
Java_com_nv_uvc_NvUvcNative_setExposureAbs(JNIEnv *env, jclass clazz, jlong h, jint v) {
    (void) env; (void) clazz;
    return uvc_set_exposure_abs(CAM(h)->devh, (uint32_t) v);
}

JNIEXPORT jint JNICALL
Java_com_nv_uvc_NvUvcNative_setGain(JNIEnv *env, jclass clazz, jlong h, jint v) {
    (void) env; (void) clazz;
    return uvc_set_gain(CAM(h)->devh, (uint16_t) v);
}

JNIEXPORT jint JNICALL
Java_com_nv_uvc_NvUvcNative_setBacklightComp(JNIEnv *env, jclass clazz, jlong h, jint v) {
    (void) env; (void) clazz;
    return uvc_set_backlight_compensation(CAM(h)->devh, (uint16_t) v);
}

/* [min, max] gain, or null if the camera has no gain control. */
JNIEXPORT jintArray JNICALL
Java_com_nv_uvc_NvUvcNative_gainRange(JNIEnv *env, jclass clazz, jlong h) {
    (void) clazz;
    uint16_t lo = 0, hi = 0, res = 1;
    if (uvc_get_gain(CAM(h)->devh, &lo, UVC_GET_MIN) < 0 ||
        uvc_get_gain(CAM(h)->devh, &hi, UVC_GET_MAX) < 0) return NULL;
    /* RES = the smallest change the camera accepts. Optional in practice: default 1. */
    if (uvc_get_gain(CAM(h)->devh, &res, UVC_GET_RES) < 0 || res == 0) res = 1;
    jint v[3] = {lo, hi, res};
    jintArray arr = (*env)->NewIntArray(env, 3);
    if (arr) (*env)->SetIntArrayRegion(env, arr, 0, 3, v);
    return arr;
}

JNIEXPORT jstring JNICALL
Java_com_nv_uvc_NvUvcNative_errorName(JNIEnv *env, jclass clazz, jint code) {
    (void) clazz;
    return (*env)->NewStringUTF(env, uvc_strerror((uvc_error_t) code));
}
