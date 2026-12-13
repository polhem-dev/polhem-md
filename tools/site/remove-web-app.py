"""Takes the links to the web app out of the built site, for a deployment without /app/.

Run from the folder that holds _site, the built site. What links to the web app sits between <!-- web-app --> and
<!-- /web-app --> in the pages; this removes it with the markers, and leaves the markers out of the pages otherwise
untouched, so a page never links to an /app/ the deployment does not have.
"""
import pathlib
import re

# The path is fixed rather than taken from the command line, so the script reads and writes only this folder.
SITE = pathlib.Path("_site")

INLINE = re.compile(r"<!-- web-app -->.*?<!-- /web-app -->", re.DOTALL)

for page in SITE.rglob("*.html"):
    text = page.read_text(encoding="utf-8")
    if "<!-- web-app -->" not in text:
        continue
    # A marker that starts a line takes the line with it; one inside a line takes only what it wraps.
    text = re.sub(r"\n[ \t]*<!-- web-app -->.*?<!-- /web-app -->(?=\n)", "", text, flags=re.DOTALL)
    text = INLINE.sub("", text)
    page.write_text(text, encoding="utf-8")
    print(f"Removed the web app links from {page}")
