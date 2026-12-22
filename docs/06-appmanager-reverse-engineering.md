# 06 — AppManager reverse engineering: top-level VP2 APPS menu (12.00.24.01)

> **Evidence note (review 2026-12-22):** this is offline research. Unless a line says *Device*, *DEVICE* or *VERIFIED*, read
> "CONFIRMED" and "STRONG" here as **STATIC** (found in the code), not as behaviour seen on the unit. "SAFE" and "PROVEN" are not
> hardware test results either. Current truth: [24 §0](24-evidence-and-unknowns.md).

*Created 2026-12-21. Static, read-only analysis only. No device contact, no registry writes, no standalone test executable, no patches.*

This document traces how the factory VP2 **APPS** screen (`MorePlusAppMgrMain`) discovers, lists, and launches standalone
Windows CE applications via **AppManager** (`CVTOAPPMANAGERDRV.DLL`). **This is completely separate from the Uconnect LIVE
plugin loader** (`UConnectApp.exe` → `PROG\PLUG_*`, [02-plugin-guide.md](02-plugin-guide.md)).

## Confidence legend

| Tag | Meaning |
|---|---|
| **Confirmed** | Directly verified in the 12.00.24.01 binary disassembly (ARM), ECMA-335/IL metadata, `.amf`/`.xml` file, or read-only device listing |
| **Strongly supported** | Directly indicated by multiple strings/offsets/tables, but one detail (e.g. switch branch or struct layout) was not traced end-to-end |
| **Hypothesis** | Plausible reading or runtime inference; not yet proved statically or on the unit |

External binaries analysed (all kept **outside** the repo in `~/research/vp2/dl/`):
- `CVTOAPPMANAGERDRV.DLL` (449,024 B, ARM CE stream driver; exports `DAM_Close`, `DAM_Deinit`, `DAM_IOControl`, `DAM_Init`, `DAM_Open`)
- `CVTOAPPMGRFENATIVE.DLL` (17,408 B, ARM native wrapper opening `DAM1:`)
- `HS_VP2HMI.DLL` (5,221,888 B, ARM factory HMI containing `MorePlusAppMgrMain` and `AppMgrCon`)
- `GAC_CONTINENTAL.APPMANAGEMENT_V1_0_0_0_CNEUTRAL_1.DLL` (`Continental.AppManagement 1.0.0.0`, CF 3.5)
- `GAC_CONTINENTAL.APPMANAGEMENT.OTA_V1_0_0_0_CNEUTRAL_1.DLL` (`Continental.AppManagement.OTA 1.0.0.0`, CF 3.5)
- `UConnectApp.exe` (5.18.2, managed host) and `preloaded12/UConnectApp.amf`, `UpdateManager.amf`, `EMEA_Config.amf`

---

## Executive verdict

**A standalone AppManager application is technically feasible in the 12.00.24.01 design, without patching `HS_VP2HMI.DLL` or
`UConnectApp.exe` — but it is NOT yet verified at runtime and carries significantly higher recovery risk than `PLUG_*` plugins.**

| Question | Answer | Confidence |
|---|---|---|
| Can a Uconnect LIVE `PLUG_*` plugin appear directly in the factory APPS menu? | **No.** `UConnectApp.exe` / `UConnect.Utility.dll` expose no shortcut key, API, or `AppSC*` bridge. | Confirmed |
| Are RSA/SHA-1 signature checks run during boot-time registry load or app launch? | **No.** In `CVTOAPPMANAGERDRV.DLL`, `checkPubkey` / `checkSignature*` are called **only** by `USBScan`, `OTAScan`, and `PLAScan`. | Confirmed |
| Does the factory APPS menu support up to 5 top-level shortcuts? | **Yes.** `AppSCButton1`–`AppSCButton5`; `getAppSCList()` hard-caps shortcuts at **5** (`cmp #5`), positions `1..5`, one app per slot. | Confirmed |
| Does AppManager support launching a manually registered CE `.exe`? | **Likely yes** via `HKLM\Applications` + `HKLM\Application_Manifests` (persisted in `AppsRegSave_1.reg` / `AppsRegSave_2.reg`) and `\Applications\<AppName>\PROG\<AppName>.exe`. | Strongly supported (untested; binary struct layouts for `AppLabel`/`AppSCLabel`/`AppSWI`/`AppBIPID` not yet read from a live export) |
| Is modifying the registry allowed under current project rules? | **No.** [01-status.md](01-status.md) rule #5 limits writes to `\Applications\UConnectApp\PROG\PLUG_Hello*`. A separate explicit owner decision is required. | Confirmed |

---

## 1. The APPS menu path (`MorePlusAppMgrMain` → `CreateProcess`)

### 1.1 Menu screen and shortcut slots

- **Evidence:** `HS_VP2HMI.DLL` strings and ARM disassembly:
  - Screen tokens: `<(MorePlusAppMgrMain)` / `>(MorePlusAppMgrMain)`, event `[SYS]evSkMorePlusApps`.
  - Button names constructed at `0x103e06c4`–`0x103e074c`: **`AppSCButton1`**, **`AppSCButton2`**, **`AppSCButton3`**, **`AppSCButton4`**, **`AppSCButton5`**.
  - `AppMgrCon` log at `0x1021a300`–`0x1021a368`: calls `IcvtoAppMgrHMICtrl::getAppSCList()`, logs `HS_GUI:%s@%d:APPSC label='%ws' id=%d position=%d icon='%ws'`.
