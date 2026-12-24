#!/usr/bin/env python3
"""Phone-as-USB-stick: build a FAT32 image on a rooted Android phone, present it
as a USB mass-storage drive (configfs gadget) and read it back over WiFi adb.

Bench use only until the unit has accepted this gadget (see docs/05). Nothing
here talks to the car by itself: `attach` just changes what the phone's USB
port offers to whatever host is plugged in.

  vp2stick.py build SRC_DIR [--label VP2PROBE] [--size-mb 128]
  vp2stick.py attach | detach | status
  vp2stick.py pull OUT_DIR          # detach, then copy the image's files out
  vp2stick.py cycle SRC_DIR         # detach, build, attach (stick "re-insert")

Needs: adb root on the phone (userdebug), a kernel with mass_storage in
configfs, WiFi adb (set ANDROID_SERIAL or --serial host:port). USB adb drops
while attached; WiFi adb stays. `detach` restores the adb-only USB config.
"""
import argparse
import os
import shlex
import subprocess
import sys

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
       " ln -s {g}/functions/ffs.adb {g}/configs/b.1/function0; echo {u} > {g}/UDC".format(g=G, u=UDC))


def attach(serial):
    if sh(serial, "test -s %s && echo ok" % IMG).strip() != "ok":
        sys.exit("no image on the phone: run build first")
    if sh(serial, "grep -c ' %s/mnt ' /proc/mounts" % DIR, check=False).strip() not in ("", "0"):
        sys.exit("image is still mounted on the phone")
    sh(serial, "echo none > {g}/UDC; rm -f {g}/configs/b.1/function0;"
       " echo {i} > {g}/functions/mass_storage.0/lun.0/file;"
       " echo 1 > {g}/functions/mass_storage.0/lun.0/removable;"
       " ln -s {g}/functions/mass_storage.0 {g}/configs/b.1/function0; echo {u} > {g}/UDC"
       .format(g=G, i=IMG, u=UDC))


def mount_script(extra, ro=False):
    # losetup auto-clears on umount, so no explicit -d
    return ("cd {d}; mkdir -p mnt; L=$(losetup -f) && losetup $L {i} && mount -t vfat {o} $L mnt && ({x}); "
            "r=$?; sync; umount mnt; exit $r").format(d=DIR, i=IMG, o="-o ro" if ro else "", x=extra)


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
    a = ap.parse_args()
    s = a.serial
    if a.cmd == "build":
        build(s, a.src, a.label, a.size_mb)
    elif a.cmd == "cycle":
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


if __name__ == "__main__":
    main()
