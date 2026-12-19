"""Apply NAROAR visual identity to the pinned upstream checkout after patch.py."""
from pathlib import Path
import sys
root = Path(sys.argv[1]).resolve()

def replace_once(path, pairs):
    p = root / path
    s = p.read_text(encoding="utf-8")
    for old, new in pairs:
        if s.count(old) != 1:
            raise RuntimeError("Unexpected source: " + str(path))
        s = s.replace(old, new, 1)
    p.write_text(s, encoding="utf-8", newline="\n")

replace_once("crates/rf-app/src/theme.rs", [
    ("let accent = system_accent().map(|a| a.dark1()).unwrap_or(0x005FB8);", "let accent = 0xBFC4CC;"),
    ("let accent = system_accent().map(|a| a.light2()).unwrap_or(0x60CDFF);", "let accent = 0x50555C;"),
])
(root / "crates/rf-app/assets/rustyfiles-wordmark.svg").write_text("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"360\" height=\"96\" viewBox=\"0 0 360 96\">\n<g fill=\"none\" stroke=\"#f2f0ec\" stroke-width=\"5\" stroke-linejoin=\"round\" stroke-linecap=\"round\">\n<path d=\"M44 8 78 27 78 66 44 86 10 66 10 27Z\"/>\n<path d=\"M27 62V34L60 62V34\"/>\n<g transform=\"translate(99 27)\" stroke-width=\"5\">\n<path d=\"M0 40V0L30 40V0 M42 40 57 0 72 40 M48 26H66 M86 40V0H103Q117 0 117 12Q117 24 103 24H86 M102 24 119 40 M146 0Q130 0 130 20T146 40Q162 40 162 20T146 0Z M174 40 189 0 204 40 M180 26H198 M218 40V0H235Q249 0 249 12Q249 24 235 24H218 M234 24 251 40\"/>\n</g></g></svg>\n", encoding="utf-8")
