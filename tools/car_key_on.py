#!/usr/bin/env python3
"""What only the car with its key on can show (HANDOFF "Next" 1), engine off: three rounds, the spare Redmi as the stick. The owner sits in the car, the rest runs by itself. `health` passed on 2026-12-29,
`media` and `restart` are left: about five minutes.

  car_key_on.py plan          what the owner does: tell them before the first round
  car_key_on.py health        round 1: DRIVE for two and a half minutes, a picture every 5 s: glow plugs, volts, doors, lights, reverse
  car_key_on.py media         round 2: MEDIA with the owner's phone: saves the song that plays, waits for the driver's door, then a picture every 2 s for a minute: the radar in R
  car_key_on.py restart       round 3: the radio restarts and has to come back on by itself, as after a stranger's stick; no key is pressed for it
  car_key_on.py read          afterwards, nobody needed: the logs of both apps

Every round is a contact with the unit, with the owner's go. All steps have run on the unit before (docs/56). Each round leaves one sheet with its pictures; a program cannot tell a door from a boot: look at it.
With the key OUT a restart would leave the radio off (docs/56 §2), so round 3 wants to have seen the key on in one of the others, not longer ago than FRESH.
"""
import os
import re
import subprocess
import sys
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
import car_session  # noqa: E402
import vp2shot  # noqa: E402

KEY_ON, FRESH = 4, 30 * 60                    # KeySts (199), docs/66; seconds
SEEN = vp2shot.RESEARCH / "session" / "KEY_ON"
OPEN = ["wait:6000", "key:0A", "wait:3000"]
ROUNDS = {
    "health": [*OPEN, "touch:320,185", "wait:12000", *["shot", "wait:4600"] * 30],
    "media": [*OPEN, "touch:195,185", "wait:20000", "shot", "touch:200,100", "wait:700", "shot", *["wait:3000", "shot"] * 6, *["wait:1700", "shot"] * 30],
    "restart": ["shot", "restart", "wait:60000", "shot", "touch:200,150", "wait:3000", "shot"],
}
PLAN = """Key on, engine OFF, handbrake on, the Redmi plugged in. The radio has to be on for 3 minutes before the first round: earlier it stops and sets the stick's lock.
A voltmeter and a second person help; without them leave those points out.

1. HEALTH (3 minutes; passed on 2026-12-29 but for the voltmeter). DRIVE comes back by itself after half a minute; tap to the last page, the car from above. Then, about 10 seconds each, in this order:
     a. key off, wait 5 seconds, key on again, engine still off (the glow plugs)
     b. the voltmeter on the battery: note its number, and the page's at the same moment
     c. open the driver's door, close it
     d. open a rear door and the boot together, close both
     e. low beam on, wait 5 seconds, off
2. MEDIA (2 minutes). Before it starts: your phone is CONNECTED to the car (look, do not assume) and plays a song, the doors are closed, the lever is in P. MEDIA comes by itself after 40 seconds.
     a. when it has said "Brano salvato", open the driver's door: the music has to stop. Close it
     b. foot on the brake, lever to R, and stay there: somebody behind the LEFT corner, the MIDDLE, the RIGHT corner, each time from far to as near as they can and a few seconds there. Compare with the instrument panel:
        the same side, and STOP as long as the tone is one long one. Lever back to P
3. RESTART (2 minutes). Do nothing. The radio goes dark and has to come back on by itself.
"""


def key(folder):
    """KeySts as Car.exe has read it; None: not in its log."""
    log = Path(folder, "CAR_LOG.TXT")
    m = re.search(r" signal 199 \(\d+ ms\) = (\d+)", log.read_text(errors="replace")) if log.exists() else None
    return int(m.group(1)) if m else None


def lit(folder, shot):
    """Is anything on the GUI's surfaces in this picture?"""
    raws = [Path(folder, f"SHOT_{shot:02d}_{k}.RAW") for k in (0, 1, 2, 4)]
    return any(any(r.read_bytes()) for r in raws if r.exists())


def judge(name, folder):
    """What is not as it should be, as far as a program can say."""
    log = Path(folder, "DRIVE_LOG.TXT")
    text = log.read_text(errors="replace") if log.exists() else ""
    bad = [] if " end rc=0" in text else ["Drive.exe did not come to its end"]
    if name == "restart":
        if "restart: accepted" not in text or "boot continuation" not in text:
            bad.append("the radio did not restart")
        elif not lit(folder, 0):                  # the second run counts its pictures from 0 again
            bad.append("the radio was still dark 71 s after its start: it does NOT come back on by itself. The owner presses its knob")
    elif text.count(" saved") != ROUNDS[name].count("shot"):
        bad.append("pictures are missing")
    if name != "restart" and key(folder) != KEY_ON:
        bad.append(f"the key was not on at the end (KeySts {key(folder)})")
    return bad


def sheet(name, folder):
    """Our apps: the display alone. After the restart: every surface, the factory's screens are not on that one (docs/56 §5)."""
    n = len(list(Path(folder).glob("SHOT_*_0.RAW")))
    look = f"scale=1518:180,tile=1x{n}" if name == "restart" else f"crop=400:240:1624:0,tile=5x{(n + 4) // 5}"
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", str(Path(folder, "SHOT_%02d.png")), "-vf", f"{look}:padding=6:color=gray", "-frames:v", "1", str(Path(folder, f"{name}.png"))], check=True)
    return Path(folder, f"{name}.png")


def run(name):
    if name == "restart" and not (SEEN.exists() and time.time() - SEEN.stat().st_mtime < FRESH):
        sys.exit("no round 'health' or 'media' with the key on in the last half hour: with the key out this would leave the radio off. Nothing done")
    if name != "restart":
        SEEN.unlink(missing_ok=True)
        folder = vp2shot.car(["net", "read:199,100,128,260,333,334"], 60, ROUNDS[name], early=True) / "AutoLaunch" / "S"
        subprocess.run([sys.executable, str(ROOT / "tools" / "fb2png.py"), str(folder)], check=True, stdout=subprocess.DEVNULL)
        if key(folder) == KEY_ON:
            SEEN.write_text(str(folder))
    else:
        folder = vp2shot.drive(ROUNDS[name], 240, early=True) / "AutoLaunch" / "S"
    bad = judge(name, folder)
    print(f"\npictures: {sheet(name, folder)}")
    if bad:
        sys.exit(f"STOP after '{name}':\n  " + "\n  ".join(bad))
    print(f"'{name}' has run; the pictures decide")


def main():
    what = sys.argv[1] if len(sys.argv) == 2 else ""
    if what == "plan":
        print(PLAN)
        return
    if what not in (*ROUNDS, "read"):
        sys.exit(__doc__)
    os.environ["ANDROID_SERIAL"] = car_session.redmi()
    if what == "read":
        import vp2app
        vp2app.run("read")
        vp2app.run("read", True)
    else:
        run(what)


if __name__ == "__main__":
    main()
