# Static analysis of community package VP2_CO_12.00.24.01

Date of analysis: 2026-12-16. Static only: nothing was executed, installed, flashed, or connected to the head unit.
Working copies live outside this project (`/home/sleep/research/vp2/dl/`); no firmware is stored here.

## 1. Provenance

| Item | Value |
|---|---|
| Forum resource page | <https://www.fiatforum.com/downloads/uconnect-firmware-12-00-24-01.458/> — author LordMetro, created 2023-02-25, "For VP2 CO Nav, VP2 334 and VP2 CO models". Download button requires login (not used). |
| Original source named in the thread | `http://download.witexedi.aftersales.fiat.com/VP/VP2_CO_12.00.24.01.zip` (post 4340880, 2018-06-09). **Host did not resolve on 2026-12-16.** |
| Where the file actually came from | Public Google Drive folder from forum post 4348916 ("VP2 Firmware Library", 2018-07-30): `https://drive.google.com/drive/folders/1aBvqRKAiOtdTTDcRNujqfS_PVDsBVFT_` → "uConnect 5' (VP2)" → "12.00.24.01" → "VP2 CO Models" → file `1Fiv1diNHMSKwq6giylzGmHNNB4XBIAU3` |
| Filename | `VP2_CO_12.00.24.01.zip` |
| Size | 375,253,450 bytes |
| SHA-256 | `7790bfaaf135322dd2821b795f00875fef7fd53b22b1f99d7c3d626acf40664c` |
| MD5 | `55dbc16adb40346b55c21e85f319077b` |
| Drive `Last-Modified` | Mon, 30 Jul 2018 09:03:51 GMT (matches the library post date; upload time, **not** a vendor build time) |
| Container | ZIP, method "store" (no compression), 456 entries, no `../` path entries; `unzip -t`: no errors |
| Not downloaded | "VP2 CO Nav", "334" variants, any 13.x package, `UpdateDocumentationVP2.pdf` |

No vendor-published checksum exists, so provenance rests on the chain: Fiat server URL (gone) → community mirror. The package
is **internally consistent** (below) but its authenticity as an unmodified Fiat release is **not independently proven**.
(Signatures were not verified; algorithm and padding are undocumented, and verification was out of scope.)

## 2. Identity from package metadata (not from the forum title)

`Version.txt` / `version.p.txt` (identical content):

- `#CD:12.00.24.01`, `#DATE:2016-11-25`, `#Project: VP2`, `#Steckbrief: VP2-FGA`, `#MediumType: full`
- `#Carlines: 0;1;2;3;8;9;10;11;12;19;20`
- Comment: *"USB SWL Medium for VP2 - full update for all Fiat (250/263/330/312E/312NG/846/636/637/955/940) variants except APAC (including preloaded apps)"*
- Built with TreeBuilder 04.06.00.00 ("Software Loading CD for MMP based units, Continental Automotive GmbH Wetzlar")
- 48 fragment lines, all `FragmentVersion 0x12002401`.

Findings:
- Family: Continental **MMP** platform, project **VP2**, FGA ("Fiat Group Automobiles") medium. The string "CO" appears **nowhere** in the
  metadata; it is a community/filename label.
- Carline `940` and `955` appear in the comment, and `EcNrFGA940*`/`EcNrFGA955*` configuration files are in fragment 40101a0.
  I believe 940 is the Giulietta and 955 the MiTo platform code, but this package does not say so — treat as **INFERRED, not proof of compatibility**.
- Consistency checks: all 48 `Version.txt` fragment sizes equal the sizes of the FRG files in the tree (48/48); every file has a 128-byte `.sig`;
  all 48 FRG containers (33 with data, 15 with zero records; 3 of the empty ones are named `DUMMY.FRG`) parse with the reference repository's
  `frg_extract.py` with **0 errors** (8,306 records, 528,370,225 bytes of content); `UConnectApp.CAB`, `UpdateManager.CAB`, `EMEA_Config.cab` SHA-1 values equal the `hashkeyOfCAB` in their `.amf` files.
- Relation to the 13.00.78.01 reference manifest (472 files): all 456 paths of 12.x also exist in 13.x, 16 extra exist only in 13.x
  (a `MMP_MID_PIC_78K_FP` PIC variant), **196 files are byte-identical** (small metadata/CRC files), **260 differ, and no FRG container is
  identical**. Per-file manifest: `data/package-manifest-VP2_CO_12.00.24.01.json`.
- Key files in the package root: `FGA_public_KEY.DER`, `SWL_PUBKEY.DER`, `Sprint_Public_Key.DER` — each a 162-byte **RSA-1024** public key (OpenSSL),
  matching 128-byte signatures. Signing (not encryption): fragment bodies are readable.

