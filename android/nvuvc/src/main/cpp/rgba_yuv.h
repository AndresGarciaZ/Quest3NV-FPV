/* RGBA -> YUV 4:2:0 (limited-range BT.601) for the H.264 encoder. Plane strides come from
 * MediaCodec's input Image, so planar and semi-planar (NV12/NV21) layouts both work:
 * uv_pixel_stride is 1 or 2. Width and height must be even.
 * Plain C, tested on a PC by tests/rgba_yuv_test.c. */
#ifndef RGBA_YUV_H
#define RGBA_YUV_H
#include <stddef.h>
#include <stdint.h>

static void rgba_to_yuv420(const uint8_t *src, int width, int height,
                           uint8_t *yp, int y_stride, uint8_t *up, uint8_t *vp,
                           int uv_stride, int uv_pixel_stride) {
    for (int y = 0; y < height; y++) {
        const uint8_t *in = src + (size_t) y * width * 4;
        uint8_t *out = yp + (size_t) y * y_stride;
        for (int x = 0; x < width; x++, in += 4)
            out[x] = (uint8_t) ((66 * in[0] + 129 * in[1] + 25 * in[2] + 4224) >> 8);
    }
    for (int y = 0; y < height; y += 2) {
        const uint8_t *a = src + (size_t) y * width * 4, *b = a + (size_t) width * 4;
        uint8_t *u = up + (size_t) (y / 2) * uv_stride, *v = vp + (size_t) (y / 2) * uv_stride;
        for (int x = 0; x < width; x += 2, a += 8, b += 8, u += uv_pixel_stride, v += uv_pixel_stride) {
            const int r = a[0] + a[4] + b[0] + b[4];      /* sums of 2x2 pixels, hence >> 10 */
            const int g = a[1] + a[5] + b[1] + b[5];
            const int bl = a[2] + a[6] + b[2] + b[6];
            *u = (uint8_t) ((-38 * r - 74 * g + 112 * bl + 131584) >> 10);
            *v = (uint8_t) ((112 * r - 94 * g - 18 * bl + 131584) >> 10);
        }
    }
}
#endif
