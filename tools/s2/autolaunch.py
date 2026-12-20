#!/usr/bin/env python3
"""HelloApp stage 1 (docs/33 §4, docs/65): AutoLauncher helper, own implementation.

The AutoLauncher (SSW_AUTOLAUNCHER) accepts a line `<digest>|<wait>|<exe>|<args>` in `\\Hard Disk\\AutoLaunch\\Autolaunch.txt`.
The digest is SHA-256 with a non-standard initial state (8 IV words found in the 12.x and 13.x launcher, docs/05 B;
algorithm as described by the reference project, re-implemented here, not copied).

  autolaunch.py digest FILE                 print the launcher digest of FILE
  autolaunch.py selftest CMD.EXE            check against the published 12.x CMD.EXE digest (docs/04)
  autolaunch.py probe CMD.EXE OUTDIR        write the stage-1 probe tree (stick-only writes) into OUTDIR
Stdlib only."""
import hashlib
import struct
import sys
from pathlib import Path

IV = (0x72F4EAE4, 0x1C958AB6, 0xDB42F6EA, 0x2D76CA8B, 0x20AF05D5, 0xC60B27AC, 0x4C5B9A1D, 0x90DB4ACF)
SHA_IV = (0x6A09E667, 0xBB67AE85, 0x3C6EF372, 0xA54FF53A, 0x510E527F, 0x9B05688C, 0x1F83D9AB, 0x5BE0CD19)
K = [int(x, 16) for x in """
428a2f98 71374491 b5c0fbcf e9b5dba5 3956c25b 59f111f1 923f82a4 ab1c5ed5 d807aa98 12835b01 243185be 550c7dc3 72be5d74 80deb1fe
9bdc06a7 c19bf174 e49b69c1 efbe4786 0fc19dc6 240ca1cc 2de92c6f 4a7484aa 5cb0a9dc 76f988da 983e5152 a831c66d b00327c8 bf597fc7
c6e00bf3 d5a79147 06ca6351 14292967 27b70a85 2e1b2138 4d2c6dfc 53380d13 650a7354 766a0abb 81c2c92e 92722c85 a2bfe8a1 a81a664b
c24b8b70 c76c51a3 d192e819 d6990624 f40e3585 106aa070 19a4c116 1e376c08 2748774c 34b0bcb5 391c0cb3 4ed8aa4a 5b9cca4f 682e6ff3
748f82ee 78a5636f 84c87814 8cc70208 90befffa a4506ceb bef9a3f7 c67178f2""".split()]
M = 0xFFFFFFFF
CMD_12X = "d00e2ff5fca3ec8b3e14b9e7545a98df41693b441b57ec22dcc67d08555f1adf"   # docs/04 §CMD.EXE


def _ror(v, n):
    return ((v >> n) | (v << (32 - n))) & M


def digest(data, iv=IV):
    msg = data + b"\x80" + b"\x00" * ((55 - len(data)) % 64) + struct.pack(">Q", len(data) * 8)
    h = list(iv)
    for o in range(0, len(msg), 64):
        w = list(struct.unpack(">16I", msg[o:o + 64]))
        for i in range(16, 64):
            s0 = _ror(w[i - 15], 7) ^ _ror(w[i - 15], 18) ^ (w[i - 15] >> 3)
            s1 = _ror(w[i - 2], 17) ^ _ror(w[i - 2], 19) ^ (w[i - 2] >> 10)
            w.append((w[i - 16] + s0 + w[i - 7] + s1) & M)
        a, b, c, d, e, f, g, hh = h
        for i in range(64):
            t1 = (hh + (_ror(e, 6) ^ _ror(e, 11) ^ _ror(e, 25)) + ((e & f) ^ (~e & g)) + K[i] + w[i]) & M
            t2 = ((_ror(a, 2) ^ _ror(a, 13) ^ _ror(a, 22)) + ((a & b) ^ (a & c) ^ (b & c))) & M
            a, b, c, d, e, f, g, hh = (t1 + t2) & M, a, b, c, (d + t1) & M, e, f, g
        h = [(x + y) & M for x, y in zip(h, (a, b, c, d, e, f, g, hh))]
    return struct.pack(">8I", *h).hex()


def line(exe_digest, wait, exe, args):
    for v in (exe, args):
        if "|" in v or "\r" in v or "\n" in v:
            raise ValueError("no pipe or newline allowed")
    assert exe.startswith("\\Hard Disk\\")
    return f"{exe_digest}|{wait}|{exe}|{args}"


# Stage 1: three lines, one per plausible CMD.EXE argument form; every write goes to the stick (\Hard Disk\AutoLaunch\).
# Nothing reads or writes the unit's own storage. Results are marker files named P1/P2/P3_<count>.TXT.
PROBE_CMD2 = 'ECHO P2_SCRIPT_NO_SLASH_C > "\\Hard Disk\\AutoLaunch\\P2.TXT"\r\n'
PROBE_CMD3 = 'ECHO P3_SCRIPT_WITH_SLASH_C > "\\Hard Disk\\AutoLaunch\\P3.TXT"\r\n'


