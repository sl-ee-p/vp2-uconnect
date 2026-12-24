#!/usr/bin/env python3
"""vp2shot: screenshot of the VP2 screen through the phone-stick (src/ScreenShot, tools/vp2stick.py).

  vp2shot.py tree OUT [--count N] [--interval MS]   build Shot.exe and a stick tree (AutoLaunch\\shot.cmd)
  vp2shot.py take [--count N] [--interval MS] [--wait S]
                                                    tree → phone image → attach → wait → pull → PNGs

Read-only on the unit: CMD.EXE runs Shot.exe, which writes only to \\Hard Disk\\AutoLaunch\\S (the stick).
Needs the unit on and the phone set up as in tools/vp2stick.py (ANDROID_SERIAL).
"""
import argparse
import datetime
import subprocess
import sys
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools" / "s2"))
import autolaunch as al  # noqa: E402

RESEARCH = Path.home() / "research" / "vp2"
CMD_EXE = RESEARCH / "stick-probe" / "AutoLaunch" / "CMD.EXE"
MSCORLIB = RESEARCH / "phaseZ" / "refs" / "GAC_MSCORLIB_V3_5_0_0_CNEUTRAL_1.DLL"
SRC = ROOT / "src" / "ScreenShot" / "Shot.cs"
S = "\\Hard Disk\\AutoLaunch\\S"


def shot_cmd(count, interval):
    return "\r\n".join([
        "@echo off",
        f'ECHO S_START > "{S}\\S0_START.TXT"',
        f'"\\Hard Disk\\AutoLaunch\\Shot.exe" "{S}" {int(count)} {int(interval)} > "{S}\\S1_OUT.TXT"',
        f'dir "{S}" > "{S}\\S8_DIR.TXT"',
        f'ECHO S_DONE > "{S}\\S9_DONE.TXT"']) + "\r\n"


def build_exe(out):
    r = subprocess.run(["mcs", "-noconfig", "-nostdlib+", "-target:exe", "-optimize+", f"-out:{out}",
                        f"-reference:{MSCORLIB}", str(SRC)], capture_output=True, text=True)
    if r.returncode:
        sys.exit("mcs failed:\n" + r.stdout + r.stderr)


def tree(out, count, interval):
    out = Path(out)
    al.script_tree(CMD_EXE, out, "shot", shot_cmd(count, interval))
    (out / "AutoLaunch" / "S").mkdir()
    (out / "AutoLaunch" / "S" / "README.TXT").write_bytes(b"screenshot target\r\n")
    build_exe(out / "AutoLaunch" / "Shot.exe")
    return out


def stick(*args):
    subprocess.run([sys.executable, str(ROOT / "tools" / "vp2stick.py")] + list(args), check=True)


def take(count, interval, wait):
    stamp = f"{datetime.datetime.now():%Y%m%d-%H%M%S}"
    t = tree(RESEARCH / "sticks" / f"{stamp}-shot", count, interval)
    stick("cycle", str(t))
    time.sleep(wait)
    out = RESEARCH / "readback" / f"{stamp}-shot"
    stick("pull", str(out))
    s = out / "AutoLaunch" / "S"
    for f in ("S9_DONE.TXT", "SHOT_LOG.TXT", "S1_OUT.TXT"):
        p = s / f
        print(f"== {f}: " + (p.read_text(errors="replace").strip() if p.exists() else "MISSING"))
    bmps = sorted(s.glob("SHOT_*.BMP"))
    if bmps:
        subprocess.run([sys.executable, str(ROOT / "tools" / "bmp2png.py")] + [str(b) for b in bmps], check=True)
    return out


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sp = ap.add_subparsers(dest="cmd", required=True)
    for c in ("tree", "take"):
        p = sp.add_parser(c)
        if c == "tree":
            p.add_argument("out")
        p.add_argument("--count", type=int, default=1)
        p.add_argument("--interval", type=int, default=1000)
        if c == "take":
            p.add_argument("--wait", type=int, default=25)
    a = ap.parse_args()
    if a.cmd == "tree":
        print(tree(a.out, a.count, a.interval))
    else:
        take(a.count, a.interval, a.wait)


if __name__ == "__main__":
    main()
