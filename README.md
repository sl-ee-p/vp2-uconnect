# VP2 Uconnect — custom software research

Research project: can custom software run on the original Continental **Uconnect VP2 5-inch** head unit
(spare unit from a 2016 Alfa Romeo Giulietta, non-nav, EURO)?

**Status (2026-12-19): Phase S0.3 done (offline) — Kotlin phone-side PCF link: SLIP + own minimal IPv4/TCP + PCF HTTP contract + NavLink integration, VP2 Companion 0.3.0 with debug-only PCF modes; cross-checked against the Python simulator and the C# client (docs 53–55). Not tested on the unit. 0.3.0 failed emulator verification (PCF deadlock D1, doc 56); **fixed in 0.3.1, which passes on the API 36 emulator incl. a 16-min PCF soak (S0.3.1, doc 57).** **S0.4 (doc 58): 0.4.0 runs the PCF stack over a real Bluetooth RFCOMM link (test phone ↔ Raspberry Pi, no car), 10 min locked/Doze clean, ≈ 225 kB/s raw phone → Pi.** **S0.4.1 (doc 59): 0.4.1, simulator verdict from measured timing, debug DCC toggle (per new link), lint 5 → 1.** **S1-PREP (doc 60, 2026-12-20): first-car-contact procedure and risk assessment prepared, NOT executed; NO-GO until a debug observe-only RFCOMM mode (C1) exists and is rehearsed on the Pi.** **S1-PREP-2 (doc 61): 0.4.2 Observe mode (listen + log, never answers) implemented and rehearsed with the Pi; still no car contact.** **S1 Stage A (doc 62): the VP2 searches the phone's SDP for the PCF UUID right after HFP connects (verified from HCI snoop); **S1 Stage B (doc 63): with the record advertised, an HFP reconnect in the same session triggered no new search and no connection.** **Stage B2 (doc 64): after an ignition cycle the VP2 connected to the PCF service and sent a SLIP/TCP SYN to 192.168.1.100:50001 (no DCC).** **Uconnect LIVE 5.18.2 installed on the unit via the official signed USB path (doc 67).**

## Where to start

