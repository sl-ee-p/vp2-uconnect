#!/usr/bin/env python3
"""The session in the car that tries the public USB sticks on the radio (HANDOFF "Next" 1), the spare Redmi as the stick. One step a call; about 20 minutes.

  car_session.py prepare     off-car: the four sticks in ~/research/vp2/session; remove and install are the ZIP files of ~/research/vp2/release, so what is tried is what gets published
  car_session.py next        does the step that is due, judges it, and says what to look at on the radio. Calling it again means: that looked right
  car_session.py next --key-out   the same with nobody in the car: with the key out the unit comes back from a restart in standby and is off after 107 s (docs/56 §2), so the stick
                             gets one line more, the first: Drive.exe switches the radio on 51 s after the start. By itself, because the phone's Wi-Fi may be gone by then
  car_session.py status      which step is due, or why the session has stopped
  car_session.py again       after a stop has been understood: the same step is due once more
  car_session.py begin       from the start

Every `next` is a contact with the unit: with the owner's go. The steps: phone (nothing goes to the unit), look (reads only; our program started by AutoLauncher itself, without CMD.EXE),
remove, install (both with the restart, and the stick left in, so it runs once more), own (the owner's MEDIA with the badge, as an update).
It stops for good reasons only: a result that is not the expected one, a unit that does not come back, a program that did not end (that sets the crash lock, docs/58).
"""
import datetime
import hashlib
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
import time
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
sys.path.insert(0, str(ROOT / "tools" / "s2"))
import autolaunch  # noqa: E402
import make_release  # noqa: E402
import vp2lock  # noqa: E402
import vp2shot  # noqa: E402
import vp2stick  # noqa: E402

HOME = vp2shot.RESEARCH / "session"
REDMI = "M2101K6G"
APPS = ("MEDIA", "DRIVE")
POLL = 5

# what the first run and, after the restart, the second run have to say; None: no such run
STEPS = {
    "phone": dict(),
    "look": dict(tree=dict(kind="look"), minutes=2),
    "remove": dict(tree=dict(kind="remove"), public=True, first=("REMOVED", "REMOVED"), then=("ABSENT", "ABSENT"), minutes=5),
    "install": dict(tree=dict(kind="install"), public=True, first=("INSTALLED", "INSTALLED"), then=("SAME", "SAME"), minutes=6),
    "own": dict(tree=dict(kind="install", badge=True, look=True), first=("UPDATED", "SAME"), minutes=4),
}
ORDER = list(STEPS)
LOOK_AT = {
    "phone": "Open DRIVE, page 'Ultimi viaggi'. The drive of 27 December should say 16.6 km (this is still 0.9.1; the corrected version makes 16.9 of it) and about 6.0 l/100 km.",
    "look": "Nothing should have changed on the radio.",
    "remove": "Press APPS: MEDIA and DRIVE are gone, Uconnect LIVE is still there and opens. The radio and the original Media screen work as before.",
    "install": "Press APPS: MEDIA and DRIVE are back. MEDIA plays your phone (without the badge: this is the public version). DRIVE shows the coolant temperature on its second page.",
    "own": "Open MEDIA: the badge is back and it plays. Open DRIVE and tap once on the left: the last page, the car from above. Open and close the driver's door, then a rear door together with the boot: they show on the car. "
           "Read the battery's volts there, and at the same time with a voltmeter on the battery (key on, engine off): both numbers.",
}


def state(new=None):
    f = HOME / "STATE.json"
    if new is not None:
        HOME.mkdir(parents=True, exist_ok=True)
        f.write_text(json.dumps(new))
    return json.loads(f.read_text()) if f.exists() else {"due": ORDER[0], "stopped": ""}


def prepare(release=vp2shot.RESEARCH / "release"):
    for line in (release / "SHA256SUMS.txt").read_text().splitlines():
        digest, name = line.split("  ")
        if hashlib.sha256((release / name).read_bytes()).hexdigest() != digest:
            sys.exit(f"{name} is not the file of SHA256SUMS.txt: make_release.py")
    for step, what in STEPS.items():
        if "tree" not in what:
            continue
        shutil.rmtree(HOME / step, ignore_errors=True)
        if what.get("public"):
            zipfile.ZipFile(release / f"vp2-usb-{step}.zip").extractall(HOME / step)
        else:
            make_release.tree(out=HOME / step, **what["tree"])
    drive = [HOME / s / "AutoLaunch" / "VP2Drive" for s in ("install", "own")]      # DRIVE is the same in both, to the byte: another build of the same source would be an update
    shutil.rmtree(drive[1])
    shutil.copytree(*drive)
    state({"due": ORDER[0], "stopped": ""})
    print(f"four sticks in {HOME}; due: {ORDER[0]}")


