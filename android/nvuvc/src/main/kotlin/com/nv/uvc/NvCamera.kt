package com.nv.uvc

import android.app.PendingIntent
import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.content.IntentFilter
import android.content.pm.PackageManager
import android.hardware.usb.UsbConstants
import android.hardware.usb.UsbDevice
import android.hardware.usb.UsbDeviceConnection
import android.hardware.usb.UsbManager
import android.os.Build
import android.os.Process
import android.util.Log

/**
 * The USB night-vision camera: finds it, gets permission, opens it, streams RGBA
 * colour frames into a [FrameSlot], and reopens it by itself after unplug/replug.
 *
 * ## Life cycle (call from one thread, e.g. the main thread)
 *
 * ```
 *   start()  -> registers for USB plug/unplug/permission broadcasts and tries to open
 *   ...         frames arrive on a native thread; poll readLatest() from your render loop
 *   stop()   -> stops streaming, releases the USB device, unregisters broadcasts
 * ```
 *
 * Call stop() when the app pauses (headset off) and start() when it resumes. While
 * the camera is unplugged the state is NO_DEVICE; plugging it back in reopens it.
 *
 * ## Permissions: three are needed on Quest
 *
 * 1. `android.permission.CAMERA` (runtime): UVC devices count as cameras.
 * 2. `horizonos.permission.USB_CAMERA` (runtime): "Connected Cameras" in Settings.
 *    Without it Horizon OS refuses step 3 silently, with no dialog.
 * 3. Per-device USB access (UsbManager dialog), granted automatically when the user
 *    opens the app from the "camera plugged in" prompt.
 *
 * This class only *checks* 1 and 2: asking needs an Activity (the sample app, or
 * Unity's permission API), so read [requiredRuntimePermissions]. It *requests* 3 itself.
 */
class NvCamera(context: Context) {

    enum class State { NO_DEVICE, NO_PERMISSION, OPENING, STREAMING, ERROR }

    /** One video mode. [usb3] describes the link the camera is on, not the mode itself. */
    data class Mode(val width: Int, val height: Int, val fps: Int, val format: String /* "YUY2"|"MJPEG" */, val usb3: Boolean)

    private val appContext = context.applicationContext
    private val usb = appContext.getSystemService(Context.USB_SERVICE) as UsbManager

    @Volatile var state: State = State.NO_DEVICE
        private set

    /** Human-readable detail for the current state (what to do about NO_PERMISSION or ERROR). */
    @Volatile var message: String = "not started"
        private set

    @Volatile var activeMode: Mode? = null
        private set

    private var preferred = DEFAULT_MODE
    private var started = false
    private var receiverRegistered = false
    private var connection: UsbDeviceConnection? = null
    private var device: UsbDevice? = null
    @Volatile private var handle = 0L
    @Volatile private var slot: FrameSlot? = null

    @Volatile private var recorder: VideoRecorder? = null
    // Frame thread only.
    private var filledBuffer: ByteArray? = null
    private var priorityRaised = false

    /** Smoothed age of a frame (ms) when the render loop picks it up: from its last USB packet,
     *  through decoding, to here. Excludes the receiver's own delay and the display's. */
    @Volatile private var latencyMs = 0f

    // Written only by the native frame thread, read by stats(): @Volatile is enough.
    @Volatile private var fps = 0.0
    @Volatile private var dropped = 0L
    private var windowStartNs = 0L
    private var windowFrames = 0

    // ---------------------------------------------------------------- public API

    /** Start (or keep trying to start) the camera. Returns true if it is streaming now. */
    // @JvmOverloads: Kotlin default arguments are invisible to Java/JNI callers (Unity).
    // This also generates a plain start() for them.
    @JvmOverloads
    fun start(preferred: Mode = DEFAULT_MODE): Boolean {
        this.preferred = preferred
        if (!started) {
            started = true
            registerReceiver()
        }
        if (state != State.STREAMING) tryOpen()
        return state == State.STREAMING
    }

    /** Stop streaming and release the camera. Safe to call repeatedly. */
    fun stop() {
        started = false
        unregisterReceiver()
        closeDevice()
        setState(State.NO_DEVICE, "stopped")
    }

