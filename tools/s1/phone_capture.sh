#!/usr/bin/env bash
# S1-PREP (docs/60): stream the test phone's logcat (main, system, crash) with UTC timestamps to a file.
# READ-ONLY: does not clear buffers, change settings or start anything. Stop with Ctrl-C.
# The main buffer is only 256 KiB (VP2S logs 1 line/s), so this must run live over adb for the whole test.
# Usage: phone_capture.sh <adb-serial> <out-dir>
set -euo pipefail
SER=${1:?adb serial}; OUT=${2:?out dir}; mkdir -p "$OUT"
F="$OUT/logcat-$(date -u +%Y%m%dT%H%M%SZ).txt"
echo "capturing to $F (Ctrl-C to stop)"
exec adb -s "$SER" logcat -b main,system,crash -v threadtime,UTC,year > "$F"
