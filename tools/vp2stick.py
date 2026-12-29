#!/usr/bin/env python3
"""Phone-as-USB-stick: build a FAT32 image on a rooted Android phone, present it
as a USB mass-storage drive (configfs gadget) and read it back over WiFi adb.

Bench use only until the unit has accepted this gadget (see docs/05). Nothing
here talks to the car by itself: `attach` just changes what the phone's USB
port offers to whatever host is plugged in.

  vp2stick.py build SRC_DIR [--label VP2PROBE] [--size-mb 128]
  vp2stick.py attach | detach | status
  vp2stick.py pull OUT_DIR          # detach, then copy the image's files out
  vp2stick.py peek OUT_DIR          # copy the logs (AutoLaunch/LOG, RESULT.txt) out while it stays attached
  vp2stick.py cycle SRC_DIR         # detach, build, attach (stick "re-insert")
  vp2stick.py unlock [--minutes 5]  # clear the crash lock after N minutes of steady USB power

Safety (docs/58): attach refuses while the crash lock (tools/vp2lock.py) is set or while the phone sees no USB power
(the unit is off). pull checks the readback and sets the lock when an EXE did not end cleanly.

Needs: adb root on the phone (userdebug), a kernel with mass_storage in
configfs, WiFi adb (set ANDROID_SERIAL or --serial host:port). USB adb drops
while attached; WiFi adb stays. `detach` restores the adb-only USB config.
"""
import argparse
import os
import shlex
import subprocess
import sys
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import vp2lock  # noqa: E402

DIR = "/data/local/tmp/vp2gad"
IMG = DIR + "/stick.img"
G = "/config/usb_gadget/g1"
UDC = "a600000.dwc3"  # Redmi Note 10 Pro (sweet); see /sys/class/udc


def adb(serial, *args, check=True):
    cmd = ["adb"] + (["-s", serial] if serial else []) + list(args)
    r = subprocess.run(cmd, capture_output=True, text=True)
    if check and r.returncode:
        sys.exit("adb failed: %s\n%s%s" % (" ".join(cmd), r.stdout, r.stderr))
    return r.stdout


def sh(serial, script, check=True):
    return adb(serial, "shell", script, check=check)


def attached(serial):
    return sh(serial, "cat %s/functions/mass_storage.0/lun.0/file" % G).strip() != ""


def detach(serial):
    sh(serial, "echo none > {g}/UDC; echo '' > {g}/functions/mass_storage.0/lun.0/file;"
       " rm -f {g}/configs/b.1/function0;"
       " ln -s {g}/functions/ffs.adb {g}/configs/b.1/function0;"
       # adbd may not be ready again yet: "failed to start g1: -19" (three runs on 2026-12-26); or Android has been faster and the port is back already, then echo says busy (2026-12-29)
       " n=0; until echo {u} > {g}/UDC || [ \"$(cat {g}/UDC)\" = {u} ]; do n=$((n+1)); [ $n -ge 8 ] && exit 1; sleep 1; done".format(g=G, u=UDC))


def usb_powered(serial):
    """True when the host on the phone's USB port supplies power (the unit is on)."""
    return "USB powered: true" in sh(serial, "dumpsys battery", check=False)


def attach(serial):
    reason = vp2lock.locked()
    if reason:
        sys.exit("STICK LOCK set (docs/58): no attach until `vp2stick.py unlock` passes.\n" + reason)
    if not usb_powered(serial):
        sys.exit("no USB power from the host: the unit is off (or the phone is unplugged); not attaching")
    if sh(serial, "test -s %s && echo ok" % IMG).strip() != "ok":
        sys.exit("no image on the phone: run build first")
    if sh(serial, "grep -c ' %s/mnt ' /proc/mounts" % DIR, check=False).strip() not in ("", "0"):
        sys.exit("image is still mounted on the phone")
    sh(serial, "echo none > {g}/UDC; rm -f {g}/configs/b.1/function0;"
       " echo {i} > {g}/functions/mass_storage.0/lun.0/file;"
       " echo 1 > {g}/functions/mass_storage.0/lun.0/removable;"
       " ln -s {g}/functions/mass_storage.0 {g}/configs/b.1/function0; echo {u} > {g}/UDC"
       .format(g=G, i=IMG, u=UDC))


def mount_script(extra, ro=False, img=IMG, mnt="mnt"):
    # losetup auto-clears on umount, so no explicit -d
    return ("cd {d}; mkdir -p {m}; L=$(losetup -f) && losetup $L {i} && mount -t vfat {o} $L {m} && ({x}); "
            "r=$?; sync; umount {m}; exit $r").format(d=DIR, i=img, o="-o ro" if ro else "", x=extra, m=mnt)


