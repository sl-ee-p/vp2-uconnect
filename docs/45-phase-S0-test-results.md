# 45 — Phase S0: test results (2026-12-18)

All runs on the research machine (dev container) or the Android 16 emulator. No head unit, no car, no Bluetooth.

## 1. Commands

```sh
cd android/VP2Companion
export JAVA_HOME=$HOME/dev/jdk17
./gradlew --offline :navlink:testDebugUnitTest      # 39 JVM tests incl. cross-implementation checks (needs python3, mono, mcs on PATH)
./gradlew --offline :app:assembleDebug              # debug APK (app/build/outputs/apk/debug/app-debug.apk)
./gradlew --offline :app:lintDebug                  # Android lint

cd navlink && ./run_tests.sh                        # existing C# (Mono) + Python NavLink suites
python3 -m unittest discover -s tools/tests         # frame_budget tests (Pillow-only tests skip without Pillow)
bash tools/build_hello_mcs.sh REFS OUT              # HelloApp rebuild (refs outside the repo)
```

## 2. Results

| Suite | Result |
|---|---|
| Kotlin `:navlink` JVM tests | **39 passed, 0 failed, 0 skipped** (Protocol 7, Endpoint 10, Session 12, LoopbackHttp 3, CrossImplementation 4, FrameSequence 1, OsmAndTurns 2) |
| Existing NavLink C# core (Mono) | **46 passed, 0 failed** (code unchanged) |
| Existing NavLink Python simulator/co-sim/live | **24 passed** (code unchanged) |
| `tools/tests` (system Python) | 6 passed, 2 skipped (no Pillow) |
| `tools/tests` (scratch venv with Pillow 13.0) | **8 passed** |
| `:app:assembleDebug` | success, APK 15.8 MB |
| `:app:lintDebug` | 0 errors, 3 warnings (plural candidate, `allowBackup` deprecation note, KTX `createBitmap` hint) |
| HelloApp rebuild | unchanged hash `17aeba95…47af` |

### What the Kotlin tests cover

- **Protocol compatibility / validation / malformed / large messages:** the shared corpus (15 valid parse; 35 invalid with the expected code from
  `expected.tsv`), manoeuvre table vs `maneuvers.tsv` (ids, icons, names), writer escaping, 64-code-point truncation with emoji, lone-surrogate
  removal, worst-case state (64 × 4-byte code points in both roads, every field at maximum) ≤ 1 024 B, oversize/bad UTF-8/truncated/empty.
- **Endpoint:** version negotiation and 426 with `min`/`max`, 400, 410, 404, unknown parameters ignored, BUSY with `retry`, seq per sample
  (40 polls in 10 s → seq 1..10 ×4), age growth and clamp, frozen source, restart → new sid, seq from 1, no wrap at 2³¹−1, status transitions
  (guiding/recalculating/no position/arrived/no route), night `dn`, whole-route bodies 100–400 B and 0 self-check failures, `parse_qs` semantics.
- **Sessions (simulator, fake clock):** full demo route delivered in order with all 7 manoeuvres, worst data age ≤ 2.2 s, one session, 0 invalid;
  link down → Lost → Expired → resume with the **same** sid; blackhole → 2–4 timeouts in 15 s (backoff, no burst) → recovery; phone restart → one
  410 → new session accepted from a lower seq; replayed replies → duplicates counted, freshness **not** refreshed (expires while link "Connected");
  corrupt replies → ≥ 3 invalid → re-handshake → recovers; frozen source → Fresh → Aging → Expired → "data stale" screen; BUSY keeps the
  session; version mismatch (phone 2..3) → Incompatible, one retry after 30 s; 5 out-of-order replies → re-handshake; 404 → NoService, 30 s retry;
  PCF placeholder never starts and attaches no unit.
- **Loopback HTTP (real sockets):** status line, `Content-Type`, `Content-Length`, `Cache-Control`; 405 for POST, 404, 400 for a bad request line and
  a 3 000-byte target, 410; end-to-end session with the virtual VP2 over HTTP (Connected, Fresh, ≥ 3 accepted, RTT ≤ 500 ms); port in use →
  Failed → retried by the connection manager after 1 s → Ready.
