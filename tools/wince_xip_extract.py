#!/usr/bin/env python3
"""List and decompress the files stored in a WinCE 6.0 multi-XIP image (e.g. 12.00.24.01 image_0019.bin, image_000b.bin).

Stdlib only. Reads bytes; executes nothing. Output is firmware-derived: write it OUTSIDE the project (the tool refuses
a folder inside the repository) and never commit or share it (Hard Rule: no redistribution).

  wince_xip_extract.py list IMAGE
  wince_xip_extract.py extract IMAGE OUTDIR [--prefix P]

Compressed files (FILESentry attribute 0x0800) use the layout read from kernel.dll (docs/43 §1.1): a 3-byte total
size, one 3-byte end offset per 4 KB page (offsets from the start of the blob), then per page
`uint32 window_bits, uint32 total` and one or more `(uint32 comp, uint32 uncomp, LZX stream)` chunks.
Each chunk is an independent LZX stream. The Intel E8 call translation must be undone: without it every value
that contains byte 0xE8 is wrong (hive handles break, so keys go missing, and e.g. HCIWriteTimeout reads 734696
instead of 65000).
"""

import os
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import vp2_platform_audit as vpa  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ATTR_COMPRESSED = 0x0800

# ---------------------------------------------------------------- LZX (as in libmspack lzxd, window 2^15..2^21)
_EXTRA = [min(max(0, (i >> 1) - 1), 17) for i in range(51)]
_BASE = []
_acc = 0
for _e in _EXTRA:
    _BASE.append(_acc)
    _acc += 1 << _e
_SLOTS = {15: 30, 16: 32, 17: 34, 18: 36, 19: 38, 20: 42, 21: 50}


class _Bits:
    """16-bit little-endian words, bits taken MSB first; reads past the end return zeros."""

    def __init__(self, data):
        self.d, self.p, self.buf, self.n = data, 0, 0, 0

    def read(self, k):
        if k == 0:
            return 0
        while self.n < k:
            w = self.d[self.p] | (self.d[self.p + 1] << 8) if self.p + 1 < len(self.d) else 0
            self.p += 2
            self.buf = (self.buf << 16) | w
            self.n += 16
        self.n -= k
        v = (self.buf >> self.n) & ((1 << k) - 1)
        self.buf &= (1 << self.n) - 1
        return v

    def consumed_bits(self):
        return self.p * 8 - self.n


def _table(lens):
    """Canonical Huffman decode table {(length, code): symbol}."""
    t, code = {}, 0
    for length in range(1, (max(lens) if lens else 0) + 1):
        for sym, l in enumerate(lens):
            if l == length:
                t[(length, code)] = sym
                code += 1
        code <<= 1
    return t


def _sym(b, t):
    code = 0
    for length in range(1, 17):
        code = (code << 1) | b.read(1)
        s = t.get((length, code))
        if s is not None:
            return s
    raise ValueError("bad Huffman code")


def _read_lens(b, lens, first, last):
    pre = _table([b.read(4) for _ in range(20)])
    x = first
    while x < last:
        z = _sym(b, pre)
        if z == 17 or z == 18:
            run = b.read(4) + 4 if z == 17 else b.read(5) + 20
            for _ in range(run):
                lens[x] = 0
                x += 1
        elif z == 19:
            run = b.read(1) + 4
            v = (lens[x] - _sym(b, pre)) % 17
            for _ in range(run):
                lens[x] = v
                x += 1
        else:
            lens[x] = (lens[x] - z) % 17
            x += 1


