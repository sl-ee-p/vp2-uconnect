# 61 — S1-PREP-2: passive PCF observation (Observe mode, 0.4.2) and Pi rehearsal

2026-12-20. Owner approval: implement a debug-only Observe mode; temporarily unblock the Pi's Bluetooth for an off-car rehearsal
and restore it afterwards. **Not approved and not done:** car pairing, advertising near the car, Stage A/B, any VP2 contact.
Devices: the API 36 emulator, the spare test phone (`192.168.0.13`, not paired with the car), and the Pi (`raspberrypi`) as the RFCOMM client.
Commits: `21f8bd7` (observer, 0.4.2), `9309b80` (rehearsal fixes), docs separately.

## Result

| Requirement | Result |
|---|---|
| Advertise the PCF UUID, accept RFCOMM | **PASS** (SDP record seen from the Pi; links accepted) |
| No application bytes written (no DCC, no HTTP/properties/NavLink) | **PASS**: 0 bytes received by the Pi on every link (14 links); `bytesOut=0` in every CLOSE record; no write path in the code (§2) |
| Bytes recorded exactly, without interpretation | **PASS**: phone hex dump = bytes sent by the Pi, byte for byte (links 1–3, 97 B each; a 14 B peer-close link) |
| Time, peer address, connect/disconnect, counts, reasons | **PASS** (log format §3) |
| Persistent, bounded log; storage errors visible | **PASS**: `files/s1-observe.log` + one rotated `.1`, ≤ 256 KiB each; errors counted, shown in the status/VP2S line and the event log (JVM-tested; no device storage fault was induced) |
| Close a link after 10 s | **PASS**: the phone reset each link after 10.01–10.02 s (Pi-measured) |
| Stop after 3 links / 10 min | **PASS** for 3 links (SDP record gone, 4th attempt "no PCF SDP record", direct connect to the old channel refused). 10 min: **PASS** (START 12:58:38.3, FINISH 13:08:38.3 "limit: listened 600000 ms", record gone, service ended) |
| Explicit, reliable stop | **PASS**: chip, adb broadcast (works on a running or background process and a locked phone), mid-link stop closed the link 2.2 s after ACCEPT |
| No automatic restart | **PASS**: never persisted; after force-stop + relaunch "never started" and no SDP record; a finished observer cannot be restarted (one-shot) |
| Normal PCF · Bluetooth mode unchanged | **PASS**: `pcf_sim --rfcomm` from the Pi, 20 s: DCC answered, 19 states, judge ok, 0 invalid/errors/retx |

Two defects were found **by the rehearsal** and fixed before the final runs (§4). In both cases nothing was sent to the peer.

## 1. Design

- **`com.slp.pcf.PcfObserver`** (`pcf/src/main/kotlin/com/slp/pcf/Observer.kt`) is a separate class, not a mode of `PcfLinkService`.
  - Its constructor takes only a `LinkAcceptor`, an `ObserveSink`, limits and clocks.
  - Each accepted link is wrapped in a private `ReadOnlyLink` that exposes `read` and `close` only. The observer therefore **cannot**
    call `write`.
  - It holds no `PcfRouter`, `PcfLinkSession`, `PcfConfig`, DCC, SLIP, TCP, HTTP or NavLink object. A JVM test asserts this by reflection
    on its fields.
- **State machine:** IDLE → LISTENING ⇄ OBSERVING → FINISHED. FINISHED is terminal: `start()` returns false afterwards.
- **Limits** (`ObserveLimits`):
  - hold 10 s per link;
  - 3 links, or 10 min of total listening, whichever comes first. Then the server socket is closed, which also removes the SDP
    record.
  - The hex dump covers the first 2 KiB per link; beyond that only counts are recorded.
  - Links are handled one at a time.
- **Bluetooth:** the existing `BluetoothLinkAcceptor` (secure RFCOMM, `listenUsingRfcommWithServiceRecord`, PCF UUID) and `BluetoothByteLink`
  are reused **unchanged**. The normal PCF transport was not modified.
