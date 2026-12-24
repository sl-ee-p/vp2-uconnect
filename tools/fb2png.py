#!/usr/bin/env python3
"""Convert Fb.exe dumps to PNG (stdlib only).

  fb2png.py DIR          FB_<n>.RAW + FB_INFO.TXT (RGB565), and BLK_<virt>_<size>.RAW pool blocks: a block that holds
                         240 rows (and up to 128 header bytes) is RGB565 if the row is >= 800 bytes, else 8-bit gray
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


def gray_rows(raw, w, h, stride):
    return [bytes(b for v in raw[y * stride: y * stride + w] for b in (v, v, v)) for y in range(h)]


def blocks(d, w=400, h=240):
    for f in sorted(d.glob("BLK_*.RAW")):
        raw = f.read_bytes()
        stride = len(raw) // h
        if stride >= 2 * w:
            rows = rgb565_rows(raw, w, h, stride)
        elif stride >= w:
            rows = gray_rows(raw, w, h, stride)
        else:
            print(f"{f.name}: {len(raw)} bytes, not a {w}x{h} surface")
            continue
        out = f.with_suffix(".png")
        out.write_bytes(png(w, h, rows))
        print(out, f"stride {stride}")


def main():
    d = Path(sys.argv[1])
    blocks(d)
    if not (d / "FB_INFO.TXT").exists():
        return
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
