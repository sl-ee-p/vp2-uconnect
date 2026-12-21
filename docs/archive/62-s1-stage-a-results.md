# 62 — S1 Stage A: HFP only, PCF service not advertised (results)

2026-12-20. **Owner-approved Stage A** (doc 60 §3).
- The owner paired the spare test phone with the car from the head unit/phone UI, connected it, and enabled the HCI snoop log.
- I only read state from the phone: snapshots, logcat and two bugreports.
- **Observe mode was not started and no PCF service was advertised; nothing was sent to the head unit by me.** No head-unit menu was
  used by me; the Pi stayed soft-blocked; the main phone was not touched by me.

## Answer

**Yes: the VP2 looks for the PCF service by SDP right after the phone's HFP connection comes up.** (VERIFIED, HCI snoop)

| UTC | Direction | Packet (decoded) |
|---|---|---|
| 13:14:36.7 | — | bonding starts (owner), SSP numeric comparison |
| 13:14:43.6 | — | bonded |
| 13:14:44.7 | phone ↔ car | A2DP connected (SBC 44.1 kHz) |
| 13:14:44.9 | phone → car | HFP RFCOMM link to the car's channel 4 (closed 13:14:50.2, reopened 13:14:50.4) |
| **13:14:53.875** | **car → phone** | L2CAP on PSM 1 (SDP), then **SDP `ServiceSearchAttributeRequest`**: pattern = UUID128 **`2AA1B750-4346-420E-80CF-8F38CE1AD163`**, max 0x0FF8 bytes, attribute list = **0x0004 (ProtocolDescriptorList)**, i.e. "which RFCOMM channel is the PCF service on?" |
| 13:14:53.877 | phone → car | `ServiceSearchAttributeResponse`, byte count 2, **empty sequence (`35 00`)**: no such record (correct; Observe was off) |
| **13:14:54.184** | **car → phone** | the same request again on a new SDP channel (0.3 s later) |
| 13:14:54.186 | phone → car | the same empty answer |
| 13:14:54.5 / 13:15:02–03 | car → phone | ordinary inbound RFCOMM to the phone's own services (channels 4 and 5, app uid 1002 = Bluetooth: PBAP/MAP sockets) |
| 13:14:57.0 | phone → car | MAP notification client (OBEX) to the car's channel 1 |
| 13:14:53.9 → 13:20:00 | — | **no further PCF search** in ≈ 5 min of continuous HFP + A2DP connection |

Raw request (packet #658):
```
02 0220 2400 | 2000 4d00 | 06 0000 001b 35 11 1c 2aa1b750 4346 420e 80cf 8f38ce1ad163 0ff8 35 03 09 0004 00
ACL h=2      | L2CAP len=32 cid=0x004d | SDP SSAReq tid=0 plen=27 pattern{UUID128 PCF} maxbytes attrs{0x0004} cont=0
```
Full extract: [`assets/s1a/pcf-sdp-packets.txt`](../assets/s1a/pcf-sdp-packets.txt) (made with `tools/s1/snoop_find_uuid.py`).

### What this shows, and what not

- **CONFIRMED on the real unit (was CONFIRMED static only, doc 49):** with 12.00.24.01, the PCF client is triggered by the phone's
  HFP connection and looks for UUID 2AA1B750 over SDP, asking for the protocol descriptor (RFCOMM channel). This matches
  `CBTPort:handleBTNotif:HFP connected` → `connectDevice` → port setup with `uuidService` = PCF GUID.
- **Discovery is distinct from ordinary pairing/HFP:** the request names the PCF UUID explicitly. Pairing, HFP, A2DP, PBAP and MAP
  happened around it and are not evidence of PCF support.
- **Retry behaviour, no service present:** two searches 0.3 s apart, then nothing for ≥ 5 min while HFP stayed up. So `autoConnectRetry`
  does **not** poll SDP while the service is absent. It probably runs on the next HFP connection (INFERRED; not tested).
- **Not shown:** whether the unit then opens RFCOMM, what it sends first, how it reacts to a silent peer. That is Stage B.

## Normal function (owner observations needed)

From the phone's side:
- HFP is connected and the car is the active HFP device;
- A2DP connected, audio started at 13:15:10.97 and again at 13:15:14.10, codec SBC;
- no crash (`FATAL`/ANR) in the phone logs.

**Not yet confirmed by the owner:** call audio on the car speakers, music quality, radio, any popup or error on the head unit, and the
main phone's state.

## Deviations from the doc 60 plan (for the record)

- **Contacts and messages:** at pairing, PBAP (contacts) and MAP (messages) were **allowed** for the car (connection policy 100). The
  car read the phone's SMS store via MAP right after connecting (`MmsProvider` queries, 13:14:57). Doc 60 A2 suggested denying both.
  This does not affect the PCF finding. It is the owner's choice; it can be changed in Android Bluetooth settings → the car → toggles.
- **An extra device appeared:** the phone now also lists an LE device "MC701007734", bonded or seen. I did not add it, and it is not the car. Its origin is unknown;
  it may be a nearby LE device that was paired or seen during the session.
- **Car name:** the car's Bluetooth name includes what looks like a full VIN. It is redacted in the committed files. Raw logs and the
  bugreports (they contain personal data) are kept **outside git** in `~/research/vp2/s1a/`.
- **Logcat:** the live capture started at 13:16:33, after the pairing. The 13:14 events came from the logcat ring buffer, dumped at
  13:17, plus the snoop log, so no evidence was lost.

## Device state now

- **Test phone:** paired and connected to the car (HFP + A2DP, plus PBAP/MAP allowed); companion 0.4.2 in Simulator mode; **Observe not
  running** (last observer record is the rehearsal's 13:08:38 FINISH); no foreground service; btsnoop on (owner).
- **Pi:** soft-blocked, untouched since S1-PREP-2. **Head unit, main phone:** not touched by me.

## Next

**Stage B** (Observe on, at most 10 min / 3 links, nothing sent) needs your separate approval. Stage A shows how to trigger it:
1. start Observe from the open app;
2. then make the unit search again by giving it a **new HFP connection**: phone Bluetooth off/on, or let the car reconnect. A search
   happens only on HFP connect, not periodically.

The doc 60 §4.2 residual risk still applies: how the unit reacts to a phone that offers the service and then stays silent is unknown,
and there is no recovery beyond an ignition cycle.
