"""Convert the Electron-rendered icon sheet into transparent white masks.

Run scripts/make-native-icons.cjs first, then:
    python scripts/split-native-icons.py
"""
from __future__ import annotations

import json
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
SHEET_DIR = ROOT / "artifacts" / "icon-sheet"
OUT = ROOT / "native" / "assets" / "icons"


def main() -> None:
    manifest = json.loads((SHEET_DIR / "icons-manifest.json").read_text("utf-8"))
    names = manifest["names"]
    cols = int(manifest["cols"])
    rows = int(manifest["rows"])
    sheet = Image.open(SHEET_DIR / "icons-sheet.png").convert("RGB")
    cell_w = sheet.width / cols
    cell_h = sheet.height / rows
    expected_w = cell_w * cols
    expected_h = cell_h * rows
    if abs(cell_w - round(cell_w)) > 0.05 or abs(cell_h - round(cell_h)) > 0.05:
        raise SystemExit(f"unexpected sheet cell size: {cell_w} x {cell_h} from {sheet.size}")
    cell = int(round(cell_w))
    if sheet.size != (cols * cell, rows * int(round(cell_h))):
        print(f"note: sheet {sheet.size} padded to {expected_w:.0f}x{expected_h:.0f}")
    OUT.mkdir(parents=True, exist_ok=True)
    for old in OUT.glob("*.png"):
        old.unlink()
    for i, name in enumerate(names):
        c, r = i % cols, i // cols
        box = (round(c * cell_w), round(r * cell_h), round((c + 1) * cell_w), round((r + 1) * cell_h))
        crop = sheet.crop(box)
        rgb = crop.convert("RGB")
        # The sheet is white-on-black.  The brightest channel is a clean
        # coverage mask; turn it into alpha while keeping RGB white so native
        # GDI+ can tint it to the theme's icon colour.
        coverage = rgb.getchannel("R")
        out = Image.new("RGBA", rgb.size, (255, 255, 255, 0))
        out.putalpha(coverage)
        out.save(OUT / (name + ".png"), optimize=True)
    print(f"wrote {len(names)} icon masks to {OUT} (cell {cell}x{cell})")


if __name__ == "__main__":
    main()
