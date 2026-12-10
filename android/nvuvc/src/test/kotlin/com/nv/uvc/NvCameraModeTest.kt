package com.nv.uvc

import com.nv.uvc.NvCamera.Mode
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

/**
 * Picks the video mode to open from what the camera reports. Order of preference:
 * exact match -> same size/fps as MJPEG -> 1280x720 YUY2 (fastest) -> anything.
 */
class NvCameraModeTest {

    private val preferred = Mode(1920, 1080, 60, "YUY2", usb3 = true)

    @Test
    fun picksExactMatchWhenOffered() {
        val supported = listOf(
            Mode(1920, 1080, 60, "MJPEG", true),
            Mode(1920, 1080, 60, "YUY2", true),
        )
        assertEquals(supported[1], NvCamera.chooseMode(supported, preferred))
    }

    @Test
    fun openFallsBackWhenModeRejected() {
        // On a USB 2 link the camera cannot offer 1080p60 YUY2 (too much data),
        // but it can still send compressed MJPEG at that size.
        val supported = listOf(
            Mode(1920, 1080, 5, "YUY2", false),
            Mode(1920, 1080, 60, "MJPEG", false),
            Mode(1280, 720, 10, "YUY2", false),
        )
        assertEquals(Mode(1920, 1080, 60, "MJPEG", false), NvCamera.chooseMode(supported, preferred))
    }

    @Test
    fun prefers720pYuyOverNothing() {
        // No 1080p at all: take 720p YUY2, at its highest frame rate.
        val supported = listOf(
            Mode(640, 480, 60, "MJPEG", false),
            Mode(1280, 720, 30, "YUY2", false),
            Mode(1280, 720, 60, "YUY2", false),
        )
        assertEquals(Mode(1280, 720, 60, "YUY2", false), NvCamera.chooseMode(supported, preferred))
    }

    // ---- MJPEG-first default (Ruling 2026-12-06: on Quest 3 the camera's YUY2
    // isochronous packets arrive nearly empty; MJPEG streams complete frames).

    // 30 fps (Ruling 2026-12-06): decoding a 1080p JPEG takes ~20 ms on Quest 3, so at
    // 60 fps the camera thread skipped ~25% of frames (48 fps); 30 fps leaves 33 ms per frame.
    @Test
    fun defaultModeIs1080p30Mjpeg() {
        assertEquals(Mode(1920, 1080, 30, "MJPEG", true), NvCamera.DEFAULT_MODE)
    }

    @Test
    fun defaultPicksMjpegWhenBothFormatsOffered() {
        val supported = listOf(
            Mode(1920, 1080, 60, "MJPEG", true),
            Mode(1920, 1080, 30, "YUY2", true),
            Mode(1920, 1080, 30, "MJPEG", true),
        )
        assertEquals(supported[2], NvCamera.chooseMode(supported, NvCamera.DEFAULT_MODE))
    }

    @Test
    fun defaultFallsBackTo720pMjpegBefore720pYuy() {
        // No 1080p: 720p MJPEG (highest fps) beats 720p YUY2.
        val supported = listOf(
            Mode(1280, 720, 60, "YUY2", true),
            Mode(1280, 720, 30, "MJPEG", true),
            Mode(1280, 720, 60, "MJPEG", true),
        )
        assertEquals(Mode(1280, 720, 60, "MJPEG", true), NvCamera.chooseMode(supported, NvCamera.DEFAULT_MODE))
    }

    @Test
    fun usb2WarningOnlyOnAUsb2Link() {
        assertTrue(NvCamera.streamingMessage(Mode(1920, 1080, 60, "MJPEG", false)).startsWith("WARNING: USB2"))
        assertFalse(NvCamera.streamingMessage(Mode(1920, 1080, 60, "MJPEG", true)).contains("WARNING"))
    }

    @Test
    fun returnsNullForEmptyList() {
        assertNull(NvCamera.chooseMode(emptyList(), preferred))
    }

    // ---- add-nv-auto-gain: frame-rate choice falls back to the nearest LOWER 1080p MJPEG rate.

    private val want20 = Mode(1920, 1080, 20, "MJPEG", usb3 = true)

    @Test
    fun picks1080p20WhenOffered() {
        val supported = listOf(Mode(1920, 1080, 30, "MJPEG", true), Mode(1920, 1080, 20, "MJPEG", true))
        assertEquals(supported[1], NvCamera.chooseMode(supported, want20))
    }

    @Test
    fun picksNearestLowerRateWhen20Missing() {
        val supported = listOf(
            Mode(1920, 1080, 30, "MJPEG", true),
            Mode(1920, 1080, 25, "MJPEG", true),
            Mode(1920, 1080, 15, "MJPEG", true),
            Mode(1920, 1080, 10, "MJPEG", true),
        )
        assertEquals(Mode(1920, 1080, 15, "MJPEG", true), NvCamera.chooseMode(supported, want20))
    }

    @Test
    fun staysAt30WhenNoLowerRate() {
        val supported = listOf(Mode(1920, 1080, 30, "MJPEG", true), Mode(1280, 720, 60, "MJPEG", true))
        assertEquals(supported[0], NvCamera.chooseMode(supported, want20))
    }

    @Test
    fun fpsSummaryListsRatesForOneSizeAndFormat() {
        val supported = listOf(
            Mode(1920, 1080, 30, "MJPEG", true), Mode(1920, 1080, 20, "MJPEG", true),
            Mode(1920, 1080, 5, "YUY2", true), Mode(1280, 720, 60, "MJPEG", true),
            Mode(1920, 1080, 30, "MJPEG", true),
        )
        assertEquals("1920x1080 MJPEG fps: 20,30", NvCamera.fpsSummary(supported, 1920, 1080, "MJPEG"))
    }

    // ---- Viewer format toggle (2026-12-09): 720p YUY2 keeps its format when the rate is missing.

    private val want720Yuy20 = Mode(1280, 720, 20, "YUY2", usb3 = true)

    @Test
    fun yuy720KeepsFormatAtNearestLowerRate() {
        val supported = listOf(
            Mode(1280, 720, 60, "YUY2", true), Mode(1280, 720, 15, "YUY2", true),
            Mode(1280, 720, 20, "MJPEG", true),
        )
        assertEquals(Mode(1280, 720, 15, "YUY2", true), NvCamera.chooseMode(supported, want720Yuy20))
    }

    @Test
    fun yuy720TakesHigherRateBeforeSwitchingFormat() {
        val supported = listOf(Mode(1280, 720, 60, "YUY2", true), Mode(1280, 720, 20, "MJPEG", true))
        assertEquals(Mode(1280, 720, 60, "YUY2", true), NvCamera.chooseMode(supported, want720Yuy20))
    }

    @Test
    fun yuy720FallsBackToMjpegWhenOnlyAFractionOfTheRate() {
        // USB 2 link: 720p YUY2 only at 10 fps; asked for 30 -> 720p MJPEG 30 is better than 10 fps.
        val supported = listOf(Mode(1280, 720, 10, "YUY2", false), Mode(1280, 720, 30, "MJPEG", false))
        assertEquals(Mode(1280, 720, 30, "MJPEG", false),
            NvCamera.chooseMode(supported, Mode(1280, 720, 30, "YUY2", false)))
    }
}