    /** Copy the newest frame into [dst] (RGBA, `width*height*4` bytes). Timestamp, or -1 if nothing new. */
    fun readLatest(dst: ByteArray): Long = slot?.readLatest(dst) ?: -1L

    // ---- Plain-typed getters for Unity's JNI calls (ints/strings, no Kotlin objects).
    /** State as a string, e.g. "STREAMING". */
    fun stateName(): String = state.name
    /** Width of the streaming mode in pixels, 0 when not streaming. */
    fun activeWidth(): Int = activeMode?.width ?: 0
    /** Height of the streaming mode in pixels, 0 when not streaming. */
    fun activeHeight(): Int = activeMode?.height ?: 0

    /** For Unity: copy the newest frame into a direct ByteBuffer (see FrameSlot). -1 if none. */
    fun readLatest(dst: java.nio.ByteBuffer): Long {
        val ts = slot?.readLatest(dst) ?: -1L
        if (ts > 0) {
            val ms = (System.nanoTime() - ts) / 1e6f
            latencyMs = if (latencyMs == 0f) ms else latencyMs + 0.05f * (ms - latencyMs)
        }
        return ts
    }

    fun setAutoExposure(on: Boolean) = control("auto-exposure") {
        if (on) {
            // Cameras support different "auto" modes; try the common one first.
            val r = NvUvcNative.setAeMode(it, NvUvcNative.AE_APERTURE_PRIORITY)
            if (r < 0) NvUvcNative.setAeMode(it, NvUvcNative.AE_AUTO) else r
        } else {
            NvUvcNative.setAeMode(it, NvUvcNative.AE_MANUAL)
        }
    }

    /** Last exposure we set (100 µs units); 0 before the camera is open. */
    @Volatile var exposure100us: Int = 0
        private set
    /** Last gain we set; 0 before the camera is open. */
    @Volatile var gain: Int = 0
        private set

    /** Low-light compensation (UVC AE priority). Off = constant frame rate (default). */
    @Volatile var dimCompensation: Boolean = false
        private set

    /**
     * Hard exposure ceiling: one frame of the active mode (333 at 30 fps, 500 at 20) while
     * dim compensation is off; 2000 (200 ms) while it is on. See [ExposureLadder.hardMax].
     */
    fun maxExposure100us(): Int = ExposureLadder.hardMax(activeMode?.fps ?: 60, dimCompensation)

    /**
     * Turn low-light compensation on/off. Off also pulls the exposure back to one frame, so
     * the frame rate returns at once. Remembered across reconnects (re-applied at open).
     */
    fun setDimCompensation(on: Boolean): Boolean {
        dimCompensation = on
        val ok = control("ae-priority") { NvUvcNative.setAePriority(it, if (on) 1 else 0) }
        if (!on && exposure100us > maxExposure100us()) setExposure100us(maxExposure100us())
        return ok
    }

    /** Frame rate of the open mode (0 when closed) and the rate asked for. */
    fun activeFps(): Int = activeMode?.fps ?: 0
    fun requestedFps(): Int = preferred.fps
    /** Format of the open mode ("YUY2"/"MJPEG", "" when closed) and the format asked for. */
    fun activeFormat(): String = activeMode?.format ?: ""
    fun requestedFormat(): String = preferred.format
    /** Size asked for (the open size is [activeWidth] x [activeHeight]). */
    fun requestedWidth(): Int = preferred.width
    fun requestedHeight(): Int = preferred.height
    /** True when the camera is open at a different rate than requested (e.g. no 1080p20). */
    fun requestedFpsUnavailable(): Boolean = activeMode.let { it != null && it.fps != preferred.fps }
    /** Measured frames per second (the camera lowers this with long dim exposures). */
    fun measuredFps(): Float = fps.toFloat()

    /**
     * Switch frame rate (same size and format). Restarts the stream, ~1 s. Exposure and
     * gain are reset by the reopen; the caller re-applies its own values once STREAMING.
     */
    fun setFrameRate(fps: Int): Boolean {
        if (fps == preferred.fps && state == State.STREAMING) return true
        preferred = preferred.copy(fps = fps)
        if (!started) return false
        closeDevice()
        tryOpen()
        return state == State.STREAMING
    }

