# 60 — S1-PREP: preparation of the first car contact (NOT executed)

2026-12-20. Preparation and read-only inspection only. **Nothing was paired, advertised, connected or sent; the car and the head unit
were not touched; the main phone was not touched.** The Pi stayed rfkill soft-blocked throughout.

Question S1 has to answer, and nothing more:

> With the spare phone paired and HFP-connected to the car, does the VP2 try to **discover** (SDP) or **connect to** (RFCOMM) the phone's PCF
> service, UUID `2AA1B750-4346-420E-80CF-8F38CE1AD163`?

Evidence labels as in docs/14 §0: VERIFIED (checked by me today), CONFIRMED (static firmware evidence, cited), DEVICE (owner-observed),
INFERRED, UNKNOWN.

## 1. Verified current state (2026-12-20, ≈ 12:15 UTC)

| Item | State | How verified |
|---|---|---|
| Git | clean, HEAD `5dca6db` (S0.4.1 docs) | `git status`, `git log` |
| Companion source version | 0.4.1, versionCode 6 | `app/build.gradle.kts` |
| APK on the test phone | 0.4.1 / 6, SHA-256 `0a338d4e…2ed7`, **identical to doc 59's artifact** | pulled `base.apk`, `sha256sum` |
| Fresh rebuild from `5dca6db` | SHA-256 `42c6d79e…223a`; **all 17 zip entries byte-identical** to the installed APK; only the container/signing block differs (timestamps) | `gradlew clean :app:assembleDebug`, unzip + `diff -r` |
| Test phone | Redmi Note 10 Pro M2101K6G, LineageOS 23.2-20261126, wireless adb `192.168.0.13:41771` (port changes) | `getprop` |
| Test phone Bluetooth | adapter **ON**, connection state DISCONNECTED, **1 bond: `raspberrypi` (…:58:ED)**, **not paired with the car** | `dumpsys bluetooth_manager` |
| Companion config | transport **SIMULATOR**, source MOCK, `dcc_answer=true`; **no foreground service, no RFCOMM listener**; BLUETOOTH_CONNECT granted | `run-as … shared_prefs`, `dumpsys activity services` |
| Test phone lock | keyguard showing at 12:13 UTC; **not showing at 12:15 UTC**. I did not unlock it or send input; someone else did, or it timed out differently | `dumpsys window` |
| HCI snoop log | **off** (`persist.bluetooth.btsnooplogmode` empty, snoop setting EMPTY) | `getprop`, `dumpsys` |
| Logcat buffers | main 256 KiB (already full; VP2S writes 1 line/s), system 256 KiB | `logcat -g` |
| Clocks | phone and dev box agree to the second (UTC) | `date` both |
| Pi (`raspberrypi`, 192.168.0.12) | `hci0 soft=1 hard=0` (**soft-blocked**); BlueZ 5.82; paired only with the test phone `02:00:00:00:00:01`; `btmon`, `sdptool` present; S0.4 results in `~/vp2-s04` | `tools/s1/pi_snapshot.sh` |
| Main phone | not touched, not inspected | — |
| Head unit | 12.00.24.01 (DEVICE, doc 32). After that update the owner had to **re-pair** the main phone; music works; **calls, radio, CD after update not reported** | doc 32 §1 |
| Emulator | not used | — |

Snapshots: [`assets/s1/prep/`](../assets/s1/prep/).

## 2. What the code does today and why it is not fit for first contact

The firmware facts that matter (doc 49, CONFIRMED from `CVTOPCFLINKSRV.DLL` / `CVTOPCFCONNMGR.DLL`):

- The unit is the **RFCOMM client**. It finds the service by **SDP on the PCF UUID**, encrypted, as virtual port COM8.
- The dial is **triggered by HFP connected** (`CBTPort:handleBTNotif:HFP connected`).
- `CPCFLink::connectDevice` **refuses if another BT_HFP device is connected or connecting**.
- There is a policy engine with `startAutoConnect` / `autoConnectRetry`. **The retry interval is UNKNOWN.**
- Once a link is up, the host polls `/app/properties`. Refusals make it retry every 15 s. The popups `PCFNotConnectedStandard` etc. exist, but
  when they show is only partly traced (doc 49 §7).

