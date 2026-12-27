# Documentation

Start with **01** for operational status and hard rules, **02** for the proven plugin recipe, and **[24 §0](24-evidence-and-unknowns.md)** for what is seen on the unit, what is only read in code, and what is unknown. Docs **06–41** and **43–55** are offline research: unless a line says *Device*, their "CONFIRMED" means "found in the code". Everything older is in `archive/`, kept unchanged as evidence.

## Operational & Recipe Guides (01–06)

| Doc | Read it for |
|---|---|
| [01-status.md](01-status.md) | **Start here.** What works, hard rules, open items, next steps, where things are |
| [02-plugin-guide.md](02-plugin-guide.md) | **The proven recipe**: build a plugin, how the host loads it, install by stick, CE `CMD.EXE` pitfalls, debugging, removal |
| [03-device-log.md](03-device-log.md) | Every contact with the car/unit, in order, with results and lessons |
| [04-firmware-and-platform.md](04-firmware-and-platform.md) | Short summary: firmware 12.00.24.01, platform, app installation, LIVE host |
| [05-companion-and-pcf.md](05-companion-and-pcf.md) | Short summary: NavLink, VP2 Companion Android app, PCF Bluetooth findings |
| [06-appmanager-reverse-engineering.md](06-appmanager-reverse-engineering.md) | Deep ARM disassembly of `CVTOAPPMANAGERDRV.DLL`, APPS shortcuts (`AppSCButton1..5`), registry schema, standalone EXE feasibility |

## Complete Platform Engineering Reference (07–24)

| Doc | Subsystem / Topic |
|---|---|
| [07-platform-architecture.md](07-platform-architecture.md) | Overall platform architecture, layered diagram, target baseline & customization boundaries |
| [08-hardware-and-windows-ce.md](08-hardware-and-windows-ce.md) | TI Jacinto DRA44x, C64x+ DSP, PIC MCU, RAM/XIP memory map, boot sequence, WinCE 6.0 internals |
| [09-application-and-process-architecture.md](09-application-and-process-architecture.md) | Complete EXE/DLL/service inventory, 14 KB user-mode driver hosts, IPC layers (`HMI1:`, `DAM1:`, K2L ACS/MOST, DSPLink), watchdogs |
| [10-hmi-and-ui-architecture.md](10-hmi-and-ui-architecture.md) | **Factory HMI architecture (`HS_VP2HMI.DLL`, 917 screens):** screen-by-screen ownership, input routing, focus arbitration |
| [11-graphics-and-rendering-framework.md](11-graphics-and-rendering-framework.md) | **Unified graphics pipeline:** VPBE OSD0/1, `CafeGraphics565_8`, `Continental.GUI` → `HMI1:` proxy, `\ResFiat\resource.file` 5-section format |
| [12-appmanager-and-installation.md](12-appmanager-and-installation.md) | AppManager lifecycle, standalone EXEs vs `PLUG_*` plugins, USB/PLA/OTA CAB gates, persistence & rollback |
| [13-uconnect-live-and-plugins.md](13-uconnect-live-and-plugins.md) | Uconnect LIVE 5.18.2 host, 8 factory plugins decoded, plugin lifecycle, `PluginKit`/`SafePlugin`, capabilities & limits |
| [14-bluetooth-and-phone-integration.md](14-bluetooth-and-phone-integration.md) | CSR H4 UART, WinCE BT profiles (HFP/A2DP/AVRCP/PBAP/MAP/RFCOMM), `CVTOBTPHONE`, PCF RFCOMM, audio+data coexistence |
| [15-networking-and-communication.md](15-networking-and-communication.md) | SLIP/RAS, IPv4/TCP/ICMP, HTTP/1.1 proxy mode & `/app/properties`, SWL `.100:50001` hazard, NavLink v1, WinCE net services |
| [16-audio-radio-and-media.md](16-audio-radio-and-media.md) | C64x+ DSP, `entAudio`/`entRadio`/`entMedia`, `MEDIACORE`, `HS_RADPICODE`, CD/USB/BT/iPod routing, SWC, managed audio/media APIs |
| [17-vehicle-integration.md](17-vehicle-integration.md) | HECC1 CAN, `DEVDRIVVEHICLEACCESS`, `CVTOVEHFUNCDEVICE`, EcoDrive, `ssw_DiagServer` UDS/PROXI, strict safety boundaries |
| [18-storage-registry-and-persistence.md](18-storage-registry-and-persistence.md) | NOR vs NAND, WinCE hives, AppManager `.reg`, Embedded Registry (`SysCfgConfig`), USB scan triggers, survival matrix |
| [19-firmware-and-update-architecture.md](19-firmware-and-update-architecture.md) | `VP2_CO_12.00.24.01` 48-fragment anatomy, RSA-1024 keys, dual-OS SWL sequence, OTA `UpdateManager`, compatibility |
| [20-android-companion-and-navigation.md](20-android-companion-and-navigation.md) | `VP2Companion` 0.4.2 & `navlink/` architecture, OsmAnd AIDL V2, Kotlin PCF stack, FGS/Doze, alternative nav & Google Maps options |
| [21-ui-customisation-feasibility.md](21-ui-customisation-feasibility.md) | **UI customisation feasibility matrix:** all 10 UI surfaces × 6 approaches, risks, factory preservation, tiered strategy |
| [22-api-and-interface-catalogue.md](22-api-and-interface-catalogue.md) | Consolidated catalogue of 19 Continental GAC assemblies, native stream drivers, `WM_DEF_VP2_SDK`, and HTTP/PCF endpoints |
| [23-security-reliability-and-recovery.md](23-security-reliability-and-recovery.md) | Trust boundaries, signing gates, watchdog/crash hazards, dual-BL/SWL redundancy, rollback & recovery limits |
| [24-evidence-and-unknowns.md](24-evidence-and-unknowns.md) | **§0 = current truth (DEVICE / TEST / STATIC / INFERRED / UNKNOWN) and pending owner decisions.** Then the detailed register, missing material, next experiments |

