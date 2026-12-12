#!/usr/bin/env bash
# Builds Polhem MD for iPhone and iPad and packs the .ipa that App Store Connect takes.
#
# The signing comes from the environment, never from the repository:
#   IOS_APP_IDENTITY          The certificate that signs the app: "Apple Distribution: …" for the App Store, or
#                             "Apple Development: …" for a build to install on a device of the team.
#   IOS_PROVISIONING_PROFILE  The provisioning profile (.mobileprovision) for dev.polhem.md: of type App Store for the
#                             store, or a development profile that covers the app's identifier. It is installed where
#                             Xcode keeps profiles, because the .NET iOS build finds a profile only there; the app
#                             carries it and takes its entitlements from it.
#   IOS_BUILD_NUMBER          Optional CFBundleVersion. App Store Connect takes each build number of a version once,
#                             so a second upload of the same version needs a higher one. Defaults to the version.
#
# Usage: tools/package/package-ios.sh <version> <output folder>
# For example: tools/package/package-ios.sh 0.6.0 artifacts
set -euo pipefail

version=$1
out=$2
root=$(cd "$(dirname "$0")/../.." && pwd)
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
mkdir -p "$out"
out=$(cd "$out" && pwd)

: "${IOS_APP_IDENTITY:?Set IOS_APP_IDENTITY to the certificate that signs the app.}"
: "${IOS_PROVISIONING_PROFILE:?Set IOS_PROVISIONING_PROFILE to the provisioning profile for dev.polhem.md.}"

# The store accepts the app only when its signature names the application and team the profile was made for. A
# development profile may cover every identifier of the team.
security cms -D -i "$IOS_PROVISIONING_PROFILE" > "$work/profile.plist"
application=$(plutil -extract Entitlements.application-identifier raw "$work/profile.plist")
team=$(plutil -extract Entitlements.com\\.apple\\.developer\\.team-identifier raw "$work/profile.plist")
if [[ "$application" != "$team.dev.polhem.md" && "$application" != "$team.*" ]]; then
  echo "The provisioning profile is for $application, not $team.dev.polhem.md." >&2
  exit 1
fi
uuid=$(plutil -extract UUID raw "$work/profile.plist")
profiles="$HOME/Library/Developer/Xcode/UserData/Provisioning Profiles"
mkdir -p "$profiles"
if ! cmp -s "$IOS_PROVISIONING_PROFILE" "$profiles/$uuid.mobileprovision"; then
  cp "$IOS_PROVISIONING_PROFILE" "$profiles/$uuid.mobileprovision"
fi

# Published to its default folder: with --output the iOS SDK runs dsymutil on frameworks it has not copied there.
dotnet publish "$root/src/PolhemMd.iOS/PolhemMd.iOS.csproj" \
  --configuration Release \
  --runtime ios-arm64 \
  -p:Version="$version" \
  -p:ApplicationVersion="${IOS_BUILD_NUMBER:-$version}" \
  -p:CodesignKey="$IOS_APP_IDENTITY" \
  -p:CodesignProvision="$uuid"

name="PolhemMD-$version-ios.ipa"
cp "$root/src/PolhemMd.iOS/bin/Release/net10.0-ios/ios-arm64/publish/PolhemMd.iOS.ipa" "$out/$name"
echo "Packed $out/$name"
