"""Points the site's download buttons at the files of a release, and writes in its version.

Run from the folder that holds latest.json, the release as the GitHub API returns it, and _site, the built site.

A button carries data-asset="<runtime identifier>", and its file is the release asset whose name ends in
"-<runtime identifier>.zip" or "-<runtime identifier>.tar.gz". An element with data-version gets the version.
"""
import json
import pathlib
import re
import sys

# The paths are fixed rather than taken from the command line, so the script reads and writes only these.
RELEASE = pathlib.Path("latest.json")
SITE = pathlib.Path("_site")

release = json.loads(RELEASE.read_text(encoding="utf-8"))
version = release["tag_name"].removeprefix("v")
assets = {}
for asset in release["assets"]:
    match = re.search(r"-([a-z]+-[a-z0-9]+)\.(zip|tar\.gz)$", asset["name"])
    if match:
        assets[match.group(1)] = asset["browser_download_url"]


def link(match: re.Match) -> str:
    rid = match.group(1)
    if rid not in assets:
        sys.exit(f"The release {version} has no download for {rid}.")
    return f'data-asset="{rid}" href="{assets[rid]}"'


for page in SITE.rglob("*.html"):
    text = page.read_text(encoding="utf-8")
    text = re.sub(r'data-asset="([^"]+)" href="[^"]*"', link, text)
    text = re.sub(r"(<span data-version>)[^<]*(</span>)", rf"\g<1>{version}\g<2>", text)
    page.write_text(text, encoding="utf-8")
print(f"Linked the downloads of {version}: {', '.join(sorted(assets))}")
