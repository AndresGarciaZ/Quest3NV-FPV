/* PC test for yuy2_rgba.h. Build: cc -O2 -I.. yuy2_rgba_test.c && ./a.out */
#include <stdio.h>
#include <stdlib.h>
#include <time.h>
#include "../yuy2_rgba.h"
static int fails;
static void colour(const char *n, int y, int u, int v, int r, int g, int b) {
    uint8_t in[4] = {(uint8_t) y, (uint8_t) u, (uint8_t) y, (uint8_t) v}, o[8];
    yuy2_to_rgba(in, 4, 2, 1, o);
    for (int i = 0; i < 8; i += 4)
        if (abs(o[i] - r) > 2 || abs(o[i + 1] - g) > 2 || abs(o[i + 2] - b) > 2 || o[i + 3] != 255) {
            printf("FAIL %s: %d %d %d %d\n", n, o[i], o[i + 1], o[i + 2], o[i + 3]); fails++;
        }
}
int main(void) {
    colour("black", 16, 128, 128, 0, 0, 0);
    colour("white", 235, 128, 128, 255, 255, 255);
    colour("grey", 126, 128, 128, 128, 128, 128);
    colour("red", 81, 90, 240, 255, 0, 0);
    colour("green", 145, 54, 34, 0, 255, 0);
    colour("blue", 41, 240, 110, 0, 0, 255);
    /* Row padding must be skipped; the second row must land right after the first. */
    uint8_t pad[16] = {16, 128, 16, 128, 9, 9, 9, 9, 235, 128, 235, 128, 9, 9, 9, 9}, o[16];
    yuy2_to_rgba(pad, 8, 2, 2, o);
    if (o[0] != 0 || o[4] != 0 || o[8] != 255 || o[12] != 255) { printf("FAIL stride\n"); fails++; }
    enum { W = 720, H = 480, N = 300 };
    uint8_t *a = malloc(W * H * 2), *d = malloc(W * H * 4);
    for (int i = 0; i < W * H * 2; i++) a[i] = (uint8_t) rand();
    clock_t t = clock();
    for (int i = 0; i < N; i++) { a[i]++; yuy2_to_rgba(a, W * 2, W, H, d); }
    printf("720x480: %.3f ms/frame on this PC\n", 1000.0 * (clock() - t) / CLOCKS_PER_SEC / N);
    puts(fails ? "FAILED" : "ALL OK");
    return fails;
}
