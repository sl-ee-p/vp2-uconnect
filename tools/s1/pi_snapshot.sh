#!/usr/bin/env bash
# S1-PREP (docs/60): READ-ONLY snapshot of the Raspberry Pi's Bluetooth state (rfkill, BlueZ pairings).
# Never unblocks Bluetooth. Usage: pi_snapshot.sh <out-dir> <label> [ssh-target]
set -euo pipefail
OUT=${1:?out dir}; LABEL=${2:?label}; PI=${3:-claude@192.168.0.12}
mkdir -p "$OUT"; F="$OUT/$LABEL-pi.txt"
ssh -o BatchMode=yes -o ConnectTimeout=5 "$PI" '
  echo "## $(hostname) utc=$(date -u +%FT%T.%3NZ)"
  for d in /sys/class/rfkill/*; do echo "$(cat $d/name) $(cat $d/type) soft=$(cat $d/soft) hard=$(cat $d/hard)"; done
  echo "## paired"; timeout 5 bluetoothctl devices Paired 2>&1 | tail -n +1
' > "$F" 2>&1
echo "wrote $F"; cat "$F"
