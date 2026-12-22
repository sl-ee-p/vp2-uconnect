# 07 — Overall Platform Architecture

> **Evidence note (review 2026-12-22):** this is offline research. Unless a line says *Device*, *DEVICE* or *VERIFIED*, read
> "CONFIRMED" and "STRONG" here as **STATIC** (found in the code), not as behaviour seen on the unit. "SAFE" and "PROVEN" are not
> hardware test results either. Current truth: [24 §0](24-evidence-and-unknowns.md).

*Target: 2016 Alfa Romeo Giulietta (Type 940), Continental Uconnect VP2 5" non-navigation (EURO), firmware 12.00.24.01, Uconnect LIVE 5.18.2, HelloApp 0.2 installed.*

This chapter provides the top-level architectural synthesis of the Continental VP2 infotainment platform. Subsequent chapters (`08`–`24`) detail each subsystem with exact binary, address, and log evidence.

## Evidence & Confidence Legend (Docs 07–24)

| Label | Meaning |
|---|---|
| **CONFIRMED** | Directly demonstrated by 12.00.24.01 binary/disassembly/IL/metadata, package files, reproducible offline tests, or live head-unit observation (method explicitly noted: *Static*, *Test*, or *Device*). |
| **STRONGLY SUPPORTED** | Supported by multiple independent static/runtime indicators, with one minor link not directly executed or observed on the live unit. |
| **HYPOTHESIS** | Plausible engineering interpretation requiring live-device or further binary validation. |
| **UNKNOWN** | Insufficient evidence in available artifacts or live readbacks. |

---

## 1. Platform Overview

The Continental Uconnect VP2 5" is an embedded automotive infotainment platform built on **Continental's MMP (Multi-Media Platform)** architecture:

