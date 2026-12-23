package com.nv.uvc

import android.content.ContentValues
import android.content.Context
import android.media.MediaCodec
import android.media.MediaCodecInfo
import android.media.MediaFormat
import android.media.MediaMuxer
import android.net.Uri
import android.os.Environment
import android.os.ParcelFileDescriptor
import android.os.Process
import android.os.StatFs
import android.provider.MediaStore
import android.util.Log
import java.nio.ByteBuffer
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale
import java.util.concurrent.ArrayBlockingQueue
import java.util.concurrent.TimeUnit

/**
 * Records the camera picture itself (no passthrough, no HUD, no head movement) as H.264 MP4
 * in Movies/QuestFPV.
 *
 * The camera thread only copies a frame into a free buffer ([offer]); encoding and disk
 * writes happen on this class's own thread. If that thread falls behind, frames are left out
 * of the recording, never out of the live picture.
 *
 * An MP4 has no index until it is closed, so a crash or an empty battery makes the open file
 * unreadable. The recording is therefore split into [SEGMENT_US] long files, cut at a
 * keyframe with no frame lost between them: at worst the last file is lost.
 *
 * No sound: only the video interface of the capture card is read.
 */
internal class VideoRecorder(
    private val context: Context, private val width: Int, private val height: Int, private val fps: Int,
) {
    private class Frame(size: Int) {
        val data: ByteBuffer = ByteBuffer.allocateDirect(size)
        var tsUs = 0L
    }

    private val free = ArrayBlockingQueue<Frame>(POOL)
    private val filled = ArrayBlockingQueue<Frame>(POOL)
    @Volatile private var stopping = false
    @Volatile private var firstTsUs = -1L
    @Volatile private var lastTsUs = -1L

    /** Frames that didn't make it into the file because the encoder was busy. */
    @Volatile var skipped = 0
        private set
    /** Why the recording ended early, or null. */
    @Volatile var error: String? = null
        private set
    @Volatile var finished = false
        private set

    val elapsedSeconds: Int get() = if (firstTsUs < 0) 0 else ((lastTsUs - firstTsUs) / 1_000_000).toInt()

    // Used by the encoder thread only.
    private val startedAt = SimpleDateFormat("yyyyMMdd_HHmmss", Locale.US).format(Date())
    private var part = 0
    private var muxer: MediaMuxer? = null
    private var track = -1
    private var file: ParcelFileDescriptor? = null
    private var uri: Uri? = null
    private var segmentStartUs = 0L
    private var samplesInSegment = 0

    private val thread = Thread({ run() }, "nv-recorder")

    fun start() {
        repeat(POOL) { free.add(Frame(width * height * NvCamera.BYTES_PER_PIXEL)) }
        thread.start()
    }

    /** Camera thread: queue one RGBA frame. Never blocks. */
    fun offer(rgba: ByteArray, tsNs: Long) {
        if (stopping || finished) return
        val f = free.poll()
        if (f == null) { skipped++; return }
        f.data.clear()
        f.data.put(rgba, 0, f.data.capacity())
        // The encoder needs strictly increasing times.
        val ts = maxOf(tsNs / 1000, lastTsUs + 1)
        if (firstTsUs < 0) firstTsUs = ts
        lastTsUs = ts
        f.tsUs = ts
        filled.add(f)
    }

    /** Ask the recording to end; the file is closed in the background. */
    fun requestStop() { stopping = true }

    /** End the recording and wait until the file is closed (app paused, camera unplugged). */
    fun stopAndWait() {
        stopping = true
        thread.join(STOP_TIMEOUT_MS)
    }

    // ---------------------------------------------------------------- encoder thread

    private fun run() {
        var codec: MediaCodec? = null
        // Below the live picture: recording may fall behind, the view may not.
        Process.setThreadPriority(Process.THREAD_PRIORITY_LESS_FAVORABLE)
        try {
            checkSpace()
            codec = MediaCodec.createEncoderByType(MediaFormat.MIMETYPE_VIDEO_AVC)
            codec.configure(format(), null, null, MediaCodec.CONFIGURE_FLAG_ENCODE)
            codec.start()
            val info = MediaCodec.BufferInfo()
            while (true) {
                val f = filled.poll(10, TimeUnit.MILLISECONDS)
                if (f != null) {
                    try { encode(codec, f, info) } finally { free.add(f) }
                } else if (stopping) break
                drain(codec, info, 0)
            }
            endOfStream(codec, info)
        } catch (e: Exception) {
            Log.e(TAG, "recording failed", e)
            error = e.message ?: e.javaClass.simpleName
        } finally {
            closeSegment()
            try { codec?.release() } catch (e: Exception) { Log.w(TAG, "encoder release", e) }
            finished = true
            Log.i(TAG, "recording ended: ${elapsedSeconds}s, $part file(s), skipped=$skipped error=$error")
        }
    }

    private fun format() = MediaFormat.createVideoFormat(MediaFormat.MIMETYPE_VIDEO_AVC, width, height).apply {
        setInteger(MediaFormat.KEY_COLOR_FORMAT, MediaCodecInfo.CodecCapabilities.COLOR_FormatYUV420Flexible)
        setInteger(MediaFormat.KEY_BIT_RATE, bitRate(width, height, fps))
        setInteger(MediaFormat.KEY_FRAME_RATE, fps)
        setInteger(MediaFormat.KEY_I_FRAME_INTERVAL, 1)
        // Same colours as rgba_yuv.h writes.
        setInteger(MediaFormat.KEY_COLOR_STANDARD, MediaFormat.COLOR_STANDARD_BT601_NTSC)
        setInteger(MediaFormat.KEY_COLOR_RANGE, MediaFormat.COLOR_RANGE_LIMITED)
        setInteger(MediaFormat.KEY_COLOR_TRANSFER, MediaFormat.COLOR_TRANSFER_SDR_VIDEO)
    }

    private fun encode(codec: MediaCodec, f: Frame, info: MediaCodec.BufferInfo) {
        var i = codec.dequeueInputBuffer(0)
        val giveUp = System.nanoTime() + 100_000_000L
        while (i < 0 && System.nanoTime() < giveUp) {
            drain(codec, info, 5_000)          // the encoder may need its output taken first
            i = codec.dequeueInputBuffer(5_000)
        }
        if (i < 0) { skipped++; return }
        val image = codec.getInputImage(i) ?: error("encoder gave no input image")
        val (y, u, v) = image.planes
        val ok = NvUvcNative.rgbaToYuv(f.data, width, height, y.buffer, y.rowStride,
            u.buffer, v.buffer, u.rowStride, u.pixelStride)
        check(ok) { "unsupported encoder buffer layout" }
        codec.queueInputBuffer(i, 0, width * height * 3 / 2, f.tsUs, 0)
    }

    private fun endOfStream(codec: MediaCodec, info: MediaCodec.BufferInfo) {
        val giveUp = System.nanoTime() + 1_000_000_000L
        var sent = false
        while (System.nanoTime() < giveUp) {
            if (!sent) {
                val i = codec.dequeueInputBuffer(5_000)
                if (i >= 0) {
                    codec.queueInputBuffer(i, 0, 0, lastTsUs + 1, MediaCodec.BUFFER_FLAG_END_OF_STREAM)
                    sent = true
                }
            }
            if (drain(codec, info, 5_000)) return
        }
        Log.w(TAG, "encoder didn't finish in time")
    }

    /** Write everything the encoder has ready. True once the end of the stream came out. */
    private fun drain(codec: MediaCodec, info: MediaCodec.BufferInfo, firstWaitUs: Long): Boolean {
        var wait = firstWaitUs
        while (true) {
            val i = codec.dequeueOutputBuffer(info, wait)
            wait = 0
            if (i == MediaCodec.INFO_OUTPUT_FORMAT_CHANGED) continue
            if (i < 0) return false
            val end = info.flags and MediaCodec.BUFFER_FLAG_END_OF_STREAM != 0
            val config = info.flags and MediaCodec.BUFFER_FLAG_CODEC_CONFIG != 0   // already in outputFormat
            try {
                if (info.size > 0 && !config) write(codec, codec.getOutputBuffer(i)!!, info)
            } finally {
                codec.releaseOutputBuffer(i, false)
            }
            if (end) return true
        }
    }

    private fun write(codec: MediaCodec, data: ByteBuffer, info: MediaCodec.BufferInfo) {
        val key = info.flags and MediaCodec.BUFFER_FLAG_KEY_FRAME != 0
        if (key && muxer != null && info.presentationTimeUs - segmentStartUs >= SEGMENT_US) {
            closeSegment()
            checkSpace()
        }
        if (muxer == null) {
            if (!key) return                    // a file must start with a keyframe
            openSegment(codec.outputFormat, info.presentationTimeUs)
        }
        val out = MediaCodec.BufferInfo()
        out.set(info.offset, info.size, info.presentationTimeUs - segmentStartUs, info.flags)
        muxer!!.writeSampleData(track, data, out)
        samplesInSegment++
    }

    // ---------------------------------------------------------------- files

    private fun openSegment(format: MediaFormat, startUs: Long) {
        part++
        val values = ContentValues().apply {
            put(MediaStore.Video.Media.DISPLAY_NAME, "FPV_%s_%02d.mp4".format(Locale.US, startedAt, part))
            put(MediaStore.Video.Media.MIME_TYPE, "video/mp4")
            put(MediaStore.Video.Media.RELATIVE_PATH, Environment.DIRECTORY_MOVIES + "/QuestFPV")
            put(MediaStore.Video.Media.IS_PENDING, 1)     // hidden from other apps until closed
        }
        val resolver = context.contentResolver
        uri = resolver.insert(MediaStore.Video.Media.getContentUri(MediaStore.VOLUME_EXTERNAL_PRIMARY), values)
            ?: error("can't create the video file")
        file = resolver.openFileDescriptor(uri!!, "rw") ?: error("can't open the video file")
        val m = MediaMuxer(file!!.fileDescriptor, MediaMuxer.OutputFormat.MUXER_OUTPUT_MPEG_4)
        muxer = m
        track = m.addTrack(format)
        m.start()
        segmentStartUs = startUs
        samplesInSegment = 0
    }

    private fun closeSegment() {
        val u = uri ?: return
        var good = samplesInSegment > 0
        try { if (good) muxer?.stop() } catch (e: Exception) {
            Log.e(TAG, "closing $u", e)
            error = error ?: "couldn't close the video file"
            good = false
        }
        try { muxer?.release() } catch (e: Exception) { Log.w(TAG, "muxer release", e) }
        try { file?.close() } catch (e: Exception) { Log.w(TAG, "file close", e) }
        try {
            if (good) context.contentResolver.update(u,
                ContentValues().apply { put(MediaStore.Video.Media.IS_PENDING, 0) }, null, null)
            else context.contentResolver.delete(u, null, null)     // our own unplayable file
        } catch (e: Exception) { Log.w(TAG, "publishing $u", e) }
        muxer = null; file = null; uri = null; track = -1
    }

    private fun checkSpace() {
        val bytes = StatFs(Environment.getExternalStorageDirectory().path).availableBytes
        check(bytes >= MIN_FREE_BYTES) { "storage almost full" }
    }

    companion object {
        private const val TAG = "NvRecorder"
        private const val POOL = 8                          // ~130 ms at 60 fps
        private const val SEGMENT_US = 120_000_000L         // 2 minutes
        private const val STOP_TIMEOUT_MS = 2_500L
        private const val MIN_FREE_BYTES = 500_000_000L

        /** 0.35 bits per pixel (analog noise compresses badly), 4-30 Mbit/s: ~7 at 480p60. */
        fun bitRate(w: Int, h: Int, fps: Int): Int =
            (w.toLong() * h * fps * 35 / 100).coerceIn(4_000_000L, 30_000_000L).toInt()
    }
}
