# VP2 Uconnect — custom software on the Continental Uconnect VP2 5"

The goal is to run our own software on the stock head unit of a 2016 Alfa Romeo Giulietta (VP2 5", non-nav, EURO), without opening it,
without CAN access and without custom firmware.

**Status (2026-12-22): custom plugins run on the unit; the wider custom UI is still research.** A custom Uconnect LIVE plugin (HelloApp 0.2) is installed on the unit (firmware 12.00.24.01,
Uconnect LIVE 5.18.2). It shows in the LIVE menu, opens its own screen and responds to touch. Factory-service access, performance, focus behaviour and the phone link
with LIVE installed are not yet tested on the unit. It was installed with an AutoLauncher
USB stick. A phone-side companion (navigation over the Bluetooth PCF link) is built and tested off-car.

## Start here

| Read | For |
|---|---|
| [docs/01-status.md](docs/01-status.md) | What works, **hard rules**, open items, next steps |
| [docs/24 §0](docs/24-evidence-and-unknowns.md) | **Current truth**: seen on the unit, only read in code, assumed, unknown |
| [docs/02-plugin-guide.md](docs/02-plugin-guide.md) | **How to build and install a plugin** (the proven recipe and its pitfalls) |
| [docs/03-device-log.md](docs/03-device-log.md) | Every device contact and its result |
| [docs/07-platform-architecture.md](docs/07-platform-architecture.md) | **Complete VP2 Engineering Reference (docs 07–24)**: hardware/WinCE, processes, factory HMI (`HS_VP2HMI.DLL`), graphics/CAFE (`resource.file`), AppManager, LIVE plugins, BT/PCF, audio/media, vehicle, companion, UI feasibility |
| [docs/25-standalone-app-implementation-spec.md](docs/25-standalone-app-implementation-spec.md) | **Focused Implementation Specs (docs 25–29)**: standalone APPS-menu EXE spec, graphics focus/overlay limits, lifecycle/reliability model, PCF phone integration proof, and recommended dual-adapter architecture |
| [docs/30-appmanager-complete-reference.md](docs/30-appmanager-complete-reference.md) | **Deep Interface, Protocol & Capability Reference (docs 30–36)**: complete `DAM1:`/`HMI1:`/`PCM1:` IOCTL maps, `RM::handleSDKEvent` disassembly, pure-polling PCF analysis, graphics/cache performance, all 19 GAC SDKs vs shipped callers (incl. SVOX TTS & uncalled Radio/Media APIs), SecBL/WDOG model (recovery unproven), and undocumented shipped interfaces |
| [docs/37-ui-revamp-feasibility.md](docs/37-ui-revamp-feasibility.md) | **UI Revamp Feasibility & Factory-Service Integration (docs 37–41)**: master screen-by-screen feasibility matrix, native ACS/MOST backend audit (`AMFM`/`Media`/`Audio`/`Phone`/`TTS`), Options A–D comparison (**Option C Hybrid** recommended) + conceptual wireframes, input/focus/transition limits, and performance/cache constraints |
| [docs/43-wince-xip-hives-and-boot-configuration.md](docs/43-wince-xip-hives-and-boot-configuration.md) | **Exhaustive Software Reverse Engineering & Interoperability Reference (docs 43–55)**: 100% decompressed WinCE 6.0 `MIKE` registry hives (3.25 Mbps BT warm baud, OS `CertMod` absent, full driver boot order), SecBL/EBoot/TestOS/SWLOS/dual-MCU (`HC08` + `78K0R`) & all 27 fragment scripts, SSW core drivers (`SLS0:`, `RTP1:` PIC SPI, `NOH0:`, `ERG1:`, K2L ACS/MOST), `HS_RADPICODE` myth-bust & all 21 `HS_*` bridges / display / RVC / secret menus, entertainment & DSP codecs, BT/PCF/iAP/`HTTPD`/`SMSC9500`, CAN/UDS (`ssw_DiagServer`, static only), all 8 LIVE plugins, API of the 22 Continental-key GAC assemblies + 4,660 constants, and byte-level `resource.file` / plugin-host / PCF / Giulietta 940 SysCfg contracts ([55](docs/55-interoperability-formats-and-plugin-contract.md)) |
| [docs/21-ui-customisation-feasibility.md](docs/21-ui-customisation-feasibility.md) | **UI Customisation Feasibility Assessment** across all 10 UI surfaces while preserving factory functionality |
| [docs/README.md](docs/README.md) | Full doc index (operational docs 01–06, engineering reference 07–24, implementation specs 25–29, deep interface reference 30–36, UI revamp feasibility 37–41, test plan 42, exhaustive software RE & interoperability reference 43–55, and archive 00–68) |
| [HANDOFF.md](HANDOFF.md) | Short resume point for the next session |

## Layout

| Path | Content |
|---|---|
| `src/PluginKit/`, `src/HelloApp/`, `src/M2Bench/` | Reusable `SafePlugin` base class (paint/event/timer/thread guards, rotating `PluginTrace`), HelloApp 0.3.0, and read-only M2a benchmark plugin (`PLUG_HelloM2Bench_v0_1_0`) (C# 2.0, CF 3.5) |
| `build/PLUG_HelloApp/` | Generated descriptor and icons |
| `tools/` | Read-only analysis scripts (`vp2_platform_audit.py`, `pe_info.py`, `clr_meta.py`, …), `vp2plug.py`, stick builders (`s2/`), car-test helpers (`s1/`), tests (`tests/`) |
| `android/VP2Companion/` | Android companion (Kotlin: NavLink, PCF stack, Bluetooth modes) |
| `navlink/` | NavLink protocol: spec, core, simulator, mock-ups |
| `data/` | Hash manifests of the 12.00.24.01 package and `unit-plugins.json` |
| `docs/` | Operational docs 01–05, offline research 06–41 & 43–55, test plan 42, `archive/` (phase docs 00–68), `assets/` (raw outputs, photos) |

Firmware, extracted assemblies, stick trees and readbacks are proprietary or bulky. They live **outside the repo** in
`~/research/vp2/` and are never published.
