package com.nv.sample

import android.app.Activity
import android.content.pm.PackageManager
import android.graphics.Bitmap
import android.graphics.Color
import android.graphics.PorterDuff
import android.os.Bundle
import android.view.Choreographer
import android.view.Gravity
import android.widget.Button
import android.widget.ImageView
import android.widget.LinearLayout
import android.widget.TextView
import com.nv.uvc.ExposureLadder
import com.nv.uvc.NvCamera
import java.nio.ByteBuffer

/**
 * Minimal camera test window: live greyscale image, a stats line, and
 * exposure/gain buttons. Everything runs on the main (UI) thread except the
 * camera's own frame thread inside NvCamera.
 */
class MainActivity : Activity() {

    private lateinit var camera: NvCamera
    private lateinit var image: ImageView
    private lateinit var statsText: TextView

    // Reused every frame: no per-frame allocation (avoids garbage-collector stutter).
    private var bitmap: Bitmap? = null
    private var frame = ByteArray(0)
    private var frameBuffer: ByteBuffer = ByteBuffer.wrap(frame)

    private var exposure = NvCamera.MAX_EXPOSURE_100US
    private var gain = -1
    private var lastStatsMs = 0L

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        camera = NvCamera(this)

        image = ImageView(this).apply {
            setBackgroundColor(Color.BLACK)
            scaleType = ImageView.ScaleType.FIT_CENTER
            // An ALPHA_8 bitmap is only a brightness mask. Painting white through
            // it (SRC_IN) onto the black background gives a normal greyscale image.
            setColorFilter(Color.WHITE, PorterDuff.Mode.SRC_IN)
        }
        statsText = TextView(this).apply {
            setTextColor(Color.rgb(255, 80, 80))
            textSize = 16f
            setPadding(16, 8, 16, 8)
        }
        val buttons = LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.CENTER
            addView(button("Exp −") { stepExposure(-1) })
            addView(button("Exp +") { stepExposure(+1) })
            addView(button("Gain −") { stepGain(-1) })
            addView(button("Gain +") { stepGain(+1) })
        }
        setContentView(LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setBackgroundColor(Color.BLACK)
            addView(image, LinearLayout.LayoutParams(LinearLayout.LayoutParams.MATCH_PARENT, 0, 1f))
            addView(statsText)
            addView(buttons)
        })
    }

    override fun onResume() {
        super.onResume()
        val missing = NvCamera.requiredRuntimePermissions.filter {
            checkSelfPermission(it) != PackageManager.PERMISSION_GRANTED
        }
        if (missing.isNotEmpty()) requestPermissions(missing.toTypedArray(), REQ_PERMISSIONS)
        camera.start(requestedMode())
        Choreographer.getInstance().postFrameCallback(onVsync)
    }

    override fun onPause() {
        Choreographer.getInstance().removeFrameCallback(onVsync)
        camera.stop()   // release the USB camera while we are not visible
        super.onPause()
    }

    override fun onRequestPermissionsResult(requestCode: Int, permissions: Array<out String>, results: IntArray) {
        if (requestCode == REQ_PERMISSIONS) camera.start(requestedMode())
    }

    /** Runs once per display refresh: show the newest camera frame, if any. */
    private val onVsync = object : Choreographer.FrameCallback {
        override fun doFrame(frameTimeNanos: Long) {
            val mode = camera.activeMode
            if (mode != null) {
                val bmp = ensureBitmap(mode.width, mode.height)
                if (camera.readLatest(frame) >= 0) {
                    frameBuffer.rewind()
                    bmp.copyPixelsFromBuffer(frameBuffer)
                    image.invalidate()
                }
            }
            // No retry here: plug-in, the USB dialog result and onResume (back from
            // Settings) already call start(). Retrying per frame would re-open dialogs.
            val now = System.currentTimeMillis()
            if (now - lastStatsMs > 500) {
                lastStatsMs = now
                statsText.text = "${camera.state}  ${camera.stats()}  exp=%.1f ms  gain=%d\n%s"
                    .format(exposure / 10.0, gain, camera.message)
            }
            Choreographer.getInstance().postFrameCallback(this)
        }
    }

    /**
     * Test hook: force a video mode from adb without rebuilding, e.g.
     *   adb shell am start -n com.nv.sample/.MainActivity --ei w 1280 --ei h 720 --ei fps 60 --es fmt YUY2
     * With no extras, the library default (720x480 MJPEG @60) is used.
     */
    private fun requestedMode(): NvCamera.Mode {
        val d = NvCamera.DEFAULT_MODE
        val x = intent ?: return d
        return NvCamera.Mode(
            x.getIntExtra("w", d.width), x.getIntExtra("h", d.height),
            x.getIntExtra("fps", d.fps), x.getStringExtra("fmt") ?: d.format, d.usb3)
    }

    // singleTask: a second "am start" arrives here instead of creating a new activity.
    override fun onNewIntent(intent: android.content.Intent) {
        super.onNewIntent(intent)
        setIntent(intent)
    }

    private fun ensureBitmap(w: Int, h: Int): Bitmap {
        bitmap?.let { if (it.width == w && it.height == h) return it }
        frame = ByteArray(w * h * NvCamera.BYTES_PER_PIXEL)
        frameBuffer = ByteBuffer.wrap(frame)
        return Bitmap.createBitmap(w, h, Bitmap.Config.ARGB_8888).also {
            bitmap = it
            image.setImageBitmap(it)
        }
    }

    private fun stepExposure(dir: Int) {
        exposure = ExposureLadder.step(exposure, dir)
        camera.setExposure100us(exposure)
    }

    private fun stepGain(dir: Int) {
        val range = camera.gainRange()
        if (range.last <= range.first) return
        if (gain < 0) gain = (range.first + range.last) / 2   // NvCamera's default on open
        val step = maxOf(1, (range.last - range.first) / 16)
        gain = (gain + dir * step).coerceIn(range.first, range.last)
        camera.setGain(gain)
    }

    private fun button(label: String, onClick: () -> Unit) = Button(this).apply {
        text = label
        setOnClickListener { onClick() }
    }

    private companion object {
        const val REQ_PERMISSIONS = 1
    }
}
