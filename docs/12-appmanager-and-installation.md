# 12 — AppManager and Application Installation

> **Evidence note (review 2026-12-22):** this is offline research. Unless a line says *Device*, *DEVICE* or *VERIFIED*, read
> "CONFIRMED" and "STRONG" here as **STATIC** (found in the code), not as behaviour seen on the unit. "SAFE" and "PROVEN" are not
> hardware test results either. Current truth: [24 §0](24-evidence-and-unknowns.md).

This chapter synthesizes how the VP2 **AppManager** (`CVTOAPPMANAGERDRV.DLL`, device `DAM1:`, hosted in `CVTODAM.EXE`) discovers, installs, registers, persists, launches, and supervises standalone Windows CE applications. For the full ARM disassembly, 28-entry manifest serializer table, and `AppLabel`/`AppSCLabel` binary format, see [06-appmanager-reverse-engineering.md](06-appmanager-reverse-engineering.md).

---

## 1. Standalone AppManager Apps vs. Uconnect LIVE Plugins (`PLUG_*`)

A fundamental architectural boundary separates **AppManager standalone applications** from **Uconnect LIVE plugins**:

| Dimension | AppManager Standalone App | Uconnect LIVE Plugin (`PLUG_*`) | Confidence |
|---|---|---|---|
| **Owner / Launcher** | `CVTOAPPMANAGERDRV.DLL` (`DAM1:`) | `UConnectApp.exe` (`PluginEnumerator` + `PresenterController`) | **CONFIRMED (Static + Device)** |
| **Menu Location** | Top-level factory **APPS** menu (`MorePlusAppMgrMain`, up to **5 shortcuts** `AppSCButton1..5`, positions `1..5`) | **Inside** the Uconnect LIVE submenu only (cannot register in top-level APPS) | **CONFIRMED (Static + Device)** |
| **Process Model** | Separate OS process (`CreateProcessW` on `\Applications\<Name>\PROG\<Name>.exe` with arg `AUTO`/`MANUAL`) | **In-process** managed DLL (`*app.dll` / `*manager.dll`) loaded into `UConnectApp.exe` via `Assembly.LoadFrom` | **CONFIRMED (Static + Device)** |
| **Registration Store** | `HKLM\Applications` + `HKLM\Application_Manifests` (persisted in `\Applications\AppsRegSave_1.reg` / `AppsRegSave_2.reg`) | Filesystem scan of `\Applications\UConnectApp\PROG\PLUG_*` + protobuf descriptor `PLUG_<Name>.bin` | **CONFIRMED (Static + Device)** |
| **Signature Checks** | **Install-time only** (`USBScan`, `OTAScan`, `PLAScan` verify RSA-1024 `.amf.sig` + CAB/icon SHA-1). **Not** run at boot (`dam_initThread`) or launch (`performStartApp`). | **None** in `UConnectApp.exe` `PluginEnumerator` / `LoadAppAssemblyInstance` | **CONFIRMED (Static + Device)** |
| **Lifecycle Contract** | `Continental.AppManagement` (`RegisterToAppManager`, `RegisterWatchdog`/`RefreshWatchdog`, `InitDone`, `WM_APPMGR_STOP_APP`, `DeregisterFromAppManager`) | Derive `UConnect.Utility.PlugIn.PlugIn` (or `PluginKit.SafePlugin`): `Init`, `InitOnHMIThread`, `Start`, `ApplicationWidget`, `ManageHardBack`, `Stop` | **CONFIRMED (Static + Device)** |
| **Crash Blast Radius** | Isolated to its own process; AppManager retries start timeouts up to 3× and watchdog kills up to retry cap | Unhandled exception on worker thread or `InitOnHMIThread` kills **all of Uconnect LIVE** | **CONFIRMED (Static)** |
| **Recovery / Rollback** | **Higher risk:** requires cleaning both live `HKLM` keys and `.reg` persistence files; corruption can break APPS menu / LIVE launch | **Low risk (verified path):** delete `PLUG_<Name>.bin` first via AutoLauncher stick; remove DLL after restart | **CONFIRMED (Static)** |
| **Live Unit Status** | **Untested** (off-device `StandaloneProbe.exe` compiled cleanly against 12.x GACs; blocked by Hard Rule #5) | **PROVEN WORKING** (`HelloApp 0.2` active in `PROG\PLUG_Hello2`) | **CONFIRMED (Device)** |

---

## 2. AppManager Installation Pipelines & Signature Gates

`CVTOAPPMANAGERDRV.DLL` implements **three official CAB/AMF installation scanners** (**CONFIRMED, Static**):

1. **PLA — Pre-Loaded Apps (`\preloadedApps\*.cab`):**
   - Populated during firmware flashing by fragments `40101a1` (`UConnectApp.CAB` 5.18.2 + `UpdateManager.CAB` 5.4.1) and `40101a2` (`EMEA_Config.cab` v2) via `LOAD_ECU_BLOCK DAL1: 2 /SWL/PreloadedApps.zip`.
   - Gated by embedded-registry flag `ERG_VP2_PRELOADED_APPS` (`0x0400820b`), HMI confirmation (`requestPLAPrepareAction`), `SkipCat0Installation`, `checkEnvironment`, and workshop diagnostic routine `dam_diag_appsInstallation_start`. On the owner's unit, PLA did not activate after the 12.00.24.01 update (doc `archive/66`, `67`).
2. **USB — Official USB App Install (`\Hard Disk\Applications\*.cab` + `.amf` + `.amf.sig` + PNGs):**
   - Triggered automatically when a USB stick contains a top-level `\Applications\` folder (`USBScan::Scanner::buildApplicationList`).
   - Verifies `.amf.sig` (128-byte RSA-1024 signature against `FGA_public_key.DER`, `Sprint_public_key.DER`, or `SWL_PUBKEY`), SHA-1 hashes (`hashkeyOfCAB`, `hashkeyOfIcon`, `hashkeyOfSCIcon`, `hashkeyOfSCDisabledIcon`), and `checkEnvironment` (`requiredFirmware`, `requiredManufacturer`, `requiredBrand`, `requiredCarline`, `requiredCountryCode`).
   - **Verified on the owner's unit (2026-12-20):** installed genuine signed Uconnect LIVE 5.18.2 (`Caricamento Applicazioni` → `Installazione applicazioni effettuata`).
   - *Operational side-effect:* Because `\Hard Disk\Applications\` triggers `USBScan`, all custom AutoLauncher sticks must keep payloads under `\Hard Disk\AutoLaunch\` (never `\Applications\`).
3. **OTA — Over-The-Air (`\overTheAirApps\*.cab`):**
   - Downloaded by `UpdateManager.exe` (via `Continental.AppManagement.OTA` `AppOTAMgmt.startOTAUpdate`) and verified by `OTAScan::Scanner::workingThread` using the same RSA/SHA-1 checks.

### CAB Extraction (`WCELDCMD.EXE`) & Installed Layout
- Validated CABs are unpacked via Windows CE CAB installer (`wceload` / `WCELDCMD.EXE`), whose `_setup.xml` extracts files to `\Applications\<AppName>\PROG\` and records WinCE package entries under `HKLM\SOFTWARE\Apps` (persisted as `WceloadRegSave.reg`).
- AppManager separately writes application registration under `HKLM\Applications\<AppName>` and 28 manifest properties under `HKLM\Application_Manifests\<AppName>`, then exports to `.reg` persistence files via `WinRegPers::exportToPersistency` (see [06-appmanager-reverse-engineering.md](06-appmanager-reverse-engineering.md) §2).

---

## 3. AppManager Boot, Discovery, and Execution Lifecycle

```mermaid
flowchart TD
    BOOT["Boot: CVTODAM.EXE -> DAM_Init -> dam_initThread"] --> CHK{"HKLM\\Applications<br/>exists?"}
    CHK -- "No (clean hive)" --> IMP["WinRegPers::importFromPersistency()<br/>Import 5 .reg files from \\Applications\\"]
    CHK -- "Yes (persisted hive)" --> SKIP["Log 'Registry already imported'<br/>Skip .reg import"]
    IMP & SKIP --> INIT["APP:MON:LIST:init (max 64 apps)<br/>Read HKLM\\Applications + Manifests + LUM<br/>Run checkEnvironment() [NO RSA check]"]
    INIT --> AUTO["Queue AutoStart=1 apps by AutoStartPriority<br/>1. UpdateManager (prio 90)<br/>2. UConnectApp (prio 50)"]

    HMI["Factory APPS Menu (MorePlusAppMgrMain)"] --> SCL["DAM1: IOCTL 0x18 getAppSCList()<br/>(Fallback: read HKLM\\Applications directly)"]
    SCL --> SLOTS["Pack up to 5 slots (AppSCPosition 1..5)<br/>Require state bit 0x08 (+0x2bc), first-come per slot<br/>Populate AppSCButton1..5 with label & _SC/_SCD PNGs"]

    TAP["User taps AppSCButtonN"] --> START["IOCC_AM_START_APP -> performStartApp()<br/>CreateProcessW('\\Applications\\<Name>\\PROG\\<Name>.exe', 'MANUAL')"]
    AUTO --> STARTA["performStartApp(..., 'AUTO')"]
    START & STARTA --> TMR1["StartTimeout timer (seconds * 1000)<br/>Retry up to 3x on timeout"]
    TMR1 --> REG["App calls RegisterToAppManager(appName, hWnd)<br/>Stop StartTimeout"]
    REG --> EXT{"ExtendedInit > 0?"}
    EXT -- "Yes" --> TMR2["ExtendedInit timer (seconds * 1000)<br/>Wait for InitDone(hWnd)"]
    EXT -- "No (0)" --> RUN["Running (optional RegisterWatchdog / RefreshWatchdog)<br/>Focus via hs_AppFocusManagerDll"]
    TMR2 --> RUN
    RUN --> STOP["Shutdown / Stop: WM_APPMGR_STOP_APP (0x0604)<br/>DeregisterWatchdog -> DeregisterFromAppManager"]
```

---

## 4. Preloaded Applications Inventory (`preloaded12/`)

| AppName | Version | Category | AutoStart / Priority | Shortcut Slot | RAM / Flash / MIPS Budget | Required FW | Role |
|---|---|---|---|---|---|---|---|
| `UConnectApp` | `05182` (5.18.2) | `1` | `true` / `50` | `1` (`""`, icon `_SC.png`) | `19000` / `10000` / `19` | `8.0.44.1` | Uconnect LIVE managed plugin host |
| `UpdateManager` | `05041` (5.4.1) | `255` | `true` / `90` | None | `5000` / `5000` / `5` | `8.00.31.0` | OTA app & update manager (`uconnect.mobility-managed.com`) |
| `EMEA_Config` | `2` | `0` | `false` / — | None | `1` / `1` / `1` | `8.0.0.0` | Category-0 EMEA configuration DLL (`Emea_Config.dll`) |

---

## 5. Coexistence, Recovery, and Remaining Unknowns

- **Coexistence:** `MorePlusAppMgrMain` dynamically enumerates up to **5** shortcut slots (`AppSCButton1..5`) with no hardcoded app allowlist. Because `UConnectApp` takes slot `1` and `UpdateManager` uses no slot, slots `2..5` are architecturally available for additional standalone apps (exact live occupancy on the Giulietta is **UNKNOWN** until `\Applications\AppsRegSave_*.reg` is read).
- **Critical Persistence Trap (`dam_initThread`):** Because `dam_initThread` (`0x100283cc`) skips importing `.reg` files whenever `HKLM\Applications` already exists in the persistent hive, **editing `.reg` files alone does nothing on reboot**, and conversely **deleting a `.reg` entry alone does not roll back a live `HKLM` key**. Any future standalone-app experiment must manage both live `HKLM` keys and persistence `.reg` files cleanly.
- **Unresolved Items:**
  1. Live contents of `\Applications\AppsRegSave_1.reg`, `AppsRegSave_2.reg`, `AppsLUM.reg`, `AppMgrSettings.reg`, `WceloadRegSave.reg` post-LIVE install (safest read-only next probe).
  2. Real stored bytes of `AppSWI`, `AppBIPID` and `ConflictingApps`: decoded statically as 3/18/320 B ([25](25-standalone-app-implementation-spec.md) §4.3) against table buffer sizes of 12/72/640 B; unchecked against a live `.reg`.
  3. Whether Windows CE 6.0 `CreateProcessW` enforces OS-level Authenticode signing on unsigned `.exe` binaries under `\Applications\`.
