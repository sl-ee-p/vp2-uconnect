#!/usr/bin/env python3
"""HelloApp stage 1 (docs/33 §4, docs/65): AutoLauncher helper, own implementation.

The AutoLauncher (SSW_AUTOLAUNCHER) accepts a line `<digest>|<wait>|<exe>|<args>` in `\\Hard Disk\\AutoLaunch\\Autolaunch.txt`.
The digest is SHA-256 with a non-standard initial state (8 IV words found in the 12.x and 13.x launcher, docs/05 B;
algorithm as described by the reference project, re-implemented here, not copied).

  autolaunch.py digest FILE                 print the launcher digest of FILE
  autolaunch.py selftest CMD.EXE            check against the published 12.x CMD.EXE digest (docs/04)
  autolaunch.py probe CMD.EXE OUTDIR        write the stage-1 probe tree (stick-only writes) into OUTDIR
  autolaunch.py install CMD.EXE PLUG OUTDIR write the stage-3 guarded HelloApp install tree (docs/68)
  autolaunch.py remove CMD.EXE OUTDIR       write the HelloApp removal tree (docs/68)
  autolaunch.py logs CMD.EXE OUTDIR         write the stage-4 read-only log collection tree (docs/68 §11)
  autolaunch.py install3 CMD.EXE DLL PLUG OUT  write the stage-5 HelloApp 0.2 install tree (PLUG_Hello2, docs/68 §12)
  autolaunch.py install2 CMD.EXE PLUG OUT   write the stage-3c fixed install tree (docs/68 §8)
Stdlib only."""
import hashlib
import re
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


# VERIFIED on the unit (docs/68 §9): the 12.x CE CMD.EXE "IF EXIST" is false for an existing folder; only test files.
# Stage 3 (docs/68): guarded HelloApp install. The payload sits under \Hard Disk\AutoLaunch\HelloApp\ (never a stick folder
# called Applications: that would trigger the app manager's USB install scan, docs/67). The script writes a before-listing
# to the stick and installs only if the 5.18.2 host files are where the CAB puts them (_setup.xml InstallDir) and no
# PLUG_HelloApp file exists yet. Nothing is overwritten. The descriptor .bin is copied last, so a partial copy is never
# discovered by the loader (INFERRED, docs/33 §8). Outputs: I*.TXT on the stick; exactly one I9_*.TXT names the outcome.
PROG = "\\Applications\\UConnectApp\\PROG"
PLUG = PROG + "\\PLUG_HelloApp"
SRC = "\\Hard Disk\\AutoLaunch\\HelloApp\\PLUG_HelloApp"
OUT = "\\Hard Disk\\AutoLaunch\\"
# (relative path, SHA-256); the .bin must stay last.
PAYLOAD = [
    ("HelloApp.dll", "17aeba95f42c66fb5cd1b059afa09e3a67c9d98115bf33c1de2a54f9469b47af"),
    ("ICONS\\Hello.png", "c49159ea841b0183dfb1a625a17a75c7a3851d2460328c908a62e6e6cec75f09"),
    ("ICONS\\Hello_Disabled.png", "40601a2e5a6e468307f82bc8f4c6ceb06b6748791eefe4bd70eed2135a2cf757"),
    ("ICONS\\Hello_MainImageDisabled.png", "09a402d366af423f39e5c6908e9871f36d8049e5812d0ab0045fb356c8bdc207"),
    ("PLUG_HelloApp.bin", "e7940cd52049252e7bb2eb3f49576f66c7ea29d358343e5826a6170b314eb835"),
]


def _outcome(label, text, prefix="I"):
    return [f":{label}", f'ECHO {text} > "{OUT}{prefix}9_{label.upper()}.TXT"', "goto done"]


