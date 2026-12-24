#!/usr/bin/env python3
"""Convert the 24-bit bottom-up BMPs written by src/ScreenShot (Shot.exe) to PNG (stdlib only).

  bmp2png.py FILE.BMP [...]      writes FILE.png next to each input
"""
import struct
import sys
import zlib


def read_bmp(data):
    if data[:2] != b"BM":
        raise ValueError("not a BMP")
    off, = struct.unpack_from("<I", data, 10)
    hdr, w, h, planes, bpp, comp = struct.unpack_from("<IiiHHI", data, 14)
    if bpp != 24 or comp != 0:
        raise ValueError(f"only 24-bit uncompressed BMP (got {bpp} bpp, compression {comp})")
    stride = (w * 3 + 3) & ~3
    rows = []
    for y in range(abs(h)):
        src = (abs(h) - 1 - y) if h > 0 else y
        r = data[off + src * stride: off + src * stride + w * 3]
        rows.append(bgr_to_rgb(r))
    return w, abs(h), rows


def bgr_to_rgb(r):
    out = bytearray(r)
    out[0::3], out[2::3] = r[2::3], r[0::3]
    return bytes(out)


def png(w, h, rows):
    def chunk(t, d):
        return struct.pack(">I", len(d)) + t + d + struct.pack(">I", zlib.crc32(t + d) & 0xffffffff)
    raw = b"".join(b"\x00" + r for r in rows)
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))


def main():
    for f in sys.argv[1:]:
        w, h, rows = read_bmp(open(f, "rb").read())
        out = f.rsplit(".", 1)[0] + ".png"
        open(out, "wb").write(png(w, h, rows))
        print(f"{out} {w}x{h}")


if __name__ == "__main__":
    main()
