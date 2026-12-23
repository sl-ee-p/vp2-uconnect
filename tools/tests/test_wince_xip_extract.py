import os
import struct
import sys
import tempfile
import unittest

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
import vp2_platform_audit as vpa
import wince_xip_extract as wx

FW = os.path.expanduser("~/research/vp2/dl/frg12")
MAIN = os.path.join(FW, "4010102/MMP_MID/VP2/PROG/4010102/data/image_0019.bin")
SWL = os.path.join(FW, "4010101/MMP_MID/VP2/PROG/4010101/data/image_000b.bin")


class _BitWriter:
    """Mirror of the LZX reader: bits MSB first into 16-bit little-endian words."""

    def __init__(self):
        self.bits = []

    def put(self, value, n):
        self.bits += [(value >> (n - 1 - i)) & 1 for i in range(n)]

    def words(self, extra_if_aligned=True):
        pad = (-len(self.bits)) % 16
        if pad == 0 and extra_if_aligned:
            pad = 16
        bits = self.bits + [0] * pad
        out = bytearray()
        for i in range(0, len(bits), 16):
            w = int("".join(map(str, bits[i:i + 16])), 2)
            out += struct.pack("<H", w)
        return bytes(out)


def uncompressed_stream(payload, filesize=0):
    w = _BitWriter()
    if filesize:
        w.put(1, 1)
        w.put(filesize >> 16, 16)
        w.put(filesize & 0xFFFF, 16)
    else:
        w.put(0, 1)
    w.put(3, 3)
    w.put(len(payload) >> 8, 16)
    w.put(len(payload) & 0xFF, 8)
    body = w.words() + struct.pack("<III", 1, 1, 1) + payload
    return body + (b"\x00" if len(payload) & 1 else b"")


class TestLzx(unittest.TestCase):
    def test_uncompressed_block_verbatim(self):
        payload = bytes(range(1, 40))
        self.assertEqual(wx.lzx_decompress(uncompressed_stream(payload), len(payload)), payload)

    def test_uncompressed_block_aligned_header_skips_padding_word(self):
        # 1 + 3 + 24 = 28 header bits: not aligned. With the E8 header, 60 bits. Both must land on the data.
        payload = b"ABCDEFGHIJKLMNOPQRSTUVWXYZ"
        self.assertEqual(wx.lzx_decompress(uncompressed_stream(payload, filesize=0x1000), len(payload)), payload)

    def test_e8_translation_is_undone(self):
        # The encoder stores absolute targets (rel + position). Decoding must give back the relative values.
        stored = bytearray(b"\xE8" + struct.pack("<i", 0x100) + b"\xE8" + struct.pack("<i", 0x10) + b"\x00" * 12)
        got = wx.lzx_decompress(uncompressed_stream(bytes(stored), filesize=0x1000), len(stored))
        self.assertEqual(struct.unpack_from("<i", got, 1)[0], 0x100)  # at position 0: 0x100 - 0
        self.assertEqual(struct.unpack_from("<i", got, 6)[0], 0x10 - 5)
        # Without the E8 header nothing is changed.
        plain = wx.lzx_decompress(uncompressed_stream(bytes(stored)), len(stored))
        self.assertEqual(plain, bytes(stored))

    def test_hive_handle_with_e8_byte_survives(self):
        # A hive handle 0x200000E8 is stored as E8 00 00 20; the encoder turns it into an absolute target.
        pos, filesize = 4, 0x1000000  # translation only applies to targets below filesize
        rel = 0x200000E8 >> 8  # bytes after E8: 00 00 20 xx -> any int32 the encoder may have rewritten
        original = bytearray(b"\x00" * 4 + b"\xE8" + struct.pack("<i", rel) + b"\x00" * 12)
        stored = bytearray(original)
        struct.pack_into("<i", stored, pos + 1, rel + pos)  # encoder: absolute = relative + position
        got = wx.lzx_decompress(uncompressed_stream(bytes(stored), filesize=filesize), len(stored))
        self.assertEqual(got, bytes(original))

    def test_bad_block_type(self):
        w = _BitWriter()
        w.put(0, 1)
        w.put(0, 3)
        w.put(0, 24)
        with self.assertRaises(ValueError):
            wx.lzx_decompress(w.words(), 10)


class TestXipFile(unittest.TestCase):
    def _blob(self, chunks):
        total = sum(len(c) for c in chunks)
        pages = []
        for c in chunks:
            s = uncompressed_stream(c)
            pages.append(struct.pack("<II", 16, len(c)) + struct.pack("<II", len(s), len(c)) + s)
        head = total.to_bytes(3, "little")
        table_len = 3 + 3 * len(pages)
        ends, pos = b"", table_len
        for p in pages:
            pos += len(p)
            ends += pos.to_bytes(3, "little")
        return head + ends + b"".join(pages), total

    def test_two_pages(self):
        a, b = bytes([7]) * 4096, b"tail of file"
        blob, total = self._blob([a, b])
        self.assertEqual(wx.decompress_file(blob, total), a + b)

    def test_size_mismatch(self):
        blob, total = self._blob([b"x" * 20])
        with self.assertRaises(ValueError):
            wx.decompress_file(blob, total + 1)

    def test_refuses_output_inside_project(self):
        with tempfile.NamedTemporaryFile(suffix=".bin") as f:
            f.write(b"\x00" * 64)
            f.flush()
            rc = wx.main(["extract", f.name, os.path.join(wx.ROOT, "build", "xip_out")])
        self.assertEqual(rc, 2)
        self.assertFalse(os.path.exists(os.path.join(wx.ROOT, "build", "xip_out")))


@unittest.skipUnless(os.path.exists(MAIN) and os.path.exists(SWL), "12.00.24.01 package not on this machine")
class TestRealImages(unittest.TestCase):
    """Optional: the owner's private copy of the package (never in the repo)."""

    def check(self, path, nfiles, hives):
        data = open(path, "rb").read()
        files = wx.xip_files(data)
        self.assertEqual(len(files), nfiles)
        for f in files:
            body = wx.extract(data, f)
            self.assertEqual(len(body), f["size"], f["name"])
            if f["name"] in hives:
                res = vpa.parse_wince_hive(body)
                self.assertEqual(len(res["keys"]), res["key_count"], f["name"])
                self.assertEqual(res["key_count"], hives[f["name"]], f["name"])

    def test_main_os(self):
        self.check(MAIN, 16, {"boot.hv": 179, "default.hv": 2174, "user.hv": 47})

    def test_swl_os(self):
        self.check(SWL, 23, {"boot.hv": 161, "default.hv": 369, "user.hv": 8})


if __name__ == "__main__":
    unittest.main()
