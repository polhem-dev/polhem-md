#!/usr/bin/env bash
# Downloads the fonts the browser head serves, with retries, before a CI build publishes it.
#
# Usage: tools/fonts/download-fonts.sh <path to PolhemMd.Browser.csproj> [msbuild argument...]
#
# The project downloads them itself, but MSBuild's DownloadFile gives up at the first HTTP error such as 429 or 503,
# whatever its Retries. This runs the project's own targets again instead, so the addresses and the SHA-256 checks stay
# in the project file. A file that has arrived is not downloaded again.
set -euo pipefail

project=$1
shift
delays=(5 15 30 60)

for attempt in $(seq 0 ${#delays[@]}); do
  if dotnet msbuild "$project" -nologo -verbosity:minimal -property:Configuration=Release \
      -target:"DownloadCjkFonts;DownloadCjkFontLicense;DownloadEmojiFont" "$@"; then
    exit 0
  fi
  if [ "$attempt" -lt "${#delays[@]}" ]; then
    echo "Downloading the fonts failed; trying again in ${delays[$attempt]} seconds."
    sleep "${delays[$attempt]}"
  fi
done

echo "::error::The fonts could not be downloaded."
exit 1
