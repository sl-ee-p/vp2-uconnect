# NavLink v1: off-device prototype and simulator (Phase S / R1, 2026-12-17)

Everything here runs on the development container only: Mono `mcs`/`mono` 6.12 (already installed in Phase F), Python 3.13 (standard library only), plus Node 20 with `playwright-core` and the existing Chromium for the mock-up renderer (doc 22). **No Continental assembly is referenced, nothing touches the head unit, no network access beyond 127.0.0.1, nothing downloaded except the `playwright-core` npm package into `/tmp/pw` (dev tooling, outside the project).** `src/HelloApp` and `build/PLUG_HelloApp` were not touched.

## 1. Layout

```
navlink/
  build.sh, run_tests.sh          build (mcs) and run all tests
  spec/maneuvers.tsv              frozen manoeuvre table (doc 20 §7)
  spec/examples/valid/*.json      15 valid messages
  spec/examples/invalid/*.json    35 malformed messages + expected.tsv (expected error code)
  core/        (C#, portable)     NavLink.Core.dll: the unit-side logic, no Continental types
    Json.cs                       strict minimal JSON reader
    Messages.cs                   message model, limits, validation (doc 20 §8–9)
    Maneuvers.cs                  id → icon key, fallback to "generic"
    NavLinkClient.cs              client state machine (handshake, polling, seq, staleness, backoff, versions)
    Display.cs                    display model + strings (English/Italian) + formatting
    Layout.cs                     400×240 draw list (rect/line/image/text only)
  tests/       (C#)               46 unit tests + a tiny runner (no NUnit on the box)
  harness/     (C#, off-device)   NavLink.Harness.exe: pipe (co-simulation), live (HTTP), mockup (draw lists)
  sim/navlink_sim/  (Python)      phone side: route.py, phone.py, faults.py, validate.py, cosim.py, server.py
  sim/tests/test_sim.py           24 tests: validator parity, route, phone endpoint, 12 co-simulation scenarios, live HTTP
  mockup/                         icons.py (SVG icon set), render.js (rasteriser), build_mockups.sh, out/ (PNG results)
  out/                            build output (regenerable)
```

## 2. Portable core constraints

- Compiled with `mcs -langversion:ISO-2 -warnaserror`: C# 2.0 syntax only (no `var`, lambdas, LINQ or auto-properties), the conservative subset for the .NET Compact Framework 3.5 host (doc 11/12). Also avoided: `TryParse` (integers parsed by hand), `char.IsHighSurrogate`, `Stopwatch` (the host supplies a monotonic millisecond clock). The strict UTF-8 decoder uses `new UTF8Encoding(false, true)`.
- **Not verified:** that every API used exists in the CF 3.5 profile. Only the Mono desktop profile is available; there are no CF reference assemblies on the box. Mono `mcs` vs Microsoft `csc` differences (doc 12 §9) also apply.
- Deterministic and transport-agnostic: the client never opens sockets. The host calls `Tick(now)`, performs the returned request (on the unit: `BasicPcfConnection`, doc 19; off-device: `HttpWebRequest` or the pipe), and reports `OnResponse` / `OnTransportError` / `OnLinkDown`.
- `DisplayBuilder` and `Layout` are pure functions of a snapshot. The thin Continental adapter (replaying draw ops on `GraphicsContext`, key and Back handling, plugin lifecycle) is **not written**: it needs the device-specific stages that remain closed.

## 3. Simulator (phone side, Python)

- `route.py`: 7-step, 11.1 km, about 9.5 min drive (urban roads, roundabout exit 2, ramp, dual carriageway, arrival on the left) with per-step speed and limit. It produces distance to manoeuvre, remaining distance and time, phone-local ETA, current and next road, and speed. Optional status windows (recalculating, no route, no GPS).
- `phone.py`: the NavLink endpoint per doc 20: random 32-bit `sid` per service start, `seq` per 1 s sample, `age` measured at reply time, version negotiation, 410/426/400/404. **Every body it emits is checked by `validate.py`.**
- `validate.py`: a **second, independent implementation** of the doc 20 rules. It agrees with the C# core on all 50 corpus files, including the expected error code.
- `faults.py`: fault windows on the shared timeline. Transport faults: `drop`, `blackhole`, `delay`, `duplicate`, `reorder`, `malformed`, `busy`, `notfound`. Phone faults: `freeze` (navigation data stops: stale), `restart` (service restarts: new session), `version` (phone speaks only v2..3), `night`.
- `cosim.py`: **deterministic co-simulation of the real C# client**. Python owns a virtual millisecond clock and talks to `NavLink.Harness.exe pipe` over stdin/stdout (TICK, RESP, TERR, DOWN). The client's requests are answered by the simulated phone through the fault plan with 60 ms latency, and the client's snapshot and display state are recorded after every event.
- `server.py`: a real-time HTTP server on 127.0.0.1 (same phone and fault plan) for live runs: `python3 -m navlink_sim.server --port 8765 --fault restart:8000:9000`, then `mono out/NavLink.Harness.exe live http://127.0.0.1:8765 30`.