The 0.4.1 "PCF · Bluetooth (dev)" mode (`BluetoothLinkAcceptor` → `PcfLinkService.begin` → `PcfLinkSession`) **accepts and fully serves**
any incoming connection:

- with DCC on (the current preference), it answers the DCC handshake;
- in either DCC mode, it answers SLIP/IPv4/ICMP/TCP and HTTP: `/app/properties` and `/navlink/*`.

That means application data would be sent to the VP2, which this first contact forbids. Turning DCC off does not change this, because TCP
and HTTP are still answered.

The app has **no observe-only path**. It also writes **no evidence file**: its own lines go only to logcat, and the 256 KiB main buffer
holds about 3–4 minutes of VP2S output.

**Missing prerequisite C1 (smallest change, NOT implemented):** a debug-only transport, "PCF · Observe (dev)" (launch extra
`transport=pcfobs`):

1. Opens the same secure RFCOMM server and SDP record (`listenUsingRfcommWithServiceRecord`, PCF UUID). This reuses `BluetoothLinkAcceptor`
   unchanged.
2. On accept, records the time (UTC ms), the remote address and name, and every inbound byte (hex dump of the first 2 KiB, then counts
   only). It records these to logcat (tag `VP2O`) **and** to an app-private file, `files/s1-observe.log` (read back with `run-as … cat`).
3. **Never writes a byte** to the socket. No `PcfLinkSession`, no DCC answer, no SLIP/TCP/HTTP.
4. Closes the socket after **10 s** or on end of stream. After **3 accepts**, or **10 min** listening, whichever comes first, it closes
   the server socket, which also removes the SDP record, and stays stopped. This bounds how long the unit can retry against a silent peer.
5. Also has a stop extra (`transport=simulator` already exists and closes the listener).

Size estimate: one new class (≈ 80 lines next to `BluetoothLinkAcceptor`), one transport enum value + extra, JVM tests with a fake `ByteLink`
proving "zero bytes written" and the 3-accept/10-min caps. It would be 0.4.2, and it needs a Pi bench rehearsal first (§5, step R).

## 3. Proposed test sequence (owner-operated in the car; for approval, not executed)

Two stages. **Stage B runs only if stage A ends clean.** Stop rules (§6) apply at every step.

**Preconditions**

- P1. C1 implemented, tested, and the Pi bench rehearsal (R) passed. Each of these needs approval.
- P2. HCI snoop log on the test phone set to *Enabled (full)*: Developer options → "Enable Bluetooth HCI snoop log", then Bluetooth
  off/on. This is a phone setting and needs the owner, because the phone is not rooted (`ro.debuggable=0`). It is the **only** evidence
  that can show an SDP query from the car. Logcat alone cannot.
- P3. Main phone: Bluetooth off, or the phone kept away from the car, for the whole test. This is required, not just tidy:
  `connectDevice` refuses while another HFP phone is connected. The owner does this; I do not touch it.
- P4. A way to read the phone after the test: back home on Wi-Fi via wireless adb (evidence lives on the phone: the btsnoop file, the C1
  file log). Live adb in the car is optional (UNKNOWN whether the home Wi-Fi reaches the car).
- P5. The owner writes down the car's paired-device list **before** starting (count and names), without changing it.

**Stage A — HFP only, no PCF service advertised** (baseline; the phone is in Simulator mode, exactly as now)

| # | Who | Step | Record |
|---|---|---|---|
| A0 | me | `phone_snapshot.sh … T0-pre`, start `phone_capture.sh` if adb reachable | T0 files |
| A1 | owner | car on, unit idle; check FM plays | log row |
| A2 | owner | pair the test phone from the head unit's normal Bluetooth pairing menu; on the phone accept pairing and "Phone calls" + "Media audio" only, **deny contacts/messages access** | time, PIN prompt, any unit message (photo) |
| A3 | owner | wait 3 min with HFP connected; note any unit popup | HFP/A2DP state |
| A4 | owner | one short call from the test phone (e.g. voicemail) on the car speakers; 30 s of music via A2DP | audio OK? |
| A5 | me (later) | snapshot T1; btsnoop: look for SDP requests from the car's address and whether any carries UUID `2AA1B750` | file refs |

