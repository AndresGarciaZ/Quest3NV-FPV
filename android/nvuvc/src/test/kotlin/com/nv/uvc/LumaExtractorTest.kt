package com.nv.uvc

import org.junit.Assert.assertArrayEquals
import org.junit.Test

/**
 * YUY2 packs two pixels into four bytes: Y0 U Y1 V. Our sensor is mono, so only
 * the Y (luma) bytes, at even offsets, carry picture data.
 */
class LumaExtractorTest {

    private fun bytes(vararg v: Int) = ByteArray(v.size) { v[it].toByte() }

    @Test
    fun extractsEvenBytes() {
        // 4x2 frame, tightly packed: stride = width * 2 = 8 bytes per row.
        val src = bytes(10, 0, 11, 0, 12, 0, 13, 0, 20, 0, 21, 0, 22, 0, 23, 0)
        val dst = ByteArray(4 * 2)

        LumaExtractor.yuy2ToY(src, width = 4, height = 2, srcStride = 8, dst = dst)

        assertArrayEquals(bytes(10, 11, 12, 13, 20, 21, 22, 23), dst)
    }

    @Test
    fun honoursStride() {
        // Same picture, but each row is followed by 4 padding bytes (stride 12).
        // Drivers often pad rows to an alignment; padding (99) must never leak in.
        val src = bytes(
            10, 0, 11, 0, 12, 0, 13, 0, 99, 99, 99, 99,
            20, 0, 21, 0, 22, 0, 23, 0, 99, 99, 99, 99,
        )
        val dst = ByteArray(4 * 2)

        LumaExtractor.yuy2ToY(src, width = 4, height = 2, srcStride = 12, dst = dst)

        assertArrayEquals(bytes(10, 11, 12, 13, 20, 21, 22, 23), dst)
    }
}
