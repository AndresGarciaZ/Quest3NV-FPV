package com.nv.uvc

/**
 * Reads the USB device descriptor, as returned by `UsbDeviceConnection.getRawDescriptors()`.
 * The first descriptor is always the 18-byte device descriptor; bytes 2-3 are bcdUSB,
 * the USB version the device enumerated at (little-endian BCD, e.g. 0x0320 = USB 3.2).
 *
 * This is how the app tells whether the camera is on a USB 3 link. A user build of
 * Horizon OS does not let us read /sys/bus/usb/.../speed.
 */
object UsbDescriptors {

    /** bcdUSB, or -1 if [raw] is too short to contain it. */
    fun bcdUsb(raw: ByteArray?): Int {
        if (raw == null || raw.size < 4) return -1
        return (raw[2].toInt() and 0xFF) or ((raw[3].toInt() and 0xFF) shl 8)
    }

    fun isUsb3(raw: ByteArray?): Boolean = bcdUsb(raw) >= 0x0300
}
