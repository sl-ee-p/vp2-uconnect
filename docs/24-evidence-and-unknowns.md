# 24 — Master Evidence Register, Unknowns, and Recommended Next Experiments

> **Evidence note (review 2026-12-22):** this is offline research. Unless a line says *Device*, *DEVICE* or *VERIFIED*, read
> "CONFIRMED" and "STRONG" here as **STATIC** (found in the code), not as behaviour seen on the unit. "SAFE" and "PROVEN" are not
> hardware test results either. Current truth: §0 below.

This chapter consolidates every major platform finding by evidence class (**CONFIRMED**, **STRONGLY SUPPORTED**, **HYPOTHESIS**, **UNKNOWN**), explicitly lists missing source material and unavailable binaries, and orders the highest-value, lowest-risk next experiments.

---

## 0. Current truth (review 2026-12-22) — read this first

If another doc disagrees with this section, this section wins. Labels used from now on:

| Label | Meaning |
|---|---|
| **DEVICE** | Seen on the owner's unit: stick output, trace, capture, photo, or the owner's report (marked OWNER) |
| **TEST** | Passed in an off-car test (dev box, phone, Pi) |
| **STATIC** | Read in 12.00.24.01 / LIVE 5.18.2 code or files. Says what the code should do, not what the unit does |
| **INFERRED** | Reasoned from the above; an assumption until tested |
| **UNKNOWN** | No usable evidence |

### DEVICE

- Firmware 12.00.24.01 and LIVE 5.18.2 are installed. AutoLauncher runs our scripts through `CMD.EXE /C`.
- HelloApp 0.2 loads, shows its tile, opens, draws text and buttons, and reacts to touch (trace + OWNER). It was picked up without an
  ignition cycle. OWNER: the rest of the unit works normally afterwards.
- Installed plugin **files** survive an ignition-off cycle (0.1 files, K1 listing).
- PCF **before LIVE was installed**: about 9 s after HFP the unit searches for our UUID, dials RFCOMM and sends a SYN to
  `192.168.1.100:50001` (never answer).
- Bezel labels (photo `assets/helloapp-s4/02-efficient-drive.jpg`): RADIO, MEDIA, SETTINGS, PHONE, APPS, plus back, mute, brightness,
  eject and the two knobs. **There is no TRIP key.**

### STATIC (useful, not yet seen on the unit)

- Apps draw through the factory HMI and only while focused, so no passive overlay on Radio or Media.
- AppManager offers up to five APPS shortcuts and has no signature check at launch. A standalone EXE is a credible later route.
- Radio, media, audio, phone and TTS libraries contain real-looking backends. Radio and media have no shipped callers.
- LIVE should contact `192.168.1.1:80` at boot, with no account needed.
- The bootloader has a `BL_FallbackEval` → `BM_SWL` code path.
- `HMI1:` `0x11012` overrides images in RAM with no bounds checks: do not call.

### INFERRED (assumptions)

- A multi-screen app in one plugin will work and perform well enough for turn cards and dashboards.
- Factory audio keeps playing normally while our UI is on screen.
- NavLink's ~0.6 KB/s fits beside Bluetooth music.
- Voice prompts over phone A2DP are heard only when Bluetooth is the active source.

### UNKNOWN

- HelloApp's visible area: did LIVE's top bar stay on screen?
- Back, Close, leaving with a bezel key and returning; focus after a call or the camera.
- Whether our plugin loads again after a full ignition cycle.
- Whether any removal script works on the unit.
- Whether LIVE really contacts `192.168.1.1:80`; warm Bluetooth baud; PCF throughput. **No fps figure for map images is supported.**
- Frame rate, image decode time and free memory.
- Side effects of every radio/media call, and TTS from our plugin.
- Whether the unit runs an unsigned EXE, and which APPS slots are free.
- Bootloader recovery behaviour. **No recovery route is proven** if the unit stops booting before AutoLauncher starts.

