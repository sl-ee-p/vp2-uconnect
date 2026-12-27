#!/bin/bash
# A recorded drive (docs/66 §2, S2): all signals once a second while the owner drives, DRIVE on the screen.
#   record_drive.sh check            phone found, no crash lock, unit on without a break for 200 s (the tools refuse a unit younger than 3 min)
#   record_drive.sh start [MINUTES]  engine running: attaches the stick and ends; the unit opens MEDIA (sound back to Bluetooth), then DRIVE, then records (10 min)
#   record_drive.sh finish           phone in the Wi-Fi again: fetches the recording, reads the logs of both apps, lists what changed
# Each one is a contact with the unit: with the owner's go. The phone stays plugged in from start to finish: plugged in again it would record anew.
set -e -o pipefail
cd "$(dirname "$0")/.."
for s in $(adb devices | awk '$2 == "device" { print $1 }'); do      # the owner's own phone may be on adb too
  [ "$(adb -s "$s" shell getprop ro.product.model | tr -d '\r')" = M2101K6G ] && export ANDROID_SERIAL=$s
done
[ -n "$ANDROID_SERIAL" ] || { echo "Redmi not on adb: Wireless debugging on? then adb connect 192.168.0.13:PORT"; exit 1; }
powered() { adb shell dumpsys battery | grep -q 'USB powered: true'; }
case "$1" in
  check)
    python3 tools/vp2lock.py status
    for i in $(seq 0 10 200); do powered || { echo "no USB power after $i s: unit off or phone unplugged"; exit 1; }; [ "$i" = 200 ] || sleep 10; done
    echo "ready: $ANDROID_SERIAL, battery $(adb shell dumpsys battery | awk '/level:/ { print $2; exit }') %, unit on for 200 s" ;;
  start)
    m=${2:-10}
    python3 tools/vp2shot.py car net "rec:$((m * 60)):1000:$(python3 tools/car_signals.py list all)" --leave \
      --first wait:6000 key:0A wait:3000 touch:195,185 wait:6000 key:0A wait:3000 touch:320,185 wait:2000 ;;
  finish)
    python3 tools/vp2shot.py car-fetch > /dev/null
    d=$(ls -d ~/research/vp2/readback/*-car | tail -1)
    tail -2 "$d/AutoLaunch/S/CAR_LOG.TXT"
    python3 tools/vp2app.py read > "$d/media_log.txt" 2>&1
    python3 tools/vp2app.py --drive read > "$d/drive_log.txt" 2>&1
    python3 tools/car_signals.py changes "$d" > "$d/changes.txt"
    grep -hE 'engine warm|turbo hot|dna |film |[Ee]xception|error' "$d/media_log.txt" "$d/drive_log.txt" | tail -40
    echo "$d: changes.txt ($(wc -l < "$d/changes.txt") lines), media_log.txt, drive_log.txt" ;;
  *) sed -n '2,6p' "$0"; exit 2 ;;
esac
