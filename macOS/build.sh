#!/bin/bash
set -euo pipefail

repo="$(cd "$(dirname "$0")/.." && pwd)"
dist="${1:-$repo/dist}"
scratch="$(mktemp -d "${TMPDIR:-/tmp}/desktopfrog.XXXXXX")"
trap 'rm -rf -- "$scratch"' EXIT
app="$scratch/DesktopFrog.app"
executable="$app/Contents/MacOS/DesktopFrog"
resources="$app/Contents/Resources"
mkdir -p "$resources" "$(dirname "$executable")" "$dist"
cp "$repo/macOS/Info.plist" "$app/Contents/Info.plist"
cp "$repo/sprites.png" "$repo/LICENSE" "$repo/ASSETS.md" "$resources"
if [[ -n "${FROG_MUSIC_PATH:-}" ]]; then
    cp "$FROG_MUSIC_PATH" "$resources/release-music.mp3"
else
    cp "$repo/frog-demo-v1.wav" "$resources"
fi
cp "$repo/macOS/closed-eyes.png" "$repo/macOS/frog.icns" "$resources"

for arch in arm64 x86_64; do
    xcrun --sdk macosx swiftc -O -parse-as-library -target "$arch-apple-macos12.0" \
        "$repo/macOS/DesktopFrog.swift" -o "$scratch/DesktopFrog-$arch"
done
xcrun lipo -create "$scratch/DesktopFrog-arm64" "$scratch/DesktopFrog-x86_64" -output "$executable"
xcrun lipo -verify_arch arm64 x86_64 "$executable"
plutil -lint "$app/Contents/Info.plist"
codesign --force --sign - "$app"
codesign --verify --strict --verbose=2 "$app"
"$executable" --self-test

archive="$dist/DesktopFrog-macOS.zip"
ditto -c -k --keepParent "$app" "$archive"
echo "Created $archive"
