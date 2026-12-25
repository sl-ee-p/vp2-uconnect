# 18 — Storage, Registry, and Persistence Architecture

> **Evidence note (review 2026-12-22):** this is offline research. Unless a line says *Device*, *DEVICE* or *VERIFIED*, read
> "CONFIRMED" and "STRONG" here as **STATIC** (found in the code), not as behaviour seen on the unit. "SAFE" and "PROVEN" are not
> hardware test results either. Current truth: [24 §0](24-evidence-and-unknowns.md).

This chapter maps every storage medium, directory layout, Windows CE registry hive, Continental Embedded Registry store, USB scan trigger, and persistence boundary across restarts and ignition cycles.

---

## 1. Storage Hierarchy

| Medium / Volume | Backing Hardware | Contents & Role | Observed Free / Size | Confidence |
|---|---|---|---|---|
| **NOR Flash (Raw Partitions)** | NOR (`nor_jacinto.dll`) | Bootloaders (`0x01`/`0x0D` SecBL, `0x02` EBoot), Main Multi-XIP OS (`0x19`, 20.6 MB), SWL/Recovery OS (`0x0B`/`0x18`, 13.4 MB), Test OS (`0x0A`, 7.3 MB), DSP (`0x08`, 3.6 MB), Jingles (`0x16`, 300 KB), **HwInfo**, **Infolog**, **Embedded Registry (EmbReg)** | Partitioned by flash table (`ssw_DefFlashtableDrv.dll`) | **CONFIRMED (Static)** |
| **NAND Flash (`\NAND Flash\` & Root TFAT Mount)** | NAND (`nand_jacintopdd.dll`, `AutoFlashMDD.dll`, `exfat.dll`) | `\WINDOWS\` (54.7 MB, 410 files), `\ResFiat\resource.file` (33.2 MB), `\SSW\SysCfgConfig\` (1.57 MB), `\CVTO\` (ECNR, EcoDrive, PCF), `\Applications\` (`UConnectApp`, `UpdateManager`, `.reg` exports), `\preloadedApps\`, `\overTheAirApps\`, `\Documents and Settings\` | **82.6 MB free** observed on `\Applications\UConnectApp\PROG` volume post-LIVE (`I1_PROG.TXT`) | **CONFIRMED (Static + Device)** |
| **USB Mass Storage (`\Hard Disk`)** | Cabin USB port (`usbh_jacinto.dll`, `autousbdisk6.dll`) | FAT32 USB sticks mount as **`\Hard Disk`** (verified in stage-1 AutoLauncher probe; `\Storage Card` is SD slot if fitted). | Variable | **CONFIRMED (Device)** |
| **Volatile RAM (`\Temp`, RAM Object Store)** | DDR SDRAM | Runtime process heaps, in-memory `ULogger` ring buffer, temporary files. Lost on ignition-off cold boot. | ~167 MB OS RAM pool | **CONFIRMED (Static + Device)** |

---

## 2. Registry Stores: Windows CE Hives vs. Continental Embedded Registry

The VP2 maintains **three separate configuration/registry layers** (**CONFIRMED, Static**):

### 2.1 Windows CE 6.0 Hive-Based Registry
- **`boot.hv`** (90,112 B in XIP Reg 1) + **`boot.rgu`** (413 B): Boot-phase registry for NOR/NAND filesystem and early device enumeration.
- **`default.hv`** (487,424 B in XIP Reg 3) & **`user.hv`** (32,768 B in XIP Reg 3): Full OS default `HKLM` and `HKCU` hives (drivers, services, `HKLM\Init`, GWES, BT stack, LayerManager, TCP/IP).
- **Corrected on the unit (DEVICE, 2026-12-25):** what we wrote under `HKLM\Application_Manifests` was gone after a restart, although it was
  flushed; only what AppManager had saved in its `.reg` files came back. Do not count on live registry writes surviving ([61](61-car-session-checklist.md) §4.1).
- **Hive Persistence & Reset:** Runtime changes persist on NAND flash via WinCE hive-based registry. Firmware fragment `4010140` executes `SET_CLEAN_HIVE_FLAG 1` to wipe and regenerate hives from ROM defaults during a full firmware update.

### 2.2 AppManager Registry Persistence Files (`\Applications\*.reg`)
`CVTOAPPMANAGERDRV.DLL` (`WinRegPers::exportToPersistency` / `importFromPersistency`) mirrors five `HKLM` subtrees to plain-text `.reg` files:
- `HKLM\Applications` ↔ `\Applications\AppsRegSave_1.reg`
- `HKLM\Application_Manifests` ↔ `\Applications\AppsRegSave_2.reg`
- `HKLM\SOFTWARE\Apps` ↔ `\Applications\WceloadRegSave.reg`
- `HKLM\LUM` ↔ `\Applications\AppsLUM.reg`
- `HKLM\SETTINGS` ↔ `\Applications\AppMgrSettings.reg`

*Critical Behavior (`dam_initThread`, `0x100283cc`):* At boot, if `HKLM\Applications` already exists in the live hive, AppManager logs `"Registry already imported"` and **skips** importing the `.reg` files. They are only re-imported after a clean-hive event.

### 2.3 Continental Embedded Registry (`EmbReg` / `SysCfgConfig`)
- Backed by NOR/Infolog via `ssw_IEmbReg.dll`, `ssw_IEmbRegL7.dll`, and `ssw_ISysCfg.dll` (and inspectable via `EMBREGTOOL.EXE` / `SSW_EMREGWEBEDITOR.DLL`).
- Populated/updated from XML datagroup definitions in `\NAND Flash\SSW\SysCfgConfig\` (`HMICfgCstFile.xml`, `CVTOCfgCstFile.xml`, `VariantCfgCstFile.xml`, `AVCfgCstFile.xml`, `AVcarEQCfgCstFile.xml`, `SysCfgCstFile.xml`, `FrontKeyIdMappingCfgCstFile.xml`).
- Key HMI/AppManager EmbReg addresses:
  - `0x01008280`: `ERG_PRD_FRONT_KEYID_MAPPING_TABLE` (Giulietta 940 front bezel key map)
  - `0x01008290`: `ERG_PRD_HMI_SPLASHSCREEN_INDEX`
  - `0x0100829D`: `ERG_VP2_3RD_PARTY_APPS_FW_ENABLE` (`01`)
  - `0x0400820B`: `ERG_VP2_PRELOADED_APPS`
  - `0x84008189`: `ERG_VP2_HMI_MANUAL_COLOR_SCHEME`
  - `0x840081B5`: `ERG_VP2_HMI_TOUCHSCREEN_BEEP_2`
  - `0x04008218`: `ERG_VP2_APPS_BUTTON_VISIBILITY`

---

## 3. USB Insertion Scanners (Folder Triggers on `\Hard Disk`)

When a FAT32 USB stick is inserted, **four independent services** inspect specific top-level folder names:

| Top-Level USB Folder | Watching Service | Behavior | Confidence |
|---|---|---|---|
| `\Hard Disk\Auto\` | `SSW_SWLMEDIADETECTOR.DLL` (`SWL1:`) | Detects `AUTO/EcuOrder.txt` firmware update package; verifies RSA-1024 signatures and launches SWL update. | **CONFIRMED (Static + Device)** |
| `\Hard Disk\Applications\` | `CVTOAPPMANAGERDRV.DLL` (`USBScan`) | Scans `*.cab` + signed `.amf`/`.amf.sig` + PNGs; installs signed standalone apps (proven: LIVE 5.18.2). | **CONFIRMED (Static + Device)** |
| `\Hard Disk\AutoLaunch\` | `SSW_AUTOLAUNCHER.DLL` (`ALA1:`) | Parses `Autolaunch.txt`, checks custom-IV SHA-256 of listed executable (`CMD.EXE` `d00e2ff5…`), runs command, increments `COUNT`. | **CONFIRMED (Static + Device)** |
| `\Hard Disk\uconnectlogs\` | `UConnectApp.exe` (`ULogger.SaveLog`) | Target for `snapshot_*.log` **only** when `CloseUCApp()` is called (not on ignition off). | **CONFIRMED (Static + Device)** |
| *(All other folders)* | `MEDIACORE.DLL` / `ENTMEDIAAPP.DLL` | Indexed as USB audio media (`"nessun file multimediale trovato"` if no audio files exist). | **CONFIRMED (Device)** |

---

## 4. Persistence Survival Matrix

| Artifact / State | App Restart (`UConnectApp.exe`) | Process / OS Reboot | Ignition Cycle (Sleep/Wake) | Full Firmware Update (`12.x`) | Confidence |
|---|---|---|---|---|---|
| `\Applications\UConnectApp\PROG\PLUG_*` | Survives | Survives | Files survive *(0.1 files were still listed after an ignition-off cycle, K1)*; **reload of the plugin after a full ignition cycle is not verified** | **UNKNOWN** (`DeleteFolder.exe` target unknown; `4010140` cleans hive) | **DEVICE (files) / UNKNOWN (plugin reload, firmware update)** |
| `\Applications\UConnectApp\DATA\*` (`HelloTrace.txt`, `UconnectApp.usersettings`) | Expected | Expected | Expected | **UNKNOWN** | **STATIC** (`HelloTrace.txt` in `DATA` has not been read back after a cycle) |
| `HKLM\Applications` & `AppsRegSave_1/2.reg` | Survives | Survives (hive) | Survives (hive) | Reset by `SET_CLEAN_HIVE_FLAG 1` (`4010140`), then re-imported from `.reg` if files survive | **CONFIRMED (Static)** |
| `UConnectApp` `ULogger` RAM log | Lost | Lost | Lost *(verified empty folder after off cycle)* | Lost | **CONFIRMED (Device)** |
| Bluetooth PCF negative SDP cache | Survives | Cleared | Cleared *(verified S1 Stage B → B2)* | Cleared (BT re-pairing required after 12.x update) | **CONFIRMED (Device)** |
| EmbReg (`SysCfgConfig` / PROXI) | Survives | Survives | Survives | Preserved except explicit `DELETE_EMBREG_ID` (`0x050080E0`) & `UPDATE_SYS_CONFIG` | **CONFIRMED (Static)** |
