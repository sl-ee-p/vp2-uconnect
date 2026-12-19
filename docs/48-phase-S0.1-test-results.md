# 48 — Phase S0.1: test results (2026-12-19)

Real phones over Wireless debugging; no car, no VP2, no Bluetooth to the car. Integration design: doc 47. Raw logs (status log `VP2S`, probe JSONL,
C# client output) are kept outside the project in `~/research/vp2/s01/`; screenshots in `docs/assets/s01/`. Times are phone local time (CET).

## 1. Commands

```sh
cd android/VP2Companion && export JAVA_HOME=$HOME/dev/jdk17
./gradlew --offline :navlink:testDebugUnitTest :app:assembleDebug :app:lintDebug
cd ../../navlink && ./run_tests.sh                      # C# (Mono) + Python suites, unchanged code
cd .. && python3 -m unittest discover -s tools/tests    # frame_budget + navlink_probe

adb install -r android/VP2Companion/app/build/outputs/apk/debug/app-debug.apk
adb shell am start -n com.slp.vp2companion/.MainActivity --es source osmand --es transport http
adb forward tcp:18765 tcp:8765
python3 tools/navlink_probe.py --seconds 90 --jsonl probe.jsonl          # Python validator, sessions, seq
mono navlink/out/NavLink.Harness.exe live http://127.0.0.1:18765 90     # C# reference client ("virtual VP2" on the PC)
adb logcat -s VP2S:I                                                     # 1 Hz companion status (debug build)
```

## 2. Results by test

| Test | Phone / OsmAnd | Result | Evidence |
|---|---|---|---|
| **A Discovery** | main (5.5.4) and test (5.4.7) | **Pass.** Both: package found, version shown, V2 service resolved ("AIDL V2 present") | status rows; `02_connected_registered_5.4.7.png` |
| **B Service connection** | main (5.5.4) | **Pass (connection), access pending.** Bound to `OsmandAidlServiceV2`; `registerForNavigationUpdates` → `-1`, `getAppInfo` → `null` until allowed; OsmAnd logged `… from com.slp.vp2companion enabled: false`; the app opened OsmAnd's own permission dialog (Navigation / My Position). The owner was not asked to answer it before switching phones | screenshots not kept (an unrelated call banner was on screen) |
| **B Service connection** | test (5.4.7) | **Pass.** `NO_PERMISSION` until "VP2 Companion" was enabled in OsmAnd → Plugins, then `registered for navigation updates (id 0)`, `getAppInfo answered`, link `CONNECTED` | `02_connected_registered_5.4.7.png` |
| **C Simulated navigation** | test (5.4.7) | **Pass.** OsmAnd route simulation ("OsmAnd development" plugin, Simulate navigation, fast preview), Milano Piazza del Duomo → Monza Villa Reale (20.7 km, Lombardy map installed). Real updates arrived: callbacks ≈ 0.5/s, `getAppInfo` 1/s | `01_osmand_route_prep_5.4.7.png`, VP2S log |
| **D NavLink conversion** | test (5.4.7) | **Pass**, see §3. Current road, next manoeuvre + road, distance, remaining distance/time, ETA and status shown and equal to OsmAnd's own screen at the same moment (e.g. OsmAnd "Keep left · Via Alessandro Manzoni · 700 m", companion `KEEP_LEFT → Via Alessandro Manzoni`, 680 m, cur Via Giuseppe Mengoni) | `03_osmand_guidance_preview_en.png`, `04_osmand_status_guiding.png`, `05`–`07` (IT, night) |
| **E End-to-end** | test (5.4.7) | **Pass**, see §4: virtual VP2 in the app, Python validator and C# client over real loopback HTTP; recovery after OsmAnd force-stop and after a companion restart | probe/C# logs |

## 3. Conversion observed (Test D)

Status log (`VP2S`, 1 Hz, debug build) over the whole session, 11:22–12:08: **2 651 samples** with the OsmAnd source, 6 companion processes
(restarts by design: reinstalls), 6 NavLink sessions. Link `CONNECTED` 2 641 s, `BINDING` 9 s, `DISCONNECTED` 1 s. Status GUIDING 1 946,
NONE 496 (before/after routes), NO_POSITION 209 (OsmAnd restored a route without simulation — a real case, correctly reported).

**Every turn string OsmAnd produced was recognised** (0 unmapped): `TSLR` 813, `KL` 241, `TSLL` 214, `C` 205, `TR` 194, `KR` 183, `RNDB2` 175, `TL` 128
readings. Manoeuvre sequence as sent to the unit (main route Milano Duomo → Monza Villa Reale, then a short route Villa Reale → Duomo di Monza):

| # | NavLink `man` | `road` (as transmitted, ≤ 64 code points) | OsmAnd raw |
|---|---|---|---|
| 1 | 11 KEEP_LEFT | Via Alessandro Manzoni | `KL` |
| 2 | 12 KEEP_RIGHT | Via Alessandro Manzoni | `KR` |
| 3 | 6 SLIGHT_RIGHT | Piazza Cavour | `TSLR` |
| 4 | 4 LEFT | Corso Venezia | `TL` |
| 5 | 7 RIGHT | Piazzale Loreto | `TR` (OsmAnd does not model Loreto as a roundabout) |
| 6 | 11 KEEP_LEFT | Piazzale Loreto | `KL` |
| 7 | 3 SLIGHT_LEFT | Via Palmanova | `TSLL` |
| 8 | 6 SLIGHT_RIGHT | `A51 Tangenziale Est Lecco, Tangenziale Nord, Torino-Venezia, Usm` | `TSLR`, name 85 chars → **truncated to 64**, body valid |
| 9 | 6 SLIGHT_RIGHT | `Tangenziale Nord di Milano Tangenziale Nord, Torino, Como, Lecco` | `TSLR` (64 after truncation) |
| 10 | 6 SLIGHT_RIGHT | A52 MONZA, LECCO | `TSLR` |
| 11 | 12 KEEP_RIGHT | SS36 Monza | `KR` |
| 12 | **32 RB_EXIT_2** | Viale Lombardia | **`RNDB2`** |
| 13 | **32 RB_EXIT_2** | Viale Cesare Battisti | **`RNDB2`** |
| 14 | 6 SLIGHT_RIGHT | Viale Cesare Battisti | `TSLR` |
| 15 | 2 STRAIGHT → (fixed: ARRIVE) | Viale Regina Margherita di Savoia | `C 85` with `leftDistance 85` = destination leg (§5 #6) |
| 16 | 12 KEEP_RIGHT | Viale Regina Margherita di Savoia | `KR` (short route) |
| 17 | **32 RB_EXIT_2** | Via Andrea Appiani | **`RNDB2`**, preview shows the exit-2 icon and the approach bar (`08_osmand_roundabout_exit2_it.png`) |
| 18 | 4 LEFT | Via Antonio Gambacorti Passerini | `TL` |
| 19 | 4 LEFT | (empty: OsmAnd had no name) | `TL`, `road` omitted correctly |
| 20 | **18 ARRIVE**, 67 m | — | `C 67` with `leftDistance 67` (fixed build) |
| 21 | **status ARRIVED** (12:09:40) → NONE (12:10:11) | — | OsmAnd cleared the route at 67 m; preview "Sei arrivato" (`10_osmand_arrived_it.png`) |

Distance to the manoeuvre counted down with OsmAnd's own screen (spot checks: OsmAnd 700 m / companion 680 m one poll later; OsmAnd 40 m
TSLR Piazza Cavour / companion 54→13 m). Remaining distance/time and ETA matched OsmAnd's bottom bar (e.g. OsmAnd "12:13 · 20 km" vs companion
`eta` 12:12, 20 394 m). `cur` followed OsmAnd's current street. `spd`/`lim` absent (not provided). `dn` from the companion setting (night verified,
`07_osmand_preview_it_night.png`).

