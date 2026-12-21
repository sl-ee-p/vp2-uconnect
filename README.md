# VP2 Uconnect — custom software on the Continental Uconnect VP2 5"

The goal is to run our own software on the stock head unit of a 2016 Alfa Romeo Giulietta (VP2 5", non-nav, EURO), without opening it,
without CAN access and without custom firmware.

**Status (2026-12-21): it works.** A custom Uconnect LIVE plugin (HelloApp 0.2) is installed on the unit (firmware 12.00.24.01,
Uconnect LIVE 5.18.2). It shows in the LIVE menu, opens its own screen and responds to touch. It was installed with an AutoLauncher
USB stick. A phone-side companion (navigation over the Bluetooth PCF link) is built and tested off-car.

## Start here

| Read | For |
|---|---|
| [docs/01-status.md](docs/01-status.md) | What works, **hard rules**, open items, next steps |
| [docs/02-plugin-guide.md](docs/02-plugin-guide.md) | **How to build and install a plugin** (the proven recipe and its pitfalls) |
| [docs/03-device-log.md](docs/03-device-log.md) | Every device contact and its result |
| [docs/README.md](docs/README.md) | Full doc index (current docs and the archive) |
| [HANDOFF.md](HANDOFF.md) | Short resume point for the next session |

## Layout

| Path | Content |
|---|---|
| `src/HelloApp/` | Plugin source (C# 2.0, CF 3.5) |
| `build/PLUG_HelloApp/` | Generated descriptor and icons |
| `tools/` | Read-only analysis scripts, stick builders (`s2/`), car-test helpers (`s1/`), tests (`tests/`) |
| `android/VP2Companion/` | Android companion (Kotlin: NavLink, PCF stack, Bluetooth modes) |
| `navlink/` | NavLink protocol: spec, core, simulator, mock-ups |
| `data/` | Hash manifests of the 12.00.24.01 package (metadata only) |
| `docs/` | Current docs 01–05, `archive/` (phase docs 00–68), `assets/` (raw outputs, photos) |

Firmware, extracted assemblies, stick trees and readbacks are proprietary or bulky. They live **outside the repo** in
`~/research/vp2/` and are never published.
