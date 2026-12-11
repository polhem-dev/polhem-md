#!/usr/bin/env bash
# Builds Polhem MD for one runtime as a single executable that carries .NET, and packs it for download:
# a zipped Polhem MD.app on macOS, a zip on Windows, a tar.gz on Linux.
#
# On macOS, MACOS_SIGNING_IDENTITY signs the app with a Developer ID, and NOTARY_KEY_FILE, NOTARY_KEY_ID and
# NOTARY_ISSUER_ID have Apple notarize it. Without them the app gets an ad-hoc signature only.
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

# The macOS app is built by macos-app.sh, which the Mac App Store package shares.
case "$rid" in
  osx-*) ;;
  *)
    dotnet publish "$root/src/PolhemMd/PolhemMd.csproj" -c Release -r "$rid" --self-contained true \
      -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true \
      -p:DebugType=none -p:GenerateDocumentationFile=false -p:Version="$version" -o "$work/publish"
    ;;
esac

name="PolhemMD-$version-$rid"
case "$rid" in
  osx-*)
    app="$work/Polhem MD.app"
    "$root/tools/package/macos-app.sh" "$rid" "$version" "$app"
    if [[ -n "${MACOS_SIGNING_IDENTITY:-}" ]]; then
      # The libraries are signed before the app, whose signature covers them. The hardened runtime that notarization
      # requires lets .NET compile code at run time only with the entitlements in entitlements.plist.
      for library in "$app/Contents/MacOS/"*.dylib; do
        codesign --force --timestamp --options runtime --sign "$MACOS_SIGNING_IDENTITY" "$library"
      done
      codesign --force --timestamp --options runtime --entitlements "$root/tools/package/entitlements.plist" \
        --sign "$MACOS_SIGNING_IDENTITY" "$app"
      codesign --verify --deep --strict --verbose=2 "$app"
    else
      # Apple silicon runs only signed code. Without a Developer ID the bundle gets an ad-hoc signature, which macOS
      # accepts once the user opens the app the first time.
      codesign --force --deep --sign - "$app"
    fi
    if [[ -n "${NOTARY_KEY_ID:-}" ]]; then
      ditto -c -k --keepParent "$app" "$work/notarize.zip"
      result=$(xcrun notarytool submit "$work/notarize.zip" --key "$NOTARY_KEY_FILE" --key-id "$NOTARY_KEY_ID" \
        --issuer "$NOTARY_ISSUER_ID" --wait --output-format json)
      echo "$result"
      if [[ "$(echo "$result" | sed -n 's/.*"status" *: *"\([^"]*\)".*/\1/p')" != "Accepted" ]]; then
        id=$(echo "$result" | sed -n 's/.*"id" *: *"\([^"]*\)".*/\1/p')
        xcrun notarytool log "$id" --key "$NOTARY_KEY_FILE" --key-id "$NOTARY_KEY_ID" --issuer "$NOTARY_ISSUER_ID" || true
        echo "Notarization was not accepted." >&2
        exit 1
      fi
      # The ticket stapled to the app lets macOS open it without asking Apple, even offline.
      xcrun stapler staple "$app"
    fi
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
    cp "$root/src/PolhemMd.UI/Assets/AppIcon.png" "$work/$name/polhem-md.png"
    tar -czf "$out/$name.tar.gz" -C "$work" "$name"
    ;;
  *)
    echo "Unknown runtime identifier: $rid" >&2
    exit 1
    ;;
esac
echo "Packed $out/$name"
