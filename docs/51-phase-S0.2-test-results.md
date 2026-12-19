# 51 — Phase S0.2: test results (2026-12-19)

Owner's main phone (Redmi Note 13 Pro, HyperOS 3.0, OsmAnd 5.5.4); setup and method in doc 50. No car, no VP2, no Bluetooth to the car.
Raw logs (outside the project): `~/research/vp2/s02/logs/` (`vp2s_endurance.log` 1 Hz status, `events_endurance.log` kill/freeze events,
`probe_*.jsonl` validator runs, `csharp_*.txt` C# client, `batterystats_*`). Screenshots: `docs/assets/s02/`. Times are phone local time (CET).

## 1. Commands

```sh
adb -s <phone> install -r android/VP2Companion/app/build/outputs/apk/debug/app-debug.apk   # owner confirmed the HyperOS prompt
adb -s <phone> shell am start -n com.slp.vp2companion/.MainActivity --es source osmand --ez allow true   # OsmAnd dialog; owner allowed
adb -s <phone> shell am start -f 0x20000000 -n com.slp.vp2companion/.MainActivity --es transport http
adb -s <phone> forward tcp:18766 tcp:8765
python3 tools/navlink_probe.py --url http://127.0.0.1:18766 --seconds 2400 --jsonl probe_endurance.jsonl
mono navlink/out/NavLink.Harness.exe live http://127.0.0.1:18766 60
~/research/vp2/s02/capture.sh 2700   # reconnecting logcat -s VP2S; capture_ev.sh: events buffer filtered for both packages
```

## 2. Results by test

| # | Test | Result | Evidence |
|---|---|---|---|
| 1 | OsmAnd service connection, 5.5.4 | **Pass.** After the owner allowed Navigation + My Position: registered for navigation updates, `getAppInfo` answering, link CONNECTED. Before that (S0.1) the same build got `-1`/`null` | `01_osmand55_permission_dialog.png`, VP2S |
| 2 | Simulated navigation | **Pass.** Milano Duomo → Monza Villa Reale (23.7 km), OsmAnd's simulation; then a 2.9 km Monza route and a third short route | VP2S |
| 3 | Current road and manoeuvre | **Pass.** e.g. OsmAnd "Slight right · Piazza Cinque Giornate · 700 m" = companion `SLIGHT_RIGHT` (6), 750 m one poll earlier, `cur` Via Larga | `02_main_guidance_preview_en.png`, `03_main_osmand_same_moment.png` |
| 4 | Distance, ETA, remaining | **Pass.** 23 km / 35 min / ETA 16:54 vs OsmAnd's 16:55 (minute rounding, as in S0.1) | same |
| 5 | Roundabout exits | **Pass.** `RNDB2` → `RB_EXIT_2` (32) three times (Viale Lombardia, Viale Cesare Battisti, Via Andrea Appiani), screen off for the first two | VP2S, probe |
| 6 | Final approach and ARRIVED | **Pass.** last leg `C` with distance = remaining → `ARRIVE` (18) 187 → 93 m; OsmAnd cleared the route at **93 m** → status ARRIVED (3) at 16:52:55, held, then NONE. All with the screen off | VP2S, probe (`st` 3 × 39 polls) |
| 7 | Route cancellation → NO_ROUTE | **Pass.** owner cancelled at ≈ 16:58:20; GUIDING at 16:58:19 → NONE (0) at 16:58:21 | VP2S |
| 8 | OsmAnd restart and reconnection | **Pass.** `am force-stop net.osmand` at 16:56:31 during guidance: `DISCONNECTED (binding died)` → `BINDING` → `CONNECTED` at 16:56:33 (2 s); OsmAnd came back without its route → NONE; callbacks resumed with the next route (cb 34 → 45); same NavLink session | VP2S, `events_endurance.log` (`am_kill … net.osmand`) |
| 9 | Companion service restart | **Pass.** `am force-stop` + relaunch at 16:55:52: new process, source and transport restored, foreground service running again (`isForeground=true`, `types=0x40000000`), guiding again at 16:55:56 | VP2S, dumpsys |
| 10 | NavLink session and sequence recovery | **Pass.** Python probe: 2 transport errors while the app was down, then **one 410 → re-hello → new session**, sequence never backwards; C# client: 151 requests, 143 accepted, **0 invalid**, 0 timeouts, 2 sessions, 1 session error | `probe_recovery*.json*`, `csharp_recovery.txt` |
| 11 | Virtual VP2 display | **Pass.** in-app preview EN and IT (`04_main_preview_it_noroute.png`), status screen (`05_main_status_it.png`); C# client screens Guidance / NoRoute / NoPosition | screenshots |

**Validator totals on this phone:** steady 20 s (19/19 valid), C# 60 s (61 requests, 60 accepted, 0 invalid, 0 timeouts, 1 session),
40-minute probe (**2,394 state + 2 hello replies, 0 invalid**, 3 transport errors and 1 × 410, all from the deliberate companion restart,
2 sessions, sequence never backwards, exit 0), recovery 150 s (above). **Unmapped turns: 0.** Turn strings seen: `TSLR, KR, RNDB2, TSLL, TL, TR, C`.

## 3. Observations

- **`cur` vs OsmAnd's street bar:** at 16:20 the companion's `cur` (from `turnInfo.current_turn_name`) said "Via Larga" while OsmAnd's street
  bar showed "Corso di Porta Vittoria". The field is OsmAnd's "current turn" name, which can lag or differ from the street-name widget
  (doc 52 A3). Not a mapping error.
- **First instruction `C`** at the start of a route is correctly STRAIGHT (2), not ARRIVE: the ARRIVE rule needs distance = remaining.
- **Name truncation:** "Tangenziale Nord di Milano Tangenziale Nord, Torino, Como, Lecco, Malpensa" → 64 code points, body valid (as S0.1).
- **NO_POSITION (4):** shown while OsmAnd had a route but no simulated position (route preparation), as in S0.1.

## 4. Comparison with the spare phone (OsmAnd 5.4.7, doc 48)

| Aspect | Spare, 5.4.7, LineageOS | Main, 5.5.4, HyperOS |
|---|---|---|
| Access step | enable app in OsmAnd → Plugins | OsmAnd's two-group dialog (owner) |
| Fields delivered | dir callback + `getAppInfo` turnInfo | identical fields and semantics |
| Callback rate while moving | ≈ 0.5/s | ≈ 0.55/s screen on, **≈ 0.30/s screen off** |
| Route cleared before destination | ≈ 57–67 m | **≈ 93 m** (still within the 150 m ARRIVED rule) |
| Post-turn "no next turn" gap | ≈ 1 poll | same; hold produced 2 s of `Aging` once on the final approach |
| Force-stop of OsmAnd | reconnect ≈ 3 s, NONE | reconnect ≈ 2 s, NONE |
| Companion restart | 410 → re-hello | 410 → re-hello |
| Code changes needed | — | **none** |

## 5. HyperOS background reliability (screen-off run)

Run: OsmAnd in front, simulation on, **screen off ≈ 16:21:30 → ≈ 16:54:30 (≈ 33 min)**, phone unplugged and untouched; probe polling at 1 Hz
over Wireless debugging the whole time.

| Measure | Result |
|---|---|
| Power / Doze state | `mWakefulness=Dozing` (screen off), **`deviceidle mState=IDLE` (deep Doze) already ≈ 3 min after screen-off**, still IDLE at 16:53 |
| Companion process | one pid (14498) for the whole run; procState 4 (foreground service), oom_adj 200; never frozen; standby bucket 10 (ACTIVE); not on the Doze whitelist; appops unchanged |
| Kills / freezes | **none** (`events` buffer: only the two deliberate force-stops afterwards; no `am_freeze`) |
| OsmAnd binding | `CONNECTED` 100 % of 1,499 status lines |
| Update continuity | status tick mean **1.30 s** (target 1 s), max 2.3 s, 28 gaps > 2 s, none > 5 s; `getAppInfo` ≈ 0.75/s and callbacks ≈ 0.30/s screen-off (0.97/s and 0.55/s screen on) |
| Data age at the unit | probe max `age` 4.3 s (2 polls, the designed post-turn hold on the final approach), otherwise ≤ 2.3 s; in-app virtual VP2: Fresh 1,503, **Aging 2, Expired 0** |
| Reconnection | adb/Wi-Fi never dropped (no reconnect needed by the capture scripts) |
| Battery (phone gauge) | 97 % → 95 % in 33 min (→ 94 % at 17:02, after the recovery tests); integer-percent resolution, all apps |
| Battery (batterystats model, read without reset) | companion **+1.5 mAh** in the run (7.93 → 9.42 mAh; screen-off CPU 79 s, all in the foreground-service state) ≈ **2.7 mAh/h**; OsmAnd +6.1 mAh. These are Android's power-model estimates, not measured current |

**Interpretation.** On HyperOS 3.0 the `specialUse` foreground service is enough: no kill, no freeze, continuous data for 33 min of deep
Doze. HyperOS does stretch timers (≈ 1.3 s instead of 1 s) and OsmAnd itself sends fewer callbacks with the screen off; the result stayed
within the unit's 3 s freshness threshold. A partial wake lock would tighten the 1 Hz cadence but costs battery and was not added.

**Limitations.** The probe over Wireless debugging kept Wi-Fi busy at 1 Hz. In the real setup the unit's polls arrive over Bluetooth, which
may wake the phone differently. Longer runs (hours), screen-off with another app in front, and a run without adb are untested (doc 52 A1).
No HyperOS setting was read beyond the queries in doc 50 §3, and none was changed (battery optimisation, autostart, background
restrictions untouched). The run passed without changing any of them.

## 6. Test suites (all re-run in S0.2)

| Suite | Result |
|---|---|
| Kotlin `:navlink` JVM tests (forced re-run) | **48 passed, 0 failed** (code unchanged since S0.1) |
| `:app:assembleDebug` / `:app:lintDebug` | success / **0 errors**, 5 warnings (as S0.1) |
| NavLink C# core (Mono) | **46 passed, 0 failed** |
| NavLink Python simulator / co-sim / live | **24 passed** |
| `tools/tests` | **32 passed, 2 skipped** (Pillow-only): 9 existing + **23 new `test_pcf_sim`** |
| HelloApp (`tools/build_hello_mcs.sh`) | builds; SHA-256 `17aeba95…47af`, unchanged |

## 7. Not verified

- Hours-long background run, a run without adb/Wi-Fi activity, and real (non-simulated) driving with OFFR/recalculation.
- The "location group not granted" fallback on 5.5.4 (both groups were granted).
- Anything Bluetooth/PCF on the phone (no RFCOMM server was opened in this phase).
- 2× font scale (not requested).
