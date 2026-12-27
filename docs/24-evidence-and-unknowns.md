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
- WinCE 6.0 OS code-signing / Trust Model (`CertMod.dll`/`LVMod.dll`/`RequireCertMod`) is absent from `image_0019.bin` (`ceconfig.h`, `boot.hv`, `default.hv`, `nk.exe`); `devauthkey.dat`/`devauthsig.dat` are all zeros ([43](43-wince-xip-hives-and-boot-configuration.md)). Still unverified on the live unit.
- Bluetooth CSR H4 UART warm baud is `3,250,000 bps` (`3.25 Mbps`, `coldbaud=115200`, `MapSCOOverPCM=1`) on `COM3:` in `mainos/default.hv`; `TcpWindowSize = 32768`; `HTTPD` is enabled (`Order 8`) while `TELNETD`/`FTPD` are disabled (`Flags=4`) ([43](43-wince-xip-hives-and-boot-configuration.md)). Real-car PCF throughput remains unmeasured.
- `UConnectApp.MainView::ManageStatusBar(int h)` hides LIVE's `400×36` top bar when `h == 240` (`Y=0..239`) unless a popup is visible (the bar then takes `CurrentPopup.Visible`), and shows it when `h != 240` (`Y=36..239`) ([45](45-hmi-graphics-resource-file-and-live-host-internals.md)). Still confirm visually on the session-2 photo.
- Radio, media, audio, phone and TTS libraries contain real-looking backends (`AMFM_SKD_API`, `ENTMEDIANATIVESDK`, `ENTAUDIOSDK_API`, SVOX `HS_TTSACCESSWRAPPER` with `CONNECTION_TYPE_NAV`). Radio and media have no shipped callers. `CVTOECODRIVESDK.DLL` (`ECO1:`) calls `ssw_VecAccAddEventNotification` (`ProdVehicleAccess` / `DCAN1:` CAN vehicle access), confirming `ECO1:` is CAN-backed; it also contains a CAN write path (`ssw_VehicleNetworkSendSignal`) ([46](46-native-subsystems-speech-dsp-mcu-and-syscfg.md)).
- LIVE should contact `192.168.1.1:80` at boot, with no account needed; `SSW_SWLMEDIADETECTOR.DLL` proves `192.168.1.100:50001` is `SWLInfoServer` requesting an SMB share name (`SWL_SHARE`) for network flashing — directly backing Hard Rule #6 ([44](44-bootloaders-swl-recovery-and-autolauncher.md)).
- The bootloader (`image_0001.bin`) `BL_FallbackEval` computes `FallbackLevel = nofBootFailure >> 1` into a 6×5 table (`0x802001e8`: `0–1 → STD`, `2–3 → SWL`, `4–5 → SWLB`, `6–7 → STD`, `8+ → SLEEP` + `BM_SWL`), and `DeleteFolder.exe` (`image_000b.bin`) only touches 7 `\MMC_Card\*` dirs, `\MMC_Card\Art\Cars`, and `DABAPPDEVICEDRIVER_DTC.DLL` (not `\Applications\`) ([44](44-bootloaders-swl-recovery-and-autolauncher.md)). Live recovery behaviour remains unproven — never rely on it.
- `HMI1:` `0x11012` overrides images in RAM with no bounds checks: do not call.
- All 21 `Continental.*` GAC assemblies (4,660 enum/constant definitions, full `WM_*` table `0x0600`–`0x0BA0`) and all 24 `\ResFiat\resource.file` font metrics are completely mapped ([45](45-hmi-graphics-resource-file-and-live-host-internals.md), [47](47-complete-gac-enum-and-wm-message-reference.md)).

### INFERRED (assumptions)

- A multi-screen app in one plugin will work and perform well enough for turn cards and dashboards.
- Factory audio keeps playing normally while our UI is on screen.
- NavLink's ~0.6 KB/s fits beside Bluetooth music.
- Voice prompts over phone A2DP are heard only when Bluetooth is the active source.

### UNKNOWN

- HelloApp's actual visible area on the unit (statically `MainView::ManageStatusBar(240)` hides the 36 px top bar while no popup is visible; still confirm on the session-2 photo).
- Back, Close, leaving with a bezel key and returning; focus after a call or the camera.
- Whether our plugin loads again after a full ignition cycle.
- Whether any removal script works on the unit.
- Whether LIVE really contacts `192.168.1.1:80`; real-car PCF throughput & A2DP contention (warm Bluetooth UART baud is `3.25 Mbps` statically in `default.hv`, but live throughput is unmeasured). **No fps figure for map images is supported.**
- Frame rate, image decode time and free memory.
- Side effects of every radio/media call, and TTS from our plugin.
- Whether the unit runs an unsigned EXE in practice (WinCE `CertMod`/`LVMod` is absent statically in `image_0019.bin`, but unverified on the live unit), and which APPS slots are free.
- Bootloader recovery behaviour on the live unit. **No recovery route is proven** if the unit stops booting before AutoLauncher starts.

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
| **`\ResFiat\resource.file` (33.18 MB) 5-section binary format:** 2,928 bitmaps (`400×240` RGB565 etc.), 24 pre-rasterized fonts (matching `ContiFontTypes.Fonts`), 18 language tables, 17 skins, metadata | `tools/vp2_platform_audit.py resfile` + `HS_VP2HMI.DLL` `ResourceLoader`/`SS::` strings |
| **Giulietta 940 front-bezel key map (`front_cst_000E.xml`):** 11 active keys, slot 8 = `0x0E` (MORE/APPS) | `40101a0/FrontVersionMappings/front_cst_000E.xml` |
| **AppManager (`CVTOAPPMANAGERDRV.DLL`):** 5 shortcuts max (`AppSCButton1..5`), `CreateProcessW` on `\Applications\<Name>\PROG\<Name>.exe`, RSA/SHA-1 checks only in `USBScan`/`OTAScan`/`PLAScan`, `dam_initThread` skips `.reg` import if `HKLM\Applications` exists, 28-entry serializer table & `AppLabel`/`AppSCLabel` binary format | ARM disassembly (`06-appmanager-reverse-engineering.md`) |
| **PCF framing is RFC 1055 SLIP (`RASFP_Slip`), unit `192.168.1.2`, gateway `192.168.1.1`, route `/27`, HTTP proxy mode** | `CVTOPCFLINKSRV.DLL` (`0x100079a4`), `RegPCFDriverType1.REG`, `UConnect.Utility.dll` |
| **Audio/Media/Radio uses K2L ACS/MOST FBlocks + NXP Dirana (`RadioAppDeviceDriver`) + Microsoft AutoMedia `MEDIACORE.DLL` + `ENTMEDIAAPP.DLL` + 4 C64x+ DSP `ADE*` codecs** *(correction: `HS_RADPICODE.DLL` 7.75 MB has 1 export `GetStationNameForDynVocab` and is purely an RDS PI-code/SiriusXM ASR vocabulary table, not a radio/media engine)* | PE imports/exports + XIP disassembly across `ENTMEDIAAPP`, `MEDIACORE`, `RadioAppDeviceDriver`, `HS_RADPICODE`, `ADE*` ([50](50-hs-radpicode-hmi-internals-display-stack-and-secret-menus.md), [51](51-entertainment-audio-radio-media-and-dsp-codecs.md)) |
| **WinCE 6.0 XIP LZX-16 compression + all 6 `MIKE` (`FSREGHIVE`) hives decompressed & parsed (100% of keys/values):** `COM3:` CSR H4 warm baud `3,250,000 bps` (`coldbaud=115200`, `MapSCOOverPCM=1`), OS `CertMod`/`LVMod` absent, 24 `ProcGroup` hosts, full `Order 1..8960` driver boot order (`HCD1=4096`, `ALA1=4280`, `BPM1=4865`, `SPC1=5120`, `PCF1/PCM1=8630/8631`, `DAM1=8640`), `HTTPD` on / `TELNETD`+`FTPD` off, `SwapOSDLayers=1`, `UseCafeFlush=1`, NAND `Part01=\NAND Flash` & `Part02=\SpeechSrc` | `image_0019.bin` (`kernel.dll` `0x3834c`), `image_000b.bin`, `boot.hv`/`default.hv`/`user.hv`, `ceconfig.h`, `initobj.dat`, `devauthkey.dat` ([43](43-wince-xip-hives-and-boot-configuration.md)) |
| **SecBL `BL_FallbackEval` 6×5 table (`0x802001e8`, `nofBootFailure >> 1`), `DeleteFolder.exe` exact scope (7 `\MMC_Card\*` dirs + `Art\Cars` + `DABAPPDEVICEDRIVER_DTC.DLL`, does NOT delete `\Applications\`), `SSW_SWLMEDIADETECTOR.DLL` `192.168.1.100:50001` = `SWLInfoServer` (`SWL_SHARE`)** | ARM disassembly of `image_0001.bin`, `image_000b.bin` (`DeleteFolder.exe`), `SSW_SWLMEDIADETECTOR.DLL`, `SSW_AUTOLAUNCHER.DLL` ([44](44-bootloaders-swl-recovery-and-autolauncher.md)) |
| **`HS_CAFEGRAPHICSACCESSDLL` (`0x11000`–`0x11009`) → `HS_VP2HMI` 17-entry `0x11000`–`0x11010` jump table (`0x10131420`, dispatch `0x10131404`), all 24 `resource.file` font metrics, and `UConnectApp.MainView::ManageStatusBar(240)` topbar visibility rule (`400×36`) + full managed host IL (`UConnectApp`, `UConnect.Utility`, `UConnect.Controls`, `UConnect.AudioService`, `PcfAuthCS`, `UpdateManager`)** | ARM disassembly + `\ResFiat\resource.file` binary decode + CLR IL disassembly ([45](45-hmi-graphics-resource-file-and-live-host-internals.md)) |
| **All 9 native SDK backend DLLs audited (`CVTOECODRIVESDK` calls `ProdVehicleAccess`/`DCAN1:` CAN `ssw_VecAccAddEventNotification`; SVOX `HS_TTSACCESSWRAPPER` supports `CONNECTION_TYPE_NAV`), `HS_VP2SPC.DLL` (`SPC1:`), C64x+ DSP (`image_0008.bin`), car equaliser tables and two chimes (`image_0016.bin`), dual-MCU (`HC08` `0x0100/0117` + `78K0R` `0x8000/8017`), `SysCfgConfig` (504 `ERG_*` keys, 72 compact coding), and all 4,660 constants + complete API/P/Invoke surface across the 22 Continental-key GAC assemblies (21 `Continental.*` + `P2PMessageQueue`) (`WM_*` `0x0600`–`0x0BA0`)** | Native DLLs, firmware blobs, `SSW/SYSCFGCONFIG`, and CLR metadata across the 22 Continental-key GAC DLLs ([46](46-native-subsystems-speech-dsp-mcu-and-syscfg.md), [47](47-complete-gac-enum-and-wm-message-reference.md), [48](48-complete-firmware-and-binary-inventory.md), [54](54-live-plugins-and-complete-gac-api-reference.md)) |
| **Complete static map of every remaining firmware binary & interoperability contracts:** all 27 fragment `install_script.txt` directives (48 variant scripts), `EBoot` (`image_0002.bin`), `TestOS` (`image_000a.bin`), `SWL OS` & 59 `\WINDOWS\*.EXE` binaries, SSW core (`SLS0:` PowerGraph, `RTP1:` PIC SPI2, `NOH0:`, `IDS1:`/`TSD1:`/`ILM1:`, `ERG1:` 4-store backing, K2L `ACS1:`/`K2LUGW`), all 21 `HS_*` bridges, `LCM::` 4 secret combos, VPBE/OSD/`ADV7180`/`entVideoAppCE` EGL RVC, TomTom NAV (`4010108`), `HTTPD` (TCP 80/443, anonymous `/` & `/Release`, `SSW_EMREGWEBEDITOR` ISAPI), `SMSC9500` USB-Ethernet (`160.48.199.99`), `ssw_DiagServer` (AUTOSAR UDS/PROXI, static only), all 8 shipped LIVE `PLUG_*` plugins, and consolidated byte-level `resource.file` / plugin-host / PCF / Giulietta 940 SysCfg contracts | Complete XIP + NAND + CAB + hive static analysis ([48](48-complete-firmware-and-binary-inventory.md)–[55](55-interoperability-formats-and-plugin-contract.md)) |

### 1.3 Confirmed by Offline Reproducible Tests (TEST)
- `tools/tests/` (**93 Python unit tests**, re-run in the review 2026-12-23: 91 passed, 2 optional Pillow tests skipped, 0 failed; the 2 real-firmware extractor tests run only where the private package is present): XIP decompression (`wince_xip_extract.py`), AutoLauncher script invariants, `vp2plug.py` build/state/report pipeline (incl. `HelloApp 0.3.0` & `M2Bench` `PLUG_HelloM2Bench_v0_1_0` CF 3.5 Mono builds + runtime `SafePlugin`/`PluginTrace` harness), `pcf_sim.py` SLIP/IPv4/TCP/HTTP/fault injection, `frame_budget.py`, `navlink_probe.py`, `vp2_platform_audit.py`.
- `navlink/run_tests.sh` (verified 2026-12-23): **46 C# core tests (Mono)** + **24 Python simulator/HTTP tests** = **70/70 passed**.
- `android/VP2Companion/` (verified 2026-12-23 via Gradle `--offline --rerun-tasks`): **69 `:pcf` + 73 `:navlink` = 142/142 Kotlin JVM tests passed** + `:app:compileDebugKotlin` green (including 8 new `SleepClockTest` cases verifying `SystemClock::elapsedRealtime`/`elapsedRealtimeNanos` injection across deep sleep), plus prior 33 min real-phone Doze survival + Pi RFCOMM bench tests (S0.1–S0.4.1; new deep-sleep fix still needs locked-phone Pi rehearsal before M4).

---

### 1.4 Verification of the Gemini docs 06–41 and 43–55 (2026-12-23)

Every claim type that can be checked against the 12.00.24.01 package was checked mechanically; the rest was checked by
hand at the points the plan depends on. Static only: none of this is behaviour seen on the unit.

| Claim type | Checked | Result |
|---|---:|---|
| File sizes and export counts in tables and text | 156 | all correct |
| Identifiers in backticks (names of files, functions, keys, strings) | ~7,400 | present in the firmware, except our own code names, Windows/Android SDK names, design proposals and Gemini's labels for disassembled code; 4 wrong names fixed (`OccurrenceCount`, `WM_MEDIA_STREAM_NEW_*_STATE`, `IOCC_AM_CONFIRM_APP_ACTIONS`, and two IOCTL names that are labels) |
| `Name = value` (enum members, registry values) | 252 + 113 by enum type | all correct; enum prefixes are often dropped (`IDLE` for `PCF_DEVICE_CONNECTION_STATE_IDLE`) |
| `WM_*` message table (doc 47) and per-assembly constant counts | 115 | all correct after the name fix |
| GAC sizes, P/Invoke counts, type counts (doc 54) | 22 rows | sizes and P/Invoke counts correct; class vs enum/struct split fixed in 6 rows |
| Hex/decimal pairs | 36 | all consistent |
| Addresses inside the cited PE file | 262 | in range; 29 more were cited against the hosting process, all re-checked in the right DLL |
| Quoted firmware log strings | 67 + 21 | present (21 live in a DLL other than the one named); the rest are diagram labels, placeholders or examples |
| ARM instructions at cited addresses | 15 + bootloader | all correct; one wrong address fixed (start-retry `cmp r0, #3` is at `0x100432d4`, docs 25/35) |
| Registry hives, bootloader table, `resource.file` | full | re-derived with our own tools (`wince_xip_extract.py`); font header words `w3`/`w5` in doc 55 were wrong in all 24 rows and are fixed |

**Re-derived by hand (load-bearing):** signature checks are reachable only from `USBScan`/`OTAScan`/`PLAScan`, not from
launch or monitoring (direct calls, 6 levels; calls through function pointers not traced); the `dam_initThread` import
gate; the `DAM1:` IOCTL map (doc 30); the `ConflictingApps` sizes (320 B written into a 640 B buffer); the `0x11012`
handler's missing bounds check; the `AppPluginEvent` map and ERG defaults (doc 55); the secret-menu dispatch (doc 50);
image headers of the DSP, jingle and EBoot images.

**Still Gemini's reading only:** what each code path *means* beyond the instructions quoted (e.g. the meaning of each
bootloader table column, the order of the SWL/SMB handshake, `DeleteFolder`'s action per path), DSP/MCU protocol
details, UDS service flows, and constant values in prose that are not written as `Name = value`. Docs 45/55 cite
Gemini's working files (`il_ucapp_all.txt`, `re_step4.txt`, …), which were not kept. The check scripts are outside the
repository because they read the private package.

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
3. ~~**Decompressed XIP ROM files (`boot.hv`, `default.hv`, `user.hv`, `ceconfig.h`, `initobj.dat`):**~~ **RESOLVED OFFLINE (2026-12-23):** Decompressed via LZX-16 and parsed 100% of all 6 hives (`mainos` + `swlos`) plus `ceconfig.h`, `initobj.dat`, and `devauthkey.dat` — see [43-wince-xip-hives-and-boot-configuration.md](43-wince-xip-hives-and-boot-configuration.md).
4. **Live `UConnectApp.exe` host logs (`snapshot_*.log`):** Never obtained because ignition-off does not trigger `SaveLog`.
5. **13.x firmware binaries & vendor SDK headers/documentation:** Intentionally excluded (Hard Rule #2 / #7).

### Key Technical Unknowns
1. **Does `UConnectApp.exe` (now installed) dial `192.168.1.1:80` over PCF after an ignition cycle?**
2. **Real-car PCF throughput** (idle vs. concurrent A2DP music). *(Warm BT H4 UART `baud` is now **STATIC**-proven as `3,250,000 bps` on `COM3:` in `mainos/default.hv`, doc [43](43-wince-xip-hives-and-boot-configuration.md), but actual end-to-end throughput on the car remains `UNKNOWN`.)*
3. **Real CPU clock, free physical RAM, and 400×240 JPEG/PNG decode & draw frame rate** on the DRA44x.
4. **Live-unit verification of unsigned `.exe` execution under `\Applications\`.** *(OS-level `CertMod.dll`/`LVMod.dll`/`RequireCertMod` is now **STATIC**-proven absent/disabled in `image_0019.bin`, doc [43](43-wince-xip-hives-and-boot-configuration.md), but must still be verified on the live unit.)*
5. **Hardware-back (`ManageHardBack`), Close button, actual visible area (topbar), and post-ignition-cycle behavior** of `HelloApp 0.2`. *(Topbar rule is **STATIC**-proven in `MainView::ManageStatusBar`, doc [45](45-hmi-graphics-resource-file-and-live-host-internals.md); live unit confirmation pending.)*
6. **Whether `remove-hello2` / `vp2plug.py remove` succeeds cleanly on the live unit** (offline-tested only).
7. **Effect of an active HFP voice call** on an open PCF SLIP session.
8. **Live-unit confirmation of whether `PLUG_*` survives a full firmware re-flash.** *(`DeleteFolder.exe` in `image_000b.bin` is now **STATIC**-proven to touch only `\MMC_Card\*` nav dirs and `DABAPPDEVICEDRIVER_DTC.DLL`, not `\Applications\`, doc [44](44-bootloaders-swl-recovery-and-autolauncher.md), though full SWL flash scripts are never tested per Hard Rule #2.)*

---

## 4. Recommended Next Experiments (Ordered by Value vs. Risk)

> **Order updated 2026-12-22:** the next milestone is **M1 (row 4) with M3 (row 2) on the same ignition cycle**. M2 (row 5) follows in
> two parts: rendering/memory/focus, then factory services one at a time. The numbers below are the original ranking.

All live-device experiments require a fresh explicit owner go (Hard Rule #4) and strict adherence to Hard Rules #1–#8.

| Priority | Experiment | Type & Risk | Value / Question Answered |
|---:|---|---|---|
| **1 (Offline — DONE 2026-12-23)** | ~~Decompress `default.hv`, `boot.hv`, `ceconfig.h` from `image_0019.bin` + disassemble `image_0001.bin` `BL_get_nofBootfailure` & `HS_VP2HMI.DLL` `RM::handleSDKEvent`~~ **Completed statically across the entire software stack** in [docs 43–55](43-wince-xip-hives-and-boot-configuration.md) | **Offline Static — ZERO risk** | Completed: 100% of WinCE hives, SecBL/EBoot/TestOS/SWLOS/dual-MCU/DSP/27 fragments, SSW core & K2L ACS, `HS_RADPICODE` + 21 `HS_*` bridges + secret combos + display/RVC, entertainment/DSP codecs, BT/PCF/iAP/`HTTPD`/`SMSC9500`, CAN/UDS (`ssw_DiagServer`, static only), all 8 LIVE plugins, the 22 Continental-key GAC assemblies + 4,660 constants, and byte-level `resource.file`/plugin-host/PCF/940 SysCfg contracts. |
| **2 (Car — Read-Only)** | **M3: PCF Observe with LIVE 5.18.2 installed** (1 ignition cycle, phone in Observe mode — listen only, never writes) | **Passive BT — Minimal risk** | Confirms whether `UConnectApp.exe` now sends TCP SYN to `192.168.1.1:80` (blocking gate for NavLink M4). |
| **3 (Car — Read-Only)** | **Read-only AutoLauncher stick copying `\Applications\*.reg` + `dir /s \Applications`** | **Read-only USB — Minimal risk** | Captures live post-LIVE AppManager registry schema, real `AppSWI`/`AppBIPID` bytes, and free `AppSCPosition` slots (`2..5`). |
| **4 (Car — Own Plugin)** | **M1: First `vp2plug.py` cycle (`HelloApp 0.3` on `PluginKit`) + verify hardware Back & Close + optional cleanup of 0.1 leftovers (`remove-hello2`)** | **Write to `PLUG_Hello*` only — Low risk** | Validates the automated versioned build/install/readback/removal pipeline and verifies hardware Back & ignition-cycle survival. |
| **5 (Car — Own Plugin)** | **M2: Read-only Performance / Input / Memory / API Probe Plugin** (parked, local pre-stored test JPEGs/PNGs) | **Write to `PLUG_*` only — Low risk** | Measures real 400×240 decode & draw fps, `GlobalMemoryStatus` RAM, and touch coordinates. Factory services are a separate second part, one API at a time. Motion state **needs an owner ruling under Hard Rule #1** (vehicle-data access). |
| **6 (Bench → Car)** | **M4: Guarded Companion (v0.5.0, allowlist `192.168.1.1:80` only, Pi-rehearsed) + NavLink Plugin on `PluginKit`** | **Bench + `PLUG_*` — Low–Medium risk** | Delivers live OsmAnd turn-by-turn navigation on the Giulietta 5" dashboard while preserving 100% factory radio/BT/media. |
| **7 (Deferred)** | **Standalone AppManager EXE (`AppSCButton2..5`)** | **Registry writes — Medium–High risk** | Only pursue *after* Experiments #1 and #3 are analyzed, a verified two-layer rollback (`HKLM` + `.reg`) is designed, and the owner explicitly lifts Hard Rule #5. |