def redmi():
    """The spare phone's serial; the owner's own may be on adb too."""
    for line in subprocess.run(["adb", "devices"], capture_output=True, text=True).stdout.splitlines()[1:]:
        if line.endswith("\tdevice"):
            s = line.split("\t")[0]
            if vp2stick.adb(s, "shell", "getprop ro.product.model").strip() == REDMI:
                return s
    sys.exit("Redmi not on adb: Wireless debugging on? then adb connect 192.168.0.13:PORT")


# ---- what a run left on the stick ----

def text(tree, *path):
    f = Path(tree, "AutoLaunch", "LOG", *path)
    return f.read_text(encoding="utf-8-sig", errors="replace") if f.exists() else ""


def runs(tree, last):
    """How often the launcher has got to the end of the stick."""
    return len(re.findall(r" end rc=\d+", text(tree, *last)))


def told(tree):
    return tuple(text(tree, a, "RESULT.TXT").strip() or "nothing" for a in APPS)


def judge(step, trees):
    """What is not as it should be; trees: the stick after its first run and, if there is one, its second."""
    want, bad = STEPS[step], []
    logs = {f"{a}{x}": text(trees[-1], f"{a}{x}", "APPREG_LOG.TXT") for a in APPS for x in ("-LOOK", "")}
    for name, log in logs.items():
        for line in re.findall(r"^.*(?:REFUSED|FAIL|ABORT|WATCHDOG).*$", log, re.M):
            bad.append(f"{name}: {line}")
        if log.count("start AppReg") != len(re.findall(r" end rc=0\b", log)):
            bad.append(f"{name}: not every run ended with rc=0")
    if want["tree"]["kind"] == "look" or want["tree"].get("look"):
        bad += [f"{a}-LOOK: no log" for a in APPS if not logs[f"{a}-LOOK"]]
    for tree, expected in zip(trees, (want.get("first"), want.get("then"))):
        if expected and told(tree) != expected:
            bad.append(f"MEDIA, DRIVE: {', '.join(told(tree))} instead of {', '.join(expected)}")
    if "then" in want and len(trees) < 2:
        return bad                                                              # stopped after the first run
    restarts = text(trees[-1], "FINISH_LOG.TXT").count("restart: accepted")
    if restarts != (1 if "then" in want else 0):
        bad.append(f"{restarts} restarts asked for")
    if "then" in want and "waiting until 180 s" not in logs["MEDIA"]:
        bad.append("the second run does not say that the unit had just started")
    if Path(trees[-1], "AutoLaunch", "LOG", "POWERON").exists():
        log = text(trees[-1], "POWERON", "DRIVE_LOG.TXT")
        if "key 03: press ok (0), release ok (0)" not in log or len(re.findall(r" end rc=0\b", log)) != 2:
            bad.append("the line for the key out did not switch the radio on: " + (re.findall(r"poweron: .*|ERROR .*", log) or ["it did not get that far"])[-1])
    return bad


# ---- a step ----

def follow(serial, step, folder):
    """Watches the stick until its last run is over. Returns a copy after each run; after a first run that did not do its work there is no restart to wait for."""
    want = STEPS[step]
    last = ("FINISH_LOG.TXT",) if want["tree"]["kind"] != "look" else (f"{APPS[-1]}-LOOK", "APPREG_LOG.TXT")
    trees, end = [], time.time() + want["minutes"] * 60
    for run in range(1, 3 if "then" in want else 2):
        seen = folder / f"run{run}"
        while True:
            time.sleep(POLL)
            shutil.rmtree(seen, ignore_errors=True)
            if vp2stick.peek(serial, str(seen)) and runs(seen, last) >= run:
                break
            if time.time() > end:
                raise TimeoutError(f"run {run} of the stick did not end within {want['minutes']} minutes")
        trees.append(seen)
        if run == 1 and "then" in want:
            if told(seen) != want["first"]:
                break
            print(f"first run: {', '.join(told(seen))}. The radio now goes dark for a few seconds and starts again; leave the phone plugged in, about 4 minutes.", flush=True)
            end = time.time() + 6 * 60
    return trees


