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
cp "$repo/sprites.png" "$repo/yellow-sprites.png" "$repo/laugh-sprites.png" "$repo/laugh-audio.wav" \
    "$repo/LICENSE" "$repo/ASSETS.md" "$resources"
cp "$repo"/wake-sounds/wake-*.wav "$resources"
cp "$repo/macOS/closed-eyes.png" "$repo/macOS/yellow-closed-eyes.png" "$repo/macOS/guitar.png" \
    "$repo/macOS/frog.icns" "$resources"

for arch in arm64 x86_64; do
    xcrun --sdk macosx swiftc -O -parse-as-library -target "$arch-apple-macos12.0" \
        "$repo/macOS/DesktopFrog.swift" "$repo/macOS/GuitarDrawing.swift" -o "$scratch/DesktopFrog-$arch"
done
xcrun lipo -create "$scratch/DesktopFrog-arm64" "$scratch/DesktopFrog-x86_64" -output "$executable"
xcrun lipo "$executable" -verify_arch arm64 x86_64
plutil -lint "$app/Contents/Info.plist"
codesign --force --sign - "$app"
codesign --verify --strict --verbose=2 "$app"
"$executable" --self-test

archive="$dist/DesktopFrog-macOS.zip"
ditto -c -k --keepParent "$app" "$archive"
echo "Created $archive"
