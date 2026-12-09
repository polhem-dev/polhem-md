#!/usr/bin/env bash
# Builds Polhem MD for one macOS runtime and lays it out as an unsigned Polhem MD.app. package.sh signs it with a
# Developer ID for the downloads, and package-appstore.sh signs it for the Mac App Store, so both ship the same bundle.
#
# Usage: tools/package/macos-app.sh <runtime identifier> <version> <app path> [more dotnet publish arguments...]
# For example: tools/package/macos-app.sh osx-arm64 0.1.0 "artifacts/Polhem MD.app"
set -euo pipefail

rid=$1
version=$2
app=$3
shift 3
root=$(cd "$(dirname "$0")/../.." && pwd)
publish=$(mktemp -d)
trap 'rm -rf "$publish"' EXIT

# The native libraries stay beside the executable instead of inside it: notarization and the Mac App Store need every
# piece of code signed, and a library unpacked at run time would carry no signature.
dotnet publish "$root/src/PolhemMd/PolhemMd.csproj" -c Release -r "$rid" --self-contained true \
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=false -p:EnableCompressionInSingleFile=true \
  -p:DebugType=none -p:GenerateDocumentationFile=false -p:Version="$version" "$@" -o "$publish"

rm -rf "$app"
mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"
cp "$publish/PolhemMd" "$app/Contents/MacOS/PolhemMd"
cp "$publish/"*.dylib "$app/Contents/MacOS/"
cp "$root/src/PolhemMd/Assets/AppIcon.icns" "$app/Contents/Resources/AppIcon.icns"
sed "s/@VERSION@/$version/g" "$root/tools/package/Info.plist" > "$app/Contents/Info.plist"