## 4. End-to-end runs (Test E, loopback HTTP on the phone, `adb forward` to the PC)

| Run | Python probe (`navlink_probe.py`, every body through `navlink_sim.validate`) | C# reference client (`NavLink.Harness.exe live`) |
|---|---|---|
| Steady guidance, 15–20 s | 15 polls, all 200 and **valid**, 1 session, seq strictly increasing, max `age` 423 ms, `st` GUIDING, `man` 11 | 21 requests, **20 accepted, 0 invalid**, 0 timeouts, 1 session, Connected · Fresh · Guidance, `man` 6 after the next turn |
| **OsmAnd force-stopped** at +25 s, 90 s | 90 polls, all valid, **1 session** kept, seq never backwards (3 repeats while frozen), max `age` **2 624 ms** during the outage, then `st` NONE (OsmAnd came back without a route) | 91 requests, 84 accepted, **0 invalid**, 0 timeouts, 1 session, stayed Fresh (outage < 3 s), screen NoRoute at the end |
| **Companion restarted** (reinstall during navigation), 60 s | 4 transport errors while the app was down, then **one 410 SESSION → re-handshake → new session**, all bodies valid | 62 requests, 56 accepted, **0 invalid**, 2 transport errors, 1 session error, **2 sessions**, back to Connected · Fresh · Guidance |

