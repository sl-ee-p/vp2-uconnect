#!/usr/bin/env python3
"""Convert Fb.exe frame-buffer dumps (FB_<n>.RAW + FB_INFO.TXT) to PNG. RGB565 little-endian, top-down rows (stdlib only).

  fb2png.py DIR          writes DIR/FB_<n>.png
"""
import re
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from bmp2png import png  # noqa: E402


def rgb565_rows(raw, w, h, stride):
    rows = []
    for y in range(h):
        r = raw[y * stride: y * stride + w * 2]
        out = bytearray(w * 3)
        for x in range(w):
            v = r[2 * x] | (r[2 * x + 1] << 8)
            out[3 * x] = ((v >> 11) & 31) * 255 // 31
            out[3 * x + 1] = ((v >> 5) & 63) * 255 // 63
            out[3 * x + 2] = (v & 31) * 255 // 31
        rows.append(bytes(out))
    return rows


def main():
    d = Path(sys.argv[1])
    info = dict(re.findall(r"(\w+)=(\w+)", (d / "FB_INFO.TXT").read_text()))
    w, h, stride = int(info["width"]), int(info["height"]), int(info["stride"])
    if stride < w * 2:
        sys.exit(f"stride {stride} < width*2: not RGB565")
    for f in sorted(d.glob("FB_*.RAW")):
        out = f.with_suffix(".png")
        out.write_bytes(png(w, h, rgb565_rows(f.read_bytes(), w, h, stride)))
        print(out)


if __name__ == "__main__":
    main()