### Owner decisions pending

| Decision | Needed for |
|---|---|
| ~~Did HelloApp cover LIVE's top bar?~~ Owner does not remember; the session 2 photo will show it | Screen layout |
| Lift the cleanup hold, so removal can be tested on the retired `PLUG_Hello2` | M1 |
| Reliable USB port or stick, and a go for the car session | M1 |
| Rule #1: may our code read motion state, `ECO1:`, `Proxi`/`Powernet*` or VIN? | Before using any of them |
| Rule #5: allow folder names other than `PLUG_Hello*` | M2/M4 plugins under other names |

---

## 1. Confirmed Capabilities & Findings

### 1.1 Confirmed on the Live Head Unit (DEVICE / OWNER)
| Finding | Evidence | Reference |
|---|---|---|
| Unit runs **12.00.24.01** (upgraded from 11.02.00.00) on 2016 Alfa Romeo Giulietta 940 5" non-nav EURO | Engineering menu + owner report (2026-12-17); radio/BT/media operational | [03-device-log.md](03-device-log.md) |
| **Uconnect LIVE 5.18.2** installed via official signed USB app path (`\Applications\UConnectApp.CAB/.amf/.amf.sig/.png`) | Photos (`assets/live-install/`), stage-3 `I1_PROG.TXT` listing (8 factory `PLUG_*` folders, 82.6 MB free) | [03-device-log.md](03-device-log.md), `archive/67` |
| **AutoLauncher** runs on 12.00.24.01 (`\Hard Disk\AutoLaunch\Autolaunch.txt`, `CMD.EXE /C`, digest `d00e2ff5…`) | Stage-1 probe (`VP2PROBE`), stages 2–5 stick readbacks | [02-plugin-guide.md](02-plugin-guide.md) §6 |
| **Custom Uconnect LIVE Plugin (`HelloApp 0.2`, `PLUG_Hello2`) runs end-to-end** (menu tile, screen opens, Tap button updates counter, no ignition cycle needed for pick-up; owner reports no regressions). Back, Close, visible area and reload after an ignition cycle are not checked | Owner report + `assets/helloapp-s5/HelloTrace.txt` (`ctor → Init → InitOnHMIThread → Start → widget created`) + `K9_INSTALLED` | [02-plugin-guide.md](02-plugin-guide.md), [03-device-log.md](03-device-log.md) |
| **CE `CMD.EXE` `IF EXIST` returns false for folders**; file tests, `copy`, `del /F`, `>` redirects work | Stages 3, 3c, 5 raw stick outputs | [02-plugin-guide.md](02-plugin-guide.md) §6 |
| **Host `ULogger.SaveLog` does NOT flush on ignition off** | Stage-4 read-only stick: empty `uconnectlogs\` after ignition-off cycle | [02-plugin-guide.md](02-plugin-guide.md) §7 |
| **Bluetooth PCF RFCOMM discovery & SLIP link:** ~9 s after HFP connects, VP2 SDP-searches UUID `2AA1B750` twice (cached per session until ignition cycle), dials encrypted RFCOMM, sends SLIP/TCP SYN `192.168.1.2:49155 → 192.168.1.100:50001` (SWL probe — never answer!), redials 0.8 s after close | S1 Stages A, B, B2 btsnoop & Observe captures (`archive/62`–`64`) | [14-bluetooth-and-phone-integration.md](14-bluetooth-and-phone-integration.md), [15-networking-and-communication.md](15-networking-and-communication.md) |

### 1.2 Confirmed Statically in 12.00.24.01 Package & Binaries (STATIC)
| Finding | Primary Binary / File Evidence |
|---|---|
| **TI Jacinto DRA44x + Windows CE 6.0 Multi-XIP (3 regions) + C64x+ DSP (`image_0008.bin` @ `0x8E100000+`) + PIC MCU (`4010110`) + ADV7180 RVC** | `image_0019.bin` (`ROMHDR` via `tools/vp2_platform_audit.py`), `image_0001.bin`, `image_0008.bin`, `4010110` |
| **167.18 MB WinCE OS RAM window** (`0x81950000`–`0x8C07E000`) | `image_0019.bin` `ROMHDR` |
| **Unified Native HMI (`HS_VP2HMI.DLL`, 5.22 MB, 917 FSM screens, `HMI1:`)** hosted in `HS_VP2HSSERVICES.EXE`, using **CAFE Graphics (`CafeGraphics565_8`)** over VPBE `OSDWIN0/1` & `eCLIB_server` (`ECS1:`) | `HS_VP2HMI.DLL`, `LAYERMANAGERPROXY.DLL`, `image_0019.bin` |
| **Managed `Continental.GUI` proxies drawing through `HMI1:`** via `HS_CAFEGRAPHICSACCESSDLL.DLL` (`BeginDraw`…`FinishDraw`), focus via `HS_APPFOCUSMANAGERDLL.DLL`, resource access via `HS_RESOURCEACCESSDLL.DLL` (`0x11012`/`0x11013`) | PE imports/exports + ARM disassembly + `GAC_CONTINENTAL.GUI` metadata |
| **`\ResFiat\resource.file` (33.18 MB) 5-section binary format:** 732+ bitmaps (`400×240` RGB565), 24 pre-rasterized fonts (matching `ContiFontTypes.Fonts`), 18 language tables, 17 skins, metadata | `tools/vp2_platform_audit.py resfile` + `HS_VP2HMI.DLL` `ResourceLoader`/`SS::` strings |
| **Giulietta 940 front-bezel key map (`front_cst_000E.xml`):** 11 active keys, slot 8 = `0x0E` (MORE/APPS) | `40101a0/FrontVersionMappings/front_cst_000E.xml` |
| **AppManager (`CVTOAPPMANAGERDRV.DLL`):** 5 shortcuts max (`AppSCButton1..5`), `CreateProcessW` on `\Applications\<Name>\PROG\<Name>.exe`, RSA/SHA-1 checks only in `USBScan`/`OTAScan`/`PLAScan`, `dam_initThread` skips `.reg` import if `HKLM\Applications` exists, 28-entry serializer table & `AppLabel`/`AppSCLabel` binary format | ARM disassembly (`06-appmanager-reverse-engineering.md`) |
| **PCF framing is RFC 1055 SLIP (`RASFP_Slip`), unit `192.168.1.2`, gateway `192.168.1.1`, route `/27`, HTTP proxy mode** | `CVTOPCFLINKSRV.DLL` (`0x100079a4`), `RegPCFDriverType1.REG`, `UConnect.Utility.dll` |
| **Audio/Media/Radio uses K2L ACS/MOST FBlocks + Microsoft AutoMedia `MEDIACORE.DLL` + `ENTMEDIAAPP.DLL` + `HS_RADPICODE.DLL` (7.75 MB)** | PE imports + strings across `ENTMEDIAAPP`, `MEDIACORE`, `AMFM_SKD_API`, `HS_VP2HMI` |

### 1.3 Confirmed by Offline Reproducible Tests (TEST)
- `tools/tests/` (**75 Python unit tests**; re-run after the review on the dev box: 73 passed, 2 skipped, 0 failed): AutoLauncher script invariants, `vp2plug.py` build/state pipeline, `pcf_sim.py` SLIP/IPv4/TCP/HTTP/fault injection, `frame_budget.py`, `navlink_probe.py`, `vp2_platform_audit.py`.
- `navlink/run_tests.sh`: **46 C# core tests (Mono)** + **24 Python simulator/HTTP tests** = 70/70 passed (Gemini's report; not re-run in the review).
- `android/VP2Companion/`: **69 `:navlink` + 50 `:pcf` = 119 Kotlin JVM tests** + 33 min real-phone Doze survival + Pi RFCOMM bench tests (previously verified in S0.1–S0.4.1).

---

## 2. Strongly Supported & Hypotheses

| Item | Classification | Basis | What Would Confirm It |
|---|---|---|---|
| **256 MB total physical DDR SDRAM** (`~192 MB` ARM + `~31 MB` shared/video + `~32 MB` C64x+ DSP) | **STRONGLY SUPPORTED** | `ROMHDR` `ramEnd=0x8C07E000` + DSP segments `0x8E100000`–`0x8E870000` | Read-only `GlobalMemoryStatus` check in M2 plugin |
| **Standalone AppManager EXE (`AppSCButton2..5`) works without patching `HS_VP2HMI.DLL`** | **STRONGLY SUPPORTED** | Disassembly of `getAppSCList`, `performStartApp`, `dam_initThread`; `StandaloneProbe.exe` compiles cleanly | Read live `\Applications\*.reg` + verify WinCE EXE loader policy |
| **Plugins remain resident in `UConnectApp.exe` while user switches to Radio/Media** | **STRONGLY SUPPORTED** | Only `ChangeLanguageProcedure` calls `ManageStartedAppsStopAndResume` | Trace timestamps in M2 plugin across source switches |
| **`hs_changeImgResource` (`HMI1:` IOCTL `0x11012`) can swap select UI images at runtime** | **STATIC, UNSAFE** | `RM::handleSDKEvent` disassembled ([31](31-hmi-extension-point-catalogue.md) §2): RAM-only image override, no bounds checks | Nothing planned: **do not call** |
| **Boot-failure counter (`BL_get_nofBootfailure`) auto-recovers into SWL OS (`0x0B`)** | **HYPOTHESIS** (code path STATIC, behaviour UNKNOWN) | `BL_FallbackEval` → `BM_SWL` read in `image_0001.bin` ([35](35-failure-isolation-and-recovery.md) §1) | Cannot be tested safely on the daily car; **never rely on it** |
| **`IMediaPlayer` / `IAmFmTuner` return live USB/BT/FM data to plugins** | **HYPOTHESIS** | Managed GAC interfaces exist (`API-ONLY`, zero shipped callers) | Safe read-only query inside a future probe plugin |

---

## 3. Explicit Inventory of Missing Source Material & Unknowns

### Missing / Unavailable Artifacts
1. **Original `11.02.00.00` firmware package & LIVE `5.9.6` binaries:** Not publicly archived; Fiat server offline (historically irrelevant now that unit runs `12.00.24.01` + LIVE `5.18.2`).
2. **Live unit `\Applications\*.reg` exports (`AppsRegSave_1/2.reg`, `AppsLUM.reg`, `AppMgrSettings.reg`, `WceloadRegSave.reg`) post-LIVE install:** Never read since LIVE 5.18.2 was installed; required to see exact factory bytes for `AppSWI`/`AppBIPID`/`ConflictingApps` and occupied `AppSCPosition` slots.
3. **Decompressed XIP ROM files (`boot.hv`, `default.hv`, `user.hv`, `ceconfig.h`, `initobj.dat`):** Present inside `image_0019.bin` but compressed with WinCE `CECompress`; decompressing them offline would reveal `HKLM\Init`, `HKLM\Drivers\BuiltIn`, and warm Bluetooth UART `baud` statically.
4. **Live `UConnectApp.exe` host logs (`snapshot_*.log`):** Never obtained because ignition-off does not trigger `SaveLog`.
5. **13.x firmware binaries & vendor SDK headers/documentation:** Intentionally excluded (Hard Rule #2 / #7).

### Key Technical Unknowns
1. **Does `UConnectApp.exe` (now installed) dial `192.168.1.1:80` over PCF after an ignition cycle?**
2. **Bluetooth H4 UART warm `baud` rate and real-car PCF throughput** (idle vs. concurrent A2DP music).
3. **Real CPU clock, free physical RAM, and 400×240 JPEG/PNG decode & draw frame rate** on the DRA44x.
4. **Whether WinCE `CreateProcessW` enforces OS-level code signing** on unsigned `.exe` binaries under `\Applications\`.
5. **Hardware-back (`ManageHardBack`), Close button, and post-ignition-cycle behavior** of `HelloApp 0.2`.
6. **Whether `remove-hello2` / `vp2plug.py remove` succeeds cleanly on the live unit** (offline-tested only).
7. **Effect of an active HFP voice call** on an open PCF SLIP session.
8. **Exact target directory deleted by `DeleteFolder.exe`** during firmware re-flash (whether `PLUG_*` survives a re-flash).

---

## 4. Recommended Next Experiments (Ordered by Value vs. Risk)

> **Order updated 2026-12-22:** the next milestone is **M1 (row 4) with M3 (row 2) on the same ignition cycle**. M2 (row 5) follows in
> two parts: rendering/memory/focus, then factory services one at a time. The numbers below are the original ranking.

All live-device experiments require a fresh explicit owner go (Hard Rule #4) and strict adherence to Hard Rules #1–#8.

| Priority | Experiment | Type & Risk | Value / Question Answered |
|---:|---|---|---|
| **1 (Offline)** | **Decompress `default.hv`, `boot.hv`, `ceconfig.h` from `image_0019.bin`** + disassemble `image_0001.bin` `BL_get_nofBootfailure` & `HS_VP2HMI.DLL` `RM::handleSDKEvent` | **Offline Static — ZERO risk** | Reveals exact `HKLM\Init` boot order, BT warm `baud` rate, LayerManager registry defaults, bootloader recovery threshold, and `ChangeImgRes` scope without touching the car. |
| **2 (Car — Read-Only)** | **M3: PCF Observe with LIVE 5.18.2 installed** (1 ignition cycle, phone in Observe mode — listen only, never writes) | **Passive BT — Minimal risk** | Confirms whether `UConnectApp.exe` now sends TCP SYN to `192.168.1.1:80` (blocking gate for NavLink M4). |
| **3 (Car — Read-Only)** | **Read-only AutoLauncher stick copying `\Applications\*.reg` + `dir /s \Applications`** | **Read-only USB — Minimal risk** | Captures live post-LIVE AppManager registry schema, real `AppSWI`/`AppBIPID` bytes, and free `AppSCPosition` slots (`2..5`). |
| **4 (Car — Own Plugin)** | **M1: First `vp2plug.py` cycle (`HelloApp 0.3` on `PluginKit`) + verify hardware Back & Close + optional cleanup of 0.1 leftovers (`remove-hello2`)** | **Write to `PLUG_Hello*` only — Low risk** | Validates the automated versioned build/install/readback/removal pipeline and verifies hardware Back & ignition-cycle survival. |
| **5 (Car — Own Plugin)** | **M2: Read-only Performance / Input / Memory / API Probe Plugin** (parked, local pre-stored test JPEGs/PNGs) | **Write to `PLUG_*` only — Low risk** | Measures real 400×240 decode & draw fps, `GlobalMemoryStatus` RAM, and touch coordinates. Factory services are a separate second part, one API at a time. Motion state **needs an owner ruling under Hard Rule #1** (vehicle-data access). |
| **6 (Bench → Car)** | **M4: Guarded Companion (v0.5.0, allowlist `192.168.1.1:80` only, Pi-rehearsed) + NavLink Plugin on `PluginKit`** | **Bench + `PLUG_*` — Low–Medium risk** | Delivers live OsmAnd turn-by-turn navigation on the Giulietta 5" dashboard while preserving 100% factory radio/BT/media. |
| **7 (Deferred)** | **Standalone AppManager EXE (`AppSCButton2..5`)** | **Registry writes — Medium–High risk** | Only pursue *after* Experiments #1 and #3 are analyzed, a verified two-layer rollback (`HKLM` + `.reg`) is designed, and the owner explicitly lifts Hard Rule #5. |