- **App wiring** (`CompanionApp.observe`, debug builds only):
  - **Refused** while PCF · Bluetooth is selected, because both would hold the same UUID. Selecting PCF · Bluetooth stops the observer.
  - **Refused** without BLUETOOTH_CONNECT.
  - **Refused, and rolled back,** if the foreground service cannot be started (§4 D-R1).
  - Runs under the existing foreground service with the connectedDevice type. When the observer finishes, the service type is
    recomputed.
  - The service's `onDestroy` stops a running observer ("service ended"), checked 0.5 s later so that a stale destroy does not hit a new
    start (§4 D-R2).
  - **Never persisted.**
- **Controls:**
  - chip "Observe PCF only (dev)" (synced with the real state);
  - launch extra `--es observe start|stop` (applies on a cold start only, see §6);
  - **adb broadcast** `am broadcast -n com.slp.vp2companion/.ObserveControlReceiver -a com.slp.vp2companion.OBSERVE --es cmd start|stop|status`.
    The receiver is exported but guarded by `android.permission.DUMP`, which the adb shell has and apps do not. It is a no-op in release
    builds.
- **Release builds:** the chip is hidden, the receiver and extra are ignored, and `observe()` returns "debug builds only". This was checked
  by code inspection only; no release build was made.

## 2. Security and reliability review

| Check | How verified |
|---|---|
| No application-level byte is written | **Structural:** `ReadOnlyLink` has no write; `grep` finds no `.write`/`outputStream`/router/session/SLIP/HTTP/DCC reference in `Observer.kt`. **Tests:** a spy link counts 0 writes; the peer end receives 0 bytes after DCC + SLIP-framed HTTP input. **Device:** the Pi received 0 bytes on all 14 links. Note: the Bluetooth stack itself still sends RFCOMM/L2CAP **link-layer** frames (SABM/UA, MSC, credits, DISC on close), as for any RFCOMM socket. Those are not application data |
| DCC/HTTP/NavLink unreachable | no references in the class (reflection test); protocol-looking input (DCC `CLIENT`, SLIP + `GET …/app/properties`, `/navlink/hello`, `QUIT/STOP/SINK`) ×50 changes nothing but counters |
| Limits and timeouts | JVM tests (hold, 3 links, total listen time cutting an active link) + device (10 s, 3 links, 4th refused, 10 min in §5 R7) |
| Unexpected input cannot trigger commands | the input is only hex-encoded into the log; nothing parses it |
| Log bounded | `BoundedFileSink`: ≤ 2 × 256 KiB, rotation tested; one record is also truncated to the cap |
| Clean stop after service termination / no restart | service-destroy hook (delayed check); process death ends everything; never persisted (device: force-stop → relaunch → "never started", no SDP record) |
| Personal data | only the peer's Bluetooth name and address and the raw bytes it sends on the PCF channel. No contacts, messages, call audio, HFP/A2DP data or location |

## 3. Log format (`files/s1-observe.log`, UTC)

```
2026-12-20T12:51:08.081Z ACCEPT #1 peer=rfcomm raspberrypi 02:00:00:00:00:02
2026-12-20T12:51:08.083Z RX #1 off=0 len=97 hex=533152454845415253414c2d317c434c49454e54c0474554…
2026-12-20T12:51:18.085Z CLOSE #1 reason=hold timeout 10000 ms bytesIn=97 bytesOut=0 durationMs=10004
2026-12-20T12:51:38.856Z FINISH reason=limit: 3 links links=3 bytesIn=291
```

Read back with `adb shell run-as com.slp.vp2companion cat files/s1-observe.log`. The same lines also go to logcat, tag `VP2O`.
A process kill leaves a START with no FINISH. The next START implies that the previous observer ended.

## 4. Defects found in the rehearsal (fixed)

**D-R1: observer without a foreground service (found in run R0).**
- What happened: the observer was started by the adb broadcast while the app was not running. `startForegroundService()` was refused in
  the background ("not allowed due to mAllowStartForeground false"). The process was then cached and frozen, but the observer still
  reported "listening".