INSTALL_CMD = "\r\n".join(
    ["@echo off",
     f'ECHO I_START > "{OUT}I0_START.TXT"',
     f'dir "\\" > "{OUT}I1_ROOT.TXT"',
     f'dir "{PROG}" > "{OUT}I2_PROG_BEFORE.TXT"',
     f'dir /s "{PROG}" > "{OUT}I3_PROG_S_BEFORE.TXT"',
     # host present where the CAB installs it, factory plugin layout as expected
     f'if not exist "{PROG}\\UConnectApp.exe" goto abort_no_host',
     f'if not exist "{PROG}\\UConnect.Utility.dll" goto abort_no_host',
     f'if not exist "{PROG}\\PLUG_TuneInApp\\PLUG_TuneInApp.bin" goto abort_layout',
     f'if not exist "{PROG}\\PLUG_TuneInApp\\TuneInApp.dll" goto abort_layout',
     # payload complete on the stick
     ] + [f'if not exist "{SRC}\\{p}" goto abort_payload' for p, _ in PAYLOAD] +
    # never overwrite: any existing target aborts before the first write
    [f'if exist "{PLUG}\\{p}" goto abort_exists' for p, _ in PAYLOAD] +
    [f'md "{PLUG}"',
     f'md "{PLUG}\\ICONS"'] +
    [x for p, _ in PAYLOAD for x in (f'copy "{SRC}\\{p}" "{PLUG}\\{p}"', "if errorlevel 1 goto copy_failed",
                                     f'if not exist "{PLUG}\\{p}" goto copy_failed')] +
    [f'dir /s "{PLUG}" > "{OUT}I4_PLUG_AFTER.TXT"',
     f'dir "\\" > "{OUT}I5_ROOT_AFTER.TXT"'] +
    _outcome("installed", "INSTALLED: PLUG_HelloApp written, restart the unit (ignition cycle) to load it") +
    _outcome("abort_no_host", "ABORTED, nothing written: UConnectApp.exe or UConnect.Utility.dll not in " + PROG) +
    _outcome("abort_layout", "ABORTED, nothing written: factory PLUG_TuneInApp layout not found in " + PROG) +
    _outcome("abort_payload", "ABORTED, nothing written: payload incomplete on the stick") +
    _outcome("abort_exists", "ABORTED, nothing written: PLUG_HelloApp or one of its files already exists") +
    # reached after md: the unit may hold a partial PLUG_HelloApp without .bin (not discovered); use the removal stick
    [":copy_failed", f'dir /s "{PLUG}" > "{OUT}I4_PLUG_AFTER.TXT"'] +
    _outcome("failed", "FAILED during copy: partial PLUG_HelloApp may exist, use the removal stick") +
    [":done", f'ECHO I_DONE > "{OUT}I_DONE.TXT"']) + "\r\n"

# Removal (docs/33 §8, G5): .bin first (stops discovery), then the rest; a DLL held by a running host may refuse deletion,
# so the script is safe to run again after a restart. Touches nothing outside PLUG_HelloApp. Outputs: R*.TXT on the stick.
REMOVE_CMD = "\r\n".join(
    ["@echo off",
     f'ECHO R_START > "{OUT}R0_START.TXT"',
     f'dir /s "{PLUG}" > "{OUT}R1_PLUG_BEFORE.TXT"',
     f'if exist "{PLUG}\\PLUG_HelloApp.bin" del /F "{PLUG}\\PLUG_HelloApp.bin"',
     f'if exist "{PLUG}\\PLUG_HelloApp.bin" goto bin_left'] +
    [f'if exist "{PLUG}\\{p}" del /F "{PLUG}\\{p}"' for p, _ in PAYLOAD[:-1]] +
    [f'rd "{PLUG}\\ICONS"',
     f'rd "{PLUG}"',
     f'dir "{PROG}" > "{OUT}R2_PROG_AFTER.TXT"',
     f'if exist "{PLUG}\\HelloApp.dll" goto dll_left',
     ] +
    _outcome("removed", "REMOVED: PLUG_HelloApp gone", "R") +
    _outcome("bin_left", "NOT REMOVED: PLUG_HelloApp.bin could not be deleted", "R") +
    _outcome("dll_left", "PARTIAL: .bin deleted, HelloApp.dll in use; restart the unit and insert this stick again", "R") +
    [":done", f'ECHO R_DONE > "{OUT}R_DONE.TXT"']) + "\r\n"


def _check_payload(plug_dir):
    for p, want in PAYLOAD:
        got = hashlib.sha256((plug_dir / p.replace("\\", "/")).read_bytes()).hexdigest()
        if got != want:
            raise SystemExit(f"payload {p}: {got} != {want}")


def install_tree(cmd_exe, plug_dir, out):
    """plug_dir = folder with HelloApp.dll, PLUG_HelloApp.bin and ICONS/ (hash-checked against PAYLOAD)."""
    plug_dir = Path(plug_dir)
    _check_payload(plug_dir)
    listing_tree(cmd_exe, out, INSTALL_CMD)
    (out / "AutoLaunch" / "list.cmd").rename(out / "AutoLaunch" / "install.cmd")
    l = line(digest(Path(cmd_exe).read_bytes()), 1, "\\Hard Disk\\AutoLaunch\\CMD.EXE",
             '/C "\\Hard Disk\\AutoLaunch\\install.cmd"')
    (out / "AutoLaunch" / "Autolaunch.txt").write_bytes((l + "\r\n").encode("ascii"))
    dst = out / "AutoLaunch" / "HelloApp" / "PLUG_HelloApp"
    for p, _ in PAYLOAD:
        t = dst / p.replace("\\", "/")
        t.parent.mkdir(parents=True, exist_ok=True)
        t.write_bytes((plug_dir / p.replace("\\", "/")).read_bytes())
    _check_payload(dst)
    return [l]


