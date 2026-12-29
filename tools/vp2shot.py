#!/usr/bin/env python3
"""vp2shot: screenshot of the VP2 screen through the phone-stick (src/ScreenShot, tools/vp2stick.py).

  vp2shot.py tree OUT [--count N] [--interval MS]   build Shot.exe and a stick tree (AutoLaunch\\shot.cmd)
  vp2shot.py take [--count N] [--interval MS] [--wait S]
                                                    tree → phone image → attach → wait → pull → PNGs
  vp2shot.py erg read KEYS [LEN] | write KEY HEX OLD   src/ErgTool/Erg.exe: Embedded Registry via ERG1:
  vp2shot.py drive STEP...                          src/Drive/Drive.exe: shot | key:HH | tap:X,Y | wait:MS | load:MS |
                                                    react:HH or X,Y | threads | files in one launch (docs/56)
  vp2shot.py net STEP... [--wait S]                src/NetProbe/Net.exe: ips | get:PATH | bench:N | wait:MS, HTTP to
                                                    192.168.1.1:80 over PCF (needs the phone's guarded answering)
  vp2shot.py nav SECONDS [--it] [--wait S]         src/NavProbe/NavProbe.exe: NavLink v1 client (navlink/core) polling the
                                                    phone over PCF (needs guarded answering with answerNav=on)
  vp2shot.py svc STEP... [--wait S] [--music]       src/SvcProbe/Svc.exe: READ-ONLY factory radio/media/audio reads
                                                    (audio | radio | lists | media:TYPE | meta:TYPE |
                                                    listen:audio|TYPE:S | evmeta:TYPE:S | wait:MS), docs/57 R1-R1c; --music adds
                                                    test MP3s; rehearse new calls first (test_svc_probe.py)
  vp2shot.py act STEP... --first DRIVE_STEPS        src/ActProbe/Act.exe: COMMANDS (state | watch:S | wait:MS | pause | play |
                                                    next | previous | bluetooth), docs/57 R2; one new command per run
  vp2shot.py car STEP... [--wait S] [--first ...]   src/CarProbe/Car.exe: READ-ONLY car signals (net | read:N,N | rec:S:MS:N,N |
                                                    wait:MS), docs/65; numbers and meaning: tools/car_signals.py
  vp2shot.py car STEP... --leave [--first ...]      for a drive: ends as soon as the stick is attached, the unit records on its own
  vp2shot.py car-fetch                              afterwards, phone in the Wi-Fi again: pulls that recording; refuses before its time is over
  vp2shot.py regs [--wait S]                        docs/59 A1, read-only: AppManager .reg files + app listings
  vp2shot.py media SECONDS [--wait S] [--steps ...] [--music] [--reverse] docs/59 A2: VP2Media.exe unregistered from the stick for SECONDS;
                                                    it starts Drive.exe (--steps, default two shots) for screenshots
  vp2shot.py demo SECONDS [--events | --reverse] [--wait S] [--steps ...]  docs/65 D6: VP2Drive.exe, the driving data screen, from the stick with a SIMULATED drive;
                                                    the car is not asked anything. --events: the engine gets warm at 20 s, a hot turbo parks at 36 s (docs/70 §6);
                                                    --reverse: the parking radar, R at 24 s and again at 62 s (docs/71)
  vp2shot.py bench                                  docs/59 §12: the app from the stick, timing images, texts, rectangles and repaints
  vp2shot.py fb                                     src/FrameGrab/Fb.exe: read the HMI's CAFE frame buffers → PNG
  vp2shot.py tap selftest                           src/TapTool/Tap.exe: injects one tap into its own probe window only
  vp2shot.py proc list|restart-live|stop-drive [--watch S]     src/ProcTool/Proc.exe the same way: process/window list, or
                                                    the guarded Uconnect LIVE restart (only UConnectApp.exe)

Shot.exe and `proc list` are read-only on the unit: they write only to \\Hard Disk\\AutoLaunch\\S (the stick).
`proc restart-live` stops UConnectApp.exe (WM_CLOSE, then TerminateProcess after 20 s) and changes nothing else.
Needs the unit on and the phone set up as in tools/vp2stick.py (ANDROID_SERIAL).
"""
import argparse
import datetime
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools" / "s2"))
import autolaunch as al  # noqa: E402

