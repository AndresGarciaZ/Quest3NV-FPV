# Native part of nvuvc: libusb + libuvc (git submodules in third_party/) and our JNI glue.
# Built by the Android Gradle Plugin with the NDK inside the Unity install; no Android Studio.
#
# Why build from source: the camera streams over USB *isochronous* transfers, which
# Android's Java USB API cannot do, and the prebuilt Android UVC libraries bundle an
# old libuvc that ignores USB 3 burst bandwidth (needed for 1080p60 uncompressed).
cmake_minimum_required(VERSION 3.22)
project(nvuvc C)

set(TP ${CMAKE_CURRENT_SOURCE_DIR}/third_party)

# --- libusb: talks to the USB device through the file descriptor Android gives us.
add_library(usb1 STATIC
    ${TP}/libusb/libusb/core.c
    ${TP}/libusb/libusb/descriptor.c
    ${TP}/libusb/libusb/hotplug.c
    ${TP}/libusb/libusb/io.c
    ${TP}/libusb/libusb/sync.c
    ${TP}/libusb/libusb/strerror.c
    ${TP}/libusb/libusb/os/linux_usbfs.c
    ${TP}/libusb/libusb/os/events_posix.c
    ${TP}/libusb/libusb/os/threads_posix.c
    ${TP}/libusb/libusb/os/linux_netlink.c)
target_include_directories(usb1
    PUBLIC  ${TP}/libusb/libusb
    PRIVATE ${TP}/libusb/android ${TP}/libusb/libusb/os)   # android/config.h
target_compile_options(usb1 PRIVATE -pthread -fvisibility=hidden)
target_link_libraries(usb1 PUBLIC log)

# --- libuvc: the USB Video Class protocol (formats, stream negotiation, controls).
add_library(uvc STATIC
    ${TP}/libuvc/src/ctrl.c
    ${TP}/libuvc/src/ctrl-gen.c
    ${TP}/libuvc/src/device.c
    ${TP}/libuvc/src/diag.c
    ${TP}/libuvc/src/frame.c
    ${TP}/libuvc/src/init.c
    ${TP}/libuvc/src/stream.c
    ${TP}/libuvc/src/misc.c)
# gen/ holds libuvc_config.h, which libuvc's own CMake would normally generate.
target_include_directories(uvc PUBLIC ${TP}/libuvc/include ${CMAKE_CURRENT_SOURCE_DIR}/gen)
target_compile_options(uvc PRIVATE -fvisibility=hidden)
target_link_libraries(uvc PUBLIC usb1)

# --- libnvuvc.so: the JNI library Kotlin loads (System.loadLibrary("nvuvc")).
add_library(nvuvc SHARED nvuvc_jni.c)
# jnigraphics = AImageDecoder, used only for the MJPEG fallback mode.
target_link_libraries(nvuvc PRIVATE uvc jnigraphics log)
# 16 KB page alignment: harmless today, required by newer Android releases.
target_link_options(nvuvc PRIVATE "-Wl,-z,max-page-size=16384")