## Focused Implementation Specifications (25–29)

| Doc | Focus Area |
|---|---|
| [25-standalone-app-implementation-spec.md](25-standalone-app-implementation-spec.md) | **Standalone AppManager EXE spec (`AppSCButton2..5`):** exact `32×32`/`100×30` PNG sizes, decoded `AppSWI`/`AppBIPID`/`ConflictingApps` binary layouts, `0x1003bffc` bit `0x08` init, `UpdateManager.exe` minimal lifecycle, DAM1 IOCTLs (`0x18`/`0x20`/`0x22`/`0x27`/`0x2B`), WinCE loader trust analysis |
| [26-ui-customisation-capabilities.md](26-ui-customisation-capabilities.md) | **Graphics & UI customisation capabilities:** `HS_CAFEGRAPHICSACCESSDLL` IOCTLs (`0x11000`–`0x11009`) & focus gate (`0x10001524`), `EAppView` (FullScreen vs StatusBar), `EManagedPriorities` popups, `ImageResource.replaceNativeImage` (`0x11012`, unused/experimental), customization boundary |
| [27-lifecycle-and-reliability.md](27-lifecycle-and-reliability.md) | **Lifecycle & reliability model:** Standalone vs LIVE plugin state machines, focus arbitration (`0x0650`–`0x065A`), Back/Close routing, ignition/power/clamp/thermal (`0x0600`–`0x0604`), start (3×) & watchdog (2×) retry caps, zero-interference rules |
| [28-phone-integration-findings.md](28-phone-integration-findings.md) | **Bluetooth, PCF & phone integration:** IL evidence (not yet seen on the car) of `UConnectApp.exe` boot-time PCF connect & `192.168.1.1:80` poll, multi-client `PCM1:` & system-wide WinCE IP route sharing, A2DP/HFP/PCF coexistence, passive M3 observation checklist |
| [29-recommended-system-architecture.md](29-recommended-system-architecture.md) | **Recommended Dual-Adapter Architecture:** Shared `NavLink.Core` + `VP2Dashboard.UI` hosted first as a `PLUG_*` plugin (route proven with HelloApp) and later as a standalone AppManager EXE (`AppSCButton2..5`, untested), leaving factory radio/BT/CD/USB untouched by design |