RESEARCH = Path.home() / "research" / "vp2"
PENDING = RESEARCH / "PENDING_RECORDING.json"     # `car --leave`: recorded, still on the phone
CMD_EXE = RESEARCH / "stick-probe" / "AutoLaunch" / "CMD.EXE"
MSCORLIB = RESEARCH / "phaseZ" / "refs" / "GAC_MSCORLIB_V3_5_0_0_CNEUTRAL_1.DLL"
CF_SYSTEM = RESEARCH / "phaseZ" / "refs" / "GAC_SYSTEM_V3_5_0_0_CNEUTRAL_1.DLL"
NET_SRC = ROOT / "src" / "NetProbe" / "Net.cs"
NAV_SRCS = [ROOT / "src" / "NavProbe" / "NavProbe.cs", ROOT / "src" / "NavProbe" / "PcfHttp.cs"] + sorted((ROOT / "navlink" / "core").glob("*.cs"))
SVC_SRC = ROOT / "src" / "SvcProbe" / "Svc.cs"
SVC_REFS = [RESEARCH / "phaseZ" / "refs" / f"GAC_CONTINENTAL.{n}_V1_0_0_0_CNEUTRAL_1.DLL" for n in ("BROADCAST", "MEDIA", "AUDIO")]
MAINS = {"Drive.exe": "Vp2Drive.Drive", "NavProbe.exe": "Vp2Nav.NavProbe", "UnitMedia.exe": "Vp2AppReg.AppReg", "UnitDrive.exe": "Vp2AppReg.AppReg"}
ACT_SRC = ROOT / "src" / "ActProbe" / "Act.cs"
ACT_COMMANDS = ("pause", "play", "next", "previous", "bluetooth")
ACT_PROVEN = set(ACT_COMMANDS)      # commands that have run on the unit (docs/03); every other one: one per run, after all others (docs/01 rule 9)
CAR_SRC = ROOT / "src" / "CarProbe" / "Car.cs"
CAR_REFS = [RESEARCH / "phaseZ" / "refs" / "GAC_CONTINENTAL.VEHICLEBUS_V1_0_0_0_CNEUTRAL_1.DLL"]
CAR_PROVEN = {"net", "read"}    # kinds of car step that have run on the unit (docs/03); a new one: alone of its kind and last in the list (docs/01 rule 9)
SRC = ROOT / "src" / "ScreenShot" / "Shot.cs"
PROC_SRC = ROOT / "src" / "ProcTool" / "Proc.cs"
TAP_SRC = ROOT / "src" / "TapTool" / "Tap.cs"
FB_SRC = ROOT / "src" / "FrameGrab" / "Fb.cs"
ERG_SRC = ROOT / "src" / "ErgTool" / "Erg.cs"
DRIVE_SRCS = [ROOT / "src" / "Drive" / "Drive.cs", ROOT / "src" / "Drive" / "Load.cs", ROOT / "src" / "Drive" / "React.cs", FB_SRC, TAP_SRC]
WATCHDOG = ROOT / "src" / "Common" / "Watchdog.cs"
S = "\\Hard Disk\\AutoLaunch\\S"


def run_cmd(exe, args):
    return "\r\n".join([
        "@echo off",
        f'ECHO S_START > "{S}\\S0_START.TXT"',
        f'"\\Hard Disk\\AutoLaunch\\{exe}" "{S}" {args} > "{S}\\S1_OUT.TXT"',
        f'dir "{S}" > "{S}\\S8_DIR.TXT"',
        f'ECHO S_DONE > "{S}\\S9_DONE.TXT"']) + "\r\n"


