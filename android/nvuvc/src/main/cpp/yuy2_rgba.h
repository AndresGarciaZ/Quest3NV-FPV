/* YUY2 (4:2:2, limited-range BT.601) -> RGBA, 8 bits per channel, alpha 255.
 * Plain C with no Android dependency, so it can be tested on a PC
 * (tests/yuy2_rgba_test.c). BT.601 is what UVC assumes when the device sends no
 * colour descriptor; if reds/greens look slightly off, try the BT.709 constants
 * 459, 55, 136, 541 instead of 409, 100, 208, 516. */
#ifndef YUY2_RGBA_H
#define YUY2_RGBA_H
#include <stddef.h>
#include <stdint.h>

static inline uint8_t nv_clamp8(int v) { return (uint8_t) (v < 0 ? 0 : v > 255 ? 255 : v); }

static void yuy2_to_rgba(const uint8_t *src, size_t src_stride, int width, int height, uint8_t *dst) {
    for (int y = 0; y < height; y++) {
        const uint8_t *in = src + (size_t) y * src_stride;
        uint8_t *out = dst + (size_t) y * width * 4;
        for (int x = 0; x + 1 < width; x += 2, in += 4, out += 8) {
            const int u = in[1] - 128, v = in[3] - 128;
            const int r = 409 * v + 128, g = -100 * u - 208 * v + 128, b = 516 * u + 128;
            const int y0 = 298 * (in[0] - 16), y1 = 298 * (in[2] - 16);
            out[0] = nv_clamp8((y0 + r) >> 8);
            out[1] = nv_clamp8((y0 + g) >> 8);
            out[2] = nv_clamp8((y0 + b) >> 8);
            out[3] = 255;
            out[4] = nv_clamp8((y1 + r) >> 8);
            out[5] = nv_clamp8((y1 + g) >> 8);
            out[6] = nv_clamp8((y1 + b) >> 8);
            out[7] = 255;
        }
    }
}
#endif