## Deep Interface, Protocol & Capability Reference (30–36)

| Doc | Focus Area |
|---|---|
| [30-appmanager-complete-reference.md](30-appmanager-complete-reference.md) | **Complete `DAM1:` IOCTL map (`0x01`–`0x10000`)**, `AppSWI`/`AppBIPID`/`ConflictingApps` (`checkConflicts` 5×64 B blacklist) runtime effects, RAM/MIPS gating, multi-app coexistence, negative finding on dynamic registration |
| [31-hmi-extension-point-catalogue.md](31-hmi-extension-point-catalogue.md) | **Complete `HMI1:` 6-range IOCTL map**, full disassembly of `RM::handleSDKEvent` (`0x11012`/`0x11013` volatile RAM map, unsafe/no bounds checks), 37 exports of `HS_APPFOCUSMANAGERDLL`, `HS_REGISTRYACCESSDLL` (`ERA_TOUCH_SCREEN_BEEP`/`ERA_SHOW_TIME_STATUS`), caller-tier matrix |
| [32-pcf-protocol-deep-analysis.md](32-pcf-protocol-deep-analysis.md) | **`RegPCFDriverType0/1/2.REG`**, all 6 `PCM1:` IOCTLs (`0x310005`–`0x360005`), pure-polling proof (no push), exact `/app/properties` XML XPaths & offline fallback, `NavigatorManager` route-sharing proof, A2DP/HFP coexistence |
| [33-graphics-and-multimedia-performance.md](33-graphics-and-multimedia-performance.md) | **`IMAGING.DLL` vs `HS_VP2HMI` libpng/CAFE**, `VPSS_LAYER_MODE_RGB565_A4_RGB888_YCBCR422`, BPP table `[2,3,4,4]`, when the image cache is emptied (`APP_CLEAR_CACHE`), dead `DeleteImageFromCache` P/Invoke, C64x+ DSP audio isolation, theoretical drawing estimates (map/Bluetooth fps figures withdrawn) |
| [34-factory-api-and-hidden-capabilities.md](34-factory-api-and-hidden-capabilities.md) | **All 19 Continental GAC assemblies × 18 shipped callers:** uncalled full native backends (`IAmFmTuner`, `IMediaPlayer`, `IStreamPlayer`, `IAudio.CurrentVolume`, `IJinglePlayer.PlayMp3Jingle`), shipped SVOX **`ITtsClient`**, `SDKCONFIGURATION` (144 read-only exports), negative findings (no Climate or Display Brightness SDK) |
| [35-failure-isolation-and-recovery.md](35-failure-isolation-and-recovery.md) | SecBL `BL_FallbackEval` → `BM_SWL` code path (**recovery behaviour unproven**), OS `WDOG` (`ProcessWatchdogStart2`) vs AppManager watchdog, 12-scenario failure & isolation matrix, credible-rollback vs brick-risk table |
| [36-undocumented-interface-discoveries.md](36-undocumented-interface-discoveries.md) | **`P2PMessageQueue` IPC** (`UConnect.UpdateSvc` & `NavigatorManager`), `ECO1:` driver, `UConnect.Controls.dll` reusable widgets, `UConnectDevSettingsView`, `GAC_IONIC.ZIP.CF`, and explicit negative findings (dead P/Invokes `DeleteImageFromCache`/`releaseFocusSync`) |

## UI Revamp Feasibility & Factory-Service Integration (37–41)

