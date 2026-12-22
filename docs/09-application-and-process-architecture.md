# 09 — Application and Process Architecture

> **Evidence note (review 2026-12-22):** this is offline research. Unless a line says *Device*, *DEVICE* or *VERIFIED*, read
> "CONFIRMED" and "STRONG" here as **STATIC** (found in the code), not as behaviour seen on the unit. "SAFE" and "PROVEN" are not
> hardware test results either. Current truth: [24 §0](24-evidence-and-unknowns.md).

This chapter maps every discovered executable, service host, managed application, and core DLL in firmware `12.00.24.01`, together with startup orchestration, inter-process communication (IPC), watchdogs, and dependency relationships.

---

## 1. Process Architecture Model

The VP2 platform uses **four distinct process classes** on Windows CE 6.0 (**CONFIRMED, Static**):

1. **Kernel & Core OS Processes (XIP ROM):** `nk.exe` (kernel + kernel-mode drivers `k.*.dll`), `udevice.exe` (standard WinCE user-mode driver host), `servicesd.exe` (WinCE services daemon hosting `HTTPD.DLL`, `FTPD.DLL`, `TELNETD.DLL`, `OBEXSRVR.DLL`, `BTAVSVC.DLL`, `HFPSVC.DLL`, `IPDSVC.DLL`, `MTPSVC.DLL`, etc.).
2. **Continental Stream-Driver Host Processes (11 × 14,336 B stubs):** Eleven major VP2 subsystems are compiled as WinCE stream driver DLLs (`*_Init`/`*_Open`/`*_IOControl`/`*_Close`/`*_Deinit`) and hosted inside dedicated, identically sized **14,336-byte** user-mode host executables (`CVTOBTPHONE.EXE`, `CVTODAM.EXE`, `CVTOPCF.EXE`, `CVTOVF2.EXE`, `HS_VP2HSSERVICES.EXE`, `HS_VP2SPCSERVICES.EXE`, `MSFTBLUETOOTH.EXE`, `NAVTTAPPSLOADER.EXE`, `SSW_AUTOLAUNCHER.EXE`, `SSW_SWLOADING.EXE`, `SYSTEMINFORMATION.EXE`). Each imports only `COREDLL.dll` and invokes `Init`/`PreDeinit`/`Deinit` to isolate its DLL in its own process address space.
3. **Standalone Native Daemons (XIP + NAND):** Dedicated C++ service executables for audio, media, radio, video, lifecycle, network protocols, and diagnostics (`systemServices.exe`, `sswSysLifecycle.exe`, `entAudio.exe`, `entMedia.exe`, `entRadio.exe`, `entVideo.exe`, `entVideoSink.exe`, `entIPSP.exe`, `ADV7180.exe`, `cvtoVF.exe`, `ssw_NetworkProt.exe`, `sswProtocols.exe`, `CONNMGR.EXE`, `ENTHMISERVER.EXE`, `VSPSERVER.EXE`, `EQTOOLSERVERPROD.EXE`).
4. **AppManager-Managed .NET CF 3.5 Processes (`\Applications\<Name>\PROG\`):** `UConnectApp.exe` (Uconnect LIVE 5.18.2, hosting `PLUG_*` plugins **in-process**) and `UpdateManager.exe` (5.4.1), launched by `CVTOAPPMANAGERDRV.DLL` via `CreateProcessW` with argument `AUTO` or `MANUAL`.

---

## 2. Complete Executable Inventory (12.00.24.01)

### 2.1 XIP ROM Executables (`image_0019.bin` Regions 1–3)

| Executable | XIP Region | Role & Primary Dependencies | Confidence |
|---|---|---|---|
| `nk.exe` | Reg 1 | Windows CE 6.0 kernel, scheduler, memory manager, kernel-mode driver host | **CONFIRMED** |
| `systemServices.exe` | Reg 2 | Core Continental SSW system services host | **CONFIRMED** |
| `sswSysLifecycle.exe` | Reg 2 | System power/clamp/thermal lifecycle daemon (`L7e_ssw_sysLifecycle.dll`) | **CONFIRMED** |
| `entAudio.exe` | Reg 2 | Early audio & DSP audio manager (`entAudioCore.dll`, `entAudioRouter.dll`, `entPowerAmpDriver.dll`) | **CONFIRMED** |
| `ADV7180.exe` | Reg 2 | Analog Devices ADV7180 composite video decoder host (Rearview Camera) | **CONFIRMED** |
| `cvtoVF.exe` | Reg 2 | Early vehicle functions daemon (`cvtoVehFuncDeviceEarly.dll`, `cvtoAntiTheft.dll`, `cvtoPersonalization.dll`, `cvtoICDisplay.dll`) | **CONFIRMED** |
| `ssw_NetworkProt.exe` | Reg 2 | Continental network protection / early stack daemon | **CONFIRMED** |
| `sswProtocols.exe` | Reg 2 | Low-level vehicle/IPC protocol host | **CONFIRMED** |
| `SysHoldTrigger.exe` | Reg 2 | System hold / power-hold trigger helper (`SysHoldDev.dll`) | **CONFIRMED** |
| `ssw_LtExceptionHandler.exe` | Reg 2 | Log & Trace crash/exception capture helper | **CONFIRMED** |
| `ssw_ThrowNullPointerException.exe` | Reg 2 | Test utility for crash-handler validation | **CONFIRMED** |
| `udevice.exe` | Reg 3 | Windows CE 6.0 user-mode device driver host | **CONFIRMED** |
| `entMedia.exe` | Reg 3 | Media player backend host (`ENTMEDIAAPP.DLL`, `MEDIACORE.DLL`) | **CONFIRMED** |
| `entRadio.exe` | Reg 3 | AM/FM/DAB/SDARS radio backend host (`RadioAppDeviceDriver.dll`, `DABAppDeviceDriver.dll`) | **CONFIRMED** |
| `entVideo.exe` / `entVideoSink.exe` | Reg 3 | Video pipeline & sink processes (`entVideoAppCE.dll`, `entVideoSink.dll`) | **CONFIRMED** |
| `entIPSP.exe` | Reg 3 | Entertainment IP/service provider (`ENTBACKENDIPSP.DLL`, `ENTFRONTENDIPSP.DLL`) | **CONFIRMED** |

*(In SWL OS `image_000b.bin` only: `DeleteFolder.exe`, `sswDiagnostics.exe`.)*

### 2.2 NAND Flash Executables (`4010107`, `\NAND Flash\WINDOWS\` — 59 EXEs)

| Group | Executables (Size) | Role | Confidence |
|---|---|---|---|
| **HMI & Speech Hosts** | `HS_VP2HSSERVICES.EXE` (14,336 B), `HS_VP2SPCSERVICES.EXE` (14,336 B) | User-mode process hosts for `HS_VP2HMI.DLL` (`HMI1:`) and `HS_VP2SPC.DLL` (`SPC1:`) | **CONFIRMED** |
| **AppManager & Nav Loader** | `CVTODAM.EXE` (14,336 B), `NAVTTAPPSLOADER.EXE` (14,336 B), `WCELDCMD.EXE` (49,664 B) | Hosts `CVTOAPPMANAGERDRV.DLL` (`DAM1:`); TomTom Nav app loader (nav units); CLI CAB installer (`wceload` command-line) | **CONFIRMED** |
| **BT / Phone / PCF / VF Hosts** | `CVTOBTPHONE.EXE` (14,336 B), `MSFTBLUETOOTH.EXE` (14,336 B), `CVTOPCF.EXE` (14,336 B), `CVTOVF2.EXE` (14,336 B) | User-mode hosts for `CVTOBTPHONE.DLL`, WinCE BT stack, `CVTOPCFLINKSRV.DLL`/`CVTOPCFCONNMGR.DLL`, and Stage-2 Vehicle Functions (`CVTOVEHFUNCDEVICE.DLL`) | **CONFIRMED** |
| **AutoLauncher / SWL / SysInfo** | `SSW_AUTOLAUNCHER.EXE` (14,336 B), `SSW_SWLOADING.EXE` (14,336 B), `SYSTEMINFORMATION.EXE` (14,336 B) | Hosts `SSW_AUTOLAUNCHER.DLL` (`ALA1:`), `SSW_SWLMANAGER.DLL` (`SWL1:`), and `SI_SYSTEMINFORMATIONDRIVER.DLL` | **CONFIRMED** |
| **WinCE Core Services & ConnMgr** | `SERVICESD.EXE` (28,160 B), `SERVICES.EXE` (11,264 B), `SERVICESSTART.EXE` (4,096 B), `CONNMGR.EXE` (58,880 B), `CGACUTIL.EXE` (22,904 B) | WinCE service host & control CLI; Connection Manager (`DEFAULTCONFIG.XML`); .NET CF GAC utility | **CONFIRMED** |
| **Engineering / Bench Servers** | `ENTHMISERVER.EXE` (295,936 B), `CVTOCONSOLEHMI.EXE` (119,296 B), `EQTOOLSERVERPROD.EXE` (146,944 B), `VSPSERVER.EXE` (22,528 B), `GPS2NAV.EXE` (3,584 B) | TCP bench servers for Entertainment HMI shadow testing, AppManager console test client, Audio EQ tuning, VSP EC/NR tuning (`\Hard Disk\vsp`), GPS-to-Nav bridge | **CONFIRMED** |
| **Shell, Diagnostics & CLI Tools** | `CMD.EXE` (70,656 B), `SHELL.EXE` (55,808 B), `SERIALSHELL.EXE` (72,192 B), `PS.EXE` (7,168 B), `KILL.EXE` (5,120 B), `CLEANTOOL.EXE` (86,016 B), `MEMDUMPER.EXE` (15,872 B), `PAGEPOOLSTATE.EXE` (6,144 B), `CAPTUREDUMP.EXE` (4,608 B), `AUTODW.EXE` (13,312 B), `EJECT.EXE` (4,608 B), `SIXCOPY.EXE` (13,824 B), `UNLDCMD.EXE` (12,800 B), `WAVPLAY.EXE` (4,608 B), `WAVREC.EXE` (5,632 B) | Standard WinCE shell/process/memory/filesystem/audio utilities (`CMD.EXE` is the AutoLauncher helper proven on 12.x) | **CONFIRMED** |
| **Networking CLI Utilities** | `IPCONFIG.EXE`, `NET.EXE`, `NETSTAT.EXE`, `PING.EXE`, `ROUTE.EXE`, `TRACERT.EXE`, `NDISCONFIG.EXE`, `IPSECCFG.EXE` | Standard WinCE TCP/IP and NDIS CLI tools | **CONFIRMED** |
| **Continental SSW / EmbReg / Trace CLI** | `EMBREGTOOL.EXE`, `TESTEMBREG.EXE`, `TESTEMBREGSEND.EXE`, `ILTOOL.EXE`, `LOADBOOTCONFIG.EXE`, `GETBUILDINFOAPP.EXE`, `IllumTest.exe`, `PERFMONITORCLIENT.EXE`, `SSW_LTCONFIGCONVERT.EXE`, `SSW_LTFILECOPY.EXE`, `SSW_LTTOOL.EXE`, `SSW_PERFORMANCEMONITOR.EXE`, `SSW_SELAPP.EXE`, `ssw_SysCfgTestApp.exe` | Embedded Registry, Infolog, BootConfig, Illumination, Performance Monitor, Log & Trace, and SysCfg test utilities | **CONFIRMED** |

### 2.3 Managed Applications (`\Applications\`)

| Application | Binary Path | Version | AutoStart / Priority | Shortcut Slot | Confidence |
|---|---|---|---|---|---|
| **Uconnect LIVE** | `\Applications\UConnectApp\PROG\UConnectApp.exe` (226,816 B) | `5.18.2` (`05182`) | `true` / `50` | `AppSCPosition = 1` | **CONFIRMED (Static + Device)** |
| **UpdateManager** | `\Applications\UpdateManager\PROG\UpdateManager.exe` (136,704 B) | `5.4.1` (`05041`) | `true` / `90` | None (`appCategoryID = 255`) | **CONFIRMED (Static)** |
| **EMEA_Config** | `\Applications\Emea_Config\Emea_Config.dll` (6,144 B) | `2` | Config package (`appCategoryID = 0`) | None | **CONFIRMED (Static)** |

---

## 3. Process and Dependency Map

```mermaid
flowchart LR
    subgraph ManagedApps["Managed Processes (AppManager-launched)"]
        UCA["UConnectApp.exe<br/>(in-process PLUG_*)"]
        UMA["UpdateManager.exe"]
    end

    subgraph HMIProc["HMI & Speech Processes"]
        HSS["HS_VP2HSSERVICES.EXE<br/>HS_VP2HMI.DLL (HMI1:)"]
        SPS["HS_VP2SPCSERVICES.EXE<br/>HS_VP2SPC.DLL (SPC1:)"]
    end

    subgraph CoreDaemons["Core Subsystem Daemons"]
        DAM["CVTODAM.EXE<br/>CVTOAPPMANAGERDRV (DAM1:)"]
        BTP["CVTOBTPHONE.EXE<br/>CVTOBTPHONE.DLL"]
        PCF["CVTOPCF.EXE<br/>CVTOPCFLINKSRV / CONNMGR (PCM1:)"]
        VF["cvtoVF.exe + CVTOVF2.EXE<br/>CVTOVEHFUNCDEVICE"]
        AUD["entAudio.exe<br/>entAudioCore/Router"]
        MED["entMedia.exe<br/>ENTMEDIAAPP + MEDIACORE"]
        RAD["entRadio.exe<br/>AM/FM + DAB"]
        LIF["sswSysLifecycle.exe<br/>L7e_ssw_sysLifecycle"]
        ALA["SSW_AUTOLAUNCHER.EXE<br/>(ALA1:)"]
        SWL["SSW_SWLOADING.EXE<br/>(SWL1:)"]
    end

    subgraph SharedMemBus["IPC & Hardware Backplanes"]
        ACS["K2L ACS/MOST FBlock Bus<br/>(ACSCLIENT / ACSMOST)"]
        ECS["eCLIB Server (ECS1:)<br/>+ DSPLink (PROC/POOL/MSGQ)"]
        FM["hs_AppFocusManagerDll<br/>(.GUIData / .FMListe)"]
    end

    DAM -- "CreateProcessW (AUTO/MANUAL)" --> UCA & UMA
    UCA -- "DAM1: Register/Watchdog/InitDone" --> DAM
    UMA -- "DAM1: Register/OTA" --> DAM
    UCA -- "HMI1: hs_CafeGraphicsAccessDLL" --> HSS
    UCA <--> FM
    HSS <--> FM
    HSS -- "HMI1: / Wrapper DLLs" --> DAM & BTP & VF
    HSS <--> ACS
    SPS <--> ACS
    AUD & MED & RAD <--> ACS
    HSS & SPS & AUD --> ECS
    UCA -- "HTTP 192.168.1.1:80" --> PCF
    PCF -- "COM8: RFCOMM" --> BTP
    LIF --> DAM & HSS & AUD
```

---

## 4. Inter-Process Communication (IPC) Mechanisms

| IPC Mechanism | Scope & Usage | Concrete Evidence | Confidence |
|---|---|---|---|
| **WinCE Stream Driver IOCTLs (`CreateFile` / `DeviceIoControl`)** | Primary cross-process RPC between apps/wrappers and subsystem daemons. | `HMI1:` (`HS_CAFEGRAPHICSACCESSDLL`, `HS_RESOURCEACCESSDLL` `0x11012`/`0x11013`, `HS_APPFOCUSMANAGERDLL`), `DAM1:` (`CVTOAPPMGRFENATIVE`, `HS_VP2HMI` `0x18` `getAppSCList`), `ECS1:` (`LAYERMANAGERPROXY` `IOCTL_ECS_EVRU_GET_FREE_HEAP_SIZE`), `PCM1:` (`CVTOPCFCONNMGRFE`), `SWL1:`, `ALA1:`, `DSR1:`, `DAL1:`. | **CONFIRMED (Static)** |
| **K2L ACS / MOST FBlock Messaging** | Publish-subscribe & RPC bus for Entertainment (Audio, Media, Radio, SoundGen, Video), Speech, and Drive Service. Runs over local IPC (`localhost` / `k.K2LUGW.dll`) even on non-MOST cars. | `HS_VP2HMI.DLL`, `HS_VP2SPC.DLL`, `ENTMEDIAAPP.DLL`, `AMFM_SKD_API.DLL`, `SSW_DRIVESERVICEAPPLICATION.DLL` all import `ACSCLIENT.dll`, `ACSMOST.dll`, `ACSEVENTS.dll`. | **CONFIRMED (Static)** |
| **Win32 Window Messages (`WM_DEF_VP2_SDK`)** | Asynchronous notifications from native subsystems to managed apps (`MessageWindow` / `RegisterAppWndProc`). | `Continental.WM_MESSAGE_DEFINITION.WM_DEF_VP2_SDK`: `0x0600`–`0x0BFF` covering AppMgr, OTA, GUI, Speech, Audio, Media, Phone, BT, SMS, PB, Nav, Vehicle, VehFunc, Broadcast, Config, PCF. | **CONFIRMED (Static)** |
| **Shared DLL Memory Sections** | Zero-copy state sharing across processes for focus/visibility and graphics state. | `HS_APPFOCUSMANAGERDLL.DLL` PE sections `.GUIData`, `.FMListe` (guarded by `GUIMutex` + `FMListenerEv`); `HS_CAFEGRAPHICSACCESSDLL.DLL` section `.Drawing` (guarded by `hs_CGAMutex`). | **CONFIRMED (Static)** |
| **TI DSPLink (`POOL` + `MSGQ`)** | ARM-to-C64x+ DSP shared memory and message queues for graphics video buffers, audio streams, and voice recognition. | `HS_VP2HMI.DLL` & `LAYERMANAGERPROXY.DLL` import `PROC_attach`/`POOL_open`/`POOL_translateAddr`; `HS_VP2SPC.DLL` additionally imports `MSGQ_alloc`/`put`/`get`. | **CONFIRMED (Static)** |
| **WinCE P2P Message Queues & Named Events** | Device notifications (`RequestDeviceNotifications`), startup sync (`veh_SynchTrip`), media mount events. | `GAC_P2PMESSAGEQUEUE_V1_0_0_0`, `CVTOBTPHONE.DLL` (`CreateMsgQueue`), `SSW_DRIVESERVICEAPPLICATION.DLL`, `CVTOVEHFUNCDEVICE.DLL`. | **CONFIRMED (Static)** |

---

## 5. Lifecycle, Watchdogs, and Error Handling

- **System Lifecycle (`sswSysLifecycle.exe` / `L7e_ssw_sysLifecycle.dll`):** Tracks vehicle power (`SLEEP`, `IDLE`, `FULL_OPERATIONAL`, `STANDBY`), clamp (`OFF`, `RADIO`, `ON`, `ENGINE_START`), battery voltage (`ssw_Vlow.dll`, `ssw_UBattMgtAccLib.dll`), and thermal states (Amplifier/Display/Disc/System Hot), broadcasting `WM_APPMGR_*` messages (`0x0600`–`0x0604`) via AppManager. (*Static: CONFIRMED*.)
- **Native Process Watchdogs:** Native daemons such as `CVTOBTPHONE.DLL` register with the system watchdog (`WDOG: ProcessWatchdogStart2`, `ReportError`). (*Static: CONFIRMED*.)
- **AppManager Managed Process Supervision:** `CVTOAPPMANAGERDRV.DLL` enforces:
  1. `StartTimeout` (`seconds × 1000`, `120 s` for `UConnectApp.exe`) until `RegisterToAppManager(appName, hWnd)` arrives; retries up to **3 times** before giving up.
  2. `ExtendedInit` (`seconds × 1000`, `255 s` for `UConnectApp.exe`; `0` skips timer) until `InitDone(hWnd)` arrives.
  3. Periodic watchdog (`RegisterWatchdog(hWnd, 65535)` in `UConnectApp.exe`, refreshed every `10,000 ms`); timeout terminates and restarts the process up to the retry limit.
  4. Graceful stop via `WM_APPMGR_STOP_APP (0x0604)` before process termination. (*Static: CONFIRMED*; see [06-appmanager-reverse-engineering.md](06-appmanager-reverse-engineering.md) §1.4.)
- **In-Process Plugin Error Handling:** `UConnectApp.exe` catches exceptions during `LoadFrom`/`GetType`/`Init`, silently dropping failed plugins, but **does not catch** exceptions inside `InitOnHMIThread()` or on plugin worker threads (where an unhandled CF 3.5 exception terminates the entire `UConnectApp.exe` process). (*Static + Device: CONFIRMED*; see [02-plugin-guide.md](02-plugin-guide.md) §4–5.)