def lzx_decompress(data, outlen, window_bits=16):
    """Decode one LZX stream (fresh state) to outlen bytes, then undo the E8 translation."""
    if window_bits not in _SLOTS:
        raise ValueError(f"window_bits {window_bits}")
    b = _Bits(data)
    nmain = 256 + _SLOTS[window_bits] * 8
    mainl, lenl = [0] * nmain, [0] * 249
    r = [1, 1, 1]
    out = bytearray()
    filesize = ((b.read(16) << 16) | b.read(16)) if b.read(1) else 0
    while len(out) < outlen:
        btype = b.read(3)
        blen = (b.read(16) << 8) | b.read(8)
        if btype == 3:
            # Uncompressed: skip to the next 16-bit boundary (a whole padding word if already aligned).
            p = (b.consumed_bits() // 16 + 1) * 2
            r = list(struct.unpack_from("<III", data, p))
            p += 12
            out += data[p:p + blen]
            p += blen + (blen & 1)
            b.p, b.buf, b.n = p, 0, 0
            continue
        if btype not in (1, 2):
            raise ValueError(f"bad block type {btype}")
        aligned = _table([b.read(3) for _ in range(8)]) if btype == 2 else None
        _read_lens(b, mainl, 0, 256)
        _read_lens(b, mainl, 256, nmain)
        mt = _table(mainl)
        _read_lens(b, lenl, 0, 249)
        lt = _table(lenl)
        end = min(len(out) + blen, outlen)
        while len(out) < end:
            me = _sym(b, mt)
            if me < 256:
                out.append(me)
                continue
            me -= 256
            ml = me & 7
            if ml == 7:
                ml += _sym(b, lt)
            ml += 2
            slot = me >> 3
            if slot == 0:
                off = r[0]
            elif slot == 1:
                off = r[1]
                r[1] = r[0]
                r[0] = off
            elif slot == 2:
                off = r[2]
                r[2] = r[0]
                r[0] = off
            else:
                ex = _EXTRA[slot]
                off = _BASE[slot] - 2
                if aligned is not None and ex >= 3:
                    if ex > 3:
                        off += b.read(ex - 3) << 3
                    off += _sym(b, aligned)
                else:
                    off += b.read(ex)
                r[2], r[1], r[0] = r[1], r[0], off
            if off > len(out):
                raise ValueError("match before start of stream")
            for _ in range(ml):
                out.append(out[-off])
    out = out[:outlen]
    if filesize and len(out) > 10:
        i = 0
        while i < len(out) - 10:
            if out[i] != 0xE8:
                i += 1
                continue
            a = struct.unpack_from("<i", out, i + 1)[0]
            if -i <= a < filesize:
                struct.pack_into("<i", out, i + 1, a - i if a >= 0 else a + filesize)
            i += 5
    return bytes(out)


def decompress_file(blob, real_size):
    """Decode one compressed XIP file blob (page table + per-page LZX chunks)."""
    total = int.from_bytes(blob[0:3], "little")
    if total != real_size:
        raise ValueError(f"size header {total} != {real_size}")
    npages = (total + 4095) // 4096
    ends = [int.from_bytes(blob[3 + 3 * i:6 + 3 * i], "little") for i in range(npages)]
    out, prev = bytearray(), 3 + 3 * npages
    for e in ends:
        page, prev = blob[prev:e], e
        window_bits, page_total = struct.unpack_from("<II", page, 0)
        q, got = 8, bytearray()
        while len(got) < page_total:
            cs, us = struct.unpack_from("<II", page, q)
            q += 8
            got += lzx_decompress(page[q:q + cs], us, window_bits)
            q += cs
        out += got
    if len(out) != real_size:
        raise ValueError(f"decoded {len(out)} != {real_size}")
    return bytes(out)


# ---------------------------------------------------------------- XIP file table
def xip_files(data):
    """Every FILESentry of every XIP region: name, attributes, real/compressed size, file offset of the blob."""
    out = []
    for reg in vpa.parse_xip_regions(data):
        base, va = reg["file_offset"], reg["va_base"]
        romhdr_va = struct.unpack_from("<I", data, reg["ecec_offset"] + 4)[0]
        hdr = base + (romhdr_va - va)
        nummods = struct.unpack_from("<I", data, hdr + 16)[0]
        numfiles = struct.unpack_from("<I", data, hdr + 48)[0]
        cur = hdr + 0x54 + 32 * nummods
        for _ in range(numfiles):
            attr, _t1, _t2, rsz, csz, name_va, load_va = struct.unpack_from("<7I", data, cur)
            cur += 28
            no = base + (name_va - va)
            name = data[no:data.find(b"\x00", no)].decode("ascii", "replace")
            out.append({"name": name, "attr": attr, "size": rsz, "csize": csz, "offset": base + (load_va - va)})
    return out


def extract(data, f):
    blob = data[f["offset"]:f["offset"] + f["csize"]]
    if f["attr"] & ATTR_COMPRESSED and f["size"]:
        return decompress_file(blob, f["size"])
    return blob


def main(argv=None):
    argv = sys.argv[1:] if argv is None else argv
    if len(argv) < 2 or argv[0] not in ("list", "extract") or (argv[0] == "extract" and len(argv) < 3):
        print(__doc__.split("\n\n")[1], file=sys.stderr)
        return 2
    data = open(argv[1], "rb").read()
    files = xip_files(data)
    if argv[0] == "list":
        for f in files:
            c = "C" if f["attr"] & ATTR_COMPRESSED else "-"
            print(f"{c} {f['size']:>9} {f['csize']:>9}  {f['name']}")
        return 0
    outdir = os.path.abspath(argv[2])
    if outdir == ROOT or outdir.startswith(ROOT + os.sep):
        print("refusing to write firmware-derived files inside the project", file=sys.stderr)
        return 2
    prefix = argv[argv.index("--prefix") + 1] if "--prefix" in argv else ""
    os.makedirs(outdir, exist_ok=True)
    bad = 0
    for f in files:
        try:
            body = extract(data, f)
        except (ValueError, struct.error, IndexError) as e:
            print(f"FAIL {f['name']}: {e}")
            bad += 1
            continue
        with open(os.path.join(outdir, prefix + f["name"]), "wb") as o:
            o.write(body)
        print(f"ok   {len(body):>9}  {f['name']}")
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit(main())