| Read this | For |
|---|---|
| [HANDOFF.md](HANDOFF.md) | Current state, what is verified, what is not, next step |
| [docs/00-rules-and-scope.md](docs/00-rules-and-scope.md) | Hard project rules (no flashing, no device changes, etc.) |
| [docs/01-hardware-baseline.md](docs/01-hardware-baseline.md) | What is known / unknown about the unit |
| [docs/02-landscape-and-sources.md](docs/02-landscape-and-sources.md) | GitHub projects and forum evidence, with confidence |
| [docs/03-enhance-uconnect-5-audit.md](docs/03-enhance-uconnect-5-audit.md) | Source audit of the only relevant project |
| [docs/04-firmware-12.00.24.01-analysis.md](docs/04-firmware-12.00.24.01-analysis.md) | Provenance + static analysis of the 12.x package |
| [docs/05-compatibility-matrix.md](docs/05-compatibility-matrix.md) | Giulietta 11.02 vs 12.00.24.01 vs 13.00.78.01 |
| [docs/06-plugin-api-comparison.md](docs/06-plugin-api-comparison.md) | PhoneMirror plugin API vs 12.x assemblies |
| [docs/07-risk-and-recovery.md](docs/07-risk-and-recovery.md) | What the firmware shows about removal/recovery |
| [docs/09-vehicle-variant-verification.md](docs/09-vehicle-variant-verification.md) | Carline numbers, is 940 the Giulietta, variant-specific fragments |
| [docs/10-host-version-compatibility.md](docs/10-host-version-compatibility.md) | Uconnect LIVE 5.9.6 vs 5.18.2: what is and is not known |
| [docs/11-hello-world-design.md](docs/11-hello-world-design.md) | Minimal plugin: identity, descriptor, references, signature check |
| [docs/12-build-environment.md](docs/12-build-environment.md) | Compiler requirements, Windows vs Mono, nothing installed |
| [docs/13-next-steps.md](docs/13-next-steps.md) | Final answers, approvals requested, ranked options |
| [docs/20-navlink-v1-spec.md](docs/20-navlink-v1-spec.md) | NavLink v1 protocol (phone-assisted navigation) |
| [docs/21-navlink-prototype.md](docs/21-navlink-prototype.md) | Off-device prototype, simulator, test results |
| [docs/22-navigation-ui-design.md](docs/22-navigation-ui-design.md) | 400×240 navigation UI and mock-ups |
| [docs/23-android-endpoint-design.md](docs/23-android-endpoint-design.md) | Android phone-side endpoint design |
| [docs/32-successful-12.00.24.01-upgrade-report.md](docs/32-successful-12.00.24.01-upgrade-report.md) | Owner-reported 11.02 → 12.00.24.01 upgrade: facts vs conclusions |
| [docs/33-helloapp-device-test-plan.md](docs/33-helloapp-device-test-plan.md) | HelloApp first device test: mechanism, stages, go/no-go (not installed) |
| [docs/34-platform-architecture.md](docs/34-platform-architecture.md) | Phase AA: platform map (CE 6.0, Jacinto, BT UART, GUI, PCF), evidence legend for 34–43 |
| [docs/35-plugin-development-reference.md](docs/35-plugin-development-reference.md) | Plugin developer reference + minimum persistent projection app |
| [docs/36-graphics-and-display.md](docs/36-graphics-and-display.md) | Drawing/decoding/input APIs; the 7 display questions answered |
| [docs/37-bluetooth-pcf-transport.md](docs/37-bluetooth-pcf-transport.md) | PCF transport limits, UART ceiling, what PCF can carry |
| [docs/38-android-auto-projection-research.md](docs/38-android-auto-projection-research.md) | Options A/B/C compared; licensing; recommendation |
| [docs/39-android-companion-architecture.md](docs/39-android-companion-architecture.md) | Android companion app architecture and platform rules |
| [docs/40-performance-and-bandwidth-analysis.md](docs/40-performance-and-bandwidth-analysis.md) | Frame sizes, fps/bandwidth tables, latency, bottlenecks |
| [docs/41-firmware-compatibility.md](docs/41-firmware-compatibility.md) | 12.x vs 13.x for projection; no upgrade |
| [docs/42-development-roadmap.md](docs/42-development-roadmap.md) | Stages S0–S8 from HelloApp to projection; smallest PoC |
| [docs/43-open-questions.md](docs/43-open-questions.md) | Ranked unknowns and the test that closes each |
| [docs/44-phase-S0-android-companion.md](docs/44-phase-S0-android-companion.md) | Phase S0: Android companion architecture, NavLink implementation, image and audio groundwork |
| [docs/45-phase-S0-test-results.md](docs/45-phase-S0-test-results.md) | S0 commands, test results, emulator verification, defects fixed |
| [docs/46-phase-S0-open-questions.md](docs/46-phase-S0-open-questions.md) | S0 open questions (PCF framing, host polls, lanes, background) |
| [docs/47-phase-S0.1-osmand-integration.md](docs/47-phase-S0.1-osmand-integration.md) | Phase S0.1: OsmAnd AIDL V2 integration on real phones (interface, fields, turn mapping, permissions, lifecycle) |
| [docs/48-phase-S0.1-test-results.md](docs/48-phase-S0.1-test-results.md) | S0.1 device tests A–E, end-to-end runs, defects fixed |
| [docs/49-pcf-communication-architecture.md](docs/49-pcf-communication-architecture.md) | Phase S0.2: PCF stack from the 12.x binaries (RFCOMM client, SLIP, addressing, host HTTP contract, coexistence, BT audio; UART-ceiling correction; offline simulator) |
| [docs/50-phase-S0.2-main-phone-validation.md](docs/50-phase-S0.2-main-phone-validation.md) | S0.2 main-phone validation: OsmAnd 5.5.4 access, method, test list |
| [docs/51-phase-S0.2-test-results.md](docs/51-phase-S0.2-test-results.md) | S0.2 results: navigation/recovery tests, 5.4.7 vs 5.5.4, HyperOS screen-off run, suites |
| [docs/52-phase-S0.2-open-questions.md](docs/52-phase-S0.2-open-questions.md) | S0.2 open questions (DCC, TCP, UART rate, calls, host reactions, long background runs) |
| [docs/53-slip-transport-design.md](docs/53-slip-transport-design.md) | S0.3: SLIP codec and network-layer choice (own minimal IPv4/TCP) with limitations |
| [docs/54-phone-side-pcf-implementation.md](docs/54-phone-side-pcf-implementation.md) | S0.3: phone-side PCF modules, DCC, HTTP contract, x-pcf-code evidence, Android dev modes, open questions |
| [docs/55-s0.3-test-results.md](docs/55-s0.3-test-results.md) | S0.3 results: 111 Kotlin tests, cross-checks with Python and C#, sustained run, not-verified list |
| [docs/56-s0.3-emulator-verification.md](docs/56-s0.3-emulator-verification.md) | S0.3-V: 0.3.0 on the API 36 emulator: FAIL, PCF-mode deadlock D1 (ANR traces in docs/assets/s03v) |
| [docs/57-s0.3.1-deadlock-fix.md](docs/57-s0.3.1-deadlock-fix.md) | S0.3.1: D1 lock analysis, fix, concurrency regression tests, 0.3.1 emulator revalidation |
| [docs/58-s0.4-rfcomm-phone-test.md](docs/58-s0.4-rfcomm-phone-test.md) | S0.4: RFCOMM server on the test phone, Pi as unit, B8 partly answered, throughput, locked/Doze soak |
| [docs/59-s0.4.1-offcar-cleanup.md](docs/59-s0.4.1-offcar-cleanup.md) | S0.4.1: pcf_sim timing-based verdict, debug DCC toggle per new link, lint 5 → 1, 0.4.1 |
| [docs/60-s1-prep-first-car-contact.md](docs/60-s1-prep-first-car-contact.md) | S1-PREP: verified device state, first-car-contact procedure (stage A HFP only, stage B observe-only), risk assessment, NO-GO until observe-only mode C1 + Pi rehearsal (not executed) |
| [docs/61-s1-prep2-observe-mode.md](docs/61-s1-prep2-observe-mode.md) | S1-PREP-2: debug Observe mode (0.4.2), security review, 13 tests, Pi rehearsal incl. 2 defects found and fixed, device state |
| [docs/62-s1-stage-a-results.md](docs/62-s1-stage-a-results.md) | S1 Stage A: pairing + HFP, VP2 SDP search for UUID 2AA1B750 captured (2 requests, no retry), deviations, state |
| [docs/63-s1-stage-b-results.md](docs/63-s1-stage-b-results.md) | S1 Stage B: Observe with the car, BT reconnect, no PCF search/connection (negative result cached), next triggers |
| [docs/64-s1-stage-b2-first-pcf-contact.md](docs/64-s1-stage-b2-first-pcf-contact.md) | S1 Stage B2: first real PCF contact: RFCOMM accept, SLIP TCP SYN to 192.168.1.100:50001, no DCC, redial |
| [docs/65-helloapp-stage1-probe-stick.md](docs/65-helloapp-stage1-probe-stick.md) | HelloApp stage 1: stick-only AutoLauncher probe (3 CMD.EXE argument forms), stick writer, car steps |
| [docs/66-helloapp-stage2-listing.md](docs/66-helloapp-stage2-listing.md) | HelloApp stage 2/2b: read-only listings; no \\Applications\\UConnectApp, LIVE host only as CAB in \\preloadedApps |
| [docs/67-live-host-install-mechanism.md](docs/67-live-host-install-mechanism.md) | Why LIVE is not installed: app-manager PLA/USB/OTA install paths, gates, options A/B |
| [docs/68-helloapp-stage3-install-stick.md](docs/68-helloapp-stage3-install-stick.md) | HelloApp stage 3: guarded install stick (checks PROG, no overwrite, .bin last), removal stick, car procedure; prepared, not executed |
| [android/VP2Companion/](android/VP2Companion/README.md) | Android companion code (Kotlin): `pcf` link stack + `navlink` core + `app` |
| [navlink/](navlink/README.md) | NavLink code: portable core, tests, simulator, mock-ups |
| [src/HelloApp/HelloApp.cs](src/HelloApp/HelloApp.cs) | Hello World plugin source (compiles with `mcs`, never run) |
| [build/PLUG_HelloApp/](build/PLUG_HelloApp/) | Generated descriptor + icons (own data; not an installer) |
| [docs/research-log-phase-AB-C.md](docs/research-log-phase-AB-C.md) | Earlier cumulative log (phases A–C) |
| [tools/README.md](tools/README.md) | Read-only analysis scripts and how to re-run them |
| [data/](data/) | Per-file size + SHA-256 manifest of the 12.00.24.01 package (metadata only) |

## Evidence labels used throughout

- **CONFIRMED** — I read it in a primary artifact (source, package file, binary metadata).
- **REPORTED** — a source states it; I did not verify it.
- **INFERRED** — follows from confirmed evidence but is not directly shown.
- **UNKNOWN** — no evidence.

## What is deliberately not in this folder

Proprietary firmware (the 375 MB zip and everything extracted from it) lives outside the project, in
`/home/sleep/research/vp2/dl/`. Only hashes, sizes, names and the author's own analysis scripts are stored here.
