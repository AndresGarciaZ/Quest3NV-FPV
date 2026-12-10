/* Hand-written stand-in for the libuvc_config.h that libuvc's CMake generates.
 * Matches the pinned submodule (v0.0.9-56-g7955bb1). JPEG support is off:
 * MJPEG frames are decoded with Android's AImageDecoder in nvuvc_jni.c instead. */
#ifndef LIBUVC_CONFIG_H
#define LIBUVC_CONFIG_H

#define LIBUVC_VERSION_MAJOR 0
#define LIBUVC_VERSION_MINOR 0
#define LIBUVC_VERSION_PATCH 9
#define LIBUVC_VERSION_STR "0.0.9"
#define LIBUVC_VERSION_INT ((0 << 16) | (0 << 8) | (9))

#define LIBUVC_VERSION_GTE(major, minor, patch) \
  (LIBUVC_VERSION_INT >= (((major) << 16) | ((minor) << 8) | (patch)))

/* LIBUVC_HAS_JPEG intentionally undefined */

#endif