def key_out(step, out):
    """The step's stick, every file as it is, and the line that switches the radio on again after the restart; in every other run it does nothing."""
    shutil.copytree(HOME / step, out)
    a = out / "AutoLaunch"
    (a / "LOG" / "POWERON").mkdir()
    (a / "LOG" / "POWERON" / "README.TXT").write_bytes(b"output target\r\n")
    vp2shot.build_exe(a / "Drive.exe", vp2shot.DRIVE_SRCS)
    first = autolaunch.line(autolaunch.digest((a / "Drive.exe").read_bytes()), 1, f"{make_release.STICK}\\Drive.exe", f'"{make_release.STICK}\\LOG\\POWERON" boot wait:40000 poweron')
    (a / "Autolaunch.txt").write_bytes(first.encode("ascii") + b"\r\n" + (a / "Autolaunch.txt").read_bytes())
    return out


def phone(serial):
    """Nothing goes to the unit: is the phone powered by it, and can it do what the next steps need?"""
    if vp2stick.attached(serial):
        vp2stick.detach(serial)
    vp2stick.build(serial, str(HOME / "look"), "VP2PROBE", 128)
    with tempfile.TemporaryDirectory() as t:
        if not vp2stick.peek(serial, t) or not Path(t, "AutoLaunch", "LOG", "MEDIA-LOOK", "README.TXT").exists():
            return ["the phone cannot read its own stick (vp2stick.peek)"]
    for i in range(0, 201, 10):
        if not vp2stick.usb_powered(serial):
            return [f"no USB power after {i} s: radio off, or phone unplugged"]
        if i < 200:
            time.sleep(10)
    return []


def run(step, serial, out=False):
    """Does the step; out: with the key out. Returns what is wrong with it."""
    if step == "phone":
        return phone(serial)
    name = f"{datetime.datetime.now():%Y%m%d-%H%M%S}-session-{step}"
    folder = vp2shot.RESEARCH / "readback" / name
    folder.mkdir(parents=True)
    vp2shot.stick("cycle", str(key_out(step, vp2shot.RESEARCH / "sticks" / name) if out and "then" in STEPS[step] else HOME / step))
    print("the stick is in", flush=True)
    try:
        trees = follow(serial, step, folder)
        bad = []
    except TimeoutError as e:
        trees, bad = [], [str(e)]
    vp2shot.stick("pull", str(folder / "end"))
    if vp2lock.locked():
        bad.append("crash lock set (docs/58)")
    if trees:
        bad += judge(step, trees[:-1] + [folder / "end"])
    print(f"logs: {folder}")
    return bad


def step_next(out=False):
    s = state()
    if s["due"] is None:
        sys.exit("the session is over: everything passed")
    if s["stopped"]:
        sys.exit(f"stopped at '{s['due']}': {s['stopped']}\nunderstood? then: again")
    if not (HOME / "own" / "AutoLaunch" / "Autolaunch.txt").exists():
        sys.exit("first: prepare")
    if vp2lock.locked():
        sys.exit("STICK LOCK set (docs/58):\n" + vp2lock.locked())
    step = s["due"]
    os.environ["ANDROID_SERIAL"] = serial = redmi()
    state({"due": step, "stopped": "it was interrupted"})
    bad = run(step, serial, out)
    if bad:
        state({"due": step, "stopped": "; ".join(bad)})
        sys.exit(f"STOP at '{step}':\n  " + "\n  ".join(bad))
    after = ORDER[ORDER.index(step) + 1] if step != ORDER[-1] else None
    state({"due": after, "stopped": ""})
    print(f"'{step}' passed ({ORDER.index(step) + 1} of {len(ORDER)}).\nLOOK: {LOOK_AT[step]}\n" + (f"If that is right, the next one is '{after}'." if after else "That was the last one: the phone can be unplugged."))


def main():
    what = " ".join(sys.argv[1:])
    if what == "prepare":
        prepare()
    elif what == "next":
        step_next()
    elif what == "next --key-out":
        step_next(out=True)
    elif what == "status":
        s = state()
        print(f"due: {s['due'] or 'nothing, everything passed'}" + (f"; stopped: {s['stopped']}" if s["stopped"] else ""))
    elif what == "again":
        state({"due": state()["due"], "stopped": ""})
    elif what == "begin":
        state({"due": ORDER[0], "stopped": ""})
    else:
        sys.exit(__doc__)


if __name__ == "__main__":
    main()
