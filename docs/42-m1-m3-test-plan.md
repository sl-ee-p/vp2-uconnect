# 42 — M1/M3 car test plan (DRAFT, awaiting owner approval)

*2026-12-22. **Update 2026-12-24:** goes A and B done by the owner's go, through the phone-stick (`tools/vp2stick.py`) with the owner not in the car: 1.1 (hash corrected to `d2bd7b66…`) and 1.3/1.5 VERIFIED (`N9_INSTALLED`); 1.2 and 1.4 not done (nobody at the screen). The R1 rollback tree for 2.0 is built (`~/research/vp2/sticks/20261224-141211-remove-PLUG_Hello_v0_3_0`) and goes on the phone with `vp2stick.py cycle` when needed. With the phone, "insert/remove the stick" = `attach`/`detach`, and readback = `pull` (no TC1). Session 2 needs someone for the ignition cycle and screen checks.* *Update later on 24 Dec: 0.3.0 loads after a power cycle (trace); 2.4 Hello opens (full screen) and **2.5 PASS (Taps: 5)**, both driven remotely (`vp2shot.py drive`, screenshots via `fb`). Then **2.6 Close and Back PASS, 2.7 PASS** (RADIO = key code 05), 2.8 screens normal (audio unchecked); **session 3 PASS** (`X9_REMOVED`, 0.3.0 still works) → **M1 PASS**. M3 open. A unit reset occurred during a later run (docs/03).*

**Questions**
- **M1:** does the plugin pipeline work on the unit: install, reload after an ignition cycle, navigation, removal?
- **M3:** with LIVE installed, does the unit try to reach the phone at `192.168.1.1:80`?

## 1. Approvals (each is separate)

| Go | Allows | Writes to the unit? |
|---|---|---|
| **A** | Build 0.3.0 and write the install stick on TC1 | No |
| **B** | Session 1: install HelloApp 0.3.0 | Yes: new folder `PLUG_Hello_v0_3_0`; deletes `PLUG_Hello2.bin` |
| **C** | Session 2: ignition cycle, M3 listening, screen checks. Also writing the rollback stick on TC1 | No (rollback R1 only if needed) |
| **D** | Session 3: remove the retired `PLUG_Hello2` (lifts the cleanup hold for this folder only) | Yes: deletes our own old files |

**Preparation status (2026-12-22)** — the car is not available for now, so no session is scheduled.

| Item | Status |
|---|---|
| Longer Observe hold | **Done:** companion **0.4.4** holds one link for 3 minutes, then stops for good. It sends nothing |
| Phone | **Test Redmi** (owner). 0.4.4 installed; still paired with the car and the Pi. Keep 0.4.4 for M3: 0.4.5 changes only the answering, NavLink and throughput paths, and is not rehearsed |
| Pi rehearsal | **Passed** on the Redmi, locked and dozing (§10) |
| USB | Current stick and TC1 port (owner). The port drops the stick, so a failed write or verify means stop and re-seat, never use it anyway |

## 2. Rules for every session

- Car parked, handbrake on, normal battery. No updates, no other USB sticks.
- Never answer `192.168.1.100` or port 50001. The phone sends **no** data in M3.
- Read each stick on TC1 **before** the next ignition-on.
- **Stop at once** if the unit reboots by itself, the screen stays black, radio/Bluetooth/camera misbehave, or an update screen appears.
- 0.3.0 looks the same as 0.2, and 0.2 may stay in memory until a restart. So the real checks are in session 2, not session 1.

## 3. Session 1 — install (go A, then go B)

| # | Action | Expected result | Failure condition | Rollback |
|---|---|---|---|---|
| 1.1 | Dev box: `vp2plug.py install src/HelloApp --write` | DLL hash `d2bd7b66…` (current source; `a57d301a…` was the 21 Dec source, before the SafePlugin guards); every file on the stick verified | Different hash, or write/verify error | None needed: unit untouched. Stop |
| 1.2 | Unit on, home screen. Check radio, Bluetooth audio and LIVE | All normal | Anything already wrong | None needed. Stop, do not install |
| 1.3 | Insert the stick, wait 2 min, remove it | Unit stays usable; "nessun file multimediale" is normal | Reboot, freeze or black screen | Remove the stick, then R3 |
| 1.4 | Open APPS → Uconnect LIVE once | LIVE opens; a Hello tile may be 0.2, 0.3 or both | LIVE does not open | Do not retry. Read the stick, then R1 |
| 1.5 | Ignition off. `vp2plug.py readback` on TC1 | `N9_INSTALLED.TXT`; `N7_AFTER` lists 5 files; state file updated | `N9_ABORT_*`, `N9_FAILED` or no marker | See R2. **No session 2** |

## 4. Between sessions (go C)

| # | Action | Expected result | Failure condition | Rollback |
|---|---|---|---|---|
| 2.0 | Write the **rollback stick**: `vp2plug.py remove PLUG_Hello_v0_3_0 --write`. Carry it **unplugged** | Verified stick ready before 0.3.0 is loaded from a clean start | Write/verify error | Unit untouched. No session 2 without this stick |

## 5. Session 2 — ignition cycle, M3, then screen checks (go C)

