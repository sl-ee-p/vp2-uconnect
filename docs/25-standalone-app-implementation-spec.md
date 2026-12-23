# 25 — Standalone AppManager Application Implementation Specification

> **Evidence note (review 2026-12-22):** this is offline research. Unless a line says *Device*, *DEVICE* or *VERIFIED*, read
> "CONFIRMED" and "STRONG" here as **STATIC** (found in the code), not as behaviour seen on the unit. "SAFE" and "PROVEN" are not
> hardware test results either. Current truth: [24 §0](24-evidence-and-unknowns.md).

*Offline static specification based on `12.00.24.01` binaries (`CVTOAPPMANAGERDRV.DLL`, `CVTOAPPMGRFENATIVE.DLL`, `HS_VP2HMI.DLL`, `GAC_CONTINENTAL.APPMANAGEMENT_V1_0_0_0`, `GAC_CONTINENTAL.GUI_V1_0_0_0`, `UConnectApp.exe`, `UpdateManager.exe`, `image_0019.bin`, `preloaded12/`). Nothing has been installed, registered, or executed on the head unit.*

This document provides the complete technical specification required for a standalone Windows CE 6.0 / .NET CF 3.5 application to appear directly in the factory **APPS** menu (`MorePlusAppMgrMain`, `AppSCButton1..5`) alongside Uconnect LIVE, **without patching `HS_VP2HMI.DLL` or firmware**. Builds directly on [06-appmanager-reverse-engineering.md](06-appmanager-reverse-engineering.md) and [12-appmanager-and-installation.md](12-appmanager-and-installation.md).

---

## Confidence Legend (Docs 25–29)

| Label | Meaning |
|---|---|
| **CONFIRMED** | Directly demonstrated or established from definitive disassembly, IL, metadata, package bytes, or live device observation. |
| **STRONG** | Supported by multiple independent pieces of static evidence, but not yet verified on live hardware. |
| **INFERRED** | Plausible interpretation requiring validation. |
| **UNKNOWN** | Insufficient evidence. |

---

## 1. Can a Custom App Appear in the Factory APPS Menu Without Patching `HS_VP2HMI.DLL`?