# Stage 3c (docs/68 §8): fixed install after stage 3's first copy produced nothing (cause not captured). Accepts the empty
# PLUG_HelloApp\ICONS left by stage 3, still never overwrites a file. Per file it tries up to four copy forms, stopping at the
# first that makes the file appear: A quoted full paths (stage 3 form), C cd into the source folder + quoted relative name
# (reference installer form), D same unquoted, E cd into the destination folder + relative destination. Every attempt's
# output goes to the stick (C and E also redirect stderr, in case 2> is not parsed). The .bin is copied only when the other
# four files exist. Outputs: J*.TXT; exactly one J9_*.TXT names the outcome.
def _copy_forms(i, rel):
    src, dst = f"{SRC}\\{rel}", f"{PLUG}\\{rel}"
    sdir, name = (src.rsplit("\\", 1)[0], rel.rsplit("\\", 1)[-1])
    ddir = dst.rsplit("\\", 1)[0]
    log = f"{OUT}J{i}"
    nxt = f"next_{i}"
    out = []
    for form, cmd in (("A", f'copy "{src}" "{dst}" > "{log}A.TXT"'),
                      ("C", f'cd "{sdir}"\r\ncopy "{name}" "{dst}" > "{log}C.TXT" 2> "{log}CE.TXT"'),
                      ("D", f'cd "{sdir}"\r\ncopy {name} "{dst}" > "{log}D.TXT"'),
                      ("E", f'cd "{ddir}"\r\ncopy "{src}" "{name}" > "{log}E.TXT" 2> "{log}EE.TXT"')):
        out += [f'if exist "{dst}" goto {nxt}', cmd]
    out += [f'if not exist "{dst}" goto copy_failed', f":{nxt}", f'ECHO ok > "{log}_OK.TXT"']
    return "\r\n".join(out).split("\r\n")


INSTALL2_CMD = "\r\n".join(
    ["@echo off",
     f'ECHO J_START > "{OUT}J0_START.TXT"',
     f'dir /s "{PLUG}" > "{OUT}J1_PLUG_BEFORE.TXT"',
     f'if not exist "{PROG}\\UConnectApp.exe" goto abort_no_host',
     f'if not exist "{PROG}\\UConnect.Utility.dll" goto abort_no_host',
     f'if not exist "{PROG}\\PLUG_TuneInApp\\PLUG_TuneInApp.bin" goto abort_layout'] +
    [f'if not exist "{SRC}\\{p}" goto abort_payload' for p, _ in PAYLOAD] +
    [f'if exist "{PLUG}\\{p}" goto abort_exists' for p, _ in PAYLOAD] +
    # md on an existing folder only prints "already exists"; the per-file checks below catch a missing folder
    [f'md "{PLUG}"',
     f'md "{PLUG}\\ICONS"'] +
    [x for i, (p, _) in enumerate(PAYLOAD, 1) for x in _copy_forms(i, p)] +
    [f'dir /s "{PLUG}" > "{OUT}J7_PLUG_AFTER.TXT"'] +
    _outcome("installed", "INSTALLED: PLUG_HelloApp complete, restart the unit (ignition cycle) to load it", "J") +
    _outcome("abort_no_host", "ABORTED, nothing written: host files not in " + PROG, "J") +
    _outcome("abort_layout", "ABORTED, nothing written: factory PLUG_TuneInApp layout not found", "J") +
    _outcome("abort_payload", "ABORTED, nothing written: payload incomplete on the stick", "J") +
    _outcome("abort_exists", "ABORTED, nothing written: a PLUG_HelloApp file already exists", "J") +
    [":copy_failed", f'dir /s "{PLUG}" > "{OUT}J7_PLUG_AFTER.TXT"'] +
    _outcome("failed", "FAILED: a file could not be copied in any form; no .bin unless all others exist", "J") +
    [":done", f'ECHO J_DONE > "{OUT}J_DONE.TXT"']) + "\r\n"


