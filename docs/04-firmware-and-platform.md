# 04 — Firmware and platform (what the unit is, how it installs software)

A summary of the static research. Details and evidence live in the archive docs named in each section. Labels: PKG = read in the
12.00.24.01 package, STATIC = from code analysis, DEVICE = seen on the unit.

## 1. Firmware

- **Package:** `VP2_CO_12.00.24.01` (SHA-256 `7790bfaa…0664c`, 375 MB), the only firmware approved and downloaded. It is kept
  outside the repo in `~/research/vp2/dl/`, together with its extractions; never redistribute it.
- **Status:** analysed statically (archive/04) and installed by the owner (archive/32). Manifests in `data/`; checker
  `tools/vp2_media_check.py`.
- **11.02.00.00** (the original baseline) is **not obtainable publicly**: there is no Wayback copy, the Fiat host is dead, and
  community libraries start at 12.x (archive/14, 25, 26).
- **No upgrade to 13.x.** 12.x is the development baseline; carline 940 = Giulietta (archive/09, 41).

## 2. Platform (archive/34, 36)

- Windows CE 6.0 on TI Jacinto DRA44x (STATIC).
- .NET Compact Framework 3.5. Uconnect LIVE (`UConnectApp.exe`) is a managed host that loads `PLUG_*` plugins in-process.
- 400×240 display. `Continental.GUI` widgets draw into an off-screen buffer; JPEG/PNG decode is available managed
  (`ImageLoader`).
- Bluetooth over an H4 UART. The PCF phone link is RFCOMM + SLIP (see 05).

## 3. How software gets onto the unit

| Route | What it does | State |
|---|---|---|
| Firmware update stick (`AUTO\`, signed fragments) | full update | used once by the owner (12.00.24.01) |
| **App manager, USB** (`\Hard Disk\Applications\*.cab` + signed `.amf`) | installs signed apps. It checks the manifest RSA signature, the CAB/icon SHA-1 from the `.amf`, and `requiredFirmware` | **VERIFIED**: installed LIVE 5.18.2 (archive/67) |
| App manager, PLA (`\preloadedApps`) / OTA | gated: embedded-registry flag, HMI confirmation, diagnostic routine | not used |
| **AutoLauncher** (`\Hard Disk\AutoLaunch\Autolaunch.txt`) | runs a listed executable whose custom-IV SHA-256 matches; we run the unit's own `CMD.EXE /C script` | **VERIFIED**: the plugin install route ([02](02-plugin-guide.md) §6) |

## 4. Uconnect LIVE host

- **Version:** 5.18.2 (`.amf` `appVersion 05182`). `UConnect.Utility` 5.18.2.21993 is pinned by every factory plugin.
- **Install folder:** `\Applications\UConnectApp\PROG`; data in `...\DATA`.
- **Accounts:** without a LIVE account only offline plugins show (EcoDrive as "Efficient Drive" on Alfa Romeo) plus the
  "Uconnect LIVE" sign-up tile.
- **Plugin loading internals:** [02](02-plugin-guide.md) §4.

## 5. Risk and recovery (archive/07, 33)

- **No documented recovery** from a plugin or install that stops the unit booting. The AutoLauncher only runs once the system is
  up.
- **Plugin removal** is by stick: delete the `.bin` first.
- Whether a firmware re-install would remove added `PLUG_*` folders is UNKNOWN.

## 6. Reference project

- `moppeeer/enhance-uconnect-5` (AGPL) targets 13.00.78.01 on a MiTo. It was audited, and used as a pattern only; no code was
  copied (archive/03, 06).
- Its install method (AutoLauncher + `CMD.EXE` copy) matches what works on 12.x, with the CE `IF EXIST` caveat.
