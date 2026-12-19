# VP2 Uconnect — custom software research

Research project: can custom software run on the original Continental **Uconnect VP2 5-inch** head unit
(spare unit from a 2016 Alfa Romeo Giulietta, non-nav, EURO)?

**Status (2026-12-19): Phase S0.1 done — VP2 Companion 0.2.0 takes real turn-by-turn data from OsmAnd (documented AIDL V2) on a real Android phone and serves it as NavLink v1 to the virtual VP2, the Python validator and the C# client (docs 47–48); nothing connected to the car.** Earlier, Phase S0: VP2 Companion 0.1.0 ran a complete NavLink session in simulation (docs 44–46, `android/VP2Companion/`). Earlier, Phase AA, offline projection research done (docs 34–43): NavLink (structured navigation) first; full Android Auto projection is limited to ≈ 1–5 fps by a ≤ 92 KB/s Bluetooth UART (estimate, unmeasured).** Earlier, Phase Z: The owner updated the unit 11.02.00.00 → 12.00.24.01 and reports it completed (one unit; [docs/32](docs/32-successful-12.00.24.01-upgrade-report.md)). NavLink and HelloApp have not been run on or installed on the head unit; the first plugin test is prepared on paper only and is not ready ([docs/33](docs/33-helloapp-device-test-plan.md)).** No remote repository (local folder only, by decision).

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
| [android/VP2Companion/](android/VP2Companion/README.md) | Android companion code (Kotlin): `navlink` core + `app` |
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