- **Proves:** The factory APPS screen has 5 shortcut button slots (`AppSCButton1..5`) populated via `IcvtoAppMgrHMICtrl::getAppSCList()`.
- **Does not prove:** Which slots (1–5) are currently occupied or visible on the owner's Giulietta, or exact icon pixel dimensions expected by `AppSCButton*`.
- **Confidence:** **Confirmed**.

### 1.2 `getAppSCList()` — backend and registry fallback

- **Evidence:**
  1. `HS_VP2HMI.DLL` `0x10273418`–`0x102735d0` (`getAppSCList`):
     - Allocates a **`0x15a4`-byte** (5,540 B) buffer (`mov r4, #0x1500; orr r0, r4, #0xa4`).
     - If the backend connection check (`0x1027a128`) returns `1`: logs `"APP:FRONT:NATIVE:HMIFE:getAppSCList: getting shortcuts from backend"` and sends IOCTL command **`0x18`** (`mov r1, #0x18`) to the AppManager driver (`DAM1:`).
     - Otherwise: logs `"APP:FRONT:NATIVE:HMIFE:getAppSCList: getting shortcuts from registry"`, calls `getSCListFromRegistry` (`0x10273184`), which opens **`HKEY_LOCAL_MACHINE\Applications`** (`0x80000002`), enumerates subkeys, and calls `getSCLabelAndPositionFromRegistry` (`0x10272aa0`–`0x10272bc8`).
     - `getSCLabelAndPositionFromRegistry` reads manifest property indices **`0x17` (`AppSCLabel`, table index 23)** and **`0x18` (`AppSCPosition`, table index 24)** (matching the 0-based table at `0x10067280` — see §2.2).
  2. `CVTOAPPMANAGERDRV.DLL` `0x10039e48`–`0x1003a040` (`APP:MON:LIST:getAppSCList`):
     - Iterates installed apps (list size cap `MAX_APPLICATIONS = 64` at `0x10038874: cmp r4, #0x40; bhs`).
     - Requires non-null entry and extended properties (`[r4, #0xc]` and `[r4, #0x134]`).
     - Reads `appSCPosition` byte at `[ext, #0x238]`: if `> 5`, logs `defines a label position > 5 (%d)! Ignoring.` and skips (`cmp lr, #5; bls`).
     - Requires lifecycle state bit **`0x08`** set at `[entry, #0x2bc]` (`tst r3, #8`). At `0x1003bffc`, `0x08` is written as the state for an already-installed entry (whereas `0x01` is used otherwise), and `0x1003e2b0` ORs LUM `LCState` into `+0x2bc`.
     - Requires `appSCPosition != 0`.
     - Maintains a 5-byte occupied array (`sp+0x1c..sp+0x20`): if slot `pos-1` is already taken (`ldrb r3, [sb, #-1]; cmp r3, #0; bne`), the second app is skipped.
     - Packs each accepted entry into a **`0x454`-byte** (1,108 B) record (5 × 1,108 = 5,540 = `0x15a4`!):
       - `+0x000`: `uint16 appId`
       - `+0x002`: `uint8 appSCPosition` (1–5)
       - `+0x004`: `wchar_t appSCLabel[32]` (`0x20` chars max copied from `[ext, #0x23a]`)
       - `+0x044`: `wchar_t appSCIcon[260]` (`0x104` chars copied from `[ext, #0x27a]`)
       - `+0x24c`: `wchar_t appSCDisabledIcon[260]` (`0x104` chars copied from `[ext, #0x482]`)
     - Hard-stops at 5 shortcuts (`APP:MON:LIST: getAppSCList: Max number of shortcuts (%d) reached`).
- **Proves:** Exact shortcut limit (5), slot range (1–5), first-come collision rule, exact struct layout (`0x454` B × 5 = `0x15a4` B), exact state bit requirement (`+0x2bc & 0x08`), and that `HS_VP2HMI.DLL` can read shortcut metadata directly from `HKLM\Applications` / manifests as fallback.
- **Does not prove:** The exact sorting order when iterating app indices, or whether `EntryVisibleByUser` is checked earlier when populating the list or only in the full app list screen.
- **Confidence:** **Confirmed** (code layout, bounds, struct sizes, and bit `0x08`); **Strongly supported** (exact semantic label of bit `0x08` as "installed").

### 1.3 `startApplication()` and `CreateProcess` launch path

