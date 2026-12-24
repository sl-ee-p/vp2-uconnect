#!/usr/bin/env python3
"""Flatten an 8-bit RGBA PNG onto a solid background → 8-bit RGB PNG (standard library only).

The unit's CAFE layer draws a plugin's PNG without its alpha (VERIFIED 2026-12-24: transparent areas came out white), so
icons are composited at build time onto the colour they are drawn on.

  png_flatten.py IN.png OUT.png RRGGBB
"""
import struct
import sys
import zlib


def _paeth(a, b, c):
    p = a + b - c
    pa, pb, pc = abs(p - a), abs(p - b), abs(p - c)
    return a if pa <= pb and pa <= pc else b if pb <= pc else c


def decode_rgba(data):
    if data[:8] != b"\x89PNG\r\n\x1a\n":
        raise ValueError("not a PNG")
    pos, idat, hdr = 8, b"", None
    while pos < len(data):
        n, kind = struct.unpack(">I4s", data[pos:pos + 8])
        body = data[pos + 8:pos + 8 + n]
        if kind == b"IHDR":
            hdr = struct.unpack(">IIBBBBB", body)
        elif kind == b"IDAT":
            idat += body
        pos += 12 + n
    w, h, depth, ctype, _, _, interlace = hdr
    if depth != 8 or ctype != 6 or interlace:
        raise ValueError(f"only 8-bit RGBA non-interlaced PNGs (got depth {depth}, type {ctype}, interlace {interlace})")
    raw, stride, bpp = zlib.decompress(idat), w * 4, 4
    out, prev = bytearray(), bytearray(stride)
    for y in range(h):
        f, line = raw[y * (stride + 1)], bytearray(raw[y * (stride + 1) + 1:(y + 1) * (stride + 1)])
        for i in range(stride):
            a = line[i - bpp] if i >= bpp else 0
            b = prev[i]
            c = prev[i - bpp] if i >= bpp else 0
            line[i] = (line[i] + (0, a, b, (a + b) // 2, _paeth(a, b, c))[f]) & 0xFF
        out += line
        prev = line
    return w, h, bytes(out)


def encode_rgb(w, h, rgb):
    def chunk(kind, body):
        return struct.pack(">I", len(body)) + kind + body + struct.pack(">I", zlib.crc32(kind + body) & 0xFFFFFFFF)
    raw = b"".join(b"\x00" + rgb[y * w * 3:(y + 1) * w * 3] for y in range(h))
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))


def flatten(data, bg):
    """bg: (r, g, b). Returns RGB PNG bytes; deterministic."""
    w, h, px = decode_rgba(data)
    out = bytearray(w * h * 3)
    for i in range(w * h):
        r, g, b, a = px[i * 4:i * 4 + 4]
        for k, (c, back) in enumerate(((r, bg[0]), (g, bg[1]), (b, bg[2]))):
            out[i * 3 + k] = (c * a + back * (255 - a) + 127) // 255
    return encode_rgb(w, h, bytes(out))


def parse_rgb(s):
    if len(s) != 6:
        raise ValueError("colour must be RRGGBB")
    return tuple(int(s[i:i + 2], 16) for i in (0, 2, 4))


if __name__ == "__main__":
    src, dst, col = sys.argv[1:4]
    with open(src, "rb") as f:
        d = flatten(f.read(), parse_rgb(col))
    with open(dst, "wb") as f:
        f.write(d)
