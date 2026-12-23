# 30 — AppManager Complete Technical Reference

> **Evidence note (review 2026-12-22):** this is offline research. Unless a line says *Device*, *DEVICE* or *VERIFIED*, read
> "CONFIRMED" and "STRONG" here as **STATIC** (found in the code), not as behaviour seen on the unit. "SAFE" and "PROVEN" are not
> hardware test results either. Current truth: [24 §0](24-evidence-and-unknowns.md).

*Deep static reference from `12.00.24.01` `CVTOAPPMANAGERDRV.DLL`, `CVTOAPPMGRFENATIVE.DLL`, `CVTOCONSOLEHMI.EXE`, `HS_VP2HMI.DLL`, `GAC_CONTINENTAL.APPMANAGEMENT*`, `UConnectApp.exe`, and `UpdateManager.exe`. Complements [docs/06](06-appmanager-reverse-engineering.md) and [docs/25](25-standalone-app-implementation-spec.md) without duplicating them. No device registry writes performed.*

---

## Confidence Legend (Docs 30–36)

| Label | Meaning |
|---|---|
| **CONFIRMED** | Directly established by binary disassembly, CLR metadata/IL, registry files, or prior verified device logs. |
| **STRONG** | Supported by multiple independent pieces of static evidence; not yet verified on live hardware. |
| **INFERRED** | Plausible interpretation requiring live or deeper validation. |
| **UNKNOWN** | Insufficient evidence. |

---

## 1. Complete `DAM1:` IOCTL Dispatch Map (`CVTOAPPMANAGERDRV.DLL`)

Disassembled directly from `DAM_IOControl` (`0x10028c9c`–`0x1002a410`: jump tables at `0x10028d38` and `0x10029b08`, plus explicit comparisons at `0x10029ae0`, `0x10029fcc`, and `0x1002a1b8`) (**CONFIRMED**):

