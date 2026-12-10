#!/usr/bin/env sh
# Apply the project's patches to the git submodules (run once after `git submodule update --init`).
# Safe to re-run: a patch that is already applied is skipped.
set -e
root="$(cd "$(dirname "$0")/.." && pwd)"
uvc="$root/android/nvuvc/src/main/cpp/third_party/libuvc"
p="$root/patches/libuvc-quest3-iso-alt.patch"
if git -C "$uvc" apply --check --reverse "$p" 2>/dev/null; then
  echo "libuvc patch already applied"
else
  git -C "$uvc" apply "$p" && echo "libuvc patch applied"
fi
