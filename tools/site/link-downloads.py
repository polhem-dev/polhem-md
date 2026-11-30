"""Points the site's download buttons at the files of a release, and writes in its version.

Usage: python3 link-downloads.py <release JSON from the GitHub API> <site folder>

A button carries data-asset="<runtime identifier>", and its file is the release asset whose name ends in
"-<runtime identifier>.zip" or "-<runtime identifier>.tar.gz". An element with data-version gets the version.
"""
import json
import pathlib
import re
import sys

release = json.loads(pathlib.Path(sys.argv[1]).read_text(encoding="utf-8"))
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


for page in pathlib.Path(sys.argv[2]).rglob("*.html"):
    text = page.read_text(encoding="utf-8")
    text = re.sub(r'data-asset="([^"]+)" href="[^"]*"', link, text)
    text = re.sub(r"(<span data-version>)[^<]*(</span>)", rf"\g<1>{version}\g<2>", text)
    page.write_text(text, encoding="utf-8")
print(f"Linked the downloads of {version}: {', '.join(sorted(assets))}")
