#!/usr/bin/env bash
# Builds Polhem MD for one runtime as a single executable that carries .NET, and packs it for download:
# a zipped Polhem MD.app on macOS, a zip on Windows, a tar.gz on Linux.
#
# Usage: tools/package/package.sh <runtime identifier> <version> <output folder>
# For example: tools/package/package.sh osx-arm64 0.1.0 artifacts
set -euo pipefail

rid=$1
version=$2
out=$3
root=$(cd "$(dirname "$0")/../.." && pwd)
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
mkdir -p "$out"
out=$(cd "$out" && pwd)

dotnet publish "$root/src/PolhemMd/PolhemMd.csproj" -c Release -r "$rid" --self-contained true \
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true \
  -p:DebugType=none -p:GenerateDocumentationFile=false -p:Version="$version" -o "$work/publish"

name="PolhemMD-$version-$rid"
case "$rid" in
  osx-*)
    app="$work/Polhem MD.app"
    mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"
    cp "$work/publish/PolhemMd" "$app/Contents/MacOS/PolhemMd"
    cp "$root/src/PolhemMd/Assets/AppIcon.icns" "$app/Contents/Resources/AppIcon.icns"
    sed "s/@VERSION@/$version/g" "$root/tools/package/Info.plist" > "$app/Contents/Info.plist"
    # Apple silicon runs only signed code. Without a Developer ID the bundle gets an ad-hoc signature, which macOS
    # accepts once the user opens the app the first time.
    codesign --force --deep --sign - "$app"
    ditto -c -k --keepParent "$app" "$out/$name.zip"
    ;;
  win-*)
    cp "$work/publish/PolhemMd.exe" "$work/Polhem MD.exe"
    (cd "$work" && pwsh -NoProfile -Command "Compress-Archive -Path 'Polhem MD.exe' -DestinationPath '$name.zip'")
    mv "$work/$name.zip" "$out/"
    ;;
  linux-*)
    mkdir -p "$work/$name"
    cp "$work/publish/PolhemMd" "$work/$name/polhem-md"
    cp "$root/src/PolhemMd/Assets/AppIcon.png" "$work/$name/polhem-md.png"
    tar -czf "$out/$name.tar.gz" -C "$work" "$name"
    ;;
  *)
    echo "Unknown runtime identifier: $rid" >&2
    exit 1
    ;;
esac
echo "Packed $out/$name"