| # | Action | Expected result | Failure condition | Rollback |
|---|---|---|---|---|
| 2.1 | Unit fully off. Phone: Bluetooth off, companion 0.4.4 open | Observe can be started; car paired | Not paired or Observe refuses | Unit untouched. Postpone |
| 2.2 | Phone Bluetooth on, tap **Observe PCF only (dev)** in the open app, then ignition on within a few minutes | Unit boots normally; the phone connects; Observe logs a link | Unit does not boot normally | R3 |
| 2.3 | **M3:** leave the phone alone until Observe finishes (3 minutes on one link; 10 minutes at most). About 1 minute in, open APPS → LIVE to confirm that LIVE is running, and note the time | See §6. `bytesOut=0` throughout | `bytesOut` above 0, or an update screen on the unit | R4 at once |
| 2.4 | Open LIVE → Hello. Photograph the screen | Hello loads after the cycle. The photo shows whether LIVE's top bar stays | No tile, or LIVE does not open | No tile: harmless, record it. LIVE broken: R1 |
| 2.5 | Tap 5 times | Counter shows 5 | No reaction or wrong count | Press RADIO; if stuck, R1 |
| 2.6 | On-screen **Close**, reopen; hardware **Back**, reopen | Both return to the LIVE menu; Hello reopens each time | Stuck screen or LIVE closes | Press RADIO; if stuck, R1 |
| 2.7 | From Hello press **RADIO**, then return to it | Radio opens at once; Hello can be reopened and draws correctly. Record where it returns and the counter | Radio does not open, or Hello stays blank | Press RADIO/MEDIA; if stuck, R1 |
| 2.8 | Check radio, Bluetooth audio, USB, phone screen, camera if fitted | All normal | Any new fault | R1, then re-check |

## 6. Reading the M3 result

| Observe log | Verdict | Next |
|---|---|---|
| SYN to `192.168.1.1:80` | **Positive.** LIVE uses the link | Plan guarded answering on the Pi (M4). **Done 2026-12-24:** Pi rehearsal PASS, car test PASS ([03](03-device-log.md)) |
| Only `192.168.1.100:50001`, with LIVE confirmed running during the hold | **Negative for this run** | Investigate PCF off-car; no more navigation work yet |
| Only `.100:50001`, and the hold ended early or LIVE was not seen running | **Inconclusive** | Repeat needs a new go |
| No link at all | **Inconclusive** | Check the phone and Observe start order; repeat needs a new go |

M3 does not measure speed. M1 and M3 pass or fail independently.

## 7. Session 3 — prove removal (go D, only after session 2 passes)

| # | Action | Expected result | Failure condition | Rollback |
|---|---|---|---|---|
| 3.1 | Dev box: `vp2plug.py remove PLUG_Hello2 --write` | Tree names only `PLUG_Hello2`; stick verified | Any other folder named, or write error | Unit untouched. Stop |
| 3.2 | Unit on, insert the stick, wait 2 min, remove it | Unit normal | Reboot, freeze or black screen | Remove the stick, then R3 |
| 3.3 | Open LIVE → Hello | 0.3.0 still works | Hello or LIVE broken | R1 |
| 3.4 | Ignition off, `readback` | `X9_REMOVED.TXT`; `X2_PROG_AFTER` has no `PLUG_Hello2`; trace shows `ManageHardBack` from 2.6 | `X9_FILE_LEFT` (file in use), `X9_BIN_LEFT` or no marker | Deleted files are not restored (0.2 can be rebuilt). `FILE_LEFT` is harmless; a repeat needs a new go |

The `PLUG_HelloApp` 0.1 leftovers stay untouched unless the owner includes them.

## 8. Rollback procedures

| ID | When | Procedure | Result and limits |
|---|---|---|---|
| **R1** | 0.3.0 misbehaves but the unit runs | Insert the rollback stick (2.0) for 2 min, remove it, ignition off, `readback` | Deletes the 0.3.0 descriptor first, so it is not loaded next time. `X9_FILE_LEFT` is likely while LIVE holds the DLL; harmless. Ends with **no** Hello app, not with 0.2. **This script type has never run on the unit** |
| **R2** | Install did not confirm | Do nothing more in the car. Read `N9_*` and `N7_AFTER` first | `ABORT_*`: no new files; but 0.2's descriptor may already be gone, so Hello may vanish. `FAILED`: the descriptor is copied last, so a partial copy should not load. The remove tool refuses a folder that readback did not record |
| **R3** | Unit freezes or does not boot | Remove any stick, ignition off, wait for shutdown, one normal restart. If it recovers, R1 | **If it still does not boot there is no proven recovery.** Do not insert an update stick or keep retrying; stop and decide together |
| **R4** | Anything odd during M3 | Stop Observe, phone Bluetooth off | Nothing was written to the unit. An ignition cycle clears the session |

If 0.3.0 breaks LIVE in session 1, before the rollback stick exists: leave LIVE closed, use the radio normally, prepare R1 at home.

## 9. Pass criteria

- **M1 passes** when 1.5, 2.4–2.8, 3.3 and 3.4 all give the expected result. The visible area only needs recording, not a set value.
- **Remaining risk:** low but not zero. Plugin installs have worked once; removal and clean-start reload have not been proven.

## 10. Pi rehearsal record (2026-12-22, Redmi locked, the Pi playing the unit)

| Run | Build | Result |
|---|---|---|
| 1 | 0.4.3 | **Failed.** The Pi ended the link at 200 s; the phone had counted only 70 s and was still listening. 0 bytes sent. Cause: the timer used `System.nanoTime()`, which stops in deep sleep, and nothing kept the phone awake. 0.4.2 used the same clock |
| 2 | 0.4.4 | **Passed.** An early drop by the Pi was tolerated; the next link was closed by the phone at 180.02 s; 0 bytes received by the Pi; service record gone; foreground service and wake lock released; no crash |

Fix in 0.4.4: `SystemClock.elapsedRealtime()` plus a wake lock held only while observing, with its own expiry. Afterwards the Pi's Bluetooth
was blocked again, as before. Raw logs are outside the repo (they contain device addresses).
