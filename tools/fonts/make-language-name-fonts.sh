#!/bin/bash
# Cuts the fonts that draw each interface language's own name in the web app's language list, so the names show
# before that language's font is downloaded (polhem-dev/polhem-md#328). Each is a subset of the Noto Sans CJK font of
# its language with only the characters of its name, in Assets/LanguageNames/ of the browser project.
#
# Run it after a language is added or renamed in Loc.Languages; LanguageNameFontsTests fails until then.
# Needs pyftsubset (pip install fonttools) and the fonts the browser project's build downloads into wwwroot/fonts/.
set -euo pipefail

root="$(cd "$(dirname "$0")/../.." && pwd)"
fonts="$root/src/PolhemMd.Browser/wwwroot/fonts"
out="$root/src/PolhemMd.Browser/Assets/LanguageNames"

subset() {
    local code="$1" text="$2"
    pyftsubset "$fonts/NotoSans$code-Regular.otf" --text="$text" --layout-features='*' --no-hinting \
        --desubroutinize --output-file="$out/NotoSans$code-LanguageName.otf"
}

subset TC "繁體中文"
subset SC "简体中文"
subset JP "日本語"
cp "$fonts/LICENSE.txt" "$out/LICENSE.txt"
