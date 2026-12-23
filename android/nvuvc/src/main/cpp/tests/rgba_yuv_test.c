/* PC test for rgba_yuv.h. Build: cc -O2 rgba_yuv_test.c && ./a.out */
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include "../rgba_yuv.h"
static int fails;
static void near_(const char *n, int got, int want) { if (abs(got - want) > 1) { printf("FAIL %s: %d, want %d\n", n, got, want); fails++; } }
static void colour(const char *n, int r, int g, int b, int y, int u, int v, int px) {
    enum { W = 4, H = 4, YS = 8, UVS = 8 };
    uint8_t in[W * H * 4], Y[YS * H], C[UVS * H + 1];
    memset(Y, 7, sizeof Y); memset(C, 7, sizeof C);
    for (int i = 0; i < W * H; i++) { in[i * 4] = (uint8_t) r; in[i * 4 + 1] = (uint8_t) g; in[i * 4 + 2] = (uint8_t) b; in[i * 4 + 3] = 255; }
    uint8_t *V = px == 2 ? C + 1 : C + UVS * 2;
    rgba_to_yuv420(in, W, H, Y, YS, C, V, UVS, px);
    for (int j = 0; j < H; j++) { for (int i = 0; i < W; i++) near_(n, Y[j * YS + i], y); near_("y padding", Y[j * YS + W], 7); }
    for (int j = 0; j < H / 2; j++) for (int i = 0; i < W / 2; i++) { near_(n, C[j * UVS + i * px], u); near_(n, V[j * UVS + i * px], v); }
}
int main(void) {
    for (int px = 1; px <= 2; px++) {
        colour("black", 0, 0, 0, 16, 128, 128, px); colour("white", 255, 255, 255, 235, 128, 128, px);
        colour("red", 255, 0, 0, 81, 90, 240, px); colour("green", 0, 255, 0, 145, 54, 34, px); colour("blue", 0, 0, 255, 41, 240, 110, px);
    }
    puts(fails ? "FAILED" : "ALL OK");
    return fails;
}
