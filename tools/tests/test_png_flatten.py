import os
import struct
import sys
import unittest
import zlib

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
import png_flatten as pf  # noqa: E402

ICONS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "navlink", "mockup", "out", "icons")


def rgba_png(w, h, px, filt=0):
    def chunk(k, b):
        return struct.pack(">I", len(b)) + k + b + struct.pack(">I", zlib.crc32(k + b) & 0xFFFFFFFF)
    rows = []
    for y in range(h):
        line = px[y * w * 4:(y + 1) * w * 4]
        if filt == 1:  # Sub
            line = bytes((line[i] - (line[i - 4] if i >= 4 else 0)) & 0xFF for i in range(len(line)))
        rows.append(bytes([filt]) + line)
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress(b"".join(rows))) + chunk(b"IEND", b""))


def rgb_pixels(png):
    pos, idat = 8, b""
    while pos < len(png):
        n, k = struct.unpack(">I4s", png[pos:pos + 8])
        if k == b"IHDR":
            w, h, d, ct = struct.unpack(">IIBB", png[pos + 8:pos + 18])
            assert (d, ct) == (8, 2)
        if k == b"IDAT":
            idat += png[pos + 8:pos + 8 + n]
        pos += 12 + n
    raw = zlib.decompress(idat)
    return w, h, b"".join(raw[y * (w * 3 + 1) + 1:(y + 1) * (w * 3 + 1)] for y in range(h))


class PngFlattenTest(unittest.TestCase):
    def test_alpha_blend_on_black_and_colour(self):
        px = bytes([255, 255, 255, 255, 255, 255, 255, 0, 255, 255, 255, 128, 10, 20, 30, 255])
        for filt in (0, 1):
            w, h, out = rgb_pixels(pf.flatten(rgba_png(2, 2, px, filt), (0, 0, 0)))
            self.assertEqual((w, h), (2, 2))
            self.assertEqual(out, bytes([255, 255, 255, 0, 0, 0, 128, 128, 128, 10, 20, 30]))
        _, _, out = rgb_pixels(pf.flatten(rgba_png(2, 2, px), (26, 26, 26)))
        self.assertEqual(out[3:6], bytes([26, 26, 26]))

    def test_real_icons_decode(self):
        for name in ("left_n.png", "st_arrived_n.png", "link_ok.png", "limit.png"):
            with open(os.path.join(ICONS, name), "rb") as f:
                data = f.read()
            w, h, _ = pf.decode_rgba(data)
            w2, h2, out = rgb_pixels(pf.flatten(data, (0, 0, 0)))
            self.assertEqual((w, h), (w2, h2))
            self.assertEqual(len(out), w * h * 3)

    def test_rejects_rgb(self):
        with self.assertRaises(ValueError):
            pf.decode_rgba(pf.encode_rgb(1, 1, b"\0\0\0"))


if __name__ == "__main__":
    unittest.main()