- Effect: the Bluetooth stack completed four RFCOMM connections from the Pi and held them, while the frozen thread did not read, time out
  or count them. So the 10 s and 3-link limits were **not enforced**, and the 4th link was accepted.
- **0 bytes reached the Pi.** When unfrozen, the observer accepted one queued link and stopped cleanly.
- Fix: `updateService()` now reports whether the service start succeeded. `observe(true)` stops the observer and returns
  "refused, foreground service not allowed now" if it did not. Verified: a background broadcast start is refused, with no SDP record.
- Consequence for use: **start Observe from the open app** (chip, or cold-start extra), not by a broadcast to a stopped app. Stop works
  from anywhere.

**D-R2: service stop/start race (found in run R4→R5).**
- What happened: on a cold start, the app restored PCF · Bluetooth, started the foreground service, and was then switched to Simulator in
  the same moment. That stopped the service before it had called `startForeground`, and Android killed the app
  (`ForegroundServiceDidNotStartInTimeException`). Separately, the late `onDestroy` of that service instance stopped the new observer,
  and the stop was logged with the wrong reason ("stopped by user").
- The crash path is in the 0.4.x service handling: any fast "PCF · Bluetooth → another mode" switch could hit it. It was not caused by
  Observe, only exposed by it.
- Fix:
  - service stops are deferred while a start is pending (bounded to 10 s, Android's own deadline);
  - the destroy hook re-checks after 0.5 s;
  - `stop(why)` now records the caller's reason (new JVM test `stopReasonIsRecordedAsGiven`).
- Verified: the exact sequence three times; observer LISTENING each time, no new crash.

## 5. Rehearsal record (phone ↔ Pi, no car)

Phone: 0.4.2 installed, not paired with the car (only bond: `raspberrypi`), Simulator mode. Pi: Bluetooth unblocked at 12:48 UTC,
`btmon` capture running.

| Run | What | Result |
|---|---|---|
| R0 | background broadcast start, 4 links | **defect D-R1** (above); 0 bytes to the Pi |
| R1 | open-app start; SDP; links 1–4 (Pi holds 15 s, sends a marker + `CLIENT` + SLIP-framed `GET http://192.168.1.1/app/properties?gps=1`) | record on ch 14; links 1–3 accepted, reset by the phone at 10.02 s, rx 0 B; **4th: no SDP record**; direct connect to ch 14: **refused (ECONNREFUSED)**; log bytes = sent bytes exactly |
| R2/R3 | explicit stop by broadcast | stop at 2.2 s into a link: link reset at 2.23 s, `CLOSE reason=stopped by user`, reconnect: no record, foreground service gone |
| — | force-stop while listening, relaunch without extra | record gone at once; status "never started"; no record |
| R4 | normal PCF · Bluetooth (`pcf_sim --rfcomm`, 20 s) | navlink_valid, judge ok, DCC answered, 19 states, 0 invalid/errors/retx |
| — | Observe while PCF · Bluetooth is selected | refused |
| R5 | after the D-R2 fix: D-R2 sequence ×3, then links 11–14 | no crash; 3 links reset at 10.01–10.02 s, rx 0; 4th: no record; foreground service ended at the limit |
| R6 | peer closes after 2 s | `CLOSE reason=closed by peer bytesIn=14` |
| R7 | 10 min listening (one peer-close link at the start, then idle) | FINISH exactly 600 s after START; SDP record gone; foreground service ended |
| — | Pi `btmon` capture over all runs | phone → Pi RFCOMM frames on every observer channel (12, 14, 15, 16, 29, 30) are **empty credit frames only**; the only phone data frames are on ch 18 (R4, normal mode, expected) and the multiplexer control channel |

Evidence: [`assets/s1prep2/`](../assets/s1prep2/) (Pi JSON per link, observe log, phone snapshots, emulator screenshots). The Pi `btmon`
capture stays on the Pi (`~/vp2-s04/s1p2/btmon.snoop`).

## 6. Tests and checks

| Suite | Result |
|---|---|
| Kotlin `:pcf` | 63/63 (+13 `ObserverTest`: accept + exact bytes + 0 writes; no handler reachable (reflection + protocol input); hold timeout; peer close; 3-link cap; 10-min cap cuts an active link; explicit stop mid-link + one-shot; stop-before-start; stop reason; hex cap; sink failure counted, observation continues; file rotation cap; file error surfaces) |
| Kotlin `:navlink` | 69/69 |
| C# NavLink / Python NavLink / tools | 46 / 24 / 48 (2 skipped) |
| Lint | 0 errors; PluralsCandidate (unchanged, needs an Italian plurals change) + 2 GradleDependency (activity-ktx 1.13.1, lifecycle 2.11.1 newly released upstream; not upgraded in this milestone) |
| Emulator (API 36) | broadcast start/status/double start/stop; one-shot; process restart → off; refused while PCF · Bluetooth; chip follows the state and stops on tap ([01](../assets/s1prep2/01-observe-chip-emulator.png), [02](../assets/s1prep2/02-observe-chip-on-emulator.png)); PCF bridge regression with `pcf_sim --connect`: navlink_valid, DCC on |

APK **0.4.2, versionCode 7**, debug, SHA-256 `1c11886f4a81e4359beae5a552da0d4238f4a8b299a55e69b9d491e7c6d5e4be` (installed on the phone, built from `9309b80`). A rebuild from the same commit (`79a77142…2582`) has byte-identical zip entries; only the container/signing differs (as in doc 60 §1). The first 0.4.2 build `685f3006…d416` (`21f8bd7`, before the fixes) is superseded.

## 7. Limitations

- **Launch extras do not reach a running app.** `am start` on a running standard-mode activity only brings it to the front, and
  `onNewIntent` is not called. Extras apply on a cold start (`am start -S`). This affects all debug extras, so use the broadcast to stop.
- The storage-error path was tested in the JVM only; no full disk was induced on the phone.
- The service-destroy stop path cannot be triggered from adb (the service is not exported); covered by code and the JVM reason test.
- Release-build hiding: inspection only.
- Observe still needs the foreground service, so on a locked phone it must be **started before locking**. Stop works while locked.
- Only the Pi was used as the peer. How the VP2's CE stack behaves against a silent peer is still unknown (doc 60 §4).
- The observer handles one link at a time. A second connection during a 10 s hold waits in the stack's backlog and counts as the next
  link.

## 8. Device state after the rehearsal

- **Pi:** Bluetooth powered off and **soft-blocked again** (`hci0 soft=1`, 13:09 UTC), `btmon` stopped; still paired only with the test
  phone, as before. Rehearsal files: `~/vp2-s04/` (`pi_observe_rehearsal.py`, `tools/pcf_sim.py`, `s1p2/btmon.snoop`).
- **Test phone:** 0.4.2 installed; Simulator mode; observer FINISHED (not persisted); no foreground service; SDP record absent;
  **only bond `raspberrypi`, not paired with the car**; btsnoop still off. Keyguard was not showing during the session; I did not
  unlock it or bypass a lock.
- **Emulator:** stopped. **Main phone, car, head unit:** not touched.

## 9. Next step

The NO-GO of doc 60 was conditional on C1 and the rehearsal. **Both are now done.** The remaining prerequisites before any car step
(doc 60 §7) are your decisions:

1. **btsnoop on the test phone.** Prerequisites:
   - the owner toggles Developer options → "Enable Bluetooth HCI snoop log" → *Enabled*, then Bluetooth off/on;
   - the phone is not rooted and the setting cannot be set over adb here (`persist.bluetooth.btsnooplogmode` is empty and needs a system
     write);
   - the log lands in `/data/misc/bluetooth/logs/` and is pulled via `adb bugreport`.
   - **Not done; your approval is needed.**
2. **Stage A** (ordinary pairing + HFP, Observe off), approved on its own.
3. **Stage B** (Observe on, 10 min, 3 links), approved separately after Stage A, with doc 60 §4.2's residual risk accepted.
