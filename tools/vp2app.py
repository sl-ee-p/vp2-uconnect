#!/usr/bin/env python3
"""VP2Media, or with --drive VP2Drive (docs/65), in the factory APPS menu (docs/59 A3, docs/61 §4) through the phone-stick: src/AppReg/AppReg.exe does the work on the unit.

  vp2app.py read                 live registry of the app manager → log (nothing on the unit is written)
  vp2app.py install | update     builds the app and installs it, or replaces the files of an installed one
  vp2app.py remove               takes out our keys and our folder
  vp2app.py live-manual          Uconnect LIVE no longer starts with the unit (it opens from APPS as before); live-auto = as the factory has it
  vp2app.py tree MODE OUT        only build the stick tree
  vp2app.py --drive MODE         the same for VP2Drive (read, install, update, remove)

install, update and remove write to the unit. They refuse until docs/01 rule 5 carries the owner's lift for that app;
live-manual and live-auto change one value of the factory's and need their own lift (docs/61 §5).
"""
import argparse
import datetime
import re
import shutil
import subprocess
import sys
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
sys.path.insert(0, str(ROOT / "tools" / "s2"))
import autolaunch as al  # noqa: E402
import build_drive_app  # noqa: E402
import build_media_app  # noqa: E402
import vp2shot  # noqa: E402

SRC = ROOT / "src" / "AppReg" / "AppReg.cs"
RULES = ROOT / "docs" / "01-status.md"
LIFT = re.compile(r"\*Lifted by the owner on \d{4}-\d\d-\d\d for the app \*\*VP2Media\*\*")
DRIVE_LIFT = re.compile(r"\*Lifted by the owner on \d{4}-\d\d-\d\d for the app \*\*VP2Drive\*\*")      # carries all its places at once
# the second approval (docs/61 §4.1): the manifest under our application key, and our section in the saved file on removal
EXTENDED = re.compile(r"\*Extended by the owner on \d{4}-\d\d-\d\d\*")
# one value of Uconnect LIVE's (docs/61 §5)
LIVE_LIFT = re.compile(r"\*Lifted by the owner on \d{4}-\d\d-\d\d for the \*\*start of Uconnect LIVE\*\*")
MODES = ("read", "install", "update", "remove", "live-manual", "live-auto")
WAIT = {"read": 45, "install": 200, "update": 200, "remove": 90, "live-manual": 45, "live-auto": 45}     # longer than the EXE's own watchdog (150 s) where it writes


def lifted(mode, drive=False):
    text = RULES.read_text()
    if drive:
        return bool(DRIVE_LIFT.search(text)) and not mode.startswith("live-")
    if mode.startswith("live-"):
        return bool(LIVE_LIFT.search(text))
    return bool(LIFT.search(text) and EXTENDED.search(text))


def tree(mode, out, drive=False):
    out = Path(out)
    payload = f' "{vp2shot.S[:-2]}\\PAYLOAD"' if mode in ("install", "update") else ""
    al.script_tree(vp2shot.CMD_EXE, out, "run", vp2shot.run_cmd("AppReg.exe", mode + payload))
    a = out / "AutoLaunch"
    (a / "S").mkdir()
    (a / "S" / "README.TXT").write_bytes(b"output target\r\n")
    vp2shot.build_exe(a / "AppReg.exe", SRC, defines=("VP2DRIVE",) if drive else ())
    if payload:
        with_app = (build_drive_app if drive else build_media_app).build(out.parent / (out.name + "-app"))
        shutil.copytree(with_app, a / "PAYLOAD")
    return out


def run(mode, drive=False):
    if mode != "read" and not lifted(mode, drive):
        sys.exit("docs/01 rule 5 has no complete owner's lift for this: nothing done (texts: docs/61 §4.1 and §5)")
    if drive and mode in ("update", "remove"):      # its files are locked while it runs, and starting LIVE does not close it (category 2)
        out = vp2shot.proc("stop-drive", 0)
        log = out / "AutoLaunch" / "S" / "PROC_LOG.TXT"
        if not log.exists() or "end rc=0" not in log.read_text(errors="replace"):
            sys.exit("VP2Drive did not close: nothing done")
    stamp = f"{datetime.datetime.now():%Y%m%d-%H%M%S}"
    t = tree(mode, vp2shot.RESEARCH / "sticks" / f"{stamp}-app-{mode}", drive)
    vp2shot.stick("cycle", str(t))
    time.sleep(WAIT[mode])
    out = vp2shot.RESEARCH / "readback" / f"{stamp}-app-{mode}"
    vp2shot.stick("pull", str(out))
    log = out / "AutoLaunch" / "S" / "APPREG_LOG.TXT"
    print(log.read_text(encoding="utf-8-sig", errors="replace") if log.exists() else "APPREG_LOG.TXT MISSING")
    trace = log.with_name("DriveTrace.txt" if drive else "MediaTrace.txt")
    if trace.exists():
        print(f"== {trace.name}:\n" + trace.read_text(encoding="utf-8-sig", errors="replace"))
    for notes in (log.with_name("Wear.txt"), log.with_name("WearNow.txt"), log.with_name("SavedTracks.txt")):
        if notes.exists():
            print(f"== {notes.name}:\n" + notes.read_text(encoding="utf-8-sig", errors="replace").strip())


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--drive", action="store_true", help="VP2Drive instead of VP2Media")
    sp = ap.add_subparsers(dest="cmd", required=True)
    for m in MODES:
        sp.add_parser(m)
    p = sp.add_parser("tree")
    p.add_argument("mode", choices=MODES)
    p.add_argument("out")
    a = ap.parse_args()
    if a.cmd == "tree":
        print(tree(a.mode, a.out, a.drive))
    else:
        run(a.cmd, a.drive)


if __name__ == "__main__":
    main()
