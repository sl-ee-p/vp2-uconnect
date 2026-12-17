#!/usr/bin/env python3
"""Static cross-reference helper for WinCE ARM/Thumb PE files (Phase X).

Finds where a string (ASCII or UTF-16LE) is loaded through a PC-relative literal pool and
prints a Thumb disassembly window around each use, annotating literal loads that point at
strings. Needs `capstone` (e.g. in a throwaway venv). Read-only; never executes anything.

  swl_xref.py FILE.DLL "substring" [--before N] [--after N] [--max K]
"""
import argparse, re, struct, sys
from capstone import Cs, CS_ARCH_ARM, CS_MODE_THUMB, CS_OP_MEM


class PE:
    def __init__(self, path):
        self.d = open(path, "rb").read()
        d = self.d
        e = struct.unpack_from("<I", d, 0x3C)[0]
        assert d[e:e + 4] == b"PE\0\0"
        nsec = struct.unpack_from("<H", d, e + 6)[0]
        osz = struct.unpack_from("<H", d, e + 20)[0]
        opt = e + 24
        self.base = struct.unpack_from("<I", d, opt + 28)[0]
        self.secs = []
        so = opt + osz
        for i in range(nsec):
            n, vs, va, rs, rp = struct.unpack_from("<8sIIII", d, so + 40 * i)
            self.secs.append((n.rstrip(b"\0").decode("latin1"), va, vs, rp, rs))

    def off2va(self, off):
        for n, va, vs, rp, rs in self.secs:
            if rp <= off < rp + rs:
                return self.base + va + (off - rp)

    def va2off(self, va):
        r = va - self.base
        for n, sva, vs, rp, rs in self.secs:
            if sva <= r < sva + max(vs, rs):
                return r - sva + rp

    def text(self):
        for n, va, vs, rp, rs in self.secs:
            if n.lower() in (".text", "text") or n.lower().startswith(".text"):
                return self.base + va, self.d[rp:rp + min(vs, rs)]
        n, va, vs, rp, rs = self.secs[0]
        return self.base + va, self.d[rp:rp + min(vs, rs)]

    def cstr(self, va):
        o = self.va2off(va)
        if o is None:
            return None
        d = self.d
        if o + 4 > len(d):
            return None
        if d[o + 1:o + 2] == b"\0" and d[o:o + 1].isalpha():  # UTF-16
            end = o
            while end + 1 < len(d) and d[end:end + 2] != b"\0\0" and end - o < 200:
                end += 2
            try:
                s = d[o:end].decode("utf-16le")
            except Exception:
                return None
            return "U:" + s if s and s.isprintable() else None
        end = o
        while end < len(d) and d[end] != 0 and end - o < 200:
            end += 1
        s = d[o:end]
        if len(s) >= 4 and all(32 <= c < 127 or c in (9, 10, 13) for c in s):
            return s.decode("ascii")
        return None


def find_strings(pe, needle):
    hits = []
    for pat, enc in ((needle.encode("ascii"), "a"), (needle.encode("utf-16le"), "u")):
        for m in re.finditer(re.escape(pat), pe.d):
            # extend backwards to the start of the string
            s = m.start()
            if enc == "a":
                while s > 0 and 32 <= pe.d[s - 1] < 127:
                    s -= 1
            else:
                while s > 1 and pe.d[s - 1] == 0 and 32 <= pe.d[s - 2] < 127:
                    s -= 2
            va = pe.off2va(s)
            if va:
                hits.append((va, enc))
    return sorted(set(hits))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("file"); ap.add_argument("needle")
    ap.add_argument("--before", type=int, default=40); ap.add_argument("--after", type=int, default=25)
    ap.add_argument("--max", type=int, default=3)
    a = ap.parse_args()
    pe = PE(a.file)
    tva, tdata = pe.text()
    md = Cs(CS_ARCH_ARM, CS_MODE_THUMB); md.detail = True; md.skipdata = True
    ins = list(md.disasm(tdata, tva))
    index = {i.address: k for k, i in enumerate(ins)}
    # literal pool positions per string VA
    strs = find_strings(pe, a.needle)
    if not strs:
        print("string not found"); return 1
    shown = 0
    for sva, enc in strs:
        print("== string @0x%x (%s): %s" % (sva, enc, pe.cstr(sva)))
        pat = struct.pack("<I", sva)
        pools = [m.start() for m in re.finditer(re.escape(pat), pe.d) if m.start() % 4 == 0]
        for po in pools:
            pva = pe.off2va(po)
            for k, i in enumerate(ins):
                if i.mnemonic.startswith("ldr") and len(i.operands) == 2 and i.operands[1].type == CS_OP_MEM \
                        and i.reg_name(i.operands[1].mem.base) == "pc":
                    tgt = ((i.address + 4) & ~3) + i.operands[1].mem.disp
                    if tgt == pva and shown < a.max:
                        shown += 1
                        print("-- use at 0x%x (literal pool 0x%x)" % (i.address, pva))
                        lo, hi = max(0, k - a.before), min(len(ins), k + a.after)
                        for j in range(lo, hi):
                            x = ins[j]
                            note = ""
                            if x.mnemonic.startswith("ldr") and len(x.operands) == 2 and x.operands[1].type == CS_OP_MEM \
                                    and x.reg_name(x.operands[1].mem.base) == "pc":
                                t = ((x.address + 4) & ~3) + x.operands[1].mem.disp
                                o = pe.va2off(t)
                                if o is not None and o + 4 <= len(pe.d):
                                    v = struct.unpack_from("<I", pe.d, o)[0]
                                    s = pe.cstr(v) if pe.va2off(v) is not None else None
                                    note = "   ; =0x%x%s" % (v, (' "%s"' % s) if s else "")
                            mark = ">>" if j == k else "  "
                            print("%s 0x%x: %-8s %s%s" % (mark, x.address, x.mnemonic, x.op_str, note))
    return 0


if __name__ == "__main__":
    sys.exit(main())