## 3. Package structure (CONFIRMED)

- `AUTO/EcuOrder.txt`: `ALLOW_SELFGRADES`, `CHECK_MEDIUM_VERSION`, then fragment order (EBoot 4010104 first, `RESTART_SYSTEM` after 401010d,
  …, `FINISHED_DOWNLOAD`). `Dir.inf` lists the tree. Each fragment has `HwIdMap.txt` (hardware IDs → variant) and `PrjctMap.txt`
  (project IDs → variant), `DlScript.txt` (e.g. `BOOTMODE_SWL`, `INSTALL_FRAGMENT 0x4010102 <size> <path>`, `FINISHED_ECU`) and a `.FRG`.
- `HwIdMap` for the application image: `000100010102`, `000100010103`, `000100040102`, `000100040103` → `MMP_MID`. Whether the unit's
  "hardware release 0.0.3.1" maps to these is **UNKNOWN**.
- Update media detector (`SSW_SWLMEDIADETECTOR.DLL`) strings: `/Auto/EcuOrder.txt`, `SWL1:`, `SGB1:`, `\\%S\%S`, `SWL_SHARE`, `NETWORK`,
  `ServerAddress`, `SMBEnable`, and validation failures "wrong checksum / wrong version / wrong signature". So a **network (SMB share) software-load path
  exists** besides USB. Not investigated further.
- Fragment layout matches the forum post 4340886 (EBoot 4010104, Secure Bootloader 401010d, XIP application 4010102, TFAT1 file system 4010107,
  Diagnostic Server 4010132, preloaded apps 40101a1, …).
- Install scripts (`install_script.txt` inside FRG): TFAT1 `4010107` runs `RUN_EXECUTABLE DeleteFolder.exe 10000` then `INSTALL_FS_FILES`;
  `40101a1` does `INSTALL_FS_FILES` + `LOAD_ECU_BLOCK DAL1: 2 /SWL/PreloadedApps.zip`; `4010102` installs the XIP image and runs
  `ssw_LtConfigConvert.exe`. `DeleteFolder.exe` is **not in the package** (it is resident on the unit): which folder it deletes is **UNKNOWN**.

## 4. Operating system and CPU (CONFIRMED for this package)

- Every native binary inspected (`SSW_AUTOLAUNCHER.DLL/.EXE`, `CMD.EXE`, `SDKVEHICLEACCESS.DLL`, `ssw_DiagServer.dll`) is a PE with **machine 0x01C2**
  (ARM/Thumb interworking family), subsystem 9 (Windows CE), OS version 4.0, importing `COREDLL.dll` by ordinal: Windows CE, 32-bit ARM.
- Managed assemblies reference `mscorlib 3.5.0.0` and carry runtime version `v2.0.50727`: **.NET Compact Framework 3.5**.
  GAC files `GAC_MSCORLIB_V3_5_0_0…`, `GAC_SYSTEM*_V3_5_0_0…`, `GAC_MICROSOFT.WINDOWSCE.FORMS_V3_5_0_0…` are present.
- SoC, RAM size and display controller are **not identified** by this package.

## 5. AutoLauncher in 12.00.24.01 versus the 13.00.78.01 reference

Files are in fragment 4010107 (`NAND Flash/WINDOWS/`). "Custom digest" = the AutoLauncher's custom-IV SHA-256 (computed with the reference repo's read-only tool).

| File | Size (12.x) | SHA-256 (12.x) | 13.00.78.01 SHA-256 (from repo docs) | Result |
|---|---:|---|---|---|
| `SSW_AUTOLAUNCHER.DLL` | 20,480 | `855c79e75d376060321f810ee20cf692e52e6ec8e4c52fad0800f39895353dab` | `97729afbbdc2692d982b7f2c05312511284adb072e8da79ba6b07b4ef28329b8` | **differ** |
| `SSW_AUTOLAUNCHER.EXE` | 14,336 | `fc5a6750204c53ebde5bb914565543c015198ee96dd66299ce7a11f44f67b0ac` | `01f7d5f7157628eec9e46692cb0ef09bdfdc975c7a79942b74957ad06f3e2f06` | **differ** |
| `SSW_SWLMEDIADETECTOR.DLL` | 24,064 | `7e461ba377e49155993ae6022d7549ffbd1d62174c4f13f2c064bf63ed4efbad` | `152cae050422711a9d1c8561c659431d52a7d977f369ca3ee00e9b8be1dac5c9` | **differ** |
| `CMD.EXE` | 70,656 | `c1469764c23c742104d9ccca99fd3286f5feb73eb62f1be84d19d76f9f333155` | (ordinary hash not published) | custom digest 12.x `d00e2ff5fca3ec8b3e14b9e7545a98df41693b441b57ec22dcc67d08555f1adf` vs 13.x `8e07565130085dc75e9dd600dd8e9cf5dd8e56e349eddd8fc61eb6cd243de2dd`: **differ** |
| `PS.EXE` | 7,168 | `35eca5242f120194767043c575dee1a1ef7f1adca989b44de2134fc2f418bd9d` | `603691eee4d1bb59b1d64f5f513548a79f5902017a20d0bc685dd448659416b6` | **differ** (custom 12.x `5592b7c8…` vs 13.x `62a3ecba…`) |
| `WAVPLAY.EXE` | 4,608 | `057ef8295e9dd4b5ce699b74b571077b9009bb6e5818a6acb87c817572c46152` | `a110bc0a744e05cdab50f59a286516d1b9ac4fdec2aa2822fd2bbbdd281be78c` | **differ** (custom 12.x `adb70b97…` vs 13.x `c39083f6…`) |

