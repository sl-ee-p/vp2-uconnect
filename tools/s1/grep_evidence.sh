#!/usr/bin/env bash
# S1-PREP (docs/60): pull the lines that separate HFP/A2DP events from PCF RFCOMM events out of a logcat capture.
# Offline, read-only. Usage: grep_evidence.sh <logcat-file>
F=${1:?logcat file}
echo "== HFP / A2DP (ordinary profile activity, NOT PCF evidence)"
grep -E -i 'HeadsetStateMachine|HeadsetService|A2dpStateMachine|A2dpService|AvrcpTarget' "$F" | grep -i -E 'connect|state|audio' | head -200
echo "== SDP / RFCOMM server activity (2aa1b750 = PCF UUID)"
grep -E -i '2aa1b750|rfcomm|bt_rfc|sdp' "$F" | head -200
echo "== companion PCF link events and status (VP2S)"
grep -E 'pcf link (up|down)|VP2S' "$F" | grep -E -i 'pcf|link' | head -200
echo "== crashes / ANR"
grep -E 'FATAL EXCEPTION|ANR in|am_crash|am_anr' "$F" | head -50