    /**
     * Switch to another size/frame rate/format ("YUY2" or "MJPEG"). Restarts the stream, ~1 s,
     * like [setFrameRate]; the caller re-applies exposure and gain once STREAMING. If the camera
     * lacks that exact mode, [chooseMode] picks the nearest (same size and format first).
     */
    fun setVideoMode(width: Int, height: Int, fps: Int, format: String): Boolean {
        val want = Mode(width, height, fps, format, preferred.usb3)
        val m = activeMode
        if (want == preferred && state == State.STREAMING) return true
        preferred = want
        if (!started) return false
        if (m != null && m.width == width && m.height == height && m.fps == fps && m.format == format &&
            state == State.STREAMING) return true
        closeDevice()
        tryOpen()
        return state == State.STREAMING
    }

    /** Exposure in 100 µs units, capped at [maxExposure100us]. */
    fun setExposure100us(v: Int): Boolean {
        val c = v.coerceIn(1, maxExposure100us())
        val ok = control("exposure") { NvUvcNative.setExposureAbs(it, c) }
        if (ok) exposure100us = c
        return ok
    }

    /** One stick press on the exposure ladder (+1 longer, -1 shorter). */
    fun stepExposure(dir: Int): Boolean =
        setExposure100us(ExposureLadder.step(exposure100us, dir, maxExposure100us()))

    fun setGain(v: Int): Boolean {
        val r = gainRange()
        val c = if (r.last > r.first) v.coerceIn(r.first, r.last) else v
        val ok = control("gain") { NvUvcNative.setGain(it, c) }
        if (ok) gain = c
        return ok
    }

    /** Smallest gain change the camera accepts (UVC GET_RES); 1 if unknown. */
    fun gainStep(): Int {
        val h = handle
        if (h == 0L) return 1
        return NvUvcNative.gainRange(h)?.getOrNull(2)?.coerceAtLeast(1) ?: 1
    }

    fun setBacklightCompensation(v: Int) = control("backlight") { NvUvcNative.setBacklightComp(it, v) }

    /** Gain limits reported by the camera; `0..0` when not streaming or unsupported. */
    fun gainRange(): IntRange {
        val h = handle
        if (h == 0L) return 0..0
        val r = NvUvcNative.gainRange(h) ?: return 0..0
        return r[0]..r[1]
    }

    /** One line for a HUD, e.g. `fps=59.8 app=9.5ms drop=0 mode=1920x1080 YUY2 usb3`. */
    fun stats(): String {
        val m = activeMode ?: return "state=$state"
        return "fps=%.1f app=%.1fms drop=%d mode=%dx%d %s %s".format(
            fps, latencyMs, dropped, m.width, m.height, m.format, if (m.usb3) "usb3" else "USB2")
    }

    // ---------------------------------------------------------------- recording

    /** Start recording the camera picture to Movies/QuestFPV. False if not streaming. */
    fun startRecording(): Boolean {
        val m = activeMode
        if (m == null || state != State.STREAMING) return false
        if (recorder?.finished == false) return false       // still recording or saving
        recorder = VideoRecorder(appContext, m.width, m.height, m.fps).also { it.start() }
        return true
    }

    /** End the recording; the file is closed in the background (see [recordingInfo]). */
    fun stopRecording() { recorder?.requestStop() }

    /** True from [startRecording] until the file is closed. */
    fun isRecording(): Boolean = recorder?.finished == false

    /** For the HUD: "REC 01:23", "SAVED 01:23", "REC ERROR: ..." or "" when never used. */
    fun recordingInfo(): String {
        val r = recorder ?: return ""
        val time = "%02d:%02d".format(r.elapsedSeconds / 60, r.elapsedSeconds % 60)
        val lost = if (r.skipped > 0) "  skipped ${r.skipped}" else ""
        return when {
            r.error != null -> "REC ERROR: ${r.error}"
            r.finished -> "SAVED $time$lost"
            else -> "REC $time$lost"
        }
    }

    // ---------------------------------------------------------------- opening