- **Cross-implementation:** (a) the **Python validator** (`navlink_sim.validate`) accepts all 136 bodies the Kotlin endpoint produced over a
  whole route incl. errors, recalculating, no position, night and a maximal emoji state; (b) the Kotlin route model equals Python's `route.sample()`
  at every 3.7 s step over the whole drive (JSON-equal); (c) the Kotlin layout port emits **byte-identical draw lists** to the C# core's
  `NavLink.Harness.exe mockup` for all 48 cases (12 states × EN/IT × day/night); (d) the **C# reference client** (`NavLink.Harness.exe live`, Mono
  `HttpWebRequest`) holds a 6-second session against the Kotlin HTTP endpoint: Connected, Fresh, Guidance, 0 invalid, 1 session, ≥ 4 accepted.

## 3. Defects found and fixed during S0

| # | Found by | Defect | Fix |
|---|---|---|---|
| 1 | unit test | `Text.sanitise` dropped the character after a lone high surrogate | advance by one, not two |
| 2 | emulator | the virtual VP2 could not reach the loopback server: Android blocks cleartext HTTP by default | network security config allowing cleartext **only** to 127.0.0.1/localhost |
| 3 | emulator | `InetAddress.getLoopbackAddress()` is `::1` on Android (127.0.0.1 on the desktop JVM), so the server listened on IPv6 while clients dialled IPv4 | bind the IPv4 literal; tests updated to match |

Defects 2 and 3 were invisible to the JVM tests, which is why the emulator run mattered.

## 4. Emulator verification (Android 16, API 36, AVD `a16`, headless; fresh debug APK installed before each check)

Screenshots in `docs/assets/s0/`:

| Check | Result | Proof |
|---|---|---|
| App starts in Simulator mode; Start route | preview shows "550 m, right onto Via Roma", limit 50, ETA bar | `01_simulator_guidance_en.png` |
| Next step, IT, Night | roundabout exit 2, two-line Italian road name, night theme | `02_preview_it_night_roundabout.png` |
| Status table | seq 45 on both sides, unit data age 0.8 s, 46 polls/min, 0 errors, RTT 105 ms (simulated 80 ms), handler ≈ 1 ms | `03_status_simulator.png` |
| Loopback HTTP mode | Connected · Fresh, RTT 51 ms, 0 errors (after fixes 2 and 3) | `04_loopback_http.png` |
| PC C# client → app via `adb forward tcp:18765 tcp:8765` | `SNAP … "link":"Connected","fresh":"Fresh","screen":"Guidance" … "acc":6 … "inv":0 … "sess":1` | console output (this doc) |
| Link down fault | Aging after 4 s (link still inside 5 s), "Phone disconnected / Reconnecting…" after 13 s | `05_link_down_disconnected.png` |
| Link restored + Restart service | new sid, one 410 SESSION, sessions 2, seq restarted, Fresh | `06_service_restart_new_session.png` |
| Italian UI (per-app locale it-IT) | all labels, chips and values fit; no truncation | `07_italian_ui.png` |
| JPEG measurement on device | q30 7 669 B, q50 9 510 B, q70 11 654 B, PNG 21 208 B | `08_on_phone_jpeg_measure.png` |

Another app on that AVD (CamCast) showed an unrelated crash dialog at launch; it was dismissed and force-stopped.

## 5. Not verified

- **The owner's real phone:** not reachable over wireless adb during S0 (no open port on 192.168.0.13/.20/.15). The emulator (API 36, the same
  Android version as the owner's test phone) was used instead, which this phase's brief allows. A real-phone install and screenshots are still open.
- No Bluetooth, no PCF, no OsmAnd binding, no Navigation SDK: none exists in S0.
- The on-device JPEG figures are from the emulator's encoder, not from the phone.
- 2× font scale and right-to-left were not checked.
- The `navlink` module is tested on the desktop JVM; on Android it ran inside the app (emulator) but there are no instrumented tests.
