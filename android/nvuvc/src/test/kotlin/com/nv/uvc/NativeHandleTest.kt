package com.nv.uvc

import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

/**
 * NvUvcNative.open() returns either a native pointer (the camera handle) or a
 * libuvc error code. On arm64 Android, heap pointers carry a tag in the top byte
 * (e.g. 0xB4...), so a perfectly valid handle is a NEGATIVE Long. Only libuvc's
 * small error codes (-1..-99) may count as failure.
 */
class NativeHandleTest {

    @Test
    fun taggedHeapPointerIsAValidHandle() {
        // Shape of a real Scudo allocation on Quest 3: tag 0xB4 in bits 56..63.
        val tagged = 0xB400007A1234ABC0uL.toLong()
        assertTrue(tagged < 0)
        assertFalse(NvCamera.isOpenError(tagged))
    }

    @Test
    fun untaggedPointerIsAValidHandle() {
        assertFalse(NvCamera.isOpenError(0x0000007A1234ABC0L))
    }

    @Test
    fun libuvcErrorCodesAreErrors() {
        assertTrue(NvCamera.isOpenError(-6))   // UVC_ERROR_BUSY
        assertTrue(NvCamera.isOpenError(-99))  // UVC_ERROR_OTHER
        assertTrue(NvCamera.isOpenError(0))    // null handle
    }
}
