# 19 — Firmware and Update Architecture

> **Evidence note (review 2026-12-22):** this is offline research. Unless a line says *Device*, *DEVICE* or *VERIFIED*, read
> "CONFIRMED" and "STRONG" here as **STATIC** (found in the code), not as behaviour seen on the unit. "SAFE" and "PROVEN" are not
> hardware test results either. Current truth: [24 §0](24-evidence-and-unknowns.md).

> **Safety Rule:** This chapter is strictly offline documentation of the already-installed `VP2_CO_12.00.24.01` package structure. Do **not** prepare or execute firmware flashing operations or upgrade to 13.x (Hard Rule #2).

---

## 1. Firmware Package Structure (`VP2_CO_12.00.24.01`)

- **Archive Identity:** `VP2_CO_12.00.24.01.zip` (375,253,450 B, SHA-256 `7790bfaa…0664c`, 456 files, build date `2016-11-25`, TreeBuilder `04.06.00.00`, `#Project: VP2`, `#Steckbrief: VP2-FGA`, carlines including `940` Giulietta).
- **Cryptographic Signing (CONFIRMED, Static):**
  - Root carries three 162-byte **RSA-1024** DER public keys (`FGA_public_KEY.DER`, `SWL_PUBKEY.DER`, `Sprint_Public_Key.DER`), each with a 128-byte `.sig`.
  - Every `EcuOrder.txt`, `Version.txt`, `HwIdMap.txt`, `PrjctMap.txt`, `DlScript.txt`, and `.FRG` file is paired with a 128-byte `.sig` + `CRC.16`.
  - Fragments are **signed, not encrypted** — payloads parse cleanly into 8,306 records totaling 528.37 MB uncompressed (`frg12/`).
- **Hardware & Variant Dispatch:** For each fragment ID listed in `AUTO/EcuOrder.txt`, `SSW_SWLMANAGER.DLL` matches the unit's hardware ID via `HwIdMap.txt` (e.g., `000100010102/03`, `000100040102/03` → `MMP_MID`) and project ID via `PrjctMap.txt` (e.g., `VP2_ECE` vs `VP2_NAFTA`, `VP2_NAV` vs `VP2_NAV_DUMMY`, `DUMMY_HW` for unequipped DAB/SDARS/GPS), then executes `DlScript.txt` (`BOOTMODE_SWL`, `INSTALL_FRAGMENT`) and the fragment's internal `install_script.txt`.

---

## 2. Complete Fragment Map (`AUTO/EcuOrder.txt` Execution Order)

All 27 fragment IDs in `VP2_CO_12.00.24.01`, in exact installation order (**CONFIRMED, Static**):

| Order | Fragment ID | Size (FRG) | Variant(s) | `install_script.txt` / Payload Role | Applies to Giulietta 940 EU Non-Nav? |
|---:|---|---:|---|---|---|
| 1 | `4010104` | 524 KB | `MMP_MID` | `INSTALL_IMAGE 2` — **EBoot** (`image_0002.bin`) | Yes |
| 2 | `4010101` | 14.29 MB | `MMP_MID` | `DELETE_IMAGE 0x19/0xb`, `INSTALL_IMAGE_PARAMS 0xb`, `SECURE_INSTALL_BL 0x1 0xd 1` — **SWL OS (`0x0B`) + Primary/Backup SecBL** | Yes |
| 3 | `4010110` | 259 KB | `MMP_MID` / `PIC_78K` | `UPDATE_PIC 0x100 0x117` / `0x8000 0x8017` — **PIC / Renesas 78K MCU firmware** | Yes |
| 4 | `4010541` | 1.53 MB | `SDARS_X65H2/HA` / `DUMMY` | SiriusXM tuner firmware | **No (`DUMMY`)** |
| 5 | `4010439` | 6.83 MB | `DAB_HW403/404/406` / `DUMMY` | DAB tuner firmware (`.fli`) | **No (`DUMMY`, no DAB)** |
| 6 | `401010d` | 14.29 MB | `MMP_MID` | `DELETE_IMAGE 7`, `INSTALL_IMAGE 0x18`, `SECURE_INSTALL_BL 0x1 0xd 2` — **Backup SWL OS (`0x18`) + SecBL slot 2** | Yes |
| — | *`RESTART_SYSTEM`* | — | — | **Reboots into newly installed SWL OS (`image_000b.bin`)** | Yes |
| 7 | `4011101` | 1.97 MB | `SiRF_III/V` / `DUMMY` | GPS receiver firmware | **No (`DUMMY`, non-nav)** |
| 8 | `4010109` | 3.60 MB | `MMP_MID` | `INSTALL_IMAGE 8` — **TI C64x+ Audio/Voice DSP firmware (`image_0008.bin`)** | Yes |
| 9 | `4010117` | 301 KB | `MMP_MID` | `DELETE/INSTALL_IMAGE 22` — **Car equaliser tables and two chimes (`image_0016.bin`)** | Yes |
| 10 | `4010102` | 20.64 MB | `MMP_MID` | `COPY_IMAGE 0x18 0xb`, `INSTALL_IMAGE 0x19`, `RUN ssw_LtConfigConvert.exe` — **Main Multi-XIP WinCE 6.0 OS (`image_0019.bin`)** | Yes |
| 11 | `4010107` | 57.40 MB | `MMP_MID` | `RUN DeleteFolder.exe`, `INSTALL_FS_FILES` — **NAND Flash `\WINDOWS\` (410 files), `\SSW\SysCfgConfig\`, `\CVTO\`, `\RESFIAT\`** | Yes |
| 12 | `4010132` | 828 KB | `DIAG_FGA` / `CHR` | `INSTALL_FS_FILES` — **`ssw_DiagServer.dll` (AUTOSAR UDS server)** | Yes (`FGA`) |
| 13 | `4010134` | 33.19 MB | `MMP_MID` | `INSTALL_FS_FILES` — **`\NAND Flash\RESFIAT\resource.file` (HMI bitmaps, 24 fonts, 18 langs, 17 skins)** | Yes |
| 14–15 | `4010108` / `401010a` | 36.4 + 95.6 MB | `VP2_NAV` / `DUMMY` | TomTom Navigation executables, TTFs, PNGs, WAVs | **No (`DUMMY`)** |
| 16–18 | `4010141`–`4010143` | 51 + 50 + 47 MB | `VP2_ECE` / `DUMMY` | European Voice Recognition / TTS language packs (`eng`, `ged`, `ita`, `ptb`, `dun`, `frf`, `spe`, `trt`, `plp`, `ptp`, `rur`) | Yes (`ECE`) |
| 19–20 | `4010144`–`4010145` | 28.6 + 14.3 MB | `VP2_NAFTA` / `DUMMY` | North American VR/TTS packs (`frc`, `spm`, `enu`) | **No (`DUMMY`)** |
| 21 | `401013e` | 13.27 MB | `VP2_ECE` / `NAFTA` | Speech recognition acoustic/grammar models (4,569 `.isu`/`.lcf`/`.dcb` files) | Yes (`ECE`) |
| 22 | `4010130` | 4.17 MB | `VP2_SDARS` / `DUMMY` | SiriusXM channel logos (199 JPGs, 190 PNGs, 3 DBs) | **No (`DUMMY`)** |
| 23 | `401010b` | 7.34 MB | `MMP_MID` | `INSTALL_IMAGE 10` — **Manufacturing/Test OS (`image_000a.bin`, build `12.00.13.01`)** | Yes |
| 24 | `40101a0` | 54 KB | `MMP_MID` | `VP2_COPY_FRONT_MAPPING` (`front_cst_000E.xml` for 940 EU) + `UPDATE_SYS_CONFIG` | Yes |
| 25–26 | `40101a1` / `40101a2` | 3.48 MB / 15 KB | `VP2` / `DUMMY` | `LOAD_ECU_BLOCK DAL1: 2 /SWL/PreloadedApps.zip` — **Preloaded CABs (`UConnectApp` 5.18.2, `UpdateManager` 5.4.1, `EMEA_Config` v2)** | Yes |
| 27 | `4010140` | 344 B | `MMP_MID` | `SET_CLEAN_HIVE_FLAG 1`, `DELETE_EMBREG_ID 0x050080E0` — **Trigger clean registry hive on next normal boot** | Yes |

---

## 3. Dual-OS Update Sequence & Recovery Architecture

1. **Stage 1 (In Main OS or Bootloader):** `SSW_SWLMEDIADETECTOR.DLL` detects `\Hard Disk\Auto\EcuOrder.txt` (or SMB `SWL_SHARE` over `192.168.1.100:50001`), checks `ALLOW_SELFGRADES` and `CHECK_MEDIUM_VERSION`, verifies RSA signatures, and switches boot mode to `BOOTMODE_SWL`.
2. **Stage 2 (Bootloader & SWL OS Update):** Installs EBoot (`4010104`), SWL OS slot `0x0B` (`4010101`), PIC MCU (`4010110`), and backup SWL OS slot `0x18` + backup SecBL (`401010d`), then executes `RESTART_SYSTEM` into the newly flashed SWL OS (`image_000b.bin`).
3. **Stage 3 (Main OS & Filesystem Update inside SWL OS):** Runs `ssw_SWLBasicGUI.dll` (`FONT_26R.bin`, `SWL_Images.fli`), updates DSP (`4010109`), jingles (`4010117`), Main Multi-XIP OS (`4010102`), runs `DeleteFolder.exe` and unpacks NAND Flash (`4010107`), diagnostics (`4010132`), HMI resources (`4010134`), speech packs (`401013e`, `4010141`–`43`), SysCfg (`40101a0`), preloaded apps (`40101a1`–`a2`), and sets `SET_CLEAN_HIVE_FLAG 1` (`4010140`).
4. **Application-Level Updates (Independent of SWL):** Handled separately by `CVTOAPPMANAGERDRV.DLL` (USB `\Hard Disk\Applications\` or OTA via `UpdateManager.exe` polling `https://uconnect.mobility-managed.com/mms/uconnect/ws/...`, which is now retired).

---

## 4. Compatibility Notes

- **Baseline `12.00.24.01`:** Installed and verified on the owner's Giulietta (upgraded from `11.02.00.00`, which is unobtainable publicly).
- **No 13.x Upgrade:** Community projects like `enhance-uconnect-5` target `13.00.78.01` (different `CMD.EXE` custom digest `8e0756…` vs 12.x `d00e2ff5…`, `UConnect.Utility 5.21.0.24663` vs 12.x `5.18.2.21993`, and different binary hashes across all 260 non-metadata files). All research and tooling stays pinned to **12.00.24.01**.