def probe_tree(cmd_exe, out):
    data = Path(cmd_exe).read_bytes()
    d = digest(data)
    if d != CMD_12X:
        raise SystemExit(f"CMD.EXE digest {d} is not the 12.x value {CMD_12X}")
    al = out / "AutoLaunch"
    al.mkdir(parents=True, exist_ok=True)
    (al / "CMD.EXE").write_bytes(data)
    (al / "probe2.cmd").write_bytes(PROBE_CMD2.encode("ascii"))
    (al / "probe3.cmd").write_bytes(PROBE_CMD3.encode("ascii"))
    exe = "\\Hard Disk\\AutoLaunch\\CMD.EXE"
    lines = [
        line(d, 1, exe, '/C ECHO P1_INLINE_SLASH_C_%COUNT% > "\\Hard Disk\\AutoLaunch\\P1_%COUNT%.TXT"'),
        line(d, 1, exe, '"\\Hard Disk\\AutoLaunch\\probe2.cmd"'),
        line(d, 1, exe, '/C "\\Hard Disk\\AutoLaunch\\probe3.cmd"'),
    ]
    (al / "Autolaunch.txt").write_bytes(("\r\n".join(lines) + "\r\n").encode("ascii"))
    return lines


# Stage 2 (docs/66): read-only listing of the unit, every output file goes to the stick. Only `dir` and `echo`.
LIST_CMD = "\r\n".join([
    'ECHO L_START > "\\Hard Disk\\AutoLaunch\\L0_START.TXT"',
    'dir "\\" > "\\Hard Disk\\AutoLaunch\\L1_ROOT.TXT"',
    'dir "\\Applications" > "\\Hard Disk\\AutoLaunch\\L2_APPS.TXT"',
    'dir "\\Applications\\UConnectApp" > "\\Hard Disk\\AutoLaunch\\L3_UCAPP.TXT"',
    'dir "\\Applications\\UConnectApp\\PROG" > "\\Hard Disk\\AutoLaunch\\L4_PROG.TXT"',
    'dir /s "\\Applications\\UConnectApp\\PROG" > "\\Hard Disk\\AutoLaunch\\L5_PROG_S.TXT"',
    'dir "\\Hard Disk" > "\\Hard Disk\\AutoLaunch\\L6_STICK.TXT"',
    'ECHO L_DONE > "\\Hard Disk\\AutoLaunch\\L9_DONE.TXT"',
]) + "\r\n"


# Stage 2b (docs/66): where is the LIVE host? Read-only dir of the candidate trees; outputs to the stick only.
_T = ["\\preloadedApps", "\\OVERTHEAIRAPPS", "\\NATIVEINSTALLATIONFILES", "\\Program Files", "\\CVTO",
      "\\Applications\\Startup", "\\SSW", "\\RESFIAT"]
LIST2_CMD = "\r\n".join(
    ['ECHO M_START > "\\Hard Disk\\AutoLaunch\\M0_START.TXT"'] +
    [f'dir /s "{t}" > "\\Hard Disk\\AutoLaunch\\M{i + 1}.TXT"' for i, t in enumerate(_T)] +
    ['ECHO M_DONE > "\\Hard Disk\\AutoLaunch\\M9_DONE.TXT"']) + "\r\n"


def listing_tree(cmd_exe, out, script=None):
    data = Path(cmd_exe).read_bytes()
    d = digest(data)
    if d != CMD_12X:
        raise SystemExit("CMD.EXE digest mismatch")
    al = out / "AutoLaunch"
    al.mkdir(parents=True, exist_ok=True)
    (al / "CMD.EXE").write_bytes(data)
    (al / "list.cmd").write_bytes((script or LIST_CMD).encode("ascii"))
    l = line(d, 1, "\\Hard Disk\\AutoLaunch\\CMD.EXE", '/C "\\Hard Disk\\AutoLaunch\\list.cmd"')
    (al / "Autolaunch.txt").write_bytes((l + "\r\n").encode("ascii"))
    return [l]


def main():
    cmd = sys.argv[1]
    if cmd == "digest":
        print(digest(Path(sys.argv[2]).read_bytes()))
    elif cmd == "selftest":
        assert digest(b"abc", SHA_IV) == hashlib.sha256(b"abc").hexdigest(), "SHA-256 core wrong"
        for n in (0, 55, 56, 63, 64, 1000):
            assert digest(bytes(n), SHA_IV) == hashlib.sha256(bytes(n)).hexdigest(), n
        got = digest(Path(sys.argv[2]).read_bytes())
        print("core = SHA-256 with standard IV: ok")
        print("12.x CMD.EXE custom digest:", got, "MATCH" if got == CMD_12X else "MISMATCH")
        sys.exit(0 if got == CMD_12X else 1)
    elif cmd == "listing":
        for l in listing_tree(sys.argv[2], Path(sys.argv[3])):
            print(l)
    elif cmd == "listing2":
        for l in listing_tree(sys.argv[2], Path(sys.argv[3]), LIST2_CMD):
            print(l)
    elif cmd == "probe":
        for l in probe_tree(sys.argv[2], Path(sys.argv[3])):
            print(l)


if __name__ == "__main__":
    main()