def install2_tree(cmd_exe, plug_dir, out):
    install_tree(cmd_exe, plug_dir, out)
    al_dir = out / "AutoLaunch"
    (al_dir / "install.cmd").unlink()
    (al_dir / "install2.cmd").write_bytes(INSTALL2_CMD.encode("ascii"))
    l = line(digest(Path(cmd_exe).read_bytes()), 1, "\\Hard Disk\\AutoLaunch\\CMD.EXE",
             '/C "\\Hard Disk\\AutoLaunch\\install2.cmd"')
    (al_dir / "Autolaunch.txt").write_bytes((l + "\r\n").encode("ascii"))
    return [l]


# Stage 4 (docs/68 §11): why is Hello not in the LIVE menu? Read-only on the unit: only dir and copy FROM the unit TO the stick.
# The host's ULogger keeps an in-memory log (PrintLog: "Exception on LoadFrom", "ctor not found", "... will not be active") and
# SaveLog writes it as snapshot_*.log to \hard disk\uconnectlogs when that folder exists (CloseUCApp); TransferToUsb moves
# DATA\Logs\*.log there (DebugSettings only). The stick therefore also carries an empty uconnectlogs folder (with a marker file).
DATA = "\\Applications\\UConnectApp\\DATA"
G = OUT + "G\\"
LOGS_CMD = "\r\n".join(
    ["@echo off",
     f'ECHO G_START > "{G}G0_START.TXT"',
     f'dir /s "\\Applications\\UConnectApp" > "{G}G1_UCAPP_S.TXT"',
     f'dir /s "{DATA}" > "{G}G2_DATA_S.TXT"',
     f'dir /s "\\Hard Disk" > "{G}G3_STICK_S.TXT"',
     f'copy "{DATA}\\*.*" "{G}DATA" > "{G}G4_COPY_DATA.TXT"',
     f'copy "{DATA}\\Logs\\*.*" "{G}LOGS" > "{G}G5_COPY_LOGS.TXT"',
     f'copy "{PROG}\\*.ini" "{G}PROGINI" > "{G}G6_COPY_INI.TXT"',
     f'dir /s "{OUT}G" > "{G}G8_G_S.TXT"',
     f'ECHO G_DONE > "{G}G9_DONE.TXT"']) + "\r\n"


def logs_tree(cmd_exe, out):
    listing_tree(cmd_exe, out, LOGS_CMD)
    al_dir = out / "AutoLaunch"
    (al_dir / "list.cmd").rename(al_dir / "logs.cmd")
    for d in ("G/DATA", "G/LOGS", "G/PROGINI"):
        (al_dir / d).mkdir(parents=True)
        (al_dir / d / "README.TXT").write_bytes(b"stage 4 copy target\r\n")
    (out / "uconnectlogs").mkdir()
    (out / "uconnectlogs" / "README.TXT").write_bytes(b"host ULogger snapshot target\r\n")
    l = line(digest(Path(cmd_exe).read_bytes()), 1, "\\Hard Disk\\AutoLaunch\\CMD.EXE",
             '/C "\\Hard Disk\\AutoLaunch\\logs.cmd"')
    (al_dir / "Autolaunch.txt").write_bytes((l + "\r\n").encode("ascii"))
    return [l]


