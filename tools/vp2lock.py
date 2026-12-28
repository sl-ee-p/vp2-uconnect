#!/usr/bin/env python3
"""Crash lock for stick runs (docs/58, docs/56 rule 8).

On 2026-12-25 a probe died without its end line, the next stick was attached 17 s after the pull, and the unit reset
6 s later and then switched itself off. So: when a stick's readback shows an EXE that did not finish (no end line), a
watchdog kill, or a unit that had just rebooted (Drive's uptime ABORT), a lock file is written and every later attach
refuses (`vp2stick.py attach`/`cycle`). `vp2stick.py unlock` clears it only after the unit's USB power has been seen on
without a break for 5 minutes.

  vp2lock.py status | check READBACK_DIR | lock REASON
"""
import datetime
import os
import sys
from pathlib import Path

LOCK = Path(os.environ.get("VP2_STICK_LOCK", str(Path.home() / "research" / "vp2" / "STICK_LOCK.TXT")))

# EXE log -> the line it writes last. NAV_LOG.TXT (NavProbe) has no end line and is not checked.
END_MARKERS = {
    "SVC_LOG.TXT": " end fails=",
    "ACT_LOG.TXT": " end fails=",
    "CAR_LOG.TXT": " end fails=",
    "DRIVE_LOG.TXT": " end rc=",
    "NET_LOG.TXT": " end fails=",
    "SHOT_LOG.TXT": " end rc=",
    "FB_LOG.TXT": " end rc=",
    "ERG_LOG.TXT": " end rc=",
    "PROC_LOG.TXT": " end rc=",
    "TAP_LOG.TXT": " end rc=",
    "MEDIA_LOG.TXT": " end rc=",
    "VP2DRIVE_LOG.TXT": " end rc=",
    "APPREG_LOG.TXT": " end rc=",
    "FINISH_LOG.TXT": " end rc=",
}


def problems(readback):
    """Reasons to lock found in a pulled stick tree (empty list: fine)."""
    found = []
    for log in sorted(Path(readback).rglob("*_LOG.TXT")):
        marker = END_MARKERS.get(log.name.upper())
        if marker is None:
            continue
        text = log.read_text(errors="replace")
        lines = [l for l in text.splitlines() if l.strip()]
        if "WATCHDOG: deadline" in text:
            found.append(f"{log.name}: watchdog killed the EXE")
        if "ABORT: uptime" in text:
            found.append(f"{log.name}: the unit had just rebooted (uptime ABORT)")
        elif not any(marker in l for l in lines):
            last = lines[-1] if lines else "(empty)"
            found.append(f"{log.name}: no end line; the EXE died. Last line: {last.strip()}")
    return found


def locked():
    """The lock's text, or None."""
    return LOCK.read_text(errors="replace").strip() if LOCK.exists() else None


def lock(reason):
    LOCK.parent.mkdir(parents=True, exist_ok=True)
    stamp = f"{datetime.datetime.now():%Y-%m-%d %H:%M:%S}"
    with LOCK.open("a") as f:
        f.write(f"{stamp} {reason}\n")


def unlock():
    if LOCK.exists():
        LOCK.unlink()


def check(readback):
    """Lock if the readback shows trouble; print a banner. Returns the problems."""
    found = problems(readback)
    if found:
        for p in found:
            lock(f"{readback}: {p}")
        bar = "!" * 78
        print(f"{bar}\nSTICK LOCK SET: a stick run did not end cleanly (docs/58).\n"
              + "\n".join("  " + p for p in found)
              + f"\nNo further stick until `vp2stick.py unlock` passes (5 min of steady USB power). Tell the owner.\n{bar}",
              file=sys.stderr)
    return found


def main():
    if len(sys.argv) < 2 or sys.argv[1] not in ("status", "check", "lock"):
        sys.exit(__doc__)
    if sys.argv[1] == "status":
        print(locked() or "no lock")
    elif sys.argv[1] == "check":
        sys.exit(1 if check(sys.argv[2]) else 0)
    else:
        lock(" ".join(sys.argv[2:]))


if __name__ == "__main__":
    main()