    private fun tryOpen() {
        val dev = findCamera()
        if (dev == null) {
            setState(State.NO_DEVICE, "NO CAMERA: plug the camera into the headset")
            return
        }
        val missing = requiredRuntimePermissions.filter {
            appContext.checkSelfPermission(it) != PackageManager.PERMISSION_GRANTED
        }
        if (missing.isNotEmpty()) {
            setState(State.NO_PERMISSION, "NO_PERMISSION: enable Settings → Privacy & Safety → " +
                "App Permissions → Connected Cameras (missing: ${missing.joinToString()})")
            return
        }
        if (!usb.hasPermission(dev)) {
            setState(State.NO_PERMISSION, "NO_PERMISSION: accept the USB camera dialog")
            requestUsbPermission(dev)
            return   // continues in the receiver when the user answers
        }
        open(dev)
    }

    private fun open(dev: UsbDevice) {
        closeDevice()
        setState(State.OPENING, "opening ${dev.productName}")

        val conn = usb.openDevice(dev)
        if (conn == null) {
            setState(State.ERROR, "ERROR: openDevice failed (is another app using the camera?)")
            return
        }
        muteUsbAudio(dev, conn)
        val usb3 = UsbDescriptors.isUsb3(conn.rawDescriptors)
        val h = NvUvcNative.open(conn.fileDescriptor)
        if (isOpenError(h)) {
            conn.close()
            setState(State.ERROR, "ERROR: UVC open failed: ${NvUvcNative.errorName(h.toInt())}")
            return
        }
        connection = conn
        device = dev
        handle = h

        val supported = NvUvcNative.listModes(h).toList().chunked(4).map { (w, ht, f, fmt) ->
            Mode(w, ht, f, if (fmt == NvUvcNative.FORMAT_MJPEG) "MJPEG" else "YUY2", usb3)
        }
        Log.i(TAG, "bcdUSB=0x%04x modes: %s".format(UsbDescriptors.bcdUsb(conn.rawDescriptors), supported))
        Log.i(TAG, fpsSummary(supported, preferred.width, preferred.height, "MJPEG"))

        // Try the best mode first; if the camera refuses it (e.g. not enough USB
        // bandwidth), drop it from the list and let chooseMode pick the next best.
        var candidates = supported
        while (true) {
            val mode = chooseMode(candidates, preferred.copy(usb3 = usb3))
            if (mode == null) {
                closeDevice()
                setState(State.ERROR, "ERROR: no usable video mode (offered: $supported)")
                return
            }
            slot = FrameSlot(mode.width * mode.height * BYTES_PER_PIXEL)
            activeMode = mode
            windowStartNs = 0; windowFrames = 0; fps = 0.0; dropped = 0; latencyMs = 0f
            priorityRaised = false      // every stream gets a new frame thread
            val format = if (mode.format == "MJPEG") NvUvcNative.FORMAT_MJPEG else NvUvcNative.FORMAT_YUY2
            val r = NvUvcNative.start(h, mode.width, mode.height, mode.fps, format, this)
            if (r == 0) break
            Log.w(TAG, "mode $mode rejected: ${NvUvcNative.errorName(r)}")
            candidates = candidates - mode
        }

        // Night-vision defaults: manual exposure at the longest value that keeps the
        // frame rate (one frame time), and gain in the middle of its range.
        setAutoExposure(false)
        setDimCompensation(dimCompensation)   // the camera forgets it on replug
        setExposure100us(ExposureLadder.maxFor(activeMode!!.fps))
        gainRange().let { if (it.last > it.first) setGain((it.first + it.last) / 2) }
        Log.i(TAG, "gain range %s step %d".format(gainRange(), gainStep()))

        val m = activeMode!!
        setState(State.STREAMING, streamingMessage(m))
    }

