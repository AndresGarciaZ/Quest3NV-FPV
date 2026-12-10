package com.nv.uvc

/**
 * Turns a YUY2 camera frame into a plain 8-bit greyscale (luma) image.
 *
 * YUY2 (also called YUYV) stores two pixels in four bytes:
 *
 * ```
 *   byte:   0    1    2    3    4    5    6    7   ...
 *          Y0   U01  Y1   V01  Y2   U23  Y3   V23  ...
 * ```
 *
 * Y is each pixel's brightness. U and V are colour, shared by each pixel pair.
 * The IMX585 here is a **mono** sensor, so U and V carry no information and only
 * the Y bytes (every even offset) matter. Keeping only those halves the data the
 * GPU has to receive.
 *
 * **Stride** is the number of bytes from the start of one row to the start of the
 * next. It can be larger than `width * 2` when a driver pads rows for memory
 * alignment, so each row is located by stride and never by `width * 2`.
 */
object LumaExtractor {

    /**
     * @param src YUY2 frame, at least `srcStride * height` bytes.
     * @param width image width in pixels.
     * @param height image height in pixels.
     * @param srcStride bytes per source row (`>= width * 2`).
     * @param dst output, exactly `width * height` bytes, one byte per pixel, rows packed.
     */
    fun yuy2ToY(src: ByteArray, width: Int, height: Int, srcStride: Int, dst: ByteArray) {
        require(srcStride >= width * 2) { "stride $srcStride < width*2 (${width * 2})" }
        require(src.size >= srcStride * (height - 1) + width * 2) { "src too small for ${width}x$height" }
        require(dst.size == width * height) { "dst must be width*height = ${width * height}, was ${dst.size}" }

        var out = 0
        for (row in 0 until height) {
            var inp = row * srcStride      // first byte of this row in the source
            for (x in 0 until width) {
                dst[out++] = src[inp]      // Y byte of pixel x
                inp += 2                   // skip its U or V byte
            }
        }
    }
}
