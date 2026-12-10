package com.nv.uvc

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

/**
 * The USB device descriptor's bytes 2-3 hold bcdUSB, little-endian: 0x0300+ means
 * the device enumerated at SuperSpeed (USB 3). A bad cable, or a USB-C plug inserted
 * the "wrong" way round on some cameras, drops it to 0x0200 (USB 2.0, 480 Mbit/s).
 */
class UsbDescriptorsTest {

    private fun descriptor(bcdLo: Int, bcdHi: Int) =
        byteArrayOf(18, 1, bcdLo.toByte(), bcdHi.toByte(), 0xEF.toByte(), 2, 1, 9)

    @Test
    fun readsSuperSpeedDevice() {
        assertEquals(0x0320, UsbDescriptors.bcdUsb(descriptor(0x20, 0x03)))
        assertTrue(UsbDescriptors.isUsb3(descriptor(0x20, 0x03)))
    }

    @Test
    fun readsHighSpeedDevice() {
        assertFalse(UsbDescriptors.isUsb3(descriptor(0x00, 0x02)))
    }

    @Test
    fun treatsMissingDescriptorAsNotUsb3() {
        assertFalse(UsbDescriptors.isUsb3(null))
        assertFalse(UsbDescriptors.isUsb3(byteArrayOf(18, 1)))
    }
}