Companion side of the force-stop (VP2S, 1 Hz): `CONNECTED … seq 213, age 0.6 s` → `DISCONNECTED (binding died)` → `BINDING` (age 1.7, 2.7 s; sample
frozen, seq not advanced) → `CONNECTED`, `st=0`, seq 215 (same sid) about 3 s after the kill.

**Staleness with real OsmAnd data** (fault "Freeze nav source", now applied to whichever source is selected; C# client live, 45 s): unit
freshness `Fresh` → **`Aging` at 3.2 s** → **`Expired` at 10.1 s** (screen "DataStale" 26 snapshots) → `Fresh` 0.9 s after unfreezing; 46
requests, 30 accepted, **15 duplicates** (seq repeated while frozen, never refreshing freshness), 0 invalid, 1 session (`09_freeze_source_frozen_it.png`).
During this run OsmAnd's callback had stalled for 29.5 s while `getAppInfo` kept answering — one reason both readings are used.

## 5. Defects found and fixed during S0.1

| # | Found by | Defect | Fix |
|---|---|---|---|
| 1 | device (test phone) | With OsmAnd in front, Android froze the cached companion and **killed** it because OsmAnd's navigation callback is a synchronous binder call (`am_kill … Sync transaction while frozen`) | `CompanionService`, a `specialUse` foreground service only while the OsmAnd source is selected; no kill afterwards except by reinstalls |
| 2 | device (VP2S log) | For one `getAppInfo` poll after each passed turn OsmAnd's `turnInfo` has no next turn; the provider showed "ARRIVE in 17 km" for ~1 s (3 times) | a missing next turn counts as the last leg only after 3 s; shorter gaps keep the previous sample (unit test added) |
| 3 | device | After a process restart the transport fell back to Simulator, so the PC probe found no HTTP endpoint | source and transport persisted in preferences |
| 4 | lint | `FOREGROUND_SERVICE_TYPE_SPECIAL_USE` is API 34 (minSdk 29) | untyped `startForeground` below API 34 |
| 5 | device | Refusal was logged every 5 s | logged on change only |
| 6 | device (end of route) | OsmAnd clears the route ≈ 57 m before the destination (`leftDistance` never 0), so `ARRIVED` was never sent; the last leg showed STRAIGHT | route vanishing ≤ 2 s after guiding within 150 m → `ARRIVED` (held 30 s); last `C` leg with distance = remaining → `ARRIVE` (unit test with the recorded sequence) |
| 7 | test design | "Freeze nav source" only froze the mock route | applies to the selected source (`SwitchableProvider.frozen`) |
| — | doc review | doc 44 §5 listed `ADirectionInfo` fields that do not exist | corrected in doc 47 §2 |

## 6. Test suites

| Suite | Result |
|---|---|
| Kotlin `:navlink` JVM tests | **48 passed, 0 failed** (39 from S0 − 2 replaced OsmAnd tests + 11 new: turn strings, lanes, provider statuses incl. the measured end-of-route and turn-gap sequences, staleness, freeze of the selected source, direction-only, endpoint session with the OsmAnd source) |
| Existing NavLink C# core (Mono) | **46 passed, 0 failed** (code unchanged) |
| Existing NavLink Python simulator/co-sim/live | **24 passed** (code unchanged) |
| `tools/tests` (system Python) | **7 passed, 2 skipped** (Pillow-only, as in S0) — includes the new probe-vs-simulator test |
| `:app:assembleDebug` | success (VP2 Companion 0.2.0, versionCode 2) |
| `:app:lintDebug` | **0 errors**, 5 warnings (3 from S0 + 2 KTX `edit {}` hints) |

## 7. Not verified

- **OsmAnd 5.5.4 navigation data** (main phone): Tests A–B only; the permission dialog was opened but not answered, so Test C–E ran on 5.4.7. The
  interface is the same (doc 47 §2) but the 5.5 permission path is verified only up to the refusal.
- `OFFR` / recalculating: OsmAnd's simulation never leaves the route; covered by unit tests only.
- Doze / long screen-off and HyperOS background behaviour with the foreground service; battery use.
- The "location group not granted" fallback (direction-only) on a device.
- 2× font scale (not requested).
