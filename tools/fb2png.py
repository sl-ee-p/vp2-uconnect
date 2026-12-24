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


def montage(d, w=400, h=240, gap=6):
    """All RGB565 surfaces side by side (2 per row, magenta gaps) as DIR/FB_MONTAGE.png."""
    fs = [f for f in sorted(d.glob("BLK_*.RAW")) if len(f.read_bytes()) // h >= 2 * w]
    if not fs:
        return
    imgs = [rgb565_rows(f.read_bytes(), w, h, len(f.read_bytes()) // h) for f in fs]
    sep = bytes([255, 0, 255])
    out = []
    for r in range((len(imgs) + 1) // 2):
        for y in range(h):
            left = imgs[2 * r][y]
            right = imgs[2 * r + 1][y] if 2 * r + 1 < len(imgs) else bytes(w * 3)
            out.append(left + sep * gap + right)
        out += [sep * (2 * w + gap)] * gap
    (d / "FB_MONTAGE.png").write_bytes(png(2 * w + gap, len(out), out))
    print(d / "FB_MONTAGE.png")


def shots(d, w=400, h=240, gap=6):
    """Drive.exe SHOT_<n>_<i>.RAW: one row per shot, surfaces side by side, as DIR/SHOT_<n>.png."""
    import collections
    groups = collections.defaultdict(list)
    for f in sorted(d.glob("SHOT_*_*.RAW")):
        groups[f.stem.split("_")[1]].append(f)
    sep = bytes([255, 0, 255])
    for n, fs in sorted(groups.items()):
        imgs = [rgb565_rows(f.read_bytes(), w, h, 800) for f in fs]
        rows = [(sep * gap).join(img[y] for img in imgs) for y in range(h)]
        out = d / f"SHOT_{n}.png"
        out.write_bytes(png(len(imgs) * w + (len(imgs) - 1) * gap, h, rows))
        print(out)


def main():
    d = Path(sys.argv[1])
    blocks(d)
    montage(d)
    shots(d)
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