What is the same despite the different files (CONFIRMED by reading 12.x bytes):
- `SSW_AUTOLAUNCHER.DLL` exports `ALA_Init/Open/Close/Read/Write/IOControl/Deinit` (a CE stream driver), imports `COREDLL` and `ssw_TraceClient`.
- UTF-16 strings `AutoLaunch`, `Autolaunch.txt`, `Hard Disk`, `Storage Card`, `COUNT`, `%COUNT%`, `%s%04d%s`, `%s\%s`; ASCII log strings
  "ALA: Valid Autolauncher medium attached.", "ALA: Starting script parsing...", "ALA: Not allowed to launch '%S'!",
  "ALA: Successfully launched '%S %S'", etc.
- **The eight custom IV words are present** (little-endian at file offsets 0x168c–0x16a8, stored in descending order exactly as the
  reference notes describe); the standard FIPS-180 IV words are **absent**.
- SHA-256 round constants are inlined as in the reference (`428a2f98` found).
- **166 of 166** code/literal words listed in the reference's `ssw_autolauncher_pointers.txt` (function entry words, literal-pool pointers,
  log-string pointers) read **identically** from the 12.x DLL at the same virtual addresses. Image base and layout match.
  That is evidence of near-identical code; the whole-file hash still differs, and the remaining differences were not characterised
  (no 13.x binary was available).

Conclusion for the launcher: **it existed in 12.00.24.01, with the same trust model (custom-IV digest of the executable) and, by
sampled evidence, the same parser.** But `CMD.EXE`/`PS.EXE`/`WAVPLAY.EXE` are different binaries, so **a 13.x `Autolaunch.txt` line (digest
`8e0756…`) would be rejected on 12.x ("Not allowed to launch")**; each firmware needs its own digest of its own helper executable.

## 6. Uconnect LIVE application and plugin discovery in 12.x (CONFIRMED)

- `UConnectApp.CAB` (`PreloadedApps.zip` in fragment 40101a1; SHA-256 `2cb0cd3f6dc2c682ab85aec4142ea0d16f3dd988dc55b3eb17ca40ce0b6f02ff`,
  SHA-1 `9e2df458bcbbf033e974fa4eb9634b0075331cd4`) installs to `\Applications\UConnectApp\PROG` (`_setup.xml`: 91 dirs, 154 files).
- `UConnectApp.amf`: `appName UConnectApp`, `appVersion 05182` (= **5.18.2**), label "Uconnect LIVE", `requiredFirmware 8.0.44.1`,
  `deinstallByUser = false`, `hashkeyOfCAB` + a 128-byte `.sig`.
  Assembly identity: `UConnect.Utility 5.18.2.21993`, `UConnectApp.exe 5.18.2.22014`, `UConnect.Controls 5.18.2.21999`
  (reference 13.00.78.01: `UConnect.Utility 5.21.0.24663`).
- **`UpdateManager.amf`: `appVersion 05041` (= 5.4.1) — exactly the Update Manager version the owner reads on the Giulietta.** Its
  `requiredFirmware` is 8.00.31.0. (Mapping `05041` → 5.4.1 is by the same convention that gives `05182` → 5.18.2, which matches the assembly version; INFERRED but strong.)
  The owner's Uconnect LIVE 5.9.6 (≈ `05096`) is older than 12.x's 5.18.2.