- **Evidence:**
  - `HS_VP2HMI.DLL` `0x1021a50c`–`0x1021a550`: `AppMgrCon` calls `IcvtoAppMgrHMICtrl::startApplication()`, logging `APP:FRONT:NATIVE:HMIFE:startApplication: OK` (`0x10271954`) on success.
  - `CVTOAPPMANAGERDRV.DLL` `IOCC_AM_START_APP` → `performStartApp` (`0x100425c4`–`0x10042b74`):
    - Formats executable path using `0x100673f8` (`L"%s\\%s\\PROG\\%s"`) with `0x100673fc` (`L"\Applications"`), `<AppName>`, and `<AppName>.exe` (matching `L"%s.exe"` string at `0x1001bc5a`).
    - Logs `"APP:MON:CMD:performStartApp: Starting %ls"`.
    - Calls `createAppProcess` (`0x1003ee80`–`0x1003f0dc`), which sets the command-line string to **`L"AUTO"`** if `fIsAutoStart == 1` or **`L"MANUAL"`** otherwise (`0x1003ef18`–`0x1003ef24`).
    - Calls stub `0x10060aa0` → `COREDLL.dll!#493` (`CreateProcessW` on WinCE — see note below) with `lpApplicationName = exePath`, `lpCommandLine = L"AUTO" | L"MANUAL"`, `dwCreationFlags = 0`, `lpCurrentDirectory = NULL`.
    - Registers the process handle with the Resource Monitor vtable (`[r6, #0x88]+0x18`), logging error if that fails (does not abort start).
    - Starts a start-timeout timer: `timeout_ms = StartTimeout * 1000` (`0x10042a0c: mov r2, #0x3e8; mul r6, r3, r2`), logging `"APP:MON:CMD:performStartApp: SetTimer for appId: %d, timeout: %d ms"`.
    - On `CreateProcess` failure: logs `"APP:MON:CMD: performStartApp: createProcess failed for app: %d"`.
- **Proves:** Exact executable path convention (`\Applications\<AppName>\PROG\<AppName>.exe`), exact command line (`AUTO` or `MANUAL`), and that `StartTimeout` is in **seconds** multiplied by 1,000.
- **Does not prove:** That `COREDLL.dll!#493` was looked up in a WinCE SDK ordinal table in this session (inferred from the exact 10-argument call signature at `0x1003ef40`–`0x1003ef80` and the `createProcess failed` error log). Also not proven whether `performStartApp` checks `StartableByUser` when `fIsAutoStart == 0` (string `"APP:MON:CMD: requestStartApp: appId: %d not startable by user!"` confirms `requestStartApp` does check it).
- **Confidence:** **Confirmed** (path format, `AUTO`/`MANUAL` args, `StartTimeout * 1000`, no signature check); **Strongly supported** (`COREDLL!#493` = `CreateProcessW`).

### 1.4 AppManager registration & lifecycle (`RegisterToAppManager`, `InitDone`, watchdog)

- **Evidence:**
  - `CVTOAPPMGRFENATIVE.DLL` opens device **`DAM1:`** (UTF-16 string verified) and exports:
    `RegisterToAppManager`, `DeregisterFromAppManager`, `InitDone`, `RegisterWatchdog`, `DeregisterWatchdog`, `RefreshWatchdog`, `RegisterLifecycleStateNotification`, `GetPowerState`, `GetClampState`, `GetSupplyState`, `GetThermalState`, `SetKeyOffDelay`, `GetAppListCount`, `GetAppListStates`, `GetAppMgrInstallationError`, `GetAppMgrState`, `GetTotalFlashLeft`, `StartOTAUpdate`.
  - `CVTOAPPMANAGERDRV.DLL` `RegisterToAppManager` handler (`0x100447c8`–`0x10044ccc`):
    - Looks up `appId` by `appName` (`0x10037ba0`). If not found, logs `"APP:MON:CMD: RegisterToAppManager: no id for app name: %ls"` and fails.
    - Logs `"APP:MON:CMD:registerActiveApp: appId: %d, hWnd: %p, name: %ls"`.
    - Requires the app to be in state `1` (starting, `cmp r3, #1; bne`) — else logs `"invalid state: %d"`.
    - Stops the `StartTimeout` timer (`0x10060a80`).
    - If `ExtendedInit` > 0, sets an extended-init timer (`"Set extended init timer. appId %d, timeout: %d ms"`); otherwise logs `"No extended init set for appId %d. Continueing with appId %d"`.
    - Distinguishes manual vs auto start (`"manual start"` / `"finalize start sequence"`).
  - `requestInitDone` (`0x10041748`–`0x10041784`):
    - Matches `appId` from `hWnd`, stops the extended-init timer, and if another `autoStart` app is waiting in the queue, starts it (`"Starting appId %d after initDone of appId %d"`).
  - **Timeouts and retry caps (Confirmed at `0x10043238`–`0x10043300`, `0x1004413c`–`0x10044178`):**
    - On start timeout: terminates the process (`performStartAppTimeout: terminating process for appId: %d`) and retries **up to 3 times** (`cmp r0, #3; bhs` → `"Max start retries reached for appId: %d"`).
    - On watchdog timeout: terminates the process (`performWatchdogTimeout: terminating process for appId: %d`) and restarts if retry check (`0x1003e82c`) allows, else logs `"Max watchdog retries reached for appId: %d"`.
- **Proves:** Exact handshake AppManager enforces on every launched app, exact retry cap (3) for start timeouts, and that **`appName` must match a registered AppManager entry**.
- **Does not prove:** Exact watchdog retry count inside `0x1003e82c`, exact units of `ExtendedInit` (logged as `ms` after conversion; `UConnectApp.amf` sets `255`), or whether an app that never calls `RegisterWatchdog` is immune to watchdog kills.
- **Confidence:** **Confirmed**.

---

## 2. Registration data, registry schema, and persistence files

### 2.1 Registry subtrees and persisted files

Directly decoded from `CVTOAPPMANAGERDRV.DLL` `WinRegPers::exportToPersistency` (`0x1002dbc0`–`0x1002dc88`) and pointer table at `0x10067268`:

| Bitmask | Registry Subtree | Persisted File on Unit |
|---|---|---|
| `0x01` | `HKEY_LOCAL_MACHINE\Applications` | `\Applications\AppsRegSave_1.reg` |
| `0x10` | `HKEY_LOCAL_MACHINE\Application_Manifests` | `\Applications\AppsRegSave_2.reg` |
| `0x02` | `HKEY_LOCAL_MACHINE\SOFTWARE\Apps` | `\Applications\WceloadRegSave.reg` |
| `0x04` | `HKEY_LOCAL_MACHINE\LUM` | `\Applications\AppsLUM.reg` |
| `0x08` | `HKEY_LOCAL_MACHINE\SETTINGS` | `\Applications\AppMgrSettings.reg` |

- **Evidence:** ARM disassembly at `0x1002dbe4`–`0x1002dc6c` + pointer table `0x10067268`. Pre-LIVE device listing [L2_APPS.TXT](assets/helloapp-s2/L2_APPS.TXT) showed `AppsRegSave_1.reg`, `AppsLUM.reg`, and `AppMgrSettings.reg` all existed at **0 bytes** before Uconnect LIVE was installed.
- **Note on format:** `CVTOAPPMANAGERDRV.DLL` contains `ssw_import_registry_file` / `ssw_export_registry_file` strings (`%s"="%s"`, `%s"=dword:%08x`, `%s"=hex:\`, etc.) — i.e., standard text `.reg`-style format.
- **Proves:** Exact 1-to-1 mapping between all five persistence files and all five HKLM subtrees.
- **Does not prove:** Exact contents of those files on the owner's unit **after** Uconnect LIVE 5.18.2 was installed (they have not been read yet), nor whether `AppsRegSave_2.reg` is now present and non-empty.
- **Confidence:** **Confirmed** (mapping table); **Strongly supported** (text `.reg` format).

### 2.2 Complete `HKLM\Application_Manifests` property descriptor table

Directly dumped from `CVTOAPPMANAGERDRV.DLL` at `0x10067280`–`0x100673cc` (12 bytes per entry: `(type_code, value_name, buffer_size_bytes)`):

| Idx | Value Name (exact UTF-16) | Code | Buffer Size (B) | Corresponding `.amf` Key | `UConnectApp.amf` Value |
|---:|---|---:|---:|---|---|
| 0 | `AppID` | `4` | 4 | *(assigned by AppManager)* | — |
| 1 | `AppSWI` | `3` | 12 | `appSWI` | `a35` |
| 2 | `AppBIPID` | `3` | 72 | `appBIPID` | `UConnect` |
| 3 | `Version` | `4` | 4 | `appVersion` | `05182` |
| 4 | `RequiredFirmware` | `1` | 24 | `requiredFirmware` | `8.0.44.1` |
| 5 | `RequiredManufacturer` | `1` | 10 | `requiredManufacturer` | `FGA` |
| 6 | `RequiredBrand` | `1` | 30 | `requiredBrand` | `*` |
| 7 | `RequiredCarline` | `1` | 30 | `requiredCarline` | `*` |
| 8 | **`RequiredCoutryCode`** *(typo in firmware!)* | `1` | 120 | `requiredCountryCode` | `*` |
| 9 | `InstallByUser` | `4` | 4 | `installByUser` | *(absent)* |
| 10 | `DeinstallByUser` | `4` | 4 | `deinstallByUser` | `false` |
| 11 | `AutoStart` | `4` | 4 | `autoStart` | `true` |
| 12 | `StartableByUser` | `4` | 4 | `startableByUser` | `true` |
| 13 | `StoppableByUser` | `4` | 4 | `stoppableByUser` | `false` |
| 14 | `StartAllowedWhileCarInMotion` | `4` | 4 | `startAllowedWhileCarInMotion` | `true` |
| 15 | `EntryVisibleByUser` | `4` | 4 | `entryVisibleByUser` | `true` |
| 16 | `RunstateOnShutdown` | `4` | 4 | `runstateOnShutdown` | *(absent)* |
| 17 | `RequiredRAM` | `4` | 4 | `requiredRAM` | `19000` |
| 18 | `RequiredFlash` | `4` | 4 | `requiredFlash` | `10000` |
| 19 | `RequiredMIPS` | `4` | 4 | `requiredMIPS` | `19` |
| 20 | `ConflictingApps` | `3` | 640 | `appConflictInstall` | *(absent)* |
| 21 | `AppLabel` | `3` | 12,040 | `appLabel` | `99 : "Uconnect LIVE"` |
| 22 | `CategoryID` | `4` | 4 | `appCategoryID` | `1` |
| 23 | `AppSCLabel` | `3` | 1,160 | `appSCLabel` | `99 : ""` |
| 24 | `AppSCPosition` | `4` | 4 | `appSCPosition` | `1` |
| 25 | `AutoStartPriority` | `4` | 4 | `autoStartPriority` | `50` |
| 26 | `StartTimeout` | `4` | 4 | `startTimeout` | `120` |
| 27 | `ExtendedInit` | `4` | 4 | `extendedInit` | `255` |

> **Table-index note:** `HS_VP2HMI.DLL` `getSCLabelAndPositionFromRegistry` passes indices `0x17` (23 = `AppSCLabel`) and `0x18` (24 = `AppSCPosition`), which matches the table index above exactly. Note also the firmware typo **`RequiredCoutryCode`** (missing `n`).
>
> **Property serializer (`0x1002f324`, Confirmed):** `0x1002f324` is a **28-entry ARM jump table** (`cmp r3, #0x1b; bhi`) dispatching on manifest index `0..27` to convert each struct field into a byte buffer. `writeAppProperties` (`0x1002fd1c`–`0x1002fdf0`) then calls `RegSetValueEx` (`0x100351f8`) with `dwType = [table_entry + 0]` (`1` = `REG_SZ`, `3` = `REG_BINARY`, `4` = `REG_DWORD`) and `lpValueName = [table_entry + 4]`. Helper `0x1002e300` serializes fixed arrays: `AppSWI` (3 × 4 B = 12 B), `AppBIPID` (18 × 4 B = 72 B), `ConflictingApps` (320 × 2 B = 640 B). *Later disassembly gives serialised sizes of 3, 18 and 320 B ([25](25-standalone-app-implementation-spec.md) §4.3); 12/72/640 are the table's buffer sizes. Only a live `.reg` can settle it.*
>
> **`AppLabel` and `AppSCLabel` binary format (`0x100344f8` size calc + `0x10034b50`–`0x10034cc0` serializer, Confirmed):**
> ```text
> uint8   entryCount                  // byte 0: number of language entries
> repeat entryCount times:
>   uint8   langId                    // e.g. 99 (0x63) default/fallback
>   utf16z  labelText                 // null-terminated UTF-16LE, max 32 chars
>   uint8   phoneticCount             // 0..10 (setAppLabelValue checks cmp #0xa at 0x10051590 / 0x10051678)
>   repeat phoneticCount times:
>     utf16z  phoneticText            // null-terminated UTF-16LE, max 32 chars
> ```
> Size check matches byte-for-byte: `langId` + `utf16z` = `(wcslen + 1) * 2 + 1` (`0x1003455c`), `phoneticCount` = `+1` (`0x100345bc`), each `phoneticText` = `(wcslen + 1) * 2` (`0x100345a0`).
>
> **Still unresolved:** exact internal struct contents of `AppSWI` (12 B), `AppBIPID` (72 B), and `ConflictingApps` (640 B), and the live values written on the unit after LIVE 5.18.2 was installed. Reading `\Applications\AppsRegSave_1.reg` / `AppsRegSave_2.reg` (read-only) would show real factory bytes directly.

### 2.3 Old vs new registry scheme

- `CVTOAPPMANAGERDRV.DLL` has `getManifestKey` / `deleteAppManifestValues` and `OldScheme` fallbacks (`OpenKey[%ls] failed err=%d Trying old scheme`), plus `checkAndDeleteOldSchemeManifests`.
- Subkey under `HKLM\Applications` is `<AppName>` (confirmed by `HS_VP2HMI.DLL` `getSCListFromRegistry`: `HKEY_LOCAL_MACHINE\Applications\%ls`); `HKLM\Application_Manifests` holds manifest properties in the newer scheme (table `0x100673d0` = `L"Applications"`, `0x100673d4` = `L"Application_Manifests"`).
- **`HKLM\SOFTWARE\Apps` requirement (`WceloadRegSave.reg`):**
  - In `CVTOAPPMANAGERDRV.DLL`, ASCII `HKEY_LOCAL_MACHINE\SOFTWARE\Apps` (`0x10006a24`) has **only one code reference**: `0x1002dc28` inside `WinRegPers::exportToPersistency` (bitmask `0x02` → `Applications\WceloadRegSave.reg`).
  - UTF-16 `L"Software\\Apps"` (`0x10017208`, pointer `0x1006745c`) has **zero** direct PC-relative LDR references in `.text` (table entry only; not referenced by `APP:MON:LIST:init`, `getAppSCList()`, or `performStartApp()`).
  - In `HS_VP2HMI.DLL`, `Applications\WceloadRegSave.reg` appears only in the shared `WinRegPers` pointer table (`0x104558cc`).
  - **Assessment:** `HKLM\SOFTWARE\Apps` is **not required** for AppManager to list or launch an already-registered application; it is WinCE's `wceload` CAB install/uninstall database, persisted for completeness.
- **Confidence:** **Confirmed** (`0x1002dc28` and absence of `SOFTWARE\Apps` in `APP:MON:LIST:init`/`getAppSCList`/`performStartApp`); **Strongly supported** (exact runtime independence from `wceload` entries — still untested on device).

### 2.4 Icons, labels, paths, and manifest properties

- **Icon paths** (format strings in `CVTOAPPMANAGERDRV.DLL`):
  - `\Applications\<AppName>\PROG\<AppName>.png`
  - `\Applications\<AppName>\PROG\<AppName>_SC.png` (enabled shortcut icon)
  - `\Applications\<AppName>\PROG\<AppName>_SCD.png` (disabled shortcut icon)
- **Verified sizes from `UConnectApp.CAB`:** `UConnectApp.png` (643 B), `UConnectApp_SC.png` (2,415 B), `UConnectApp_SCD.png` (2,670 B) — pixel dimensions were not re-measured in this pass.
- **Executable path:** `\Applications\<AppName>\PROG\<AppName>.exe` (confirmed from `%s\%s\PROG\%s` + `%s.exe`).
- **Shortcut label:** `appSCLabel` (e.g. `UConnectApp.amf` has `99 : ""` — language ID `99` = fallback/default, empty string).
- **Position:** `appSCPosition` `1..5` (`0` = no shortcut; `> 5` ignored; duplicate slot keeps first app found).
- **Visibility / startability / timeout:**
  - `EntryVisibleByUser` (`DWORD` 0/1) — shown in app list.
  - `StartableByUser` (`DWORD` 0/1) — checked by `requestStartApp`.
  - `StartAllowedWhileCarInMotion` (`DWORD` 0/1) — motion gate.
  - `AutoStart` / `AutoStartPriority` — `UConnectApp` is `true` / `50`; `UpdateManager` is `true` / `90`.
  - `StartTimeout` — seconds (multiplied by `1000` in `performStartApp`).
  - `ExtendedInit` — **seconds** (Confirmed at `0x10044b68`–`0x10044b70`: `bl 0x1003939c; mov r3, #0x3e8; muls r6, r0, r3` → `timeout_ms = ExtendedInit * 1000`, so `UConnectApp.amf`'s `255` = **255,000 ms**). When `ExtendedInit == 0` (`0x10044c14`–`0x10044c7c`), no extended-init timer is set; it logs `"No extended init set for appId %d. Continueing with appId %d"` and advances the autostart sequence directly (`0x10040920`, msg `0x621`).

---

## 3. Boot-time registry loading vs installer signature checks

This is the central architectural question. We traced the ARM call graph upward from every signature verification function in
`CVTOAPPMANAGERDRV.DLL` (`.pdata` + `BL` scan):

```
checkSignatureWithSWLPubKey (0x1004a908)
  └─ 0x1004af84 (inside 0x1004af1c..?)
checkSignatureWithInternalPubKey (0x1004a9bc)
  └─ checkPubkey (0x1004ac90..0x1004addc)
       └─ 0x1004af1c..0x1004af7c
            ├─ OTAScan::Scanner::workingThread (0x10049b80)
            ├─ PLAScan::Scanner::workingThread (0x1004b5f4)
            └─ USBScan::Scanner::buildApplicationList (0x1004c3e4)
```

Separately, the boot-time path is:

```
DAM_Init
  └─ dam_initThread (0x1002831c)
       └─ WinRegPers::importFromPersistency (0x1002dd60)  [imports the 5 .reg files]
            └─ APP:MON:LIST:init (0x1003ddd0..0x1003e594)
                 ├─ reads registry app properties + LUM
                 └─ checkEnvironment (0x10038204..0x10038350)
                      [checks firmware, manufacturer, brand, carline, country code]
```

And the launch path is:

```
IOCC_AM_START_APP
  └─ performStartApp (0x100425c4)
       └─ createAppProcess (0x1003ee80)
            └─ COREDLL!#493 (CreateProcessW)
```

| Path | Signature / RSA / SHA-1 check? | Environment check? | Evidence |
|---|---|---|---|
| USB / PLA / OTA install scanners | **Yes** (`FGA_public_key.DER`, `Sprint_public_key.DER`, `SWL_PUBKEY`, SHA-1 of CAB & icons) | Yes | **Confirmed** |
| Boot-time `dam_initThread` → `importFromPersistency` → `APP:MON:LIST:init` | **No** (no callers to `checkPubkey` / `checkSignature*`) | **Yes** (`checkEnvironment`: firmware, manufacturer, brand, carline, country code; failure sets error bits `0x2000`/`0x4000`) | **Confirmed** |
| Launch-time `performStartApp` → `createAppProcess` | **No** | No | **Confirmed** |

- **Import gate in `dam_initThread` (`0x100283cc`–`0x10028414`, Confirmed):**
  - Calls `registryKeyExists(HKLM, L"Applications")` (`0x1002f094` with `r0 = 0x80000002`, `r1 = L"Applications"`).
  - If `HKLM\Applications` **exists** (`r0 != 0`): logs `"APP:UDEV:DRVMANI:dam_initThread: Registry already imported"` and **skips** `importFromPersistency()`.
  - If `HKLM\Applications` **does not exist** (`r0 == 0`): logs `"APP:UDEV:DRVMANI:dam_initThread: Importing registry."` and calls `WinRegPers::importFromPersistency()` (`0x1002dd60`) to import the 5 `.reg` files.
  - **Consequence:** On a persistent hive-based registry where `HKLM\Applications` survives reboot, editing `.reg` files alone will **not** take effect at boot — `dam_initThread` only replays `.reg` files when `HKLM\Applications` is absent.
- **Does not prove:**
  - That WinCE itself (`COREDLL` / `filesys.exe` / OS loader policy) does not enforce Authenticode/module signing on arbitrary `.exe` files under `\Applications\` — **not checked in this pass** (though managed `Assembly.LoadFrom` for unsigned `Hello2App.dll` already runs on the unit, and `CMD.EXE` is a stock binary).
- **Confidence:** **Confirmed** (no AppManager signature checks on boot or launch; `HKLM\Applications` existence gate).

---

## 4. `Continental.AppManagement` API & `UConnectApp.exe` lifecycle

### 4.1 Managed API surface (`Continental.AppManagement 1.0.0.0`, GAC)

References: `mscorlib 3.5.0.0`, `Continental.General.Logger 1.0.0.0`. Every method P/Invokes `cvtoAppMgrFENative.dll`.

**`IApplicationMgr` / `ApplicationMgr`:**
```csharp
bool RegisterToAppManager(string appName, IntPtr hWnd);
bool DeregisterFromAppManager(IntPtr hWnd);
bool InitDone(IntPtr hWnd);
```

**`IAppLifecycle` / `AppLifecycle`:**
```csharp
bool RegisterWatchdog(IntPtr hWnd, ushort wdPeriod);
void DeregisterWatchdog(IntPtr hWnd);
void RefreshWatchdog(IntPtr hWnd);
void RegisterLifecycleStateNotification(IntPtr hWnd, LifecycleStateNotification stateNotification);
LifecyclePowerState GetPowerState(IntPtr hWnd);
LifecycleClampState GetClampState(IntPtr hWnd);
LifecycleSupplyState GetSupplyState(IntPtr hWnd);
LifecycleThermalState GetThermalState(IntPtr hWnd);
void SetKeyOffDelay(IntPtr hWnd, ushort additionalKeyOffDelay);
```

**Window messages (`WM_APP_MANAGEMENT`, inside `WM_DEF_VP2_SDK`):**
- `WM_APPMGR_POWER_STATUS = 0x0600` (1536)
- `WM_APPMGR_CLAMP_STATUS = 0x0601` (1537)
- `WM_APPMGR_SUPPLY_STATUS = 0x0602` (1538)
- `WM_APPMGR_THERMAL_STATUS = 0x0603` (1539)
- `WM_APPMGR_STOP_APP = 0x0604` (1540)
- `WM_APPMGR_LAST = 0x0627` (1575)

**Enums:** `LifecyclePowerState` (`SLEEP=0`, `SECURITY_CHECK=1`, `IDLE=2`, `FULL_OPERATIONAL=3`, …, `STANDBY=9`), `LifecycleClampState` (`UNKNOWN=0`, `INVALID=1`, `OFF=2`, `RADIO=3`, `ON=4`, `ENGINE_START=5`), `LifecycleSupplyState` (`NORMAL=4`, …), `LifecycleThermalState` (`NORMAL=6`, …), `LifecycleStateNotification` (`POWER_STATES=1`, `CLAMP_STATES=2`, `SUPPLY_STATES=4`, `THERMAL_STATES=8`).

### 4.2 `UConnectApp.exe` lifecycle sequence (Confirmed from IL)

1. `Program.Main`:
   - Attaches `AppDomain.CurrentDomain.UnhandledException`.
   - Calls **`ApplicationMgr.RegisterToAppManager("UConnectApp", ApplicationManager.GetAppHWnd())`**.
   - Sets `ApplicationManager.StartParameters` (from `args`) and `DefaultScreen`.
   - Calls `InitializationCompletionSteps()`:
     - In `PresenterController..ctor`: calls **`AppLifecycle.RegisterWatchdog(hWnd, 65535)`** (`0xFFFF` ms = 65.5 s) and starts a `System.Windows.Forms.Timer` with interval **`10000` ms** (10 s) calling `RefreshWatchdog(hWnd)`.
     - Registers `OnWindowsMessageReceived` via `ApplicationManager.RegisterAppWndProc`.
     - Builds UI, loads plugins, waits for `InitDoneManager.InitCompletedEvent`.
   - Calls `Application.Run(DefaultScreen)`.
2. `PresenterController.InitCompletedEventProc`:
   - Calls **`ApplicationMgr.InitDone(ApplicationManager.GetAppHWnd())`**.
3. `OnWindowsMessageReceived`:
   - Handles `WM_APPMGR_STOP_APP (0x0604)` → calls `CloseUCApp()`.
   - Logs power/clamp/supply/thermal status messages.
4. `MainViewScreenClosing` & exit:
   - Calls `AppLifecycle.DeregisterWatchdog(hWnd)`, stops/disposes the timer.
   - `Program.Main` calls `ApplicationManager.Deactivate()` and **`ApplicationMgr.DeregisterFromAppManager(hWnd)`**.

### 4.3 Minimum viable standalone EXE prototype (off-device compile check ONLY)

Verified off-device in `~/research/vp2/prototypes/StandaloneProbe/` (kept **outside** the repo; **not** installed or run on the unit):
- Compiled `StandaloneProbe.cs` with Mono `mcs -noconfig -nostdlib+ -target:winexe -optimize+` against the existing 12.00.24.01 assemblies (`phaseZ/refs/` + `GAC_CONTINENTAL.APPMANAGEMENT_V1_0_0_0_CNEUTRAL_1.DLL` + `GAC_CONTINENTAL.GENERAL.LOGGER_V1_0_0_0_CNEUTRAL_1.DLL`):
  - **0 warnings, 0 errors.** Output: `StandaloneProbe.exe` (**5,120 B**, SHA-256 `eb3170f44e74d462314a529321b2948ae0811f10ad629a90eb43104aea536f1a`, CLR `v2.0.50727`).
  - Verified references (`clr_meta.py`): `Continental.AppManagement 1.0.0.0`, `Continental.GUI 1.0.0.0`, `mscorlib`, `System`, `System.Drawing`, `System.Windows.Forms`, `Microsoft.WindowsCE.Forms` (all `3.5.0.0`).
- Lifecycle implemented using confirmed signatures (`Continental.GUI.ApplicationManager` + `Continental.AppManagement`):
  - `AppDomain.CurrentDomain.UnhandledException` handler.
  - `hwnd = ApplicationManager.GetAppHWnd()` → `ApplicationMgr.RegisterToAppManager(AppName, hwnd)`.
  - `ApplicationManager.StartParameters = args`, `DefaultScreen = new ProbeScreen()` (`Continental.GUI.Screen`), `RegisterAppWndProc(OnWndProc)`.
  - `AppLifecycle.RegisterWatchdog(hwnd, 65535)` + 10 s `System.Windows.Forms.Timer` calling `RefreshWatchdog`.
  - `ApplicationMgr.InitDone(hwnd)` before `Application.Run(DefaultScreen)`.
  - `WM_APPMGR_STOP_APP (0x0604)` closes the screen; `finally` stops/disposes timer, calls `DeregisterWatchdog(hwnd)`, `ApplicationManager.Deactivate()`, and `DeregisterFromAppManager(hwnd)`.
- **Static caveat:** `StandaloneProbe` passes compile-time type checks against the exact 12.00.24.01 GAC assemblies, but **has never been run on Compact Framework 3.5 or Windows CE 6.0**. In particular, whether `GetAppHWnd()` is valid before `DefaultScreen` is constructed/shown must be checked against `UConnectApp.exe` / real hardware (note `UConnectApp.exe` calls `GetAppHWnd()` in `Program.Main` *before* creating `MainView`).
- **Shutdown/recovery design:** if ever tested on hardware, use `AutoStart = 0` (`false`) so the app is only started on user tap — a crash cannot affect boot or Uconnect LIVE.

---

## 5. Coexistence without modifying `HS_VP2HMI.DLL` or `UConnectApp.exe`

- `HS_VP2HMI.DLL`: dynamically enumerates up to 5 shortcuts (`AppSCButton1..5`) from `CVTOAPPMANAGERDRV.DLL` / `HKLM\Applications`. No hardcoded allow-list of `AppName` or `AppID` was found in `getAppSCList` or `getSCListFromRegistry`.
- `UConnectApp.exe`: runs as its own AppManager entry (`appSCPosition = 1`, `autoStart = true`). A second AppManager entry with a **different `AppName`**, **different `AppID`** (within `MAX_APPLICATIONS = 64`), and **`AppSCPosition = 2..5`** runs in a **separate OS process**, completely isolated from `UConnectApp.exe` and `PLUG_Hello2`.
- `UpdateManager`: its `.amf` sets `autoStart = true`, `appCategoryID = 255`, and **no `appSCPosition`**, so it does not consume a shortcut slot.
- **Does not prove:** How many of slots 1–5 are free on the actual unit, or whether `CVTOAPPMANAGERDRV.DLL` has any resource-budget conflict (`RequiredRAM`/`RequiredFlash`/`RequiredMIPS` — set small values like `EMEA_Config` if ever used).
- **Confidence:** **Strongly supported**.

---

## 6. Unresolved questions & risks

1. **Live registry state (highest priority gap):** We have **not** read `\Applications\AppsRegSave_1.reg`, `AppsRegSave_2.reg`, `AppsLUM.reg`, `AppMgrSettings.reg`, or `WceloadRegSave.reg` from the unit since LIVE 5.18.2 was installed. These files hold the exact real-world bytes for `AppSWI`, `AppBIPID`, `ConflictingApps`, `AppID`, `HKLM\Applications` vs `HKLM\Application_Manifests` nesting, and occupied `AppSCPosition` slots.
2. **WinCE OS-level EXE execution check:** Confirm whether WinCE loads an unsigned CF 3.5 `.exe` from `\Applications\<AppName>\PROG\` directly via `CreateProcessW` (unverified).
3. **CF 3.5 runtime test of `StandaloneProbe.exe`:** Compiled cleanly against 12.00.24.01 assemblies, but never executed on CE 6.0 / CF 3.5.
4. **Recovery risk:** Unlike a `PLUG_*` folder (where deleting `.bin` stops discovery), a corrupted `HKLM\Applications` / `AppsRegSave_*.reg` entry could break AppManager or the entire APPS screen (including Uconnect LIVE).
5. **Project rule gate:** Any write outside `\Applications\UConnectApp\PROG\PLUG_Hello*` requires explicit owner approval lifting rule #5 in [01-status.md](01-status.md).

---

## 7. Safest next off-device / read-only steps

1. **Safest device step (requires explicit owner approval, read-only only):** copy `\Applications\AppsRegSave_1.reg`, `AppsRegSave_2.reg`, `AppsLUM.reg`, `AppMgrSettings.reg`, and `WceloadRegSave.reg` (plus `dir /s \Applications`) to an AutoLauncher stick — zero writes to the unit, zero risk to HelloApp 0.2 or AppManager.
2. **Optional static follow-up (off-device):** check `AppSWI` (12 B), `AppBIPID` (72 B), and `ConflictingApps` (640 B) serializers (`0x1002e300`) and `cvtoAppMgrFENative.dll` IOCTL numbers if ever needed.
3. Do **not** attempt any registry write or standalone EXE test until (1) is reviewed and a clear removal/rollback procedure is agreed (note: because `dam_initThread` skips `.reg` import when `HKLM\Applications` exists, any rollback must address the live HKLM keys as well as `.reg` files).