| Doc | Focus Area |
|---|---|
| [37-ui-revamp-feasibility.md](37-ui-revamp-feasibility.md) | **Master UI Customisation Feasibility Matrix** (all factory screens/components with `CONFIRMED`/`STRONG`/`TENTATIVE`/`UNKNOWN`/`UNSAFE` labels), 4-tier screen replacement analysis, and factory HMI skinning / `resource.file` reality check |
| [38-factory-service-integration.md](38-factory-service-integration.md) | **Factory-Service Integration Dossier:** static evidence that uncalled `AMFM_SKD_API`, `ENTMEDIANATIVESDK`, and `ENTAUDIOSDK_API` are real K2L ACS/MOST backends, not stubs (never called on the unit), `CBTMediaImpl`, `CallInfo` caller ID, `ITtsClient` SVOX voice guidance, EQ/Settings/Brightness gaps |
| [39-custom-ui-architecture-options.md](39-custom-ui-architecture-options.md) | **Architecture Comparison (Options A–D):** evidence-based recommendation (**Option C — Hybrid Factory/Custom UI**), `PLUG_*` vs standalone EXE shared UI framework (`VP2.UI`), and non-prescriptive conceptual `400×240` wireframes |
| [40-ui-input-focus-and-lifecycle.md](40-ui-input-focus-and-lifecycle.md) | **Screen Area, Input, Focus & Lifecycle:** `400×240` full-screen vs `APP_VIEW_STATUS_BAR`, `ReleaseFocus(ENativeScreenID)` transition boundary, touch/rotary/`HardKeys` routing, `AutoStart=0` background guard, RVC/call preemption recovery |
| [41-ui-performance-and-rendering-constraints.md](41-ui-performance-and-rendering-constraints.md) | **Performance & Rendering Constraints:** `<4 MB` RAM target, `IMAGE_DAY_*` native IDs (mapping unverified) & 24 bitmap fonts vs `IMAGING.DLL` software decode, `ImageResourceCache` flush & dead `DeleteImageFromCache` trap, C64x+ DSP coexistence, M2/M3 benchmark checklist |

## Test plans

| Doc | Focus |
|---|---|
| [42-m1-m3-test-plan.md](42-m1-m3-test-plan.md) | **Next car sessions (draft, awaiting approval):** install, ignition cycle, PCF listening, removal; expected results, failure conditions, rollback |

## Deep OS Hives, Bootloaders, Resource Pack, Subsystems & Complete SDK Reference (43–55)