Stage A answers "does it **search**" with no new software risk. HFP pairing of an ordinary phone is the unit's everyday function.

**Stage B — observe-only listener** (C1, the phone still writes nothing)

| # | Who | Step | Record |
|---|---|---|---|
| B1 | owner | with HFP connected, start Observe mode (from the app, or `am start … --es transport pcfobs` if adb is reachable) | time listener on |
| B2 | owner | wait up to 10 min, or until the app has stopped itself after 3 accepts; note popups; do not touch the unit's menus | accept times |
| B3 | owner | only if no accept is seen yet: turn the **phone's** Bluetooth off/on once so the unit re-dials HFP (and so PCF); nothing is changed on the unit | time |
| B4 | owner | repeat A4 (call + music) while the listener is still on, if it is | audio OK? |
| B5 | owner | stop: switch the app to Simulator (closes listener and SDP record) | time |
| B6 | me (later) | snapshot T2; pull `s1-observe.log`, btsnoop, logcat; `grep_evidence.sh` | file refs |

**What counts as evidence**

| Observation | Means |
|---|---|
| Pairing, HFP connected, A2DP streaming, calls work | **Nothing about PCF.** Ordinary Bluetooth |
| btsnoop: SDP ServiceSearch(Attribute)Request from the car with UUID `2AA1B750…` | the unit **looks for** the PCF service (stage A or B) |
| `VP2O accept` from the car's address, on the PCF server socket | the unit **connects** to the PCF service |
| Bytes in the accept dump (e.g. the DCC `CLIENT` string, or SLIP `0xC0` frames) | first sight of the unit's link protocol; recorded, never answered |
| Accept with 0 bytes and an immediate close | connection attempt without data; still a "yes" to the question |
| No SDP query for the UUID and no accept in 10 min with HFP connected | "no attempt seen" under these conditions (does not prove the unit never tries) |

## 4. Risk assessment

### 4.1 Verified facts

- The test phone currently has one bond (the Pi) and is **not** known to the car. The Pi is soft-blocked.
- 0.4.1's Bluetooth mode would answer DCC/TCP/HTTP on any accepted link (code, §2). So it is **not** used for S1.
- The unit's PCF client is started by HFP state, needs an SDP record for the UUID, and refuses while another HFP phone is
  connected (CONFIRMED static, doc 49).
- The owner has never used Uconnect LIVE or its phone app (DEVICE, S0). **Every phone the unit has ever served had no PCF service.**
  So "HFP connected, PCF service absent" is the unit's normal daily state. Stage A and the end of stage B return it to that state.
- After the 12.00.24.01 update, Bluetooth music works and the main phone had to be re-paired (DEVICE, doc 32). **No reliable head-unit
  recovery route is established** (doc 32 §3, doc 31). I do not propose one.

### 4.2 Risk by topic

