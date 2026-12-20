# 63 — S1 Stage B: observe-only PCF listener with the car (results)

2026-12-20. **Owner-approved Stage B** (doc 60 §3).
- Test phone: paired and HFP/A2DP-connected to the car since Stage A (doc 62); companion 0.4.2; btsnoop on.
- Observe mode was the only PCF code active. It accepts but **never writes**, holds a link at most 10 s, and allows at most 3 links /
  10 min.
- **Nothing was sent to the head unit by the app.** No head-unit menu was used by me. The owner pressed the unit's Media button once
  and had music playing.

## Answer

**No PCF connection attempt was seen.** In this session, the unit did not search for the PCF service again, so it never got as far as
opening RFCOMM. (VERIFIED: observe log + HCI snoop)

| UTC | Event | Evidence |
|---|---|---|
| 13:24:17.7 | Observe started from the open app; foreground service connectedDevice; listening | `observe-B.log`, snapshot |
| 13:24:17 – 13:25:11 | no link (expected: Stage A showed the unit searches only on HFP connect) | observe log |
| 13:25:20 – 13:25:24 | **B3:** phone Bluetooth off/on (adb), once | `toggle.txt` |
| 13:25:26.8 | PCF server and SDP record reopened automatically (RFCOMM channel 8, "VP2 Companion PCF") | `dumpsys bluetooth_manager` socket table |
| 13:25:26 – 13:25:33 | the phone reconnects HFP + A2DP to the car. The car opens 2 SDP channels (13:25:31, 13:25:32) and its usual RFCOMM links (phone channels 4/5: PBAP/MAP; MAP notification to the car's channel 1) | snoop, logcat |
| 13:25:26 → 13:30:35 | **no SDP request containing UUID 2AA1B750** (`snoop_find_uuid.py`: 0 hits); no further car-opened SDP channel after 13:25:32 | snoop (two bugreports) |
| 13:29:14 | owner pressed Media: A2DP audio stopped/started; no SDP, no RFCOMM to channel 8 | snoop, A2DP state log |
| 13:31:31.7 | Observe stopped (owner: no further trigger is available); listener → DISCONNECTED, service ended | observe log, socket table |

Observe log for the whole stage: `START … / FINISH reason=stopped by user links=0 bytesIn=0`.

## Interpretation

- Stage A: the first HFP connection after pairing → 2 PCF searches, both answered "no record". Then none for ≥ 5 min.
- Stage B: the same phone, an HFP reconnect within the same ignition cycle → **no PCF search**, although the record was now present.
- **INFERRED:** the unit caches the negative SDP result for this phone, or remembers it per session, and does not re-query after a
  plain HFP reconnect. Candidate triggers for a new search, all UNVERIFIED: an ignition/unit restart, removing and re-pairing the phone,
  or a different phone. This matches `CPCFPolicyEngine` having its own `startAutoConnect`/`autoConnectRetry` state (doc 49 §4). It is
  not a plain "HFP connected" hook every time.
- Music/Media and A2DP do **not** trigger PCF. This is consistent with the firmware: PCF is keyed to `BT_HFP`.
- Not shown, still UNKNOWN: whether the unit opens RFCOMM once it finds the record, what it sends first, and how it reacts to a silent
  peer.

## Normal function during Stage B

- No phone-side crash/ANR during the stage. The only crash lines in the capture are the rehearsal's 12:53 D-R2 crashes, replayed from
  the buffer and already fixed.
- HFP and A2DP reconnected by themselves after the toggle. Music resumed after the Media press (owner).
- **Owner to confirm:** no popup or error on the head unit, radio still fine, and the main phone when it is used again.

## State now

- **Test phone:** still paired and connected to the car (HFP + A2DP, PBAP/MAP allowed); Simulator mode; **Observe stopped, no PCF
  record, no foreground service**; btsnoop on.
- **Pi:** soft-blocked (untouched). **Head unit, main phone:** not touched by me.
- Raw logs and bugreports (personal data, VIN in the car's name) stay outside git: `~/research/vp2/s1b/`. Committed snapshots are
  redacted.

## Next options (each needs your decision)

1. **Repeat Stage B with a fresh trigger.** Start Observe *before* the unit's first HFP connection of an ignition cycle: phone
   Bluetooth on, Observe on, then ignition on. Stage A says the first connection triggers the search. Same limits, nothing sent.
   This is the cheapest next test.
2. If (1) shows no search either: remove the test phone on the phone side only and re-pair it, with Observe already running. This needs
   the owner at the car UI.
3. Leave the phone paired, or unpair it (phone: Forget; car list: owner's choice), and stop here.