def build(serial, src, label, size_mb):
    if not os.path.isdir(src):
        sys.exit("not a directory: " + src)
    detach(serial)
    sh(serial, "mkdir -p {d}; rm -f {i}; truncate -s {s}M {i}; L=$(losetup -f) && losetup $L {i} && "
       "newfs_msdos -F 32 -c 1 -m 0xf8 -L {l} $L >/dev/null; losetup -d $L 2>/dev/null; true"
       .format(d=DIR, i=IMG, s=size_mb, l=shlex.quote(label)))
    adb(serial, "shell", "rm -rf %s/src; mkdir -p %s/src" % (DIR, DIR))
    adb(serial, "push", src.rstrip("/") + "/.", DIR + "/src")
    sh(serial, mount_script("cp -r {d}/src/. mnt/".format(d=DIR)))
    print("image built:", label, "%d MB" % size_mb)


def pull(serial, out):
    detach(serial)
    os.makedirs(out, exist_ok=True)
    adb(serial, "shell", "rm -rf %s/out; mkdir -p %s/out" % (DIR, DIR))
    sh(serial, mount_script("cp -r mnt/. {d}/out/".format(d=DIR), ro=True))
    adb(serial, "pull", DIR + "/out/.", out)
    print("files copied to", out)
    vp2lock.check(out)


def peek(serial, out):
    """The logs of tools/make_release.py's sticks while the unit has the stick: read from a copy of the image, so nothing the unit does is disturbed.
    False: not readable at this moment (the unit is writing): try again."""
    copy = DIR + "/peek.img"
    done = sh(serial, "cp {i} {c} && rm -rf {d}/look && mkdir -p {d}/look && ".format(i=IMG, c=copy, d=DIR)
              + "(" + mount_script("mkdir -p look/AutoLaunch; cp -r look_mnt/AutoLaunch/LOG look/AutoLaunch/ && (cp look_mnt/RESULT.txt look/ 2>/dev/null; true)", ro=True, img=copy, mnt="look_mnt")
              + ") && echo peeked", check=False)
    if "peeked" not in done:
        return False
    os.makedirs(out, exist_ok=True)
    adb(serial, "pull", DIR + "/look/.", out)
    return True


def done(serial):
    """Has the script of a tools/vp2shot.py stick come to its end (S9_DONE.TXT, written after its last program)? From a copy, as peek."""
    copy = DIR + "/peek.img"
    return "S_DONE" in sh(serial, "cp {i} {c} && ".format(i=IMG, c=copy) + mount_script("cat look_mnt/AutoLaunch/S/S9_DONE.TXT 2>/dev/null", ro=True, img=copy, mnt="look_mnt"), check=False)


def unlock(serial, minutes, poll=10, sleep=time.sleep):
    """Clear the crash lock only after `minutes` of unbroken USB power (a pending reset or switch-off shows first)."""
    if not vp2lock.locked():
        print("no lock")
        return True
    if attached(serial):
        sys.exit("a stick is attached: detach first (the watch must run with no stick)")
    print("lock:\n" + vp2lock.locked())
    checks = max(1, int(minutes * 60 / poll))
    for i in range(checks):
        if not usb_powered(serial):
            print("USB power lost during the watch (check %d of %d): lock kept; the unit reset or is off" % (i + 1, checks))
            return False
        sleep(poll)
    vp2lock.unlock()
    print("USB power steady for %g min: lock cleared" % minutes)
    return True


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--serial", default=os.environ.get("ANDROID_SERIAL"))
    sp = ap.add_subparsers(dest="cmd", required=True)
    for c in ("build", "cycle"):
        p = sp.add_parser(c)
        p.add_argument("src")
        p.add_argument("--label", default="VP2PROBE")
        p.add_argument("--size-mb", type=int, default=128)
    sp.add_parser("attach")
    sp.add_parser("detach")
    sp.add_parser("status")
    sp.add_parser("pull").add_argument("out")
    sp.add_parser("peek").add_argument("out")
    sp.add_parser("unlock").add_argument("--minutes", type=float, default=5)
    a = ap.parse_args()
    s = a.serial
    if a.cmd == "build":
        build(s, a.src, a.label, a.size_mb)
    elif a.cmd == "cycle":
        if vp2lock.locked():
            attach(s)  # refuses with the lock's reason before anything is built
        build(s, a.src, a.label, a.size_mb)
        attach(s)
        print("attached")
    elif a.cmd == "attach":
        attach(s)
        print("attached")
    elif a.cmd == "detach":
        detach(s)
        print("detached")
    elif a.cmd == "status":
        print("gadget:", "mass-storage" if attached(s) else "adb-only", "| udc:",
              sh(s, "cat /sys/class/udc/*/state").strip())
    elif a.cmd == "pull":
        pull(s, a.out)
    elif a.cmd == "peek":
        sys.exit(0 if peek(s, a.out) else 1)
    elif a.cmd == "unlock":
        sys.exit(0 if unlock(s, a.minutes) else 1)


if __name__ == "__main__":
    main()