| Topic | Assessment | Class |
|---|---|---|
| **Disturbing existing pairings** | Adding a phone through the normal menu is the unit's designed function. Unknowns: the unit's **maximum number of paired phones** and whether a full list **evicts the oldest** (it could drop the main phone's pairing), and whether the unit makes the **newest phone the preferred/auto-connect phone**, so the main phone does not reconnect automatically afterwards. Mitigation: P5 (read the list first); if the list looks full, **stop before A2**. A dropped main-phone pairing is undone by re-pairing it, as the owner already did in doc 32. | UNKNOWN (limit, eviction, preference); INFERRED (re-pair fixes it) |
| **VP2 auto-connecting to the advertised UUID** | Expected: this is what the test measures. It can only happen while the phone holds the SDP record (stage B, at most 10 min / 3 accepts). | CONFIRMED (client logic), UNKNOWN (actual behaviour on 12.00.24.01) |
| **Interference with HFP, A2DP, calls** | PCF RFCOMM shares the ACL link with HFP and A2DP. SCO is routed over PCM by default. A silent peer moves no data, so bandwidth is not an issue. Unknown: whether a failing RAS dial, retried by `autoConnectRetry`, disturbs the BT stack or audio on the CE side. Mitigation: B4 checks call and music while it happens; the 3-accept cap bounds retries. | CONFIRMED (shared link, SCO over PCM default); UNKNOWN (retry side effects) |
| **Phone service crash / Bluetooth toggled** | Phone side: the socket closes and the unit sees a dropped RFCOMM link, like a phone leaving the car. S0.4 showed the app recovers from SIGKILL and BT off/on (Pi peer). C1 has no session state to corrupt. Unit side: a dropped HFP/RFCOMM link is an everyday event (phone leaving the car), but the **PCF path's handling of it on the real unit is untested**. | VERIFIED (phone, vs Pi); INFERRED (unit treats it as a phone leaving) |
| **VP2 errors, hang, restart** | Possible: a PCF "not connected" popup while the dial fails (strings exist; trigger partly traced). Hang or restart: no evidence either way. The unit has run with LIVE-less phones every day, but it has **never seen a phone that advertises the UUID and then stays silent**. That is the new condition in stage B, and the reason stage B is capped and run only after stage A. | CONFIRMED (popup strings); UNKNOWN (hang/restart) |
| **Stopping without changing the unit** | Every stop action is on the phone: app → Simulator (closes listener and SDP record), else phone Bluetooth off. Then the unit is back to its everyday state, "no phone" or "phone without PCF". No unit menu is needed to stop. | VERIFIED (phone actions exist and were exercised in S0.4) |
| **Restoring the pairing state** | Phone: "Forget" the car in Android Bluetooth settings (owner, or I do it via UI only if the phone is unlocked by the owner). Car: removing the test phone from the unit's device list is a **normal unit menu action that only the owner can do**, and it is outside my authorisation. If it is not removed, the cost is one extra entry in the list. **Whether the unit fully restores the main phone as preferred afterwards is UNKNOWN**: re-pair it if needed. | VERIFIED (phone side); UNKNOWN (unit preference) |
| **Unit freezes or does not recover by itself** | The only actions available are the car's ordinary ones: ignition off, wait until the unit is dark, ignition on. **Whether that clears any PCF state is UNKNOWN.** There is **no verified recovery route** beyond that (doc 32). This risk cannot be reduced to zero off-car; accepting it is the owner's decision. | UNKNOWN |

### 4.3 Unexpected behaviour (stop triggers)

Stop at once (§6) on any of:

- an error popup that does not clear by itself within 30 s;
- the unit's screen freezing, or touch or buttons not responding for 10 s;
- the unit rebooting (Alfa/Uconnect splash) without the ignition being cycled;
- a call or music dropping or stuttering on the test phone when it did not in stage A;
- the radio not playing;
- the main phone disappearing from the paired list;
- more than 3 accepts in less than 60 s (a tight retry loop).

Also stop on any phone-side `FATAL`/`ANR`, or on `VP2O` showing a **write**. A write must be impossible with C1 and would be a defect.

## 5. Equipment and software

| Item | Status |
|---|---|
| Test phone (Redmi Note 10 Pro, LineageOS 23.2) with the companion | ready; needs C1 (0.4.2) and P2 btsnoop |
| APK of record today | 0.4.1, `0a338d4e146316c5f45da20bfe82105619ce58686ac028438293fa99c1902ed7` (installed). Rebuild from `5dca6db` gives identical contents (zip-level hash differs, see §1). **Not to be used for stage B** |
| C1 APK (0.4.2) | not built; hash to be recorded at build |
| `tools/s1/phone_snapshot.sh` | read-only state snapshot (bonds, profiles, prefs, FGS, keyguard, snoop) — dry-run done today |
| `tools/s1/phone_capture.sh` | live logcat capture, UTC, no buffer clearing |
| `tools/s1/grep_evidence.sh` | separates HFP/A2DP lines from SDP/RFCOMM/PCF lines offline |
| `tools/s1/pi_snapshot.sh` | read-only Pi BT state (never unblocks) — dry-run done today |
| Test log template | [`assets/s1/test-log-template.md`](../assets/s1/test-log-template.md) (events, HFP/A2DP/PCF state columns, normal-function checks, stop record) |
| Pi | **Role is limited.** Its onboard controller cannot sniff the phone ↔ car BR/EDR link, and it sits wired at home, so it is **not an in-car observer**. Its use: **bench rehearsal R** of C1 before the car. The Pi acts as the unit: it connects to `pcfobs` and sends DCC `CLIENT` and SLIP bytes, and we check that the phone logs and writes 0 bytes, closes at 10 s, stops after 3 accepts, and that the SDP record disappears. R needs the Pi's Bluetooth **unblocked, so it needs your separate approval**, then re-blocking |
| Owner's phone camera | photos of the unit screen (pairing, popups, device list) |

## 6. Stop and cleanup

**Stop (any time, in this order, stop as soon as the trigger clears):**

1. On the test phone: companion → Simulator (closes the PCF listener and SDP record). With adb:
   `adb -s <ser> shell am start -n com.slp.vp2companion/.MainActivity --es transport simulator`.
2. If the unit still misbehaves: test phone Bluetooth **off** (quick settings). The unit is now in its "no phone" state.
3. If the unit still misbehaves: ignition off, wait until the unit is dark, ignition on. Record the time. **Beyond this there is no
   known recovery; do not try menus, resets or developer settings.**
4. Write the stop record (time, trigger, action, result), and take photos.

**Cleanup (after any run):**

| Where | Action | Who |
|---|---|---|
| Test phone app | Simulator mode, no FGS (verify with `phone_snapshot.sh … T9-post`) | me / owner |
| Test phone bonds | "Forget" the car; must end with the Pi as the only bond, as at T0 | owner (UI), verified by me |
| Test phone btsnoop | back to *Disabled*, after the log is pulled | owner |
| Car device list | remove the test phone through the normal menu, **only if the owner chooses to**; compare with the P5 list | owner |
| Main phone | Bluetooth back on; confirm it reconnects, plays music and makes a call; re-pair it if it was dropped | owner |
| Pi (after rehearsal R only) | `echo 1 > /sys/class/rfkill/<hci0>/soft`, confirm `soft=1`; pairing with the test phone stays, as now | me |
| Evidence | `docs/assets/s1/run-<date>/` (log, snapshots, grep output, photos); the raw btsnoop stays outside git if it holds contact or call data | me |

## 7. Missing prerequisites (nothing here is done; each needs your go)

1. **C1 observe-only transport** (code, 0.4.2), with JVM tests, the full Gradle suites, lint, assembleDebug and the APK hash.
2. **Rehearsal R** on the Pi (needs Pi Bluetooth unblocked, then re-blocked).
3. **P2** btsnoop enabled on the test phone (owner, Developer options).
4. **P3/P5** owner-side car preparation: main phone off/away; read the paired-device list.
5. Optional, cheap: a "Restart service" launch extra (doc 59 §7). It is not needed for S1.

## 8. Recommendation

**NO-GO for car contact today.** The current build would answer the unit with PCF/HTTP data. There is no observe-only mode, and the
phone's logcat buffer cannot hold the evidence.

**GO is recommended for the next step:** implement C1 (0.4.2) and run rehearsal R on the Pi. After that, **stage A** is low-risk: it is an
ordinary phone pairing with logging, and it can be approved on its own. **Stage B** is the first time the unit sees a phone that
offers the PCF service. It should be approved separately after stage A's result, with the residual risk in §4.2 accepted explicitly: an
unknown unit reaction to a silent PCF peer, and no verified recovery beyond an ignition cycle.