*(Review 2026-12-23: every code→handler address was re-derived from `DAM_IOControl`'s jump table and `cmp` chain; the names come from each handler's own log string. Codes `0x45` and `0x100` log no name, so their names are labels. `0x16` logs `IOCC_AM_GET_APPLIST, Failed to get speech List!`, a copy-paste in the firmware's own log text.)*


| IOCTL | Handler VA | Name / Log Identifier | Exposed to Managed App? | Purpose |
|---:|---|---|---|---|
| `0x01` | `0x10028d7c` | `IOCC_AM_REGISTER_FE` | No (HMI internal) | Registers `hWnd` + front-end type (`IcvtoAppMonitor::registerHmiFe`) |
| `0x02` | `0x10028e64` | `IOCC_AM_UNREGISTER_FE` | No (HMI internal) | Unregisters front-end listener |
| `0x03`–`0x0F` | `0x1002a1e8` | *(unassigned)* | — | Logs `Unknown IOCTRL` |
| `0x10` | `0x10028f3c` | `IOCC_AM_START_APP` | No (HMI/native) | Starts registered app by `AppID` (`IcvtoAppMonitor::startApp`) |
| `0x11` | `0x10028fc4` | `IOCC_AM_STOP_APP` | No (HMI/native) | Stops running app by `AppID` (`IcvtoAppMonitor::stopApp`) |
| `0x12` | `0x10029040` | `IOCC_AM_SET_FOREGROUND` | No (HMI/native) | Requests app move to foreground (`setAppInForeground`) |
| `0x13` | `0x100290c0` | `IOCC_AM_SET_BACKGROUND` | No (HMI/native) | Requests app move to background (`setAppInBackground`) |
| `0x14` | `0x10029308` | `IOCC_AM_GET_APPENTRY` | No (HMI/native) | Queries single `ScvtoApplicationStatus` by `AppID` |
| `0x15` | `0x10029134` | `IOCC_AM_GET_APPLIST` | No (HMI/native) | Returns full installed/external app status list |
| `0x16` | `0x10029778` | `IOCC_AM_GET_SPEECHLIST` | No (`HS_VP2SPC`) | Returns app list for VR dynamic vocabulary |
| `0x17` | `0x100298dc` | `IOCC_AM_GET_SPEECHLISTENTRY` | No (`HS_VP2SPC`) | Returns single speech entry (phonetic labels) by `AppID` |
| `0x18` / `0x19` | `0x100299b0` / `0x10029994` | `IOCC_AM_GET_APPSCLIST` | No (HMI/native) | Returns up to 5 APPS-menu shortcuts (`0x454` B × 5) |
| `0x1A` | `0x10029298` | `IOCC_AM_GET_APPMONITORINGSTATUS` | No (HMI/native) | Queries overall AppManager operational state |
| `0x1C` | `0x10029394` | `IOCC_AM_SELECT_APP_ACTIONS` | No (HMI/native) | Selects install/update/deinstall action (`eAppCmd`) for `AppID` |
| `0x1D` | `0x10029428` | `IOCC_AM_CONFIRM_APP_ACTIONS` | No (HMI/native) | Confirms pending action (`confirmAppAction`) |
| `0x1E` | `0x1002945c` | *(internal monitor call)* | No | Internal AppMonitor control |
| `0x1F` / `0x23` | `0x10029a50` / `0x10029a6c` | `IOCC_AM_APP_WATCHDOG_DEREGISTRATION` | **Yes** (`DeregisterWatchdog`) | Disables per-app watchdog for `hWnd` |
| `0x20` | `0x10029550` | `IOCC_AM_APP_REGISTRATION` | **Yes** (`RegisterToAppManager`) | Registers `(hWnd, tcAppName)` as active; cancels `StartTimeout` |
| `0x21` | `0x100295f8` | `IOCC_AM_APP_DEREGISTRATION` | **Yes** (`DeregisterFromAppManager`) | Deregisters `hWnd` from AppMonitor & `CPowerStateMgr` |
| `0x22` | `0x100296ec` | `IOCC_AM_APP_WATCHDOG_REGISTRATION` | **Yes** (`RegisterWatchdog`) | Registers `(hWnd, u16Period)` watchdog |
| `0x24` | `0x10029b74` | `IOCC_AM_APP_GET_REGISTER_LIFECYCLE_NOTIFICATION` | **Yes** (`RegisterLifecycleStateNotification`) | Registers `hWnd` with `CPowerStateMgr` for `0x0600`–`0x0604` |
| `0x25` | `0x10029c00` | `IOCC_AM_APP_WATCHDOG_REFRESH` | **Yes** (`RefreshWatchdog`) | Resets watchdog timer for `hWnd` |
| `0x26` | `0x10029c74` | `IOCC_AM_APP_SET_KEYOFFDELAY` | **Yes** (`SetKeyOffDelay`) | Requests extended key-off delay via `CPowerStateMgr` |
| `0x27` | `0x10029ce4` | `IOCC_AM_APP_GET_POWERSTATE` | **Yes** (`GetPowerState`) | Reads power state |
| `0x28` | `0x10029d60` | `IOCC_AM_APP_GET_CLAMPSTATE` | **Yes** (`GetClampState`) | Reads ignition clamp state (`EcoDriveApp`/`MyCarApp` use this) |
| `0x29` | `0x10029e40` | `IOCC_AM_APP_GET_SUPPLYSTATE` | **Yes** (`GetSupplyState`) | Reads voltage/supply state |
| `0x2A` | `0x10029dd0` | `IOCC_AM_APP_GET_THERMALSTATE` | **Yes** (`GetThermalState`) | Reads thermal protection state |
| `0x2B` | `0x10029b1c` | `IOCC_AM_APP_INIT_DONE` | **Yes** (`InitDone`) | Completes extended initialization (`ExtendedInit > 0`) |
| `0x2C` | `0x10029eb0` | `IOCC_AM_CLTOOL_DELETE_APPS` | No (CL tool only) | Deletes apps when AppManager state is `OPERABLE` |
| `0x40` | `0x10029f10` | `IOCC_AM_OTA_GET_APPLIST` | **Yes** (`AppOTAMgmt.getAppListStates`) | Returns `0x2A0` B per-app OTA state array |
| `0x41` | `0x1002a124` | `IOCC_AM_OTA_GET_APPLISTCOUNT` | **Yes** (`AppOTAMgmt.appListCount`) | Returns `uint16` app count |
| `0x42` | `0x1002a0c8` | `IOCC_AM_OTA_GET_APPMGR_STATE` | **Yes** (`AppOTAMgmt.appMgrState`) | Returns AppManager state `uint32` |
| `0x43` | `0x1002a070` | `IOCC_AM_OTA_GET_APPMGR_INSTALL_ERROR` | **Yes** (`AppOTAMgmt.appMgrInstallationError`) | Returns last install error `uint32` |
| `0x44` | `0x10029ff8` | `IOCC_AM_OTA_GET_APPMGR_REMAINING_FLASH` | **Yes** (`AppOTAMgmt.appTotalFlashLeft`) | Returns remaining app flash quota `uint32` |
| `0x45` | `0x1002a19c` | *(label; no firmware name)* `OTA_START_UPDATE` | **Yes** (`AppOTAMgmt.startOTAUpdate`) | Triggers signed OTA scan/install |
| `0x100` | `0x1002a374` | *(label; no firmware name)* `DIAG_SOFTWARE_INVENTORY` | No (Diag) | Returns 100-byte (`0x64`) UDS software inventory (`AppSWI` table) |
| `0x101`–`0x102` | `0x1002a368` / `0x1002a350` | `IOCC_AM_DIAG_*` | No (Diag) | Diagnostic app queries/reset |
| `0x10000` | `0x1002a1f4` | `IOCC_AM_DIAG_UPDATE_CONFIGURATION` | No (Diag) | Diagnostic configuration update (334-byte check) |

### Key Negative Finding: No Dynamic Registration IOCTL (**CONFIRMED**)
Every single valid `dwCode` in `DAM_IOControl` is accounted for above. There is **no IOCTL to register an application dynamically in RAM without persistent registry entries**. `CVTOAPPMANAGERDRV.DLL` populates its 64-slot internal list (`APP:MON:LIST`) in only two ways:
1. At boot inside `dam_initThread` → `APP:MON:LIST:init` (`0x1003ddd0`), reading `HKLM\Applications` + `HKLM\Application_Manifests`.
2. During a signed package scan (`USBScan` / `OTAScan` / `PLAScan`) via `addExternalToAppList` (`0x1003cedc`), which enforces RSA-1024/SHA-1 signature verification (`checkSignatureWithInternalPubKey` / `checkSignatureWithSWLPubKey`).

*(Note: `CVTOCONSOLEHMI.EXE` (119 KB) is a Continental engineering console frontend/test harness referencing `\Applications\app_export_1.REG` and `\Applications\AppsRegSave_1.REG` with the same `APP:UTIL:MANRDR` / `APP:REG` serializer library. It is not launched in normal boot.)*

---

## 2. Actual Runtime Effects of `AppSWI`, `AppBIPID`, and `ConflictingApps` (**CONFIRMED**)

Disassembly of `CVTOAPPMANAGERDRV.DLL` resolves the exact runtime semantics of all three binary properties:

| Property | Binary Layout | Runtime Consumers in `CVTOAPPMANAGERDRV.DLL` | Actual Functional Effect |
|---|---|---|---|
| **`AppSWI`** | **3 raw ASCII bytes** (`+0x52`, e.g., `a35`, `u08`) | `DIAG_SOFTWARE_INVENTORY` (`0x1002a374`, log `"name=%ls SWI=%x:%x:%x"`), `APP:REG:convertLUMDataToBuffer`, `getAppLumValues` | Reported in UDS diagnostic software inventory (`0x100`) and stored inside the 16-byte `HKLM\LUM` record. Must be unique per app so diagnostic/LUM tables do not collide. |
| **`AppBIPID`** | **18 raw ASCII bytes** (`+0x55`, null-padded, e.g., `"UConnect\0..."`) | `MANRDR:convertFromStringToBIPID`, `getAppProperties` (`memcpy_s`) | Stored as metadata identifier (`BIP` = Binary/Build Identification Package) in the manifest struct and returned via `getAppProperties`; not checked during shortcut generation (`getAppSCList`) or process launch (`performStartApp`). |
| **`ConflictingApps`** | **320 bytes = 5 × 64-byte (`wchar_t[32]`) `AppName` slots** (`+0x160`) | **`APP:MON:LIST:checkConflicts` (`0x1003b1d4`–`0x1003b344`)** | Loops `r4 = 0..4` (`add r0, r5, r4, lsl #6`) comparing each non-empty slot against other installed apps' `AppName` via `wcscmp` (`0x10060910`). On match, logs `"appId %d is on appId %d blacklist"` and sets conflict flag **`0x800`**. Additionally (`0x1003b264`), any two apps with `Category/Type == 0xFE` or `0xFF` (UpdateManager) conflict automatically (`"both are UpdateManagers"`). All-zero 320 B means no conflicts. |

---

## 3. Enabling, Disabling, Hiding, Resource Gating, and Removal (**CONFIRMED**)

- **Resource-Budget Gate (`0x1003b0e0`–`0x1003b1c8`):** Iterates over all 64 slots (`cmp r6, #0x40`). For installed apps (`+0x2bc & 0x08`) in runnable states (`+0x2b8 == 8 || 0x10`):
  - Compares `RequiredRAM` (`[entry+0x2b4]`) against remaining RAM budget (`[list+0x124]`): if exceeded, sets bit **`0x2000`**; otherwise clears it.
  - Compares `RequiredMIPS` (`[entry+0x2a8]`) against remaining MIPS budget (`[list+0x12d]`): if exceeded, sets bit **`0x4000`**; otherwise clears it.
  - Setting `RequiredRAM = 1, RequiredFlash = 1, RequiredMIPS = 1` (like `EMEA_Config.amf`) guarantees custom apps never trip resource-exhaustion locks.
- **Visibility & Launch Controls:**
  - `EntryVisibleByUser = 1` controls visibility in the AppManager app list; `AppSCPosition ∈ {1..5}` controls presence in `getAppSCList()` (`AppSCButton1..5`).
  - `StartableByUser = 1` / `StoppableByUser = 1` govern whether HMI allows manual start/stop.
  - `StartAllowedWhileCarInMotion = 1` determines whether HMI greys out the shortcut (`_SCD.png`) when vehicle speed exceeds the motion threshold (**STRONG** — exact HMI greyout hook uses `AppSCButtonN` disabled icon `_SCD.png`).
  - `RunstateOnShutdown`: controls whether AppManager saves running state across ignition cycles; set to **`0`** alongside **`AutoStart = 0`** so the custom app never auto-launches at boot.
- **Removal & Refresh Behavior:**
  - `HS_VP2HMI.DLL` caches the shortcut list queried via `DAM1:` IOCTL `0x18` (`getAppSCList`) and refreshes when `DAM1:` notifies registered front ends (`IOCC_AM_REGISTER_FE`) of app list state changes (install/deinstall/reboot).
  - Because `dam_initThread` (`0x100283cc`) skips importing `\Applications\AppsRegSave_*.reg` whenever `HKLM\Applications` already exists, removing a manually registered app requires **both** deleting its live `HKLM\Applications\<AppName>` + `HKLM\Application_Manifests\<AppName>` subkeys **and** restoring the `.reg` files (plus removing `\Applications\<AppName>\`), followed by an ignition cycle (**CONFIRMED**).

---

## 4. Relationship Between Registry Subtrees & Multi-App Coexistence

| Subtree | Persistence File | Owner / Role | Status |
|---|---|---|---|
| `HKLM\Applications\<AppName>` | `\Applications\AppsRegSave_1.reg` | Master installed-app index; enumerated by `APP:MON:LIST:init` and `HS_VP2HMI` fallback (`getSCListFromRegistry`). Triggers automatic bit `0x08` at `0x1003bffc`. | **REQUIRED** (**CONFIRMED**) |
| `HKLM\Application_Manifests\<AppName>` | `\Applications\AppsRegSave_2.reg` | 28 typed manifest properties (`0x10067280`, serialized via `0x1002f358`). | **REQUIRED** (**CONFIRMED**) |
| `HKLM\LUM\<AppName>` | `\Applications\AppsLUM.reg` | 16-byte Lifecycle/Update Manager record (`CurState`, `LCState`, `SWI`, `appErr`). Not required for bit `0x08` (`0x1003bffc`). | **OPTIONAL** (**CONFIRMED**) |
| `HKLM\SETTINGS` | `\Applications\AppMgrSettings.reg` | Global AppManager state (do not edit). | **DO NOT MODIFY** (**CONFIRMED**) |
| `HKLM\SOFTWARE\Apps` | `\Applications\WceloadRegSave.reg` | Only exported by `exportToPersistency` (`0x1002dc28`); never read by `APP:MON:LIST:init`, `getAppSCList`, or `performStartApp`. | **NOT REQUIRED** (**CONFIRMED**) |

### Multi-App Coexistence & App-to-App Launch/Return (**STRONG**)
- **Multiple Custom Standalone Apps:** Supported up to the remaining free shortcut slots among **`AppSCButton1..5`** (`MAX_APPLICATIONS = 64` total installed, max **5** APPS-menu shortcut buttons, first-come per `AppSCPosition`). On Giulietta with Uconnect LIVE 5.18.2 on slot `1`, up to **4 independent custom shortcuts** (`AppSCButton2..5`) can theoretically coexist if slots `2..5` are unoccupied (**UNKNOWN** until live `\Applications\AppsRegSave_*.reg` is read).
- **App-to-App Launch & Return:**
  - Managed apps do **not** have a public `Continental.AppManagement` wrapper for `IOCC_AM_START_APP (0x10)` or `IOCC_AM_STOP_APP (0x11)`.
  - However, because `DAM1:` is an open stream driver without per-caller ACL checks in `DAM_IOControl` (`0x10028c9c`), a native P/Invoke to `DeviceIoControl("DAM1:", 0x10, &appId, ...)` could theoretically invoke `IOCC_AM_START_APP` (**INFERRED / UNTESTED — NOT recommended** due to HMI front-end state synchronization).
  - The proven, factory-supported app-to-app communication mechanism is **Windows CE Point-to-Point Message Queues (`P2PMessageQueue`)**, used in production between `UConnectApp.exe` ↔ `UpdateManager.exe` (`UConnect.UpdateSvc.dll`) and `UConnectApp.exe` ↔ TomTom (`PLUG_NavigatorManager`) (**CONFIRMED**).
  - Return to the factory APPS menu occurs cleanly via `ApplicationManager.ReleaseFocus()` (hardware **Back** / close button), which transitions `HS_VP2HMI.DLL` back to `MorePlusAppMgrMain` without terminating background processes (**CONFIRMED**).

---

## 5. Exact Standalone Registration Spec: Required vs. Optional vs. Assumptions

| Category | Item | Requirement | Evidence |
|---|---|---|---|
| **Required (Files)** | `\Applications\<AppName>\PROG\<AppName>.exe` | Exact name match (`L"%s\\%s\\PROG\\%s"`, `L"%s.exe"`) | **CONFIRMED** |
| **Required (Icons)** | `<AppName>.png` (`32×32`), `<AppName>_SC.png` (`100×30`), `<AppName>_SCD.png` (`100×30`), 8-bit RGBA PNG | Loaded by `HS_VP2HMI.DLL` via `hs_ImageDecoder.dll` | **CONFIRMED** |
| **Required (Registry)** | `HKLM\Applications\<AppName>` + `HKLM\Application_Manifests\<AppName>` (all 28 properties, exact typo `RequiredCoutryCode`, unique `AppID`, unique 3-B `AppSWI`, free `AppSCPosition` in `2..5`, `AutoStart=0`, `RunstateOnShutdown=0`, `ExtendedInit=0`, `RequiredRAM/Flash/MIPS=1`, 320 zero B `ConflictingApps`) | `0x1002f358`, `0x1003bffc`, `0x1003b1d4` | **CONFIRMED** (exact value names under `HKLM\Applications\<AppName>` **UNKNOWN** until live `.reg` dump) |
| **Required (Runtime)** | `ApplicationManager.GetAppHWnd()` → `ApplicationMgr.RegisterToAppManager("<AppName>", hwnd)` → `RegisterAppWndProc` handling `WM_APPMGR_STOP_APP (0x0604)` → `Application.Run(DefaultScreen)` → `DeregisterFromAppManager` | `UpdateManager.exe::Program::Main` | **CONFIRMED** |
| **Optional (Runtime)** | `AppLifecycle.RegisterWatchdog` / `RefreshWatchdog` / `DeregisterWatchdog`; `ApplicationMgr.InitDone` (only needed if `ExtendedInit > 0`); `HKLM\LUM` entry | `UpdateManager.exe` omits watchdog & `InitDone`; `0x1003bffc` sets bit `0x08` without LUM | **CONFIRMED** |
| **Unproven Assumption** | WinCE 6.0 `CreateProcessW` allows unsigned `.exe` execution from `\Applications\` | `OEMCertifyModule`/`LVMOD` absent in `image_0019.bin`, but that is weak evidence (a release kernel need not contain those names); never tested on the unit | **UNKNOWN (Device)** |
| **Unproven Assumption** | Shortcut slots `2..5` are completely free on the owner's Giulietta | Uconnect LIVE uses slot `1`; live `\Applications\AppsRegSave_*.reg` not yet read | **UNKNOWN (Device)** |
