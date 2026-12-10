# Applied to any app that uses nvuvc (e.g. the Unity build) if it shrinks code.
# Native code calls NvCamera.onNativeFrame by name and declares NvUvcNative's
# external functions by name, so neither may be renamed or removed.
-keep class com.nv.uvc.NvUvcNative { *; }
-keepclassmembers class com.nv.uvc.NvCamera { void onNativeFrame(long, long); }