# Stage 5 (docs/68 §12): HelloApp 0.2 (EcoDrive-shaped, traced) as a NEW folder PLUG_Hello2, so no file is overwritten and the
# 0.1 DLL (possibly mapped by the running host) is not touched. The only deletion is our own PLUG_HelloApp.bin, which stops
# discovery of 0.1 (same ID 990100) from the next start. Copies use the form proven in stage 3c (quoted full paths), .bin last.
PLUG2 = PROG + "\\PLUG_Hello2"
SRC2 = "\\Hard Disk\\AutoLaunch\\Hello2\\PLUG_Hello2"
PAYLOAD2 = [
    ("Hello2App.dll", None),   # hash set by install3_tree from the build
    ("ICONS\\Hello.png", PAYLOAD[1][1]),
    ("ICONS\\Hello_Disabled.png", PAYLOAD[2][1]),
    ("ICONS\\Hello_MainImageDisabled.png", PAYLOAD[3][1]),
    ("PLUG_Hello2.bin", PAYLOAD[4][1]),   # same descriptor bytes as PLUG_HelloApp.bin
]
OLD_BIN = PLUG + "\\PLUG_HelloApp.bin"
INSTALL3_CMD = "\r\n".join(
    ["@echo off",
     f'ECHO K_START > "{OUT}K0_START.TXT"',
     f'dir /s "{PROG}\\PLUG_Hello*" > "{OUT}K1_BEFORE.TXT"',
     f'if not exist "{PROG}\\UConnectApp.exe" goto abort_no_host',
     f'if not exist "{PROG}\\PLUG_TuneInApp\\PLUG_TuneInApp.bin" goto abort_layout'] +
    [f'if not exist "{SRC2}\\{p}" goto abort_payload' for p, _ in PAYLOAD2] +
    [f'if exist "{PLUG2}\\{p}" goto abort_exists' for p, _ in PAYLOAD2] +
    [f'if exist "{OLD_BIN}" del /F "{OLD_BIN}"',
     f'if exist "{OLD_BIN}" goto abort_old_bin',
     f'md "{PLUG2}"',
     f'md "{PLUG2}\\ICONS"'] +
    [x for i, (p, _) in enumerate(PAYLOAD2, 1) for x in (
        f'copy "{SRC2}\\{p}" "{PLUG2}\\{p}" > "{OUT}K{i}A.TXT"',
        f'if not exist "{PLUG2}\\{p}" goto copy_failed')] +
    [f'dir /s "{PROG}\\PLUG_Hello*" > "{OUT}K7_AFTER.TXT"'] +
    _outcome("installed", "INSTALLED: PLUG_Hello2 complete, old PLUG_HelloApp.bin removed; ignition cycle to load", "K") +
    _outcome("abort_no_host", "ABORTED, nothing changed: host files not found", "K") +
    _outcome("abort_layout", "ABORTED, nothing changed: factory layout not found", "K") +
    _outcome("abort_payload", "ABORTED, nothing changed: payload incomplete on the stick", "K") +
    _outcome("abort_exists", "ABORTED, nothing changed: a PLUG_Hello2 file already exists", "K") +
    _outcome("abort_old_bin", "ABORTED, nothing written: old PLUG_HelloApp.bin could not be deleted", "K") +
    [":copy_failed", f'dir /s "{PROG}\\PLUG_Hello*" > "{OUT}K7_AFTER.TXT"'] +
    _outcome("failed", "FAILED: a copy did not produce its file (no .bin unless all others exist)", "K") +
    [":done", f'ECHO K_DONE > "{OUT}K_DONE.TXT"']) + "\r\n"


def install3_tree(cmd_exe, dll, plug_dir, out):
    """dll = the 0.2 Hello2App.dll build; plug_dir = the 0.1 payload folder (icons and descriptor, hash-checked)."""
    plug_dir = Path(plug_dir)
    _check_payload(plug_dir)
    listing_tree(cmd_exe, out, INSTALL3_CMD)
    al_dir = out / "AutoLaunch"
    (al_dir / "list.cmd").rename(al_dir / "install3.cmd")
    dst = al_dir / "Hello2" / "PLUG_Hello2"
    (dst / "ICONS").mkdir(parents=True)
    (dst / "Hello2App.dll").write_bytes(Path(dll).read_bytes())
    for p, _ in PAYLOAD[1:4]:
        (dst / p.replace("\\", "/")).write_bytes((plug_dir / p.replace("\\", "/")).read_bytes())
    (dst / "PLUG_Hello2.bin").write_bytes((plug_dir / "PLUG_HelloApp.bin").read_bytes())
    (out / "uconnectlogs").mkdir()
    (out / "uconnectlogs" / "README.TXT").write_bytes(b"host ULogger snapshot target\r\n")
    l = line(digest(Path(cmd_exe).read_bytes()), 1, "\\Hard Disk\\AutoLaunch\\CMD.EXE",
             '/C "\\Hard Disk\\AutoLaunch\\install3.cmd"')
    (al_dir / "Autolaunch.txt").write_bytes((l + "\r\n").encode("ascii"))
    return [l]


def remove_tree(cmd_exe, out):
    listing_tree(cmd_exe, out, REMOVE_CMD)
    (out / "AutoLaunch" / "list.cmd").rename(out / "AutoLaunch" / "remove.cmd")
    l = line(digest(Path(cmd_exe).read_bytes()), 1, "\\Hard Disk\\AutoLaunch\\CMD.EXE",
             '/C "\\Hard Disk\\AutoLaunch\\remove.cmd"')
    (out / "AutoLaunch" / "Autolaunch.txt").write_bytes((l + "\r\n").encode("ascii"))
    return [l]


# ---- M1 (docs/02 §6): generic, any-plugin script generators used by tools/vp2plug.py ----
# Every rule learned on the unit is built in: test files only (IF EXIST is false for folders), unconditional md, quoted
# full-path copy, every output to the stick, .bin last, nothing overwritten. The only deletions are .bin files (retire) or the
# exact files of a folder being removed, and only inside folders that pass check_own_folder.
FACTORY_FOLDERS = {"PLUG_DeezerApp", "PLUG_EcoDriveApp", "PLUG_FacebookApp", "PLUG_MyCarApp", "PLUG_NavigatorManager",
                   "PLUG_ReutersApp", "PLUG_TuneInApp", "PLUG_TwitterApp"}