    /**
     * Capture cards are also USB sound cards, and the drone sends no sound: only noise. Taking
     * their audio interfaces away from the system (force = detach its driver) keeps them silent
     * until the card is plugged in again. Not essential, so a refusal is only logged.
     */
    private fun muteUsbAudio(dev: UsbDevice, conn: UsbDeviceConnection) {
        val audio = (0 until dev.interfaceCount).map { dev.getInterface(it) }
            .filter { it.interfaceClass == UsbConstants.USB_CLASS_AUDIO }
            .distinctBy { it.id }       // alternate settings are listed separately
        for (i in audio) Log.i(TAG, "USB audio interface ${i.id} muted: ${conn.claimInterface(i, true)}")
        if (audio.isEmpty()) Log.i(TAG, "no USB audio interfaces")
    }

    private fun closeDevice() {
        val h = handle
        if (h != 0L) {
            // Close BEFORE clearing handle: a frame still in flight calls copyRgba(handle)
            // on the frame thread, and copyRgba(0) dereferences a null pointer (SIGSEGV).
            // Controls run on this same thread, so they cannot use h meanwhile.
            NvUvcNative.close(h)      // stops the frame thread, then frees
            handle = 0L
        }
        // No more frames can arrive: finish the file before anything else (pause, unplug, mode change).
        recorder?.stopAndWait()
        connection?.close()
        connection = null
        device = null
        slot = null
        activeMode = null
    }

    private fun findCamera(): UsbDevice? {
        val all = usb.deviceList.values
        return all.firstOrNull { it.vendorId == VENDOR_ID && it.productId == PRODUCT_ID }
            ?: all.firstOrNull { d -> (0 until d.interfaceCount).any { d.getInterface(it).interfaceClass == UsbConstants.USB_CLASS_VIDEO } }
    }

    // ---------------------------------------------------------------- frames

    // Created once: a lambda that captured a local would be a new object every
    // frame (60 per second of garbage for the collector).
    private val fillFromNative: (ByteArray) -> Unit = { buf ->
        filledBuffer = if (NvUvcNative.copyRgba(handle, buf)) buf else null
    }

    /**
     * Called by native code on the camera's frame thread, once per complete frame.
     * Keep it short: until it returns, the camera thread cannot deliver the next frame.
     */
    @Suppress("unused") // called from C (nvuvc_jni.c)
    fun onNativeFrame(tsNs: Long, droppedSoFar: Long) {
        val s = slot ?: return
        if (!priorityRaised) {
            priorityRaised = true
            // Decode ahead of background work, so a busy headset doesn't delay the picture.
            try { Process.setThreadPriority(Process.THREAD_PRIORITY_URGENT_DISPLAY) }
            catch (e: SecurityException) { Log.w(TAG, "frame thread priority", e) }
        }
        s.write(fillFromNative, tsNs)
        // Record only after the frame is on its way to the eyes. Reading the buffer here is safe:
        // it can only be overwritten by the next s.write(), which runs on this same thread.
        filledBuffer?.let { recorder?.offer(it, tsNs) }

        dropped = droppedSoFar
        if (windowStartNs == 0L) windowStartNs = tsNs
        windowFrames++
        val elapsed = tsNs - windowStartNs
        if (elapsed >= 1_000_000_000L) {
            fps = windowFrames * 1e9 / elapsed
            windowStartNs = tsNs
            windowFrames = 0
        }
    }

    // ---------------------------------------------------------------- USB broadcasts

    private val receiver = object : BroadcastReceiver() {
        override fun onReceive(c: Context, intent: Intent) {
            val dev: UsbDevice? = intent.getParcelableExtra(UsbManager.EXTRA_DEVICE, UsbDevice::class.java)
            when (intent.action) {
                UsbManager.ACTION_USB_DEVICE_ATTACHED -> if (started && state != State.STREAMING) tryOpen()
                UsbManager.ACTION_USB_DEVICE_DETACHED -> if (dev != null && dev == device) {
                    closeDevice()
                    setState(State.NO_DEVICE, "NO CAMERA: unplugged")
                }
                ACTION_USB_PERMISSION -> if (started) {
                    if (intent.getBooleanExtra(UsbManager.EXTRA_PERMISSION_GRANTED, false)) tryOpen()
                    else setState(State.NO_PERMISSION, "NO_PERMISSION: USB access denied – " +
                        "check Settings → Privacy & Safety → App Permissions → Connected Cameras, then replug")
                }
            }
        }
    }

