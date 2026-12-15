#!/usr/bin/env bash
# Builds Polhem MD for the Mac App Store: the app of macos-app.sh, in the App Sandbox, signed for the store and packed
# into a .pkg to upload to App Store Connect.
#
# The signing comes from the environment, never from the repository:
#   MAS_APP_IDENTITY          The certificate that signs the app: "Apple Distribution: …" (or "3rd Party Mac
#                             Developer Application: …"). An "Apple Development: …" certificate signs a build to try
#                             on this Mac. Without it the app gets an ad-hoc signature, which runs only here.
#   MAS_PROVISIONING_PROFILE  The Mac App Store provisioning profile (.provisionprofile) for dev.polhem.md. The app
#                             carries it, and takes the application and team identifiers from it.
#   MAS_INSTALLER_IDENTITY    The certificate that signs the .pkg: "3rd Party Mac Developer Installer: …". Without it no
#                             .pkg is made, and the signed app is left in the output folder to try.
#   MAS_BUILD_NUMBER          Optional CFBundleVersion. App Store Connect takes each build number of a version once,
#                             so a second upload of the same version needs a higher one. Defaults to the version.
#
# POLHEM_MD_GOOGLE_CLIENT_SECRET, the Google Drive client's secret, must be in the environment too when the script packs
# a .pkg (see PolhemMd.Core.csproj). Without it Google Drive is unavailable in the build, and the network.server
# entitlement, which only Google Drive sign-in uses, has nothing behind it: App Review rejected 0.5.1 for that
# (Guideline 2.4.5). A build to try on this Mac may go without it.
#
# The app is built for Apple silicon only. A universal app would need every native library and the single-file
# executable merged from two builds, and the on-device Apple model runs only on Apple silicon anyway.
#
# Usage: tools/package/package-appstore.sh <version> <output folder>
# For example: tools/package/package-appstore.sh 0.5.0 artifacts
set -euo pipefail

version=$1
out=$2
root=$(cd "$(dirname "$0")/../.." && pwd)
if [[ -n "${MAS_INSTALLER_IDENTITY:-}" && -z "${POLHEM_MD_GOOGLE_CLIENT_SECRET:-}" ]]; then
  echo "POLHEM_MD_GOOGLE_CLIENT_SECRET is not set: the store build would have no Google Drive, and App Review rejects" >&2
  echo "its network.server entitlement. Set it to the Google Drive client's secret and run the script again." >&2
  exit 1
fi
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
mkdir -p "$out"
out=$(cd "$out" && pwd)

app="$work/Polhem MD.app"
# The store updates the app itself, so this build leaves out the app's own update check (AppDistribution).
"$root/tools/package/macos-app.sh" osx-arm64 "$version" "$app" -p:PolhemMdDistribution=MacAppStore
if [[ -n "${MAS_BUILD_NUMBER:-}" ]]; then
  plutil -replace CFBundleVersion -string "$MAS_BUILD_NUMBER" "$app/Contents/Info.plist"
fi

entitlements="$work/entitlements.plist"
cp "$root/tools/package/entitlements-appstore.plist" "$entitlements"
if [[ -n "${MAS_PROVISIONING_PROFILE:-}" ]]; then
  # The store accepts the app only when its signature names the application and team the profile was made for.
  security cms -D -i "$MAS_PROVISIONING_PROFILE" > "$work/profile.plist"
  application=$(plutil -extract Entitlements.com\\.apple\\.application-identifier raw "$work/profile.plist")
  team=$(plutil -extract Entitlements.com\\.apple\\.developer\\.team-identifier raw "$work/profile.plist")
  if [[ "$application" != "$team.dev.polhem.md" ]]; then
    echo "The provisioning profile is for $application, not $team.dev.polhem.md." >&2
    exit 1
  fi
  plutil -insert com\\.apple\\.application-identifier -string "$application" "$entitlements"
  plutil -insert com\\.apple\\.developer\\.team-identifier -string "$team" "$entitlements"
  cp "$MAS_PROVISIONING_PROFILE" "$app/Contents/embedded.provisionprofile"
fi

# The libraries are signed before the app, whose signature covers them. Only the app carries the entitlements; the
# libraries run in its process, under its sandbox.
# App Store Connect rejects a package with any file marked com.apple.quarantine, which a profile downloaded with a
# browser carries.
xattr -cr "$app"

identity=${MAS_APP_IDENTITY:--}
timestamp=()
if [[ "$identity" != "-" ]]; then
  timestamp=(--timestamp)
fi
for library in "$app/Contents/MacOS/"*.dylib; do
  codesign --force ${timestamp[@]+"${timestamp[@]}"} --options runtime --sign "$identity" "$library"
done
codesign --force ${timestamp[@]+"${timestamp[@]}"} --options runtime --entitlements "$entitlements" --sign "$identity" "$app"
codesign --verify --deep --strict --verbose=2 "$app"

name="PolhemMD-$version-appstore"
if [[ -n "${MAS_INSTALLER_IDENTITY:-}" ]]; then
  productbuild --component "$app" /Applications --sign "$MAS_INSTALLER_IDENTITY" "$out/$name.pkg"
  echo "Packed $out/$name.pkg"
else
  rm -rf "$out/Polhem MD.app"
  ditto "$app" "$out/Polhem MD.app"
  echo "No MAS_INSTALLER_IDENTITY, so no .pkg: the signed app is $out/Polhem MD.app"
fi