COLLECT = OUT + "T"       # stick folder for collected traces and listings (created on the stick by the tree builder)


def check_own_folder(folder):
    if not re.fullmatch(r"PLUG_[A-Za-z0-9_]{1,40}", folder) or folder in FACTORY_FOLDERS:
        raise ValueError(f"not an own plugin folder: {folder!r}")
    return folder


def _check_rel(rel):
    if not re.fullmatch(r"(ICONS\\)?[A-Za-z0-9_.]{1,60}", rel) or ".." in rel:
        raise ValueError(f"bad file name: {rel!r}")
    return rel


def collect_lines(tag):
    """Read-only: copy every plugin trace and the PROG listing to the stick (T\\)."""
    return [f'dir /s "{PROG}" > "{COLLECT}\\{tag}_PROG_S.TXT"',
            f'dir "{DATA}" > "{COLLECT}\\{tag}_DATA.TXT"',
            f'copy "{DATA}\\*Trace.txt" "{COLLECT}" > "{COLLECT}\\{tag}_COPY_TRACE.TXT"',
            # PluginTrace rotates a full file to <name>Trace.txt.prev; "File not found" is harmless here.
            f'copy "{DATA}\\*Trace.txt.prev" "{COLLECT}" > "{COLLECT}\\{tag}_COPY_PREV.TXT"']


def plugin_install_cmd(folder, files, retire_bins=()):
    """files: relative names (\\ separators), the descriptor <folder>.bin last. retire_bins: own folders whose .bin to delete."""
    check_own_folder(folder)
    files = [_check_rel(f) for f in files]
    if files[-1] != folder + ".bin" or files.count(folder + ".bin") != 1:
        raise ValueError("the descriptor must be the last file")
    retire = []
    for r in retire_bins:
        check_own_folder(r)
        if r == folder:
            raise ValueError("cannot retire the folder being installed")
        retire.append(f"{PROG}\\{r}\\{r}.bin")
    dst, src = f"{PROG}\\{folder}", f"\\Hard Disk\\AutoLaunch\\P\\{folder}"
    o = OUT
    L = ["@echo off",
         f'ECHO N_START > "{o}N0_START.TXT"',
         f'dir "{PROG}" > "{o}N1_PROG_BEFORE.TXT"',
         f'if not exist "{PROG}\\UConnectApp.exe" goto abort_no_host',
         f'if not exist "{PROG}\\PLUG_TuneInApp\\PLUG_TuneInApp.bin" goto abort_layout']
    L += [f'if not exist "{src}\\{f}" goto abort_payload' for f in files]
    L += [f'if exist "{dst}\\{f}" goto abort_exists' for f in files]
    for b in retire:
        L += [f'if exist "{b}" del /F "{b}"', f'if exist "{b}" goto abort_retire']
    L += [f'md "{dst}"']
    if any(f.startswith("ICONS\\") for f in files):
        L += [f'md "{dst}\\ICONS"']
    for i, f in enumerate(files, 1):
        L += [f'copy "{src}\\{f}" "{dst}\\{f}" > "{o}N2_COPY{i}.TXT"', f'if not exist "{dst}\\{f}" goto copy_failed']
    L += [f'dir /s "{dst}" > "{o}N7_AFTER.TXT"']
    L += _outcome("installed", f"INSTALLED: {folder}", "N")
    L += _outcome("abort_no_host", "ABORTED, nothing changed: host files not found", "N")
    L += _outcome("abort_layout", "ABORTED, nothing changed: factory layout not found", "N")
    L += _outcome("abort_payload", "ABORTED, nothing changed: payload incomplete on the stick", "N")
    L += _outcome("abort_exists", f"ABORTED, nothing changed: a {folder} file already exists", "N")
    L += _outcome("abort_retire", "ABORTED, nothing written: an old descriptor could not be deleted", "N")
    L += [":copy_failed", f'dir /s "{dst}" > "{o}N7_AFTER.TXT"']
    L += _outcome("failed", "FAILED: a copy did not produce its file (no .bin unless all others exist)", "N")
    L += [":done"] + collect_lines("N") + [f'ECHO N_DONE > "{o}N_DONE.TXT"']
    return "\r\n".join(L) + "\r\n"


