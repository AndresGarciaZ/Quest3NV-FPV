# Third-party notices

Quest NV's own code is licensed under the PolyForm Noncommercial License 1.0.0 (see `LICENSE`). The components below
are **not** covered by that licence; they keep their own terms, which you must follow when you distribute the APK or
the source.

| Component | Where | Licence | What it means for a distributor |
|---|---|---|---|
| **libusb** 1.0.30 | `android/nvuvc/src/main/cpp/third_party/libusb` (git submodule, unmodified) | GNU **LGPL-2.1-or-later** (`COPYING` in the submodule) | Ship (or offer) the libusb source with the APK and keep its licence text. libusb is currently **linked statically** into `libnvuvc.so`; the LGPL then also requires that users can relink against a modified libusb (provide the nvuvc object files, or build libusb as a separate shared library, which is the simpler route). |
| **libuvc** (upstream `7955bb1`) | `android/nvuvc/src/main/cpp/third_party/libuvc` (git submodule) **+ our patch** `patches/libuvc-quest3-iso-alt.patch` | **BSD-3-Clause** (`LICENSE.txt` in the submodule) | Keep libuvc's copyright notice and licence text in the source and in the app's documentation/about text. Our patch to it is under the same BSD-3-Clause terms as libuvc, so it can be offered upstream. |
| **Meta XR Core SDK** 210.0.0 | Unity package, restored by the package manager (not in this repo) | Meta / Oculus SDK licence | Not redistributed here. Apps built with it must follow Meta's SDK and developer terms. |
| **Unity** engine runtime | in the built APK | Unity terms of service | Builds must be made under a valid Unity licence. |
| **Unity OpenXR / XR Management** packages | Unity packages | Unity Companion License | Restored by the package manager. |
| Android `AImageDecoder`, NDK, Kotlin stdlib | platform / build | Apache-2.0 (Kotlin stdlib) | Keep the Apache-2.0 notice if you redistribute the stdlib. |

Prior art used for design only (no code copied): **[InfiRay P2 Pro thermal camera viewer](https://github.com/rotorB/infiray-p2-pro-thermal-camera-viewer)** by rotorB (its README says
"use and modify as needed").

## Pictures in the documentation

`docs/Media/fpv/meta-quest-3s.jpg`: "Meta Quest 3S Display Unit" by WiiBoi, CC BY 4.0 (https://creativecommons.org/licenses/by/4.0/), resized.
Source: https://commons.wikimedia.org/wiki/File:Meta_Quest_3S_Display_Unit.jpg