| Doc | Focus Area |
|---|---|
| [43-wince-xip-hives-and-boot-configuration.md](43-wince-xip-hives-and-boot-configuration.md) | **WinCE 6.0 XIP LZX-16 & Complete `MIKE` Registry Hives (`mainos` + `swlos`):** 100% parsed `boot.hv`/`default.hv`/`user.hv`, `ceconfig.h`, `initobj.dat`, OS Trust Model (`CertMod`/`LVMod` absent), exact `Order 1..8960` driver boot order & 24 `ProcGroup` hosts, CSR H4 BT `3.25 Mbps` warm baud, `HTTPD`/`TELNETD`/`FTPD`, TCP/OSD/NAND partition settings |
| [44-bootloaders-swl-recovery-and-autolauncher.md](44-bootloaders-swl-recovery-and-autolauncher.md) | **Bootloaders, SWL Recovery & AutoLauncher:** `image_0001.bin` (`SecBL`) `BL_get_nofBootfailure`, `BL_FallbackEval` 6×5 table (`0x802001e8`), `BL_ReqSleepCheck`, complete `DeleteFolder.exe` disassembly (`image_000b.bin`), `SSW_SWLMEDIADETECTOR.DLL` (`192.168.1.100:50001` = `SWLInfoServer` / `SWL_SHARE`), `SSW_AUTOLAUNCHER.DLL` internals |
| [45-hmi-graphics-resource-file-and-live-host-internals.md](45-hmi-graphics-resource-file-and-live-host-internals.md) | **HMI Graphics, `\ResFiat\resource.file` & Managed LIVE Host IL:** `HS_CAFEGRAPHICSACCESSDLL` (`0x11000`–`0x11009`) → `HS_VP2HMI` 17-entry `0x11000`–`0x11010` jump table (`0x10131420`, dispatch `0x10131404`), complete 5-section `resource.file` decode (2,928 images, all 24 font metrics, 18 languages, 17 skins), `UConnectApp.MainView::ManageStatusBar(240)` 36 px topbar rule, full IL audit of `UConnectApp`, `UConnect.Utility`, `UConnect.Controls`, `UConnect.AudioService`, `PcfAuthCS`, `UpdateManager` |
| [46-native-subsystems-speech-dsp-mcu-and-syscfg.md](46-native-subsystems-speech-dsp-mcu-and-syscfg.md) | **Native SDK Backends, Speech/TTS, DSP, MCU & SysCfg:** all 9 native SDK backend DLLs (`CVTOECODRIVESDK` → `ProdVehicleAccess`/`DCAN1:` CAN proof, SVOX `HS_TTSACCESSWRAPPER` `CONNECTION_TYPE_NAV`), `HS_VP2SPC.DLL` (`SPC1:`), C64x+ DSP (`image_0008.bin`), car equaliser tables and two chimes (`image_0016.bin`), PIC/78K MCU (`4010110`), `SSW/SYSCFGCONFIG`, and `FrontVersionMappings` |
| [47-complete-gac-enum-and-wm-message-reference.md](47-complete-gac-enum-and-wm-message-reference.md) | **Complete GAC Enum & `WM_*` Message Reference:** all 4,660 enum/constant definitions across all 21 `Continental.*` GAC assemblies (23 non-MS GAC entries), complete `WM_DEF_VP2_SDK` table (`0x0600`–`0x0BA0`), `ENativeScreenID`, `HardKeys`, `ContiFontTypes.Fonts`, `EAppView`, `AudioConnectionType`, and `SDKCONFIGURATION` keys |
| [48-complete-firmware-and-binary-inventory.md](48-complete-firmware-and-binary-inventory.md) | **Complete 27-Fragment, Auxiliary OS, Dual-MCU & Utility Inventory:** all 27 fragment `install_script.txt` directives (48 variant scripts), `EBoot` (`image_0002.bin`), `TestOS` (`image_000a.bin`, `ssw_tse_Dispatcher`, 6 PNG test patterns), `SWL OS` & `SSW_SWLMANAGER`/`UPDATEVALIDATOR`/`UDH1:`/`MSD1:`, dual-MCU proof (`HC08` `0x0100/0117` + `78K0R` `0x8000/8017`), DAB/SDARS/SiRF blobs, and all 59 shipped `\WINDOWS\*.EXE` binaries |
| [49-ssw-core-drivers-pic-protocol-embreg-and-k2l-acs.md](49-ssw-core-drivers-pic-protocol-embreg-and-k2l-acs.md) | **SSW Core Drivers, PIC SPI, EmbReg, Crypto & K2L ACS/MOST Bus:** `L7e_ssw_sysLifecycle` (`SLS0:` PowerGraph, 3-phase shutdown, PIC shadows, 4 secret combos), `ssw_PowerIcc2` (`RTP1:` over `SPI2:`), `ssw_NodeObserverHost` (`NOH0:`), `IDS1:`/`TSD1:`/`ILM1:`, `ERG1:` 4-store backing (`INF`/`WTI`/`HWI`/`VLO`), `SysCfg` (504 `ERG_*` keys, 72 compact coding), `VP2_BusEnum`, `CRY1:`, `AutoLauncher` SHA-256 proof, and `k.ACSMOSTDriver`/`k.K2LUGW` |
| [50-hs-radpicode-hmi-internals-display-stack-and-secret-menus.md](50-hs-radpicode-hmi-internals-display-stack-and-secret-menus.md) | **`HS_RADPICODE`, All 15+ `HS_*` Bridges, Secret Menus, Display/RVC & NAV:** proves `HS_RADPICODE.DLL` (7.75 MB) is purely an RDS PI-code/SiriusXM ASR vocabulary table (1 export), documents all 21 `HS_*` bridges, `LCM::` Dealer/Engineering/Calibration/Screenshot dispatch, `ssw_gfxInit`/`ddi_jacinto_conti`/`eCLIB_server`/`ADV7180`/`entVideoAppCE` EGL RVC overlay, and TomTom NAV (`4010108`) |
| [51-entertainment-audio-radio-media-and-dsp-codecs.md](51-entertainment-audio-radio-media-and-dsp-codecs.md) | **Entertainment Stack & C64x+ DSP Codecs:** `entProdAudioApp` (`AMA1:`), `entAVconnectionMaster` (`CMA1:`), `entAudioCore` (`ACO`), `entAudioRouter` (`ARE`), `entSoundGenApp` (`SGA1:`), `entPowerAmpDriver` (`APA1:`), `wavedev2_champ` (7 out / 8 in DSPLink RingIO), `RadioAppDeviceDriver` (NXP Dirana), `DABAppDeviceDriver`, `ANTENNADIAGNOSIS`, `ENTMEDIAAPP`/`MEDIACORE`, `ENTBACKENDIPSP`, 4 `ADE*` DSP codecs, `IPDSVC`/`MTPSVC`, and bench TCP tuning servers |
| [52-bluetooth-phone-pcf-networking-and-httpd-internals.md](52-bluetooth-phone-pcf-networking-and-httpd-internals.md) | **Bluetooth, Phone, PCF/iAP, WinCE `HTTPD` & Ethernet Networking:** `SSW_BTHCSRUART` (3.25 Mbps CSR BCCMD PSKEYs), `BTD`/`BTPAIRSVC`/`HFPSVC`/`BTAVSVC`/`PBAP`/`MAP`/`OBEX`, `CVTOBTPHONE` (`BPM1:`), `PCF1:`/`PCM1:`/`PIP1:` (iAP), `HTTPD` (TCP 80/443, anonymous `/` & `/Release`, `/WebAdmin`), `SSW_EMREGWEBEDITOR.DLL` ISAPI, disabled `TELNETD`/`FTPD`, and `SMSC9500` USB Ethernet (`160.48.199.99`) |
| [53-vehicle-can-antitheft-climate-ic-and-uds-diagnostics.md](53-vehicle-can-antitheft-climate-ic-and-uds-diagnostics.md) | **Vehicle CAN, Anti-Theft, Climate, IC, EcoDrive & UDS Diagnostics (Static Only — Hard Rule #1):** `ssw_ICanDrvProd` (`DCAN1:`), `DEVDRIVVEHICLEACCESS` (`VAC1:`), `VEH1:`/`VPE1:`, `ATF1:`, `ICD1:`, `SET1:`, `PER1:`, `HVA1:`, `ECO1:`, `DHK1:`, and `ssw_DiagServer` (`DSR1:` 827 KB AUTOSAR DCM/DEM/NVM/PROXI & UDS `0x10`–`0x85`) |
| [54-live-plugins-and-complete-gac-api-reference.md](54-live-plugins-and-complete-gac-api-reference.md) | **All 8 Factory LIVE Plugins, Configs & API Catalogue of the 22 Continental-Key GAC Assemblies:** full IL/metadata RE of `TuneIn`, `Deezer`, `EcoDrive` (+ `EcoDriveService`), `MyCar`, `Twitter`, `Reuters`, `Facebook`, `NavigatorManager`, `UConnect.Controls` (58 types), `UConnect.UpdateSvc`, `PROD_urls.ini`/`OtaEnvUrls`/`uninstall.amf`, and every class, interface, method & P/Invoke across all 21 `Continental.*` + `P2PMessageQueue` GAC assemblies |
| [55-interoperability-formats-and-plugin-contract.md](55-interoperability-formats-and-plugin-contract.md) | **Interoperability Binary Formats, Plugin-Host Contract, PCF Proxy Contract & Giulietta 940 SysCfg:** byte-level `\ResFiat\resource.file` spec (5 sections, 2,928 bitmaps, 24 fonts, 18 langs, 17 skins), `Continental.GUI` / `UConnectApp.exe` / `HMI1:` / SVOX TTS plugin-host contract, PCF `192.168.1.1:80` / `/app/properties` / `x-pcf-code` / `ParseGpsResponse` (`'@'`), and Giulietta 940 `SSW/SYSCFGCONFIG` + `front_cst_000E.xml` key map |
| [56-remote-control.md](56-remote-control.md) | **Remote control without anyone in the car:** phone-stick loop, `vp2shot.py` commands, `Drive.exe` steps, all bezel key codes, touch format and coordinates, screenshot surfaces, safety rules (VERIFIED on the unit 2026-12-24) |
| [57-radio-media-screens-plan.md](57-radio-media-screens-plan.md) | Plan for our own Media (priority) and Radio screens: factory media/audio APIs, phases R1–R4, R1/R1b results |
| [58-incident-2026-12-25-media-probe-reset.md](58-incident-2026-12-25-media-probe-reset.md) | **Incident 2026-12-25:** our media probe crashed, the unit reset and switched off; timeline, root cause, crash lock and fake-SDK rehearsal added so it cannot recur |
| [59-media-app-plan.md](59-media-app-plan.md) | **VP2Media:** our own full-screen Media app in the factory APPS menu (owner decision 2026-12-25): what is built (§1), title rules (§4), build switches (§7), robustness (§8), covers (§9), controls (§10), **demo page to open in a browser** (§11), device steps A1–A5 |
| [60-radio-screen-plan.md](60-radio-screen-plan.md) | **Radio screen** in the same app: model, StationTracker (no stale RDS), layout, choice of screen by source; the tuner reads are not in the shipped app until proven |
| [61-car-session-checklist.md](61-car-session-checklist.md) | **Checklist for the next car sessions:** A1, R1c runs 1–4b, A2, A2b: exact commands, pass criteria, how to abort, checks afterwards; **draft** of the rule 5 lift for A3 (not approved) |
| [62-guida-vp2media.md](62-guida-vp2media.md) | **Guida per chi usa VP2Media** (in Italian): what each screen shows, every message and what to do |
| [64-performance-plan.md](64-performance-plan.md) | **Performance (2026-12-26):** what limits the unit (measured), confirmed and refuted causes, and the prioritised plan: experiments, optimisations with benchmark, risks and undo |
| [68-ideas.md](68-ideas.md) | **All ideas since 16 December and their state:** done, approved, maybe, parked, undecided, rejected, not possible |
| [70-dna-popups.md](70-dna-popups.md) | **Our own pop-ups for the DNA switch (2026-12-27), in DRIVE 0.8.0 on the unit:** the three films, how they are rendered and played, how much memory the unit gives an app, next steps |
| [67-hidden-functions.md](67-hidden-functions.md) | **Functions not documented before (2026-12-27):** DNA switch signal, the car's own trip values, hardware flags and coding keys with a one-minute read, the 35 signals an app may send, what is ruled out |
| [66-car-signals.md](66-car-signals.md) | **Every signal the car sends** (owner's wish, 2026-12-27): all 358 names the unit knows, what each has read on this car, its scale, and the full scan that is ready to run |
| [65-drive-screen-plan.md](65-drive-screen-plan.md) | **Live driving data screen (plan, 2026-12-26):** signals of the Giulietta, read-only access, steps D0–D7; why the radio plays at switch-on and how to stop it; start-up picture |

## Historical Evidence

- [archive/](archive/README.md) — The original phase documents (00–68), grouped by topic.
- `assets/` — Raw stick outputs and photos referenced by the docs.