    private fun registerReceiver() {
        if (receiverRegistered) return
        val filter = IntentFilter().apply {
            addAction(UsbManager.ACTION_USB_DEVICE_ATTACHED)
            addAction(UsbManager.ACTION_USB_DEVICE_DETACHED)
            addAction(ACTION_USB_PERMISSION)
        }
        // NOT_EXPORTED: other apps cannot send us fake permission results. System
        // broadcasts (attach/detach) are still delivered.
        if (Build.VERSION.SDK_INT >= 33) appContext.registerReceiver(receiver, filter, Context.RECEIVER_NOT_EXPORTED)
        else appContext.registerReceiver(receiver, filter)
        receiverRegistered = true
    }

    private fun unregisterReceiver() {
        if (!receiverRegistered) return
        appContext.unregisterReceiver(receiver)
        receiverRegistered = false
    }

    private fun requestUsbPermission(dev: UsbDevice) {
        // Explicit (package-scoped) intent; MUTABLE because UsbManager adds extras to it.
        val intent = Intent(ACTION_USB_PERMISSION).setPackage(appContext.packageName)
        val pi = PendingIntent.getBroadcast(appContext, 0, intent, PendingIntent.FLAG_MUTABLE)
        usb.requestPermission(dev, pi)
    }

    private inline fun control(name: String, call: (Long) -> Int): Boolean {
        val h = handle
        if (h == 0L) return false
        val r = call(h)
        if (r < 0) Log.w(TAG, "$name failed: ${NvUvcNative.errorName(r)}")
        return r >= 0
    }

    private fun setState(s: State, msg: String) {
        if (s != state || msg != message) Log.i(TAG, "$s: $msg")
        state = s
        message = msg
    }

