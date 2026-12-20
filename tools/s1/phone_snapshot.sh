#!/usr/bin/env bash
# S1-PREP (docs/60): READ-ONLY snapshot of the test phone's Bluetooth and companion state.
# Changes nothing on the phone: only getprop, dumpsys, run-as cat, date.
# Usage: phone_snapshot.sh <adb-serial> <out-dir> <label>   (label e.g. T0-pre, T5-post)
set -euo pipefail
SER=${1:?adb serial}; OUT=${2:?out dir}; LABEL=${3:?label}
mkdir -p "$OUT"; F="$OUT/$LABEL-phone.txt"
A=(adb -s "$SER" shell)
{
  echo "## $LABEL  host_utc=$(date -u +%FT%T.%3NZ)  phone=$("${A[@]}" date -u +%FT%TZ)"
  echo "## model / build";   "${A[@]}" getprop ro.product.model; "${A[@]}" getprop ro.lineage.version
  echo "## companion";       "${A[@]}" dumpsys package com.slp.vp2companion | grep -E 'versionName|versionCode|BLUETOOTH_CONNECT: granted'
  echo "## companion prefs"; "${A[@]}" 'run-as com.slp.vp2companion sh -c "cat shared_prefs/*"' 2>&1 || true
  echo "## companion FGS";   "${A[@]}" dumpsys activity services com.slp.vp2companion | grep -E 'ServiceRecord|isForeground' || echo "none"
  echo "## keyguard";        "${A[@]}" dumpsys window | grep -E 'isKeyguardShowing' || true
  echo "## adapter / bonds / profiles"
  "${A[@]}" dumpsys bluetooth_manager | grep -E '^\s*(enabled|state|State|ConnectionState|Bonded devices):' || true
  "${A[@]}" dumpsys bluetooth_manager | grep -A30 'Bonded devices' | grep -E '\(Public|\(Random|UUIDs' || true
  echo "## HFP (HeadsetService) / A2DP excerpts"
  "${A[@]}" dumpsys bluetooth_manager | grep -A12 -E '^\s*(HeadsetService|A2dpService|Profile: HeadsetService|Profile: A2dpService)' | head -60 || true
  echo "## snoop setting";   "${A[@]}" getprop persist.bluetooth.btsnooplogmode
} > "$F" 2>&1
echo "wrote $F"
