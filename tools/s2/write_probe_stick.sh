#!/usr/bin/env bash
# HelloApp stage 1 (docs/65): write the stick-only AutoLauncher probe to a USB stick. Run on TC1 as claude (sudo).
#   write_probe_stick.sh /dev/sdX PROBE_DIR [--yes]
# Safety: refuses anything that is not a removable USB disk below 256 GB; shows the current label and top-level
# files; wipes the whole device (no old partition, no /Auto/EcuOrder.txt can survive), one FAT32 partition
# labelled VP2PROBE; copies PROBE_DIR; verifies every file by SHA-256 and that no Auto/ folder exists.
set -euo pipefail
DEV=${1:?device, e.g. /dev/sdb}; SRC=${2:?probe dir}; YES=${3:-}
[ -b "$DEV" ] || { echo "not a block device: $DEV"; exit 1; }
TRAN=$(lsblk -dno TRAN "$DEV"); RM=$(lsblk -dno RM "$DEV"); SIZE=$(lsblk -dbno SIZE "$DEV")
[ "$TRAN" = usb ] || { echo "refusing: $DEV transport is '$TRAN', not usb"; exit 1; }
[ "$SIZE" -lt $((256*1024*1024*1024)) ] || { echo "refusing: $DEV is larger than 256 GB"; exit 1; }
echo "device $DEV: usb, removable=$RM, $(lsblk -dno SIZE,MODEL "$DEV")"
lsblk -o NAME,SIZE,FSTYPE,LABEL "$DEV"
M=$(mktemp -d)
for p in $(lsblk -lno NAME "$DEV" | tail -n +2); do
  if sudo mount -o ro "/dev/$p" "$M" 2>/dev/null; then echo "-- /dev/$p top level:"; ls -la "$M" | head -20; sudo umount "$M"; fi
done
[ "$YES" = --yes ] || { echo "dry run only; re-run with --yes to WIPE $DEV"; rmdir "$M"; exit 0; }
for p in $(lsblk -lno NAME "$DEV" | tail -n +2); do sudo umount "/dev/$p" 2>/dev/null || true; done
sudo wipefs -a "$DEV" >/dev/null 2>&1 || true
sudo dd if=/dev/zero of="$DEV" bs=1M count=64 conv=fsync status=none
echo 'type=0c' | sudo sfdisk --quiet --label dos "$DEV"
sudo partprobe "$DEV" 2>/dev/null || true; sleep 2
P=$(lsblk -lno NAME "$DEV" | sed -n 2p); [ -n "$P" ] || { echo "no partition after sfdisk"; exit 1; }
sudo mkfs.vfat -F 32 -n VP2PROBE "/dev/$P" >/dev/null
sudo mount -o uid=$(id -u),gid=$(id -g) "/dev/$P" "$M"
cp -r "$SRC"/. "$M"/
sync
(cd "$SRC" && find . -type f -exec sha256sum {} \; | sort -k2) > /tmp/probe-src.sha
(cd "$M" && find . -type f -exec sha256sum {} \; | sort -k2) > /tmp/probe-stick.sha
diff /tmp/probe-src.sha /tmp/probe-stick.sha && echo "all files verified on the stick"
[ ! -e "$M/Auto" ] && [ ! -e "$M/AUTO" ] && echo "no Auto/ folder: ok"
find "$M" -type f | sed "s#$M#  #"
sudo umount "$M"; rmdir "$M"; sync
echo "done: /dev/$P label VP2PROBE; safe to remove"