**Verdict:** **STRONG** (architecturally feasible without modifying `HS_VP2HMI.DLL` or `UConnectApp.exe`, but **untested on the unit** and currently outside Hard Rule #5).

- `HS_VP2HMI.DLL` (`AppMgrCon`, `0x10273418`) dynamically queries `CVTOAPPMANAGERDRV.DLL` (`DAM1:` IOCTL `0x18`, `getAppSCList()`) and falls back to enumerating `HKLM\Applications` directly (`getSCListFromRegistry`, `0x10273184`). **No hardcoded `AppName` or `AppID` allowlist exists** (**CONFIRMED**).
- `CVTOAPPMANAGERDRV.DLL` executes RSA-1024/SHA-1 signature verification (`checkPubkey`, `checkSignatureWithInternalPubKey`, `checkSignatureWithSWLPubKey`) **exclusively** inside the three package-install scanners (`USBScan`, `OTAScan`, `PLAScan`). Neither boot-time `dam_initThread` → `APP:MON:LIST:init` (`0x1003ddd0`) nor launch-time `performStartApp` (`0x100425c4`) calls any signature check (**CONFIRMED**).
- **Important constraint:** Because installation scanners enforce RSA-1024 signatures, a custom standalone app cannot be installed via an unsigned `.cab`/`.amf` in `\Hard Disk\Applications\`. Registering one would require placing its files under `\Applications\<AppName>\PROG\` and creating its `HKLM` registry + `.reg` persistence records — which is **forbidden under current Hard Rule #5** until live `.reg` files are inspected, a two-layer rollback is validated, and the owner explicitly approves.

---

## 2. Filesystem & Icon Specification

### 2.1 Required Directory & File Paths (**CONFIRMED**)
Derived from `CVTOAPPMANAGERDRV.DLL` format strings (`0x100673f8` `L"%s\\%s\\PROG\\%s"`, `0x100673fc` `L"\Applications"`, `0x1001bc5a` `L"%s.exe"`):

```text
\Applications\<AppName>\PROG\
  <AppName>.exe          # Managed CF 3.5 WinExe (or native ARMv4/Thumb CE 6.0 EXE)
  <AppName>.png          # App list icon (32x32, 8-bit RGBA PNG)
  <AppName>_SC.png       # APPS menu shortcut enabled icon (100x30, 8-bit RGBA PNG)
  <AppName>_SCD.png      # APPS menu shortcut disabled icon (100x30, 8-bit RGBA PNG)
  [optional helper DLLs] # Any private assemblies (e.g. NavLink.Core.dll)
```

### 2.2 Exact Factory Icon Dimensions (**CONFIRMED**)
Measured directly from IHDR chunks of the genuine `preloaded12/` PNGs installed with Uconnect LIVE 5.18.2:

| File | Dimensions | Format | Factory Size | Role |
|---|---|---|---:|---|
| `UConnectApp.png` | **`32 × 32`** px | 8-bit RGBA (`color_type=6`) | 643 B | List icon |
| `UConnectApp_SC.png` | **`100 × 30`** px | 8-bit RGBA (`color_type=6`) | 2,415 B | `AppSCButtonN` enabled shortcut graphic |
| `UConnectApp_SCD.png` | **`100 × 30`** px | 8-bit RGBA (`color_type=6`) | 2,670 B | `AppSCButtonN` disabled shortcut graphic |

*(Note: `HS_VP2HMI.DLL` loads shortcut icons via `hs_ImageDecoder.dll` → `IImagingFactory`. Matching `32×32` and `100×30` 8-bit RGBA PNG avoids scaling artifacts.)*

---

## 3. Shortcut Slot Allocation Rules (**CONFIRMED**)

From ARM disassembly of `CVTOAPPMANAGERDRV.DLL` `APP:MON:LIST:getAppSCList` (`0x10039e48`–`0x1003a040`) and `HS_VP2HMI.DLL` (`0x103e06c4`–`0x103e074c`):

- **Hard Limit:** Maximum **5** shortcuts (`cmp #5`), mapped to `AppSCButton1` through `AppSCButton5`.
- **Slot Range:** `AppSCPosition` must be `1..5` (`0` = no shortcut; `> 5` logged and ignored).
- **Collision Rule:** First-come per slot via a 5-byte occupied array (`sp+0x1c..sp+0x20`). A second app claiming an already-taken `AppSCPosition` is silently skipped.
- **Lifecycle State Bit Gate:** Entry requires bit **`0x08`** set at `[entry, #0x2bc]` (`tst r3, #8`).
  - **NEW CONFIRMED FINDING (`0x1003bffc`):** When `APP:MON:LIST:init` loads an already-installed app from `HKLM\Applications`, the installed branch directly executes `moveq r2, #8; streq r2, [r3, #0x2bc]`. Therefore, **bit `0x08` is set automatically for installed registry entries even without an `HKLM\LUM` entry**. If an `HKLM\LUM` entry *also* exists (`0x1003e224`), `init` reads its 16-byte LUM record (`CurState`, `LCState`, `SWI`, `appErr`), ORs `LCState` into `+0x2bc`, and clears error bits `0x2000`/`0x4000`.
- **Record Layout (`0x454` B × 5 = `0x15A4` B buffer):** `+0x000 uint16 appId`, `+0x002 uint8 appSCPosition`, `+0x004 wchar_t appSCLabel[32]`, `+0x044 wchar_t appSCIcon[260]`, `+0x24c wchar_t appSCDisabledIcon[260]`.
- **Slot Occupancy on Giulietta:** `UConnectApp` occupies slot `1` (`appSCPosition = 1`); `UpdateManager` uses no slot. Whether slots `2..5` are completely free on the owner's unit is **UNKNOWN** until live `\Applications\AppsRegSave_*.reg` files are read.

---

## 4. Registry Schema, Property Formats, and Persistence

### 4.1 Registry Subtrees & Persistence Files (**CONFIRMED**)
Mapped in `WinRegPers::exportToPersistency` (`0x1002dbc0`, table `0x10067268`):

| Live HKLM Subtree | Persisted File | Required for App Launch / Shortcut? |
|---|---|---|
| `HKLM\Applications\<AppName>` | `\Applications\AppsRegSave_1.reg` | **Yes** — enumerated by `APP:MON:LIST:init` and `HS_VP2HMI` fallback |
| `HKLM\Application_Manifests\<AppName>` | `\Applications\AppsRegSave_2.reg` | **Yes** — holds the 28 manifest properties (new scheme) |
| `HKLM\LUM` | `\Applications\AppsLUM.reg` | Optional for bit `0x08` (`0x1003bffc` sets `0x08` directly); holds 16-byte lifecycle/update record (`CurState`, `LCState`, `SWI`, `appErr`) |
| `HKLM\SETTINGS` | `\Applications\AppMgrSettings.reg` | Global AppManager settings (do not modify) |
| `HKLM\SOFTWARE\Apps` | `\Applications\WceloadRegSave.reg` | **No** — only referenced by `exportToPersistency` (`0x1002dc28`), never read by `APP:MON:LIST:init`, `getAppSCList`, or `performStartApp` |

### 4.2 Critical Boot-Time Persistence Gate (`dam_initThread`, `0x100283cc`) (**CONFIRMED**)
At boot, `dam_initThread` calls `registryKeyExists(HKLM, L"Applications")` (`0x1002f094`):
- If `HKLM\Applications` **exists** in the persistent WinCE hive → logs `"Registry already imported"` and **skips** `importFromPersistency()`.
- If `HKLM\Applications` is **absent** (after clean-hive reset) → imports all 5 `.reg` files.
- **Specification Consequence:** Both live `HKLM` keys **and** `.reg` files must stay synchronized; any rollback procedure must delete live `HKLM` subkeys *and* restore `.reg` files.

### 4.3 Exact Property Binary Formats (Newly Decoded from Jump Table `0x1002f358`) (**CONFIRMED**)
All 28 manifest properties live in table `0x10067280` (full list in [06-appmanager-reverse-engineering.md](06-appmanager-reverse-engineering.md) §2.2). Disassembly of `0x1002f358` + `0x1002e300` (`arrToBuf`, `memcpy_s`) resolved the previously open binary fields:

| Idx | Property Name | `REG_*` Type | Exact Serialized Binary Layout | Recommended Value for Custom App |
|---:|---|---:|---|---|
| 0 | `AppID` | `REG_DWORD` (4) | `uint16` stored as DWORD (unique within `MAX_APPLICATIONS = 64`) | Unique unused ID (confirm from live `.reg`) |
| 1 | `AppSWI` | `REG_BINARY` (3) | **3 raw ASCII bytes** (`0x1002f3b4: mov r2, #3`, offset `+0x52`, e.g. `a35`, `u08`) | 3 unique ASCII bytes (e.g. `c01`) |
| 2 | `AppBIPID` | `REG_BINARY` (3) | **18 raw ASCII bytes** (`0x1002f3d8: mov r2, #0x12`, offset `+0x55`, null-padded, e.g. `"UConnect\0..."`) | 18-byte ASCII name |
| 3 | `Version` | `REG_DWORD` (4) | Integer version (e.g. `05182` for 5.18.2) | e.g. `100` |
| 4–8 | `RequiredFirmware` / `Manufacturer` / `Brand` / `Carline` / **`RequiredCoutryCode`** *(exact firmware typo!)* | `REG_SZ` (1) | UTF-16LE strings checked by `checkEnvironment` (`0x10038204`) | `"8.0.0.0"`, `"FGA"`, `"*"`, `"*"`, `"*"` |
| 9–16 | `InstallByUser`, `DeinstallByUser`, `AutoStart`, `StartableByUser`, `StoppableByUser`, `StartAllowedWhileCarInMotion`, `EntryVisibleByUser`, `RunstateOnShutdown` | `REG_DWORD` (4) | `0` or `1` | **`AutoStart = 0`** (manual start only, so the app itself does not run at boot), `StartableByUser = 1`, `StoppableByUser = 1`, `EntryVisibleByUser = 1`, `StartAllowedWhileCarInMotion = 1` |
| 17–19 | `RequiredRAM`, `RequiredFlash`, `RequiredMIPS` | `REG_DWORD` (4) | Resource budget integers | Small values like `EMEA_Config` (`1`, `1`, `1`) |
| 20 | `ConflictingApps` | `REG_BINARY` (3) | **320 bytes** (`0x1002f570: mov r2, #0x140`, offset `+0x160`) | 320 zero bytes |
| 21, 23 | `AppLabel`, `AppSCLabel` | `REG_BINARY` (3) | `uint8 entryCount`, then per entry: `uint8 langId` (`99`=default), `utf16z labelText` (≤32 chars), `uint8 phoneticCount` (`0..10`), `phoneticCount × utf16z` (`0x10034b50`) | 1 entry: `langId=99`, label text (or `""` if icon carries text), `phoneticCount=0` |
| 22 | `CategoryID` | `REG_DWORD` (4) | `1` (user app, like `UConnectApp`) | `1` |
| 24 | `AppSCPosition` | `REG_DWORD` (4) | Slot `1..5` | First verified free slot in `2..5` |
| 25–27 | `AutoStartPriority`, `StartTimeout`, `ExtendedInit` | `REG_DWORD` (4) | Priority; `StartTimeout` in **seconds** (`×1000`); `ExtendedInit` in **seconds** (`×1000`, `0` skips timer) | `AutoStartPriority = 0`, `StartTimeout = 60`, **`ExtendedInit = 0`** |

*(Still required before any live write: reading live `\Applications\AppsRegSave_1.reg` and `AppsRegSave_2.reg` to verify the exact `HKLM\Applications\<AppName>` value names paired with `HKLM\Application_Manifests\<AppName>`.)*

---

## 5. Executable & .NET CF 3.5 Lifecycle Contract

### 5.1 Build & Runtime Requirements (**CONFIRMED**)
- **Target:** `.NET Compact Framework 3.5` (`CLR v2.0.50727`), PE subsystem `9` (WinCE) or `mcs -noconfig -nostdlib+ -target:winexe -optimize+`.
- **Required GAC References:** `mscorlib`, `System`, `System.Drawing`, `System.Windows.Forms`, `Microsoft.WindowsCE.Forms` (`3.5.0.0`), `Continental.AppManagement` (`1.0.0.0`), `Continental.GUI` (`1.0.0.0`), `Continental.General.Logger` (`1.0.0.0`).
- **Off-Device Verification:** `StandaloneProbe.exe` (5,120 B, `eb3170f4…`) compiled cleanly with `mcs` against the 12.00.24.01 GAC assemblies (**CONFIRMED off-device; never run on CE/CF**).

### 5.2 Confirmed Minimal Handshake (`UpdateManager.exe` vs `UConnectApp.exe`) (**CONFIRMED**)
Disassembly of `UpdateManager.exe::Program::Main` (169 B IL) and `CVTOAPPMGRFENATIVE.DLL` (`DAM1:` IOCTLs) establishes the exact minimal contract:

1. **Attach global crash guard:** `AppDomain.CurrentDomain.UnhandledException += ...`
2. **Obtain container window handle:** `IntPtr hwnd = ApplicationManager.GetAppHWnd();` — **CONFIRMED valid before `DefaultScreen` is constructed** (both `UConnectApp.exe` and `UpdateManager.exe` call it first in `Program.Main`).
3. **Register with AppManager (`DAM1:` IOCTL `0x20`):**
   `ApplicationMgr.RegisterToAppManager("<ExactAppName>", hwnd);`
   - Must match the exact registered `AppName` in `HKLM\Applications`, otherwise `CVTOAPPMANAGERDRV.DLL` rejects it (`"no id for app name"`).
   - Stops the `StartTimeout` timer. If `ExtendedInit == 0`, startup completes immediately without requiring `InitDone()` (**CONFIRMED** in `UpdateManager.exe` & `0x10044c14`). If `ExtendedInit > 0`, call `ApplicationMgr.InitDone(hwnd)` (`DAM1:` IOCTL `0x2B`).
4. **Optional Watchdog (`DAM1:` IOCTL `0x22`):**
   - `UpdateManager.exe` **never** calls `RegisterWatchdog` (**CONFIRMED**), showing watchdog registration is opt-in.
   - `UConnectApp.exe` calls `AppLifecycle.RegisterWatchdog(hwnd, 65535)` and refreshes every `10,000 ms` on a `System.Windows.Forms.Timer`.
   - On watchdog timeout, AppManager terminates the process and retries up to **`2` times** (`0x1003e91c: mov lr, #2` → `[entry, #0x5c]`, decremented at `0x1003e8d8`). On start timeout, AppManager retries up to **`3` times** (`0x100432d4: cmp r0, #3; bhs`).
5. **Configure GUI & Message Pump:**
   - `ApplicationManager.StartParameters = args;` (`"AUTO"` or `"MANUAL"` passed by `createAppProcess`).
   - `ApplicationManager.RegisterAppWndProc(OnWndProc);` — handle **`WM_APPMGR_STOP_APP (0x0604)`** by cleanly closing the screen.
   - `ApplicationManager.DefaultScreen = new MainScreen();`
   - `Application.Run(ApplicationManager.DefaultScreen);`
6. **Clean Teardown (`finally`):**
   - Stop/dispose timers; call `AppLifecycle.DeregisterWatchdog(hwnd)` (if registered); call `ApplicationManager.Deactivate()`; call `ApplicationMgr.DeregisterFromAppManager(hwnd)`.

---

## 6. Unsigned Executable Loading — Known vs. Unknown

| Check | Evidence | Status |
|---|---|---|
| **AppManager launch (`performStartApp`)** | Calls `COREDLL!#493` (`CreateProcessW`) directly with no signature/hash check. | **CONFIRMED** |
| **WinCE Kernel (`image_0019.bin` `nk.exe` / `kernel.dll`)** | Zero occurrences of `OEMCertifyModule`, `OEMCertifyModuleInit`, or `LVMOD` strings in `image_0019.bin`. Standard WinCE `CeGetCallerTrust`/`CeGetProcessTrust`/`CeCertVerify` exports exist in `coredll.dll`; `devauthkey.dat`/`devauthsig.dat` appear in XIP Region 3 alongside `packages.cif`/`packages.sof`. | **INFERRED, weak** (no signing gate seen, but a release kernel need not contain those names, so their absence proves little) |
| **Live unsigned `.dll` execution** | Unsigned CF 3.5 `Hello2App.dll` executes via `Assembly.LoadFrom` on the unit. | **CONFIRMED (Device)** |
| **Live unsigned `.exe` execution under `\Applications\`** | Never tested on the live unit (only stock `CMD.EXE` has been launched via AutoLauncher). | **UNKNOWN** |

---

## 7. Coexistence & Risk Assessment

- **Coexistence with Uconnect LIVE & Factory Apps:** **STRONG.** A standalone app with a distinct `AppName`, unique `AppID`, `AppSCPosition ∈ {2..5}`, and `AutoStart = 0` runs in a completely separate OS process from `UConnectApp.exe` and `HS_VP2HMI.DLL`, with zero file overlap.
- **Main Risk vs. LIVE Plugins:** Modifying `HKLM\Applications` / `HKLM\Application_Manifests` affects the same registry subtree that `HS_VP2HMI.DLL` and `UConnectApp.exe` depend on. A corrupted entry could break the APPS screen or prevent Uconnect LIVE from starting. **Do not attempt live registration until `\Applications\*.reg` is read off the unit and a verified rollback script is tested.**