def build_exe(out, src=SRC, refs=(), defines=()):
    srcs = [str(x) for x in (src if isinstance(src, list) else [src])]
    main = [f"-main:{MAINS[Path(out).name]}"] if isinstance(src, list) else []
    r = subprocess.run(["mcs", "-noconfig", "-nostdlib+", "-target:exe", "-optimize+", *[f"-define:{d}" for d in defines], f"-out:{out}",
                        f"-reference:{MSCORLIB}"] + [f"-reference:{r}" for r in refs] + main + srcs + [str(WATCHDOG)], capture_output=True, text=True)
    if r.returncode:
        sys.exit("mcs failed:\n" + r.stdout + r.stderr)


def tree(out, count, interval, exe="Shot.exe", src=SRC, args=None, refs=()):
    out = Path(out)
    al.script_tree(CMD_EXE, out, "run", run_cmd(exe, args or f"{int(count)} {int(interval)}"))
    (out / "AutoLaunch" / "S").mkdir()
    (out / "AutoLaunch" / "S" / "README.TXT").write_bytes(b"output target\r\n")
    build_exe(out / "AutoLaunch" / exe, src, refs)
    return out


def stick(*args):
    if args[0] == "cycle" and PENDING.exists():      # a new image would replace the one with the recording
        sys.exit(f"a recording is still on the phone: vp2shot.py car-fetch first\n{PENDING.read_text()}")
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


def fb():
    stamp = f"{datetime.datetime.now():%Y%m%d-%H%M%S}"
    t = tree(RESEARCH / "sticks" / f"{stamp}-fb", 0, 0, "Fb.exe", FB_SRC, "")
    stick("cycle", str(t))
    time.sleep(260)
    out = RESEARCH / "readback" / f"{stamp}-fb"
    stick("pull", str(out))
    s = out / "AutoLaunch" / "S"
    for f in ("S9_DONE.TXT", "FB_LOG.TXT"):
        p = s / f
        print(f"== {f}:\n" + (p.read_text(errors="replace").strip() if p.exists() else "MISSING"))
    if list(s.glob("BLK_*.RAW")):
        subprocess.run([sys.executable, str(ROOT / "tools" / "fb2png.py"), str(s)], check=True)
    return out


def erg(args):
    stamp = f"{datetime.datetime.now():%Y%m%d-%H%M%S}"
    t = tree(RESEARCH / "sticks" / f"{stamp}-erg", 0, 0, "Erg.exe", ERG_SRC, " ".join(args))
    stick("cycle", str(t))
    time.sleep(25)
    out = RESEARCH / "readback" / f"{stamp}-erg"
    stick("pull", str(out))
    for f in ("S9_DONE.TXT", "ERG_LOG.TXT"):
        p = out / "AutoLaunch" / "S" / f
        print(f"== {f}:\n" + (p.read_text(errors="replace").strip() if p.exists() else "MISSING"))
    return out