def plugin_remove_cmd(folder, files):
    """Delete the descriptor first (stops discovery), then the listed files, then the empty folders (rd without /S)."""
    check_own_folder(folder)
    files = [_check_rel(f) for f in files]
    d = f"{PROG}\\{folder}"
    b = f"{d}\\{folder}.bin"
    rest = [f for f in files if f != folder + ".bin"]
    o = OUT
    L = ["@echo off",
         f'ECHO X_START > "{o}X0_START.TXT"',
         f'dir /s "{d}" > "{o}X1_BEFORE.TXT"',
         f'if exist "{b}" del /F "{b}"',
         f'if exist "{b}" goto bin_left']
    L += [f'if exist "{d}\\{f}" del /F "{d}\\{f}"' for f in rest]
    if any(f.startswith("ICONS\\") for f in files):
        L += [f'rd "{d}\\ICONS"']
    L += [f'rd "{d}"', f'dir "{PROG}" > "{o}X2_PROG_AFTER.TXT"']
    L += [f'if exist "{d}\\{f}" goto file_left' for f in rest]
    L += _outcome("removed", f"REMOVED: {folder} (no listed file left)", "X")
    L += _outcome("bin_left", "NOT REMOVED: the descriptor could not be deleted", "X")
    L += _outcome("file_left", "PARTIAL: descriptor deleted (not loaded at next start), a file is in use; restart and run again", "X")
    L += [":done"] + collect_lines("X") + [f'ECHO X_DONE > "{o}X_DONE.TXT"']
    return "\r\n".join(L) + "\r\n"


def plugin_logs_cmd():
    o = OUT
    L = ["@echo off", f'ECHO G_START > "{o}G0_START.TXT"',
         f'copy "{DATA}\\*.*" "{COLLECT}" > "{COLLECT}\\G_COPY_DATA.TXT"',
         f'copy "{DATA}\\Logs\\*.*" "{COLLECT}" > "{COLLECT}\\G_COPY_LOGS.TXT"']
    L += collect_lines("G") + [f'ECHO G_DONE > "{o}G9_DONE.TXT"']
    return "\r\n".join(L) + "\r\n"


APPS = "\\Applications"


def appmgr_regs_cmd():
    """docs/59 A1, read-only: copy AppManager's persisted registry files (docs/25 §4.1) and list the app folders.
    Nothing on the unit is written; every output goes to the stick (OUT / COLLECT)."""
    o, c = OUT, COLLECT
    L = ["@echo off", f'ECHO R_START > "{o}R0_START.TXT"',
         f'dir "{APPS}" > "{c}\\R_APPS.TXT"',
         f'dir /s "{APPS}\\*.reg" > "{c}\\R_REG_LIST.TXT"',
         f'copy "{APPS}\\*.reg" "{c}" > "{c}\\R_COPY_REG.TXT"',
         f'dir "{APPS}\\UConnectApp" > "{c}\\R_UCONNECT.TXT"',
         f'dir "{APPS}\\UpdateManager" > "{c}\\R_UPDMGR.TXT"',
         f'ECHO R_DONE > "{o}R9_DONE.TXT"']
    return "\r\n".join(L) + "\r\n"


def plugin_remove_multi_cmd(targets):
    """Remove multiple own plugin folders in one script.

    targets: sequence of (folder, files) pairs. Every descriptor (<folder>.bin) is deleted first before any DLL/icon
    so discovery stops cleanly even if a loaded DLL is locked by the running host. Refuses factory folders and only
    issues plain `rd` (no /S) and file-only `IF EXIST` checks. Does NOT touch anything outside the named own folders.
    """
    if not targets:
        raise ValueError("no targets given")
    checked = []
    seen = set()
    for folder, files in targets:
        check_own_folder(folder)
        if folder in seen:
            raise ValueError(f"duplicate folder: {folder!r}")
        seen.add(folder)
        cfiles = [_check_rel(f) for f in files]
        checked.append((folder, cfiles))
    o = OUT
    L = ["@echo off",
         f'ECHO Y_START > "{o}Y0_START.TXT"',
         f'dir "{PROG}" > "{o}Y1_PROG_BEFORE.TXT"']
    for folder, _ in checked:
        L += [f'dir /s "{PROG}\\{folder}" > "{o}Y1_{folder}_BEFORE.TXT"']
    # Phase 1: delete all descriptors first and abort before deleting DLLs/icons if any descriptor remains.
    for folder, _ in checked:
        b = f"{PROG}\\{folder}\\{folder}.bin"
        L += [f'if exist "{b}" del /F "{b}"', f'if exist "{b}" goto bin_left']
    # Phase 2: delete remaining listed files, then empty folders (plain rd, no /S).
    leftovers = []
    for folder, cfiles in checked:
        d = f"{PROG}\\{folder}"
        rest = [f for f in cfiles if f != folder + ".bin"]
        L += [f'if exist "{d}\\{f}" del /F "{d}\\{f}"' for f in rest]
        if any(f.startswith("ICONS\\") for f in cfiles):
            L += [f'rd "{d}\\ICONS"']
        L += [f'rd "{d}"']
        leftovers.extend((d, f) for f in rest)
    L += [f'dir "{PROG}" > "{o}Y2_PROG_AFTER.TXT"']
    for d, f in leftovers:
        L += [f'if exist "{d}\\{f}" goto file_left']
    names = ", ".join(folder for folder, _ in checked)
    L += _outcome("removed", f"REMOVED: {names} (no listed file left)", "Y")
    L += _outcome("bin_left", "NOT REMOVED: a descriptor could not be deleted", "Y")
    L += _outcome("file_left", "PARTIAL: descriptors deleted (not loaded at next start), a file is in use; restart and run again", "Y")
    L += [":done"] + collect_lines("Y") + [f'ECHO Y_DONE > "{o}Y_DONE.TXT"']
    return "\r\n".join(L) + "\r\n"