## 4. How to run

```
cd ~/projects/vp2-uconnect/navlink
./run_tests.sh              # build + 46 C# tests + 24 Python tests (~20 s)
./run_tests.sh --mockups    # also regenerate icons and the 48 mock-up screens (~25 s more)
```
The mock-up step needs `playwright-core` in `/tmp/pw/node_modules` (`cd /tmp/pw && npm install playwright-core@1.57`) and the Playwright Chromium under `~/.cache/ms-playwright/chromium-1255/`; both are overridable via `NODE_PATH` and `CHROME_PATH`.

## 5. Test results (run 2026-12-17 on the dev container)

| Suite | Result |
|---|---|
| C# core (`NavLink.Tests.exe`, Mono 6.12) | **46 passed, 0 failed** |
| Python (`unittest`, ResourceWarnings as errors) | **24 passed, 0 failed** (about 17 s; includes the 12-s live HTTP test) |
| Mock-up render | 197 icons, 48 screens, **0 text overflows** against the real font, 0 missing images |
| Core compile | `-langversion:ISO-2 -warnaserror`: 0 warnings |

Requirement coverage:

| R1 requirement | Where tested |
|---|---|
| Realistic messages, multiple manoeuvres, changing distances/ETA | `RouteModel.*`, `CoSimulation.test_full_route_clean` (all 7 manoeuvres shown in order, arrives, never stale, every body validated, age ≤ 2.2 s) |
| Phone disconnection | `ClientTests.DisconnectBackoffAndResumeSameSession`, `ShortOutageKeepsGuidanceDimmed`, `CoSimulation.test_disconnection_and_resume` (resumes ≤ 3.2 s after the phone returns, same session), `test_blackhole_timeouts`, live HTTP drop |
| Delayed messages | `ClientTests.AgeUsesRoundTripNoClockSync`, `TimeoutCountsAsFailureAndLateReplyIgnored`, `CoSimulation.test_delayed_messages` (1.5 s delay: age bound ≥ 1.5 s; 4 s delay: timeouts, late replies ignored) |
| Duplicate and out-of-order | `ClientTests.SequenceDuplicatesAndOutOfOrder`, `RepeatedOutOfOrderForcesReHandshake`, `CoSimulation.test_duplicates`, `test_out_of_order` (displayed `seq` never decreases within a session) |
| Stale navigation information | `ClientTests.StaleThenExpiredWhileLinkAlive`, `AgingMarkedBetweenThresholds`, `CoSimulation.test_stale_navigation_data` (link up, dimmed at 4.5 s, "data stale" screen, recovers) |
| Phone restart and new session | `ClientTests.PhoneRestartNewSession`, `SessionErrorFromStatusOnly`, `CoSimulation.test_phone_restart_new_session`, live HTTP restart |
| Version mismatch | `ClientTests.VersionMismatchByError`, `VersionMismatchByHelloChoice`, `PhoneEndpoint.test_hello_negotiation`, `CoSimulation.test_version_mismatch` (one request, then a 30-s retry; connects once compatible) |
| Parsing and validation | `ParserTests.*` (corpus, boundaries, UTF-8, code points, size on bytes, JSON edge cases), `ValidatorParity.*` |
| Other | malformed → re-handshake, BUSY retry, 404 no-service, recalculating window, poll clamp, Stop |

**Defect found by the simulator and fixed:** the first client design refreshed the age bound from a duplicate (`seq` equal to the last one). The `duplicate` fault replays an old body with its original small `age`, and that kept stale data "fresh" for 10 s. Rule changed (doc 20 §6.2–6.3): duplicates never refresh freshness, and the phone must re-sample (new `seq`) at least once per second while its source is alive.

## 6. What this does and does not show

- **Shows:** the protocol is implementable and robust in two independent implementations; the unit-side logic handles every listed fault deterministically; messages are about 0.2 KB; the display logic and layout fit 400×240 with the 12.x font sizes.
- **Does not show:** anything about the PCF link (reachability of `192.168.1.1` from a plugin, timeouts, behaviour of `BasicPcfConnection` with non-200 statuses, throughput); CF 3.5 API availability; 5.9.6 host behaviour; real Android data sources (doc 23); rendering speed on the unit. All remain UNKNOWN and closed to device testing.