def least_wait(steps, wait):
    """Seconds before the stick may be pulled: never less than the steps take (2026-12-25: 60 s for a 75 s list, Drive.exe was cut off).
    A `restart` step still needs its own --wait for the boot."""
    ms = 0
    for s in steps:
        head, last = s.split(":")[0], s.split(":")[-1]
        if last.isdigit() and head in ("wait", "load"):
            ms += int(last)
        elif last.isdigit() and head in ("watch", "listen", "evmeta"):
            ms += int(last) * 1000
        elif head == "rec":
            ms += int(s.split(":")[1]) * 1000
        elif head == "react":
            ms += 9000
    return max(wait, ms // 1000 + 2 * len(steps) + 30)


def hold(seconds, early):
    """The stick stays in for so long; early: or until its script has come to the end, for somebody who sits in the car."""
    if not early:
        time.sleep(seconds)
        return
    import vp2stick
    end = time.time() + seconds
    while time.time() < end and not vp2stick.done(os.environ.get("ANDROID_SERIAL")):
        time.sleep(3)


def drive(steps, wait, music=False, early=False):
    stamp = f"{datetime.datetime.now():%Y%m%d-%H%M%S}"
    t = tree(RESEARCH / "sticks" / f"{stamp}-drive", 0, 0, "Drive.exe", DRIVE_SRCS, "@STEPS.TXT")
    (t / "AutoLaunch" / "S" / "STEPS.TXT").write_text("\r\n".join(steps) + "\r\n")
    if music:
        import make_test_music
        make_test_music.make(t / "MUSIC")
    stick("cycle", str(t))
    hold(least_wait(steps, wait), early)
    out = RESEARCH / "readback" / f"{stamp}-drive"
    stick("pull", str(out))
    s = out / "AutoLaunch" / "S"
    for f in ("S9_DONE.TXT", "DRIVE_LOG.TXT"):
        p = s / f
        print(f"== {f}:\n" + (p.read_text(errors="replace").strip() if p.exists() else "MISSING"))
    subprocess.run([sys.executable, str(ROOT / "tools" / "fb2png.py"), str(s)], check=True)
    return out


def net(steps, wait):
    stamp = f"{datetime.datetime.now():%Y%m%d-%H%M%S}"
    t = tree(RESEARCH / "sticks" / f"{stamp}-net", 0, 0, "Net.exe", NET_SRC, "@NET.TXT", refs=[CF_SYSTEM])
    (t / "AutoLaunch" / "S" / "NET.TXT").write_text("\r\n".join(steps) + "\r\n")
    stick("cycle", str(t))
    time.sleep(wait)
    out = RESEARCH / "readback" / f"{stamp}-net"
    stick("pull", str(out))
    s = out / "AutoLaunch" / "S"
    for f in ("S9_DONE.TXT", "NET_LOG.TXT", "S1_OUT.TXT"):
        p = s / f
        print(f"== {f}:\n" + (p.read_text(errors="replace").strip() if p.exists() else "MISSING"))
    return out


def nav(seconds, it, wait):
    stamp = f"{datetime.datetime.now():%Y%m%d-%H%M%S}"
    t = tree(RESEARCH / "sticks" / f"{stamp}-nav", 0, 0, "NavProbe.exe", NAV_SRCS, f"{int(seconds)}" + (" it" if it else ""),
             refs=[CF_SYSTEM])
    stick("cycle", str(t))
    time.sleep(wait or seconds + 60)
    out = RESEARCH / "readback" / f"{stamp}-nav"
    stick("pull", str(out))
    s = out / "AutoLaunch" / "S"
    for f in ("S9_DONE.TXT", "NAV_LOG.TXT", "S1_OUT.TXT"):
        p = s / f
        print(f"== {f}:\n" + (p.read_text(errors="replace").strip() if p.exists() else "MISSING"))
    return out


def svc(steps, wait, music=False, first=None):
    return service_stick("Svc", SVC_SRC, steps, wait, music, first)


def check_act(steps):
    """docs/01 rule 9 for commands: known steps only, at most one command that is new on the unit, and it is the last command."""
    bad = [s for s in steps if s not in ACT_COMMANDS and s != "state" and not (s.split(":")[0] in ("wait", "watch") and s.split(":")[-1].isdigit())]
    if bad:
        sys.exit(f"unknown act steps: {bad}")
    sent = [s for s in steps if s in ACT_COMMANDS]
    new = [s for s in sent if s not in ACT_PROVEN]
    if len(new) > 1 or (new and sent[-1] != new[0]):
        sys.exit(f"one new command per run, after every other command: {new}")


def act(steps, wait, music=False, first=None):
    check_act(steps)
    return service_stick("Act", ACT_SRC, steps, wait, music, first)


def check_car(steps):
    """docs/01 rule 9 for the car's signals: known steps, `net` before any read, one new kind of call per run and that one last."""
    bad = [s for s in steps if not re.fullmatch(r"net|wait:\d+|read:\d+(,\d+)*|rec:\d+:\d+:\d+(,\d+)*", s)]
    if bad:
        sys.exit(f"unknown car steps: {bad}")
    calls = [s for s in steps if not s.startswith("wait")]
    if not calls or calls[0] != "net":
        sys.exit("the first car step must be net")
    new = [s for s in calls if ("net" if s == "net" else "read") not in CAR_PROVEN]
    if len(new) > 1 or (new and (calls[-1] != new[0] or "," in new[0] or new[0].startswith("rec"))):
        sys.exit(f"one new call per run, last in the list, and the first read of one signal only: {new}")


def car(steps, wait, first=None, leave=False, early=False):
    check_car(steps)
    out = service_stick("Car", CAR_SRC, steps, wait, False, first, CAR_REFS, leave, early)
    return out if leave else car_report(out)


def car_report(out):
    import car_signals
    print("== signals:\n" + "\n".join(car_signals.report(out)))
    return out


def car_fetch(now=None):
    """The recording of a drive (`car --leave`). Pulled before its end the stick would be taken from a running EXE (docs/58)."""
    if not PENDING.exists():
        sys.exit("no recording is waiting")
    p = json.loads(PENDING.read_text())
    left = p["not_before"] - (time.time() if now is None else now)
    if left > 0:
        sys.exit(f"the recording may still run: {left / 60:.1f} more minutes")
    out = collect(RESEARCH / "readback" / p["name"], "CAR")
    PENDING.unlink()
    return car_report(out)


def service_stick(name, src, steps, wait, music, first, refs=SVC_REFS, leave=False, early=False):
    low, up = name.lower(), name.upper()
    stamp = f"{datetime.datetime.now():%Y%m%d-%H%M%S}"
    t = tree(RESEARCH / "sticks" / f"{stamp}-{low}", 0, 0, f"{name}.exe", src, f"@{up}.TXT", refs=refs)
    if music:  # R1b: a real USB track to read (the unit may start playing it on attach; owner's go 2026-12-25)
        import make_test_music
        make_test_music.make(t / "MUSIC")
    (t / "AutoLaunch" / "S" / f"{up}.TXT").write_text("\r\n".join(steps) + "\r\n")
    if first:  # Drive.exe before the probe in the same stick session: an attach makes the unit leave Bluetooth, keys bring it back
        build_exe(t / "AutoLaunch" / "Drive.exe", DRIVE_SRCS)
        (t / "AutoLaunch" / "S" / "STEPS.TXT").write_text("\r\n".join(first) + "\r\n")
        cmd = t / "AutoLaunch" / "run.cmd"
        lines = cmd.read_bytes().decode().split("\r\n")
        cmd.write_bytes("\r\n".join(lines[:2] + [f'"\\Hard Disk\\AutoLaunch\\Drive.exe" "{S}" @STEPS.TXT > "{S}\\S1_DRIVE.TXT"'] + lines[2:]).encode())
    out = RESEARCH / "readback" / f"{stamp}-{low}"
    stick("cycle", str(t))
    seconds = least_wait(steps + (first or []), wait)
    if leave:
        PENDING.write_text(json.dumps({"name": out.name, "not_before": time.time() + seconds}))
        print(f"the unit records on its own; car-fetch from {datetime.datetime.now() + datetime.timedelta(seconds=seconds):%H:%M:%S} on")
        return out
    hold(seconds, early)
    return collect(out, up)


def collect(out, up):
    stick("pull", str(out))
    s = out / "AutoLaunch" / "S"
    for f in ("S9_DONE.TXT", f"{up}_LOG.TXT", "S1_OUT.TXT"):
        p = s / f
        print(f"== {f}:\n" + (p.read_text(errors="replace").strip() if p.exists() else "MISSING"))
    return out


def bench(wait):
    """docs/59 §12: the app from the stick with src/MediaApp/bench/, on the background in several file formats."""
    import build_media_app
    src = build_media_app.COFANO / "night" / "background.png"

    def prepare(tree):
        build_media_app.compile_exe(tree / "VP2Media.exe", [build_media_app.BENCH])
        for name, args in (("a_rgb.png", ["-pix_fmt", "rgb24"]), ("b_rgba.png", ["-pix_fmt", "rgba"]), ("c_24.bmp", ["-pix_fmt", "bgr24"]),
                           ("d_565.bmp", ["-pix_fmt", "rgb565le"]), ("e_32.bmp", ["-pix_fmt", "bgra"])):
            subprocess.run(["ffmpeg", "-loglevel", "error", "-y", "-i", str(src), *args, str(tree / "ICONS" / f"bench_{name}")], check=True)
        shutil.copy(build_media_app.COFANO / "night" / "btn_play_normal.png", tree / "ICONS" / "bench_f_button.png")
    return media_probe(70, wait, ["wait:40000", "shot"], prepare=prepare)


def media_probe(seconds, wait, steps, music=False, prepare=None, reverse=False):
    """docs/59 A2: VP2Media.exe from the stick, unregistered, for SECONDS; it starts Drive.exe for screenshots. reverse: its made-up car reverses, as in demo --reverse."""
    import build_media_app
    stamp = f"{datetime.datetime.now():%Y%m%d-%H%M%S}"
    t = RESEARCH / "sticks" / f"{stamp}-media"
    al.script_tree(CMD_EXE, t, "run", run_cmd("VP2Media.exe", f"probe {int(seconds)} drive"))
    (t / "AutoLaunch" / "S").mkdir()
    (t / "AutoLaunch" / "S" / "README.TXT").write_bytes(b"output target\r\n")
    build_exe(t / "AutoLaunch" / "Drive.exe", DRIVE_SRCS)
    app = build_media_app.build(RESEARCH / "apps" / f"stick-{stamp}")
    if reverse:
        build_media_app.compile_exe(t / "AutoLaunch" / "VP2Media.exe", ("VP2_DEMO_REVERSE",))
    else:
        shutil.copy(app / "VP2Media.exe", t / "AutoLaunch" / "VP2Media.exe")
    shutil.copytree(app / "ICONS", t / "AutoLaunch" / "ICONS")
    if prepare:
        prepare(t / "AutoLaunch")
    if music:
        import make_test_music
        make_test_music.make(t / "MUSIC")
    (t / "AutoLaunch" / "S" / "STEPS.TXT").write_text("\r\n".join(steps) + "\r\n")
    stick("cycle", str(t))
    time.sleep(max(least_wait(steps, wait), int(seconds) + 30))
    out = RESEARCH / "readback" / f"{stamp}-media"
    stick("pull", str(out))
    s = out / "AutoLaunch" / "S"
    for f in ("S9_DONE.TXT", "MEDIA_LOG.TXT", "DRIVE_LOG.TXT"):
        p = s / f
        print(f"== {f}:\n" + (p.read_text(errors="replace").strip() if p.exists() else "MISSING"))
    if list(s.glob("BLK_*.RAW")) or list(s.glob("SHOT_*")):
        subprocess.run([sys.executable, str(ROOT / "tools" / "fb2png.py"), str(s)], check=False)
    return out


def demo_tree(t, seconds, steps, events=False, reverse=False):
    import build_drive_app
    al.script_tree(CMD_EXE, t, "run", run_cmd("VP2Drive.exe", f"probe {int(seconds)} demo drive" + (" events" if events else "")))
    a = t / "AutoLaunch"
    (a / "S").mkdir()
    (a / "S" / "README.TXT").write_bytes(b"output target\r\n")
    (a / "S" / "STEPS.TXT").write_text("\r\n".join(steps) + "\r\n")
    build_exe(a / "Drive.exe", DRIVE_SRCS)
    with tempfile.TemporaryDirectory() as tmp:
        prog = build_drive_app.build(tmp, ("VP2_DEMO_REVERSE",) if reverse else ())
        shutil.copy(prog / "VP2Drive.exe", a / "VP2Drive.exe")
        shutil.copytree(prog / "ICONS", a / "ICONS")
    return t


def demo(seconds, wait, steps, events=False, reverse=False):
    """docs/65 D6: how the driving data screen looks and what it costs on the unit, with made-up values and nothing installed."""
    stamp = f"{datetime.datetime.now():%Y%m%d-%H%M%S}"
    stick("cycle", str(demo_tree(RESEARCH / "sticks" / f"{stamp}-demo", seconds, steps, events, reverse)))
    time.sleep(max(least_wait(steps, wait), int(seconds) + 60))       # longer than the EXE's own watchdog
    out = RESEARCH / "readback" / f"{stamp}-demo"
    stick("pull", str(out))
    s = out / "AutoLaunch" / "S"
    for f in ("S9_DONE.TXT", "VP2DRIVE_LOG.TXT", "DRIVE_LOG.TXT"):
        p = s / f
        print(f"== {f}:\n" + (p.read_text(errors="replace").strip() if p.exists() else "MISSING"))
    subprocess.run([sys.executable, str(ROOT / "tools" / "fb2png.py"), str(s)], check=False)
    return out


def regs(wait):
    """docs/59 A1 (read-only): AppManager's .reg files and the app folder listings onto the stick, then pulled."""
    stamp = f"{datetime.datetime.now():%Y%m%d-%H%M%S}"
    t = RESEARCH / "sticks" / f"{stamp}-regs"
    al.script_tree(CMD_EXE, t, "regs", al.appmgr_regs_cmd())
    stick("cycle", str(t))
    time.sleep(wait)
    out = RESEARCH / "readback" / f"{stamp}-regs"
    stick("pull", str(out))
    a = out / "AutoLaunch"
    print("== R9_DONE.TXT: " + ((a / "R9_DONE.TXT").read_text(errors="replace").strip() if (a / "R9_DONE.TXT").exists() else "MISSING"))
    for f in sorted((a / "T").glob("*")):
        print(f"  {f.name} {f.stat().st_size} B")
    print("NOTE: .reg files may hold the VIN/BT names: keep them in ~/research, never in the repo")
    return out


def tap_selftest():
    stamp = f"{datetime.datetime.now():%Y%m%d-%H%M%S}"
    t = tree(RESEARCH / "sticks" / f"{stamp}-tap-selftest", 0, 0, "Tap.exe", TAP_SRC, "selftest")
    stick("cycle", str(t))
    time.sleep(25)
    out = RESEARCH / "readback" / f"{stamp}-tap-selftest"
    stick("pull", str(out))
    for f in ("S9_DONE.TXT", "TAP_LOG.TXT"):
        p = out / "AutoLaunch" / "S" / f
        print(f"== {f}:\n" + (p.read_text(errors="replace").strip() if p.exists() else "MISSING"))
    return out


def proc(cmd, watch):
    args = f"restart-live {int(watch)}" if cmd == "restart-live" else cmd
    wait = int(watch) + 60 if cmd == "restart-live" else 45 if cmd == "stop-drive" else 25
    stamp = f"{datetime.datetime.now():%Y%m%d-%H%M%S}"
    t = tree(RESEARCH / "sticks" / f"{stamp}-proc-{cmd}", 0, 0, "Proc.exe", PROC_SRC, args)
    stick("cycle", str(t))
    print(f"attached; waiting {wait} s", flush=True)
    time.sleep(wait)
    out = RESEARCH / "readback" / f"{stamp}-proc-{cmd}"
    stick("pull", str(out))
    for f in ("S9_DONE.TXT", "PROC_LOG.TXT"):
        p = out / "AutoLaunch" / "S" / f
        print(f"== {f}:\n" + (p.read_text(errors="replace").strip() if p.exists() else "MISSING"))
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
    p = sp.add_parser("proc")
    p.add_argument("what", choices=["list", "restart-live", "stop-drive"])
    p.add_argument("--watch", type=int, default=150)
    sp.add_parser("tap").add_argument("what", choices=["selftest"])
    sp.add_parser("fb")
    sp.add_parser("erg").add_argument("args", nargs="+")
    p = sp.add_parser("net")
    p.add_argument("steps", nargs="+")
    p.add_argument("--wait", type=int, default=90)
    p = sp.add_parser("act")
    p.add_argument("steps", nargs="+")
    p.add_argument("--wait", type=int, default=90)
    p.add_argument("--music", action="store_true", help="as for svc")
    p.add_argument("--first", nargs="+", help="as for svc")
    p = sp.add_parser("svc")
    p.add_argument("steps", nargs="+")
    p.add_argument("--wait", type=int, default=90)
    p.add_argument("--music", action="store_true", help="add the tools/make_test_music.py tracks under MUSIC\\")
    p.add_argument("--first", nargs="+", help="Drive.exe steps to run before Svc.exe, in the same stick session")
    p = sp.add_parser("car")
    p.add_argument("steps", nargs="+")
    p.add_argument("--wait", type=int, default=60)
    p.add_argument("--first", nargs="+", help="as for svc")
    p.add_argument("--leave", action="store_true", help="end once the stick is attached (a drive); car-fetch collects it")
    sp.add_parser("car-fetch")
    p = sp.add_parser("nav")
    p.add_argument("seconds", type=int)
    p.add_argument("--it", action="store_true")
    p.add_argument("--wait", type=int, default=0)
    sp.add_parser("regs").add_argument("--wait", type=int, default=60)
    sp.add_parser("bench").add_argument("--wait", type=int, default=150)
    p = sp.add_parser("media")
    p.add_argument("seconds", type=int)
    p.add_argument("--wait", type=int, default=150)
    p.add_argument("--steps", nargs="+", default=["wait:8000", "shot", "wait:6000", "shot"])
    p.add_argument("--music", action="store_true", help="add the test tracks, so the track screen has something to show")
    p.add_argument("--reverse", action="store_true", help="the parking radar over MEDIA, as in demo --reverse")
    p = sp.add_parser("demo")
    p.add_argument("seconds", type=int)
    p.add_argument("--wait", type=int, default=60)
    p.add_argument("--events", action="store_true", help="the drive with the engine's pop-ups instead of turns of the DNA switch")
    p.add_argument("--reverse", action="store_true", help="reversing out of a parking place instead: the radar")
    p.add_argument("--steps", nargs="+", default=["wait:4000", "shot", "wait:14000", "shot", "load:10000", "wait:3000", "shot"])
    p = sp.add_parser("drive")
    p.add_argument("steps", nargs="+")
    p.add_argument("--wait", type=int, default=60)
    p.add_argument("--music", action="store_true", help="add the test tracks (the unit may start playing them)")
    a = ap.parse_args()
    if a.cmd == "regs":
        regs(a.wait)
    elif a.cmd == "bench":
        bench(a.wait)
    elif a.cmd == "media":
        media_probe(a.seconds, a.wait, a.steps, a.music, reverse=a.reverse)
    elif a.cmd == "demo":
        demo(a.seconds, a.wait, a.steps, a.events, a.reverse)
    elif a.cmd == "act":
        act(a.steps, a.wait, a.music, a.first)
    elif a.cmd == "svc":
        svc(a.steps, a.wait, a.music, a.first)
    elif a.cmd == "car":
        car(a.steps, a.wait, a.first, a.leave)
    elif a.cmd == "car-fetch":
        car_fetch()
    elif a.cmd == "nav":
        nav(a.seconds, a.it, a.wait)
    elif a.cmd == "net":
        net(a.steps, a.wait)
    elif a.cmd == "drive":
        drive(a.steps, a.wait, a.music)
    elif a.cmd == "erg":
        erg(a.args)
    elif a.cmd == "fb":
        fb()
    elif a.cmd == "tap":
        tap_selftest()
    elif a.cmd == "proc":
        proc(a.what, a.watch)
    elif a.cmd == "tree":
        print(tree(a.out, a.count, a.interval))
    else:
        take(a.count, a.interval, a.wait)


if __name__ == "__main__":
    main()