# Prepared (NOT executed on device, NO stick written): removes active HelloApp 0.2 (PLUG_Hello2) and obsolete 0.1 leftovers
# (PLUG_HelloApp). Build tree only when explicitly approved: `autolaunch.py remove-hello2 CMD.EXE OUTDIR`.
HELLO2_AND_01_TARGETS = [
    ("PLUG_Hello2", ["Hello2App.dll", "ICONS\\Hello.png", "ICONS\\Hello_Disabled.png",
                     "ICONS\\Hello_MainImageDisabled.png", "PLUG_Hello2.bin"]),
    ("PLUG_HelloApp", ["HelloApp.dll", "ICONS\\Hello.png", "ICONS\\Hello_Disabled.png",
                       "ICONS\\Hello_MainImageDisabled.png", "PLUG_HelloApp.bin"]),
]
REMOVE_HELLO2_ALL_CMD = plugin_remove_multi_cmd(HELLO2_AND_01_TARGETS)


def script_tree(cmd_exe, out, name, script):
    """Stick tree: AutoLaunch\\CMD.EXE + <name>.cmd + Autolaunch.txt, T\\ (collection) and \\uconnectlogs\\."""
    data = Path(cmd_exe).read_bytes()
    d = digest(data)
    if d != CMD_12X:
        raise SystemExit("CMD.EXE digest mismatch")
    al = Path(out) / "AutoLaunch"
    (al / "T").mkdir(parents=True)
    (al / "T" / "README.TXT").write_bytes(b"collected traces and listings\r\n")
    (al / "CMD.EXE").write_bytes(data)
    (al / f"{name}.cmd").write_bytes(script.encode("ascii"))
    l = line(d, 1, "\\Hard Disk\\AutoLaunch\\CMD.EXE", f'/C "\\Hard Disk\\AutoLaunch\\{name}.cmd"')
    (al / "Autolaunch.txt").write_bytes((l + "\r\n").encode("ascii"))
    (Path(out) / "uconnectlogs").mkdir()
    (Path(out) / "uconnectlogs" / "README.TXT").write_bytes(b"host ULogger snapshot target\r\n")
    return l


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
    elif cmd == "install":   # install CMD.EXE PLUG_DIR OUTDIR
        for l in install_tree(sys.argv[2], sys.argv[3], Path(sys.argv[4])):
            print(l)
    elif cmd == "install2":  # install2 CMD.EXE PLUG_DIR OUTDIR
        for l in install2_tree(sys.argv[2], sys.argv[3], Path(sys.argv[4])):
            print(l)
    elif cmd == "install3":  # install3 CMD.EXE HELLO2APP_DLL PLUG_DIR OUTDIR
        for l in install3_tree(sys.argv[2], sys.argv[3], sys.argv[4], Path(sys.argv[5])):
            print(l)
    elif cmd == "logs":      # logs CMD.EXE OUTDIR
        for l in logs_tree(sys.argv[2], Path(sys.argv[3])):
            print(l)
    elif cmd == "remove":    # remove CMD.EXE OUTDIR
        for l in remove_tree(sys.argv[2], Path(sys.argv[3])):
            print(l)
    elif cmd == "remove-hello2":  # remove-hello2 CMD.EXE OUTDIR (prepares script tree only; never touches a USB stick)
        print(script_tree(sys.argv[2], Path(sys.argv[3]), "remove_hello2", REMOVE_HELLO2_ALL_CMD))
    elif cmd == "probe":
        for l in probe_tree(sys.argv[2], Path(sys.argv[3])):
            print(l)


if __name__ == "__main__":
    main()
