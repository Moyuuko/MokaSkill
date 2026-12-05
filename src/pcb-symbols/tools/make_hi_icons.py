#!/usr/bin/env python3
"""Generate higher-resolution (2x) Allegro button bitmaps.

Allegro 17.4 draws SKILL-form button bitmaps at native device pixels and only
became DPI-aware with the 17.4 high-resolution-display rework, so the 72x36
bitmaps tuned for Allegro 16.6 at 96 DPI read as too small on 17.4 HiDPI
displays. This produces a parallel `*_h.bmp` set (144x72) that the SKILL panel
loads only on Allegro 17.4+. The existing 1x set is left untouched, so pre-17.4
behavior is byte-for-byte unchanged.

It reuses the committed 1x bitmaps as the source (the TrueType source font is
not shipped in this repo), upscaling the indexed palette-index channel so the
grayscale ramp palette (index 0 = white background, index 255 = ink) is kept
exactly as the 1x files use it.
"""
from __future__ import annotations

import argparse
from pathlib import Path

import numpy as np
from PIL import Image


def upscale_indexed(src: Path, dst: Path, factor: int) -> tuple[int, int]:
    with Image.open(src) as im:
        im = im.convert("P")
        palette = im.getpalette()
        width, height = im.size
        index = np.array(im, dtype=np.uint8)
    big_w, big_h = width * factor, height * factor
    upscaled = Image.fromarray(index, mode="L").resize((big_w, big_h), Image.LANCZOS)
    out = Image.fromarray(np.array(upscaled, dtype=np.uint8), mode="P")
    if palette:
        out.putpalette(palette)
    out.save(dst, format="BMP")
    return big_w, big_h


def main() -> int:
    script_dir = Path(__file__).resolve().parent
    icons_dir = script_dir.parent / "icons"
    parser = argparse.ArgumentParser()
    parser.add_argument("--icons", type=Path, default=icons_dir)
    parser.add_argument("--scale", type=int, default=2)
    args = parser.parse_args()
    if args.scale < 2:
        parser.error("--scale must be at least 2")
    made = 0
    size = (0, 0)
    for src in sorted(args.icons.glob("mts_symbol_*.bmp")):
        if src.stem.endswith("_h"):
            continue
        dst = src.with_name(src.stem + "_h.bmp")
        size = upscale_indexed(src, dst, args.scale)
        made += 1
    print(f"Wrote {made} high-resolution icons into {args.icons} at {size[0]}x{size[1]}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
