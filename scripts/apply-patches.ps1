# Apply the project's patches to the git submodules (run once after `git submodule update --init`).
# Safe to re-run: a patch that is already applied is skipped.
$root = Split-Path -Parent $PSScriptRoot
$uvc = Join-Path $root 'android/nvuvc/src/main/cpp/third_party/libuvc'
$p = Join-Path $root 'patches/libuvc-quest3-iso-alt.patch'
git -C $uvc apply --check --reverse $p 2>$null
if ($LASTEXITCODE -eq 0) { 'libuvc patch already applied' }
else { git -C $uvc apply $p; if ($LASTEXITCODE -eq 0) { 'libuvc patch applied' } else { throw 'libuvc patch failed' } }