- Installed plugin directories (12.x): `PLUG_DeezerApp`, `PLUG_EcoDriveApp`, `PLUG_FacebookApp`, `PLUG_MyCarApp`, `PLUG_NavigatorManager`,
  `PLUG_ReutersApp`, `PLUG_TuneInApp`, `PLUG_TwitterApp`, each with a `PLUG_<name>.bin` descriptor, an `…App.dll` (or `NavigatorManager.dll`),
  and an `ICONS` folder; plus shared `UConnect.Utility.dll`, `UConnect.Controls.dll`, `UConnect.AudioService.dll`, `UConnect.UpdateSvc.dll`,
  `protobuf-net.dll`, `Newtonsoft.Json.Compact.dll`, `PcfAuthCS.dll`, `UConnectApp.exe`.
- **Discovery** — `UConnect.Utility.PluginEnumerator::DiscoverInstalledPlugins` (IL strings/calls): `Directory.GetDirectories("{0}*")` with `PLUG_`,
  `.bin`, `*app.dll`, `*manager.dll`, descriptor deserialisation in a try/catch ("Exception in deserializing apps config file: ").
- **Loading** — `UConnectApp.PresenterController::LoadAppAssemblyInstance`: `Assembly.LoadFrom`, `GetType`, `Activator.CreateInstance`,
  `PlugIn.set_AppCode/AppColor/ApplicationAssemblyPath`, `PlugIn.Init`, `add_ApplicationCommunication`, under `Monitor.Enter/Exit`.
  Separate catch blocks log "Exception on LoadFrom:", "Exception on GetTypes:", "Exception on … Init method. The app will not be active",
  "Exception on … loading phase. The app will not be active". The call list contains **no signature or strong-name verification**
  (heuristic scan; INFERRED absence).
- Descriptors (decoded): same key set as the reference plugin's (`0` name, `1` ID, `2` network flag `True/False`, `3/4` icons, `6` type
  `APP`/`NAV_MANAGER`, `7` managed class, `8` menu order letter, `9–11` RGB, `12` main image, `101/102` pronunciations). Example
  Deezer: `[Deezer, 300200, True, \\ICONS\\Deezer_Disabled.png, \\ICONS\\Deezer.png, APP, DeezerApp.DeezerPlugin, C, 34,35,50, …]`.
  `EcoDrive` and `NavigatorManager` use network flag `False`.
- **ID collision:** `PLUG_NavigatorManager.bin` uses ID **400100** — the same ID the reference Phone Mirror plugin uses. Do not reuse it.
- Plugin classes expose a static `OnLoadInfo()` (e.g. `DeezerApp.DeezerPlugin`).
- Other strings of note in `UConnect.Utility.dll`: `\Applications\EnableDevelMode.bin` (`Helper.get_DevelMode` = `File.Exists`, **no static caller found**
  in the assemblies scanned), `Subscriptions.bin`, `\hard disk\uconnectlogs`, `LastActiveApps.bin` (in `UConnectApp.exe`).

## 7. Diagnostic Server (fragment 4010132) — what it is

`4010132` (FGA and CHR variants, 828,252-byte FRG each) contains one file: `NAND Flash/WINDOWS/ssw_DiagServer.dll`
(827,904 bytes, SHA-256 `20509b5998bab0cb303a26015f49fd4923e42b1e9a5668052d1318936f14a0d3`).
- A CE **stream driver** (`DSR_Init/Open/Close/Read/Write/IOControl`) built from `…\_SSW\Diagnostic\AutoSAR\project\appl\CLASS_B`.
- It implements an **AUTOSAR DCM/DEM UDS (ISO 14229) server over CAN ISO-TP**: services 0x10 (session), 0x11 (ECU reset), 0x27
  (SecurityAccess seed/key; supplier and VIN variants), 0x28 (communication control), DTC storage/reading, PROXI coding for CAN nodes
  (BCM, ECM, IPC, …), embedded-registry access (including the VIN), a `DiagNetworkSink` that rejects requests "not from an external tester",
  and a message "IOCTRL_DSR_PRIV_CODING_OVER_SWL: **Coding over USB not allowed!!**".
- **Answer:** it is a **service/manufacturing diagnostic endpoint reached over the vehicle CAN network by a diagnostic tester**, protected by
  SecurityAccess. It is **not** a development interface, nothing in it indicates USB access, and using it would mean CAN-bus diagnostics, which the
  project rules forbid. **Deprioritised: not a route for custom software.**

## 8. Direct answers to the Phase D tasks

- Task 1 provenance: done (§1–2). Package appears complete and internally consistent; authenticity unproven.
- Task 2/3 launcher, CMD.EXE, digest, plugin loading, assemblies, API: §5–6 and [06](06-plugin-api-comparison.md).
- Task 4 matrix: [05](05-compatibility-matrix.md). Task 5 recovery: [07](07-risk-and-recovery.md). Task 6: [13](13-next-steps.md).