- **SoC:** Texas Instruments **Jacinto DRA44x** heterogeneous processor combining an ARM core (running **Windows CE 6.0**) and a **C64x+ DSP** (running real-time audio decoding, equalization, and voice EC/NR), communicating via **TI DSPLink** (`PROC`/`POOL`/`MSGQ`). (*Static: CONFIRMED* for DRA44x + DSPLink + C64x+ DSP image `image_0008.bin`; exact ARM core model/clock *UNKNOWN*.)
- **Companion Vehicle MCU:** A dedicated **PIC / Renesas 78K** power & body-interface microcontroller (fragment `4010110`) connected to the DRA44x via SPI, managing wake-up, shutdown heartbeats, power states, and physical buttons/illumination. (*Static: CONFIRMED*.)
- **Operating System:** **Windows CE 6.0** deployed as a **3-region Multi-XIP ROM image** (`image_0019.bin`, 20.64 MB) paired with a writable **TFAT NAND Flash filesystem** (`\NAND Flash\`, populated by fragment `4010107`, 54.7 MB in `\WINDOWS`) and a separate **Software Loading (SWL) OS image** (`image_000b.bin`, 13.37 MB) for firmware updates and recovery. (*Static: CONFIRMED*.)
- **Managed Runtime:** **.NET Compact Framework 3.5** (`CLR v2.0.50727`, `MSCOREE3_5.DLL`, GAC assemblies in `\NAND Flash\WINDOWS\GAC_*.DLL`) hosting **Uconnect LIVE** (`UConnectApp.exe`), **UpdateManager** (`UpdateManager.exe`), and **in-process LIVE plugins** (`PROG\PLUG_*`). (*Static & Device: CONFIRMED*.)
- **HMI Architecture:** A **single native C++ factory HMI** (`HS_VP2HMI.DLL`, 5.22 MB, 917 state-machine screens) runs as a user-mode Windows CE stream driver (`HMI1:`) inside `HS_VP2HSSERVICES.EXE` and owns the hardware display pipeline (**TI Jacinto VPBE OSD0/OSD1** via **CAFE Graphics** `CafeGraphics565_8` and `eCLIB_server.dll` `ECS1:`). Managed applications (`Continental.GUI`) **do not** render directly to hardware — they proxy drawing commands (`BeginDraw`…`FinishDraw`) and focus requests through `HMI1:` (`HS_CAFEGRAPHICSACCESSDLL.DLL` and `HS_APPFOCUSMANAGERDLL.DLL`). (*Static: CONFIRMED*.)
- **Internal IPC Backbone:** Continental uses **K2L ACS/MOST NetServices** (`ACSCLIENT.dll`, `ACSMOST.dll`, `ACSEVENTS.dll`, `k.K2LUGW.dll`) over localhost/kernel IPC as a service-oriented FBlock/Shadow bus connecting HMI, Radio, Media, Audio, Speech, and Drive services, supplemented by Windows CE stream-driver `DeviceIoControl` (`HMI1:`, `DAM1:`, `ECS1:`, `PCM1:`) and `WM_DEF_VP2_SDK` (`0x0600`–`0x0BFF`) window messages. (*Static: CONFIRMED*.)

---

## 2. Layered System Architecture

```mermaid
flowchart TB
    subgraph Phone["Phone Companion (Android, Off-Unit)"]
        OSM["OsmAnd (AIDL V2)"] --> COMP["VP2 Companion 0.4.2<br/>NavLink v1 + Kotlin PCF Stack<br/>(SLIP / IPv4 / TCP / HTTP)"]
    end

    subgraph Managed["Managed Layer (.NET CF 3.5)"]
        PLUG["Uconnect LIVE Plugins (in-process)<br/>EcoDrive, MyCar, TuneIn, Deezer,<br/>Reuters, Twitter, FB, NavMgr + HelloApp 0.2"]
        LIVE["UConnectApp.exe (LIVE 5.18.2)<br/>+ UConnect.Utility / Controls / AudioService"]
        UM["UpdateManager.exe (5.4.1)"]
        GAC["Continental GAC SDK (19 assemblies)<br/>GUI, AppManagement, Audio, Media,<br/>Broadcast, SDKcvtoApp, SDKPCFApp, VehicleBus"]
        PLUG --> LIVE
        LIVE --> GAC
        UM --> GAC
    end

    subgraph NativeHMI["Factory Native HMI & Speech Layer"]
        HMI["HS_VP2HSSERVICES.EXE -> HS_VP2HMI.DLL (HMI1:)<br/>917 FSM Screens | CafeGraphics565_8 | RM/Skins"]
        SPC["HS_VP2SPCSERVICES.EXE -> HS_VP2SPC.DLL (SPC1:)<br/>SVOX TTS + Voice Dialog"]
        RES["\ResFiat\resource.file (33.2 MB)<br/>Bitmaps, 24 Fonts, 18 Langs, 17 Skins"]
        WRAP["HMI Bridges: hs_CafeGraphicsAccessDLL,<br/>hs_AppFocusManagerDll, hs_ResourceAccessDLL,<br/>LayerManagerProxy"]
        HMI --> RES
        GAC --> WRAP
        WRAP --> HMI
        SPC <--> HMI
    end

    subgraph Services["Native Subsystems & Stream Drivers (User + Kernel Mode)"]
        DAM["AppManager (CVTODAM.EXE -> DAM1:)"]
        BT["BT & Phone (CVTOBTPHONE.EXE, BTD, HFP, A2DP)"]
        PCF["PCF Link (CVTOPCF.EXE -> CVTOPCFLINKSRV + RAS/SLIP)"]
        ENT["Audio/Media/Radio (entAudio, entMedia, entRadio,<br/>MEDIACORE, ENTMEDIAAPP, DAB, AMFM)"]
        VEH["Vehicle & CAN (CVTOVF2.EXE, DEVDRIVVEHICLEACCESS,<br/>CVTOVEHFUNCDEVICE, ssw_DiagServer)"]
        SSW["Platform SSW (sswSysLifecycle, AutoLauncher ALA1:,<br/>SWLManager SWL1:, EmbReg, Infolog)"]
        HMI --> DAM & BT & ENT & VEH & SSW
        GAC --> DAM & BT & PCF & ENT & VEH
    end

    subgraph OS_HW["Windows CE 6.0 Multi-XIP Kernel & Hardware (TI Jacinto DRA44x)"]
        CE["NK.EXE / KERNEL / GWES / FSDMGR / TCPIP / PPP"]
        GFX["VPBE OSD0/OSD1 + ddi_jacinto_conti + eCLIB (ECS1:)"]
        DSP["TI C64x+ Audio/Voice DSP (image_0008.bin)<br/>via DSPLink (PROC / POOL / MSGQ)"]
        IO["NOR (XIP/BL) | NAND (TFAT) | USB | CD | CSR BT (H4) |<br/>HECC1 CAN | ADV7180 RVC | Touch/Keys | PIC MCU (SPI)"]
        HMI --> GFX
        ENT --> DSP
        SPC --> DSP
        CE --> IO
    end

    COMP <== "BT Classic RFCOMM (UUID 2AA1B750)<br/>SLIP / 192.168.1.2 <-> 192.168.1.1" ==> PCF
```

---

## 3. Architectural Boundaries Relevant to Customization

| Boundary | Owner | Key Mechanism | Implication | Confidence |
|---|---|---|---|---|
| **In-process LIVE plugin** | `UConnectApp.exe` (`PROG\PLUG_*`) | `PluginEnumerator` → `Assembly.LoadFrom` → `PlugIn` | **Proven working** on owner's unit (`HelloApp 0.2`). Appears inside Uconnect LIVE submenu only; shares process & watchdog with LIVE host. | **CONFIRMED (Device)** |
| **Standalone AppManager EXE** | `CVTOAPPMANAGERDRV.DLL` (`DAM1:`) | `HKLM\Applications` + `HKLM\Application_Manifests` → `CreateProcessW` | Separate OS process; can occupy one of 5 top-level APPS shortcuts (`AppSCButton1..5`). Untested; requires registry edits outside current rule #5. | **STRONGLY SUPPORTED (Static)** |
| **Factory HMI screens** | `HS_VP2HMI.DLL` (`HMI1:`) | Compiled C++ state machine + `\ResFiat\resource.file` | Radio, Media, Phone, Settings, Trip, Home/More are native C++ inside one 5.22 MB DLL. No supported plugin API exists to replace or inject widgets into factory screens. | **CONFIRMED (Static)** |
| **Display & Focus Arbitration** | `HS_APPFOCUSMANAGERDLL.DLL` + `HS_CAFEGRAPHICSACCESSDLL.DLL` | Shared memory (`.GUIData`, `.FMListe`) + `HMI1:` IOCTLs | Only the focused app (`MAIN_GUI`, `3RD_PARTY`, or `NAV`) can present to the OSD layer via CAFE Graphics. Managed apps render via `HMI1:` in either FullScreen or StatusBar mode. | **CONFIRMED (Static)** |
| **Vehicle & Diagnostics** | `ssw_ICanDrvProd.dll`, `DEVDRIVVEHICLEACCESS.DLL`, `ssw_DiagServer.dll` | HECC1 CAN + AUTOSAR UDS ISO-14229 | Strictly isolated from custom work by project Hard Rule #1; `DEVDRIVVEHICLEACCESS` also enforces a signal transmit allowlist. | **CONFIRMED (Static)** |

---

## 4. Target Unit Baseline vs. Firmware Extract Scope

| Property | Owner's Unit (Observed) | 12.00.24.01 Package Extract | Notes |
|---|---|---|---|
| Vehicle / Carline | 2016 Alfa Romeo Giulietta (Type 940) | `Version.txt` includes `940`; `front_cst_000E.xml` = `FIAT 940 EU`; `EcNrFGA940*` | **CONFIRMED (Device + Static)** |
| Firmware Baseline | `12.00.24.01` (updated from `11.02.00.00`) | `VP2_CO_12.00.24.01` (`7790bfaa…0664c`, 456 files) | **CONFIRMED (Device + Static)** |
| Uconnect LIVE | `5.18.2` (installed via official USB app path) | `UConnectApp.CAB` (`05182`), 8 factory `PLUG_*` plugins | **CONFIRMED (Device + Static)** |
| Update Manager | `5.4.1` (observed on 11.x; expected `05041` on 12.x) | `UpdateManager.CAB` (`05041`) | **STRONGLY SUPPORTED** |
| Custom Software | `HelloApp 0.2` active in `PROG\PLUG_Hello2` (`PLUG_HelloApp` retired) | Built off-device (`mcs`, CF 3.5); `HelloApp 0.3` / `PluginKit` ready offline | **CONFIRMED (Device)** |
| Navigation / DAB / SDARS | Non-nav, EURO, FM/AM/CD/BT, no DAB, no SDARS | Package contains conditional fragments for NAV (`4010108/a`), DAB (`4010439`), SDARS (`4010541`), GPS (`4011101`) that select `DUMMY` on non-equipped units | **CONFIRMED (Device + Static)** |

See [08-hardware-and-windows-ce.md](08-hardware-and-windows-ce.md) for hardware and OS internals, and [24-evidence-and-unknowns.md](24-evidence-and-unknowns.md) for the complete evidence register.