    companion object {
        private const val TAG = "NvCamera"

        /** Frames are RGBA, 8 bits per channel. */
        const val BYTES_PER_PIXEL = 4

        private const val ACTION_USB_PERMISSION = "com.nv.uvc.USB_PERMISSION"

        /**
         * True if NvUvcNative.open() failed. Its result is a native pointer OR a
         * libuvc error code (-1..-99). A plain "h <= 0" test is WRONG on arm64
         * Android: heap pointers are tagged in the top byte (0xB4...), which makes
         * a valid handle a negative Long. Only the small error range is failure.
         */
        internal fun isOpenError(h: Long): Boolean = h in -128L..0L

        /** "TSTC USB3.0 Camera" (IMX585). Also in res/xml/device_filter.xml. */
        const val VENDOR_ID = 7119   // 0x1BCF
        const val PRODUCT_ID = 11600 // 0x2D50

        /** UVC exposure unit is 100 µs; 166 = 16.6 ms = the longest that keeps 60 fps. */
        /** Exposure ceiling at 60 fps. For the active mode use [maxExposure100us]. */
        const val MAX_EXPOSURE_100US = 166

        const val USB_CAMERA_PERMISSION = "horizonos.permission.USB_CAMERA"

        /** Runtime permissions the host Activity must request before [start] can succeed. */
        val requiredRuntimePermissions = arrayOf(android.Manifest.permission.CAMERA, USB_CAMERA_PERMISSION)

        /** Status line once streaming. Warns only about a real USB 2 link (MJPEG is now normal). */
        fun streamingMessage(m: Mode): String {
            val what = "${m.width}x${m.height} ${m.format} ${m.fps} fps"
            return if (m.usb3) "streaming $what" else "WARNING: USB2 link – reduced mode $what"
        }

        /**
         * FPV build: 720x480 at 60 fps, MJPEG by default: analog receivers with a MacroSilicon
         * chip are USB 2 devices, and 60 fps uncompressed (41 MB/s) doesn't fit USB 2. Background from the original project:
         *
         * MJPEG first (Ruling 2026-12-06). YUY2 failed on Quest 3 until 2026-12-09: libuvc chose
         * the camera's 49 152 B isochronous alt, which the Quest's host controller can't receive.
         * The patched libuvc (stream.c) now caps the alt at 24 576 B, so YUY2 720p60 and 1080p30
         * stream complete frames; 1080p60 YUY2 does not fit under the cap. The viewer's X button
         * switches between 480p YUY2 and 480p MJPEG at the same frame rate.
         *
         * 30 fps (Ruling 2026-12-06): decoding one 1080p JPEG takes ~20 ms on Quest 3, more
         * than a 60 fps frame lasts (16.7 ms), so at 60 fps ~25% of frames were skipped
         * (measured 48 fps). At 30 fps each frame has 33 ms.
         */
        val DEFAULT_MODE = Mode(720, 480, 60, "MJPEG", usb3 = true)

        /**
         * Pick the mode to open. Order: exact match → (60 fps requests only) same size and fps as
         * MJPEG, so smooth motion wins over the pixel format → same size and format at the highest fps
         * below the request but at least half of it → same size and format at the lowest fps
         * above it → same size and fps
         * as MJPEG → same size MJPEG at the highest fps below the request (e.g. 15 when 20 is
         * missing) → same size MJPEG at any fps (lowest above) → 1280x720 MJPEG, then 1280x720
         * YUY2, each at its highest fps → whatever comes first.
         * Pure function, so it is unit-tested without a camera.
         */
        fun chooseMode(supported: List<Mode>, preferred: Mode): Mode? {
            fun matches(m: Mode, format: String) =
                m.width == preferred.width && m.height == preferred.height && m.fps == preferred.fps && m.format == format
            val sameSizeFormat = supported.filter {
                it.width == preferred.width && it.height == preferred.height && it.format == preferred.format
            }
            return supported.firstOrNull { matches(it, preferred.format) }
                ?: supported.firstOrNull { preferred.fps >= 60 && matches(it, "MJPEG") }
                ?: other60(supported, preferred)
                ?: sameSizeFormat.filter { it.fps < preferred.fps && it.fps * 2 >= preferred.fps }.maxByOrNull { it.fps }
                ?: sameSizeFormat.filter { it.fps > preferred.fps }.minByOrNull { it.fps }
                ?: supported.firstOrNull { matches(it, "MJPEG") }
                ?: sameSizeMjpeg(supported, preferred).filter { it.fps < preferred.fps }.maxByOrNull { it.fps }
                ?: sameSizeMjpeg(supported, preferred).minByOrNull { it.fps }
                ?: sd576(supported, preferred)
                ?: best720(supported, "MJPEG")
                ?: best720(supported, "YUY2")
                ?: supported.firstOrNull()
        }

        private fun sameSizeMjpeg(supported: List<Mode>, p: Mode) =
            supported.filter { it.width == p.width && it.height == p.height && it.format == "MJPEG" }

        /** One log line, e.g. `1920x1080 MJPEG fps: 5,10,20,30` (distinct, ascending). */
        fun fpsSummary(supported: List<Mode>, w: Int, h: Int, format: String): String =
            "${w}x$h $format fps: " + supported
                .filter { it.width == w && it.height == h && it.format == format }
                .map { it.fps }.distinct().sorted().joinToString(",")

        /** 480p60 asked for but the card only does 480p slower: smooth motion matters more than the
         *  exact size, so take 720x576 (or 720p) at 60 instead. MJPEG only: YUY2 won't fit USB 2. */
        private fun other60(supported: List<Mode>, p: Mode): Mode? {
            if (p.width != 720 || p.height != 480 || p.fps < 60 || p.format != "MJPEG") return null
            val fast = supported.filter { it.fps >= 60 && it.format == "MJPEG" }
            return fast.firstOrNull { it.width == 720 && it.height == 576 }
                ?: fast.firstOrNull { it.width == 1280 && it.height == 720 }
        }

        /** 480p asked for but not offered: 720x576 is closer to an analog picture than HD. */
        private fun sd576(supported: List<Mode>, p: Mode): Mode? {
            if (p.width != 720 || p.height != 480) return null
            return supported.filter { it.width == 720 && it.height == 576 }
                .maxWithOrNull(compareBy<Mode> { it.fps }.thenBy { it.format == p.format })
        }

        private fun best720(supported: List<Mode>, format: String) =
            supported.filter { it.width == 1280 && it.height == 720 && it.format == format }.maxByOrNull { it.fps }
    }
}
