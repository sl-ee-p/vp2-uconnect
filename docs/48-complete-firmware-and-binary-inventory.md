# 48 — Complete Firmware Fragment, Auxiliary OS, Companion MCU & Utility Inventory

> **Evidence note:** Every fact in this chapter is **STATIC** (extracted directly from the `VP2_CO_12.00.24.01` fragments, XIP images, PE headers, and binary strings). None of the factory test/bootloader/flashing utilities have been executed on the owner's unit (Hard Rules #2 & #3). Current truth: [24 §0](24-evidence-and-unknowns.md).

This chapter completes the 100% inventory of the `VP2_CO_12.00.24.01` software distribution: every fragment `install_script.txt`, `EBoot` (`image_0002.bin`), `TestOS` (`image_000a.bin`), `SWL OS` (`image_000b.bin`) & updater DLLs, the dual-architecture companion MCU (`4010110`), auxiliary radio/GPS firmware blobs, and every executable shipped under `\NAND Flash\WINDOWS\`.

---

## 1. Complete 27-Fragment Package & `install_script.txt` Map (**STATIC**)

All 27 fragment directories in `VP2_CO_12.00.24.01` (`AUTO/4010*`, carrying 48 variant `install_script.txt` files across all 27 fragments) and their exact `install_script.txt` directives:

| Fragment | Target Variant | Payload | Exact `install_script.txt` Commands |
|---|---|---|---|
| `4010101` | `MMP_MID` | `image_0001.bin` (SecBL), `image_000b.bin` (SWL OS, 13.37 MB), `image_000d.bin` (Backup SecBL) | `DELETE_IMAGE 0 0x19` → `DELETE_IMAGE 0 0xb` → `INSTALL_IMAGE_PARAMS 0xb 0 0xAA0000` → `SECURE_INSTALL_BL 0x1 0xd 1` |
| `4010102` | `MMP_MID` | `image_0019.bin` (Main Multi-XIP OS, 20.64 MB) | `COND_DELETE_IMAGE 0xb 0x18` → `COPY_IMAGE 0x18 0xb` → `INSTALL_IMAGE 0x19` → `RUN_EXECUTABLE ssw_LtConfigConvert.exe 10000` |
| `4010104` | `MMP_MID` | `image_0002.bin` (EBoot, 524 KB) | `INSTALL_IMAGE 2` |
| `4010107` | `MMP_MID` | `\NAND Flash\*` (532 files, 57.39 MB: 410 in `WINDOWS/`, 122 data/config) | `RUN_EXECUTABLE DeleteFolder.exe 10000` → `INSTALL_FS_FILES` |
| `4010108` | `VP2_NAV` / `DUMMY` | TomTom NAV executables (`ttn.exe` 24.4 MB, `Qt4`, `SceneComposer`, `SceneRenderer`) | `INSTALL_FS_FILES` → `RUN_EXECUTABLE DeleteFolder.exe 10000` *(skipped on non-nav)* |
| `4010109` | `MMP_MID` | `image_0008.bin` (TI C64x+ DSP, 3.60 MB) | `INSTALL_IMAGE 8` |
| `401010a` | `VP2_NAV` / `DUMMY` | `\MMC_Card\*` (2,678 NAV asset files, 95.49 MB) | `INSTALL_FS_FILES` *(skipped on non-nav)* |
| `401010b` | `MMP_MID` | `image_000a.bin` (Test OS / TSW, 7.34 MB) | `INSTALL_IMAGE 10` |
| `401010d` | `MMP_MID` | `image_0001.bin`, `image_000d.bin`, `image_0018.bin` (Backup SWL OS, 13.37 MB) | `DELETE_IMAGE 0 7` → `INSTALL_IMAGE 0x18` → `SECURE_INSTALL_BL 0x1 0xd 2` |
| `4010110` | `MMP_MID` / `MMP_MID_PIC_78K` | `image_0100/0117.bin` (HC08) & `image_8000/8017.bin` (78K0R) | `UPDATE_PIC 0x100 0x117` (HC08) or `UPDATE_PIC 0x8000 0x8017` (78K0R) |
| `4010117` | `MMP_MID` | `image_0016.bin` (car equaliser tables and two chimes, 300 KB) | `DELETE_IMAGE 0 22` → `INSTALL_IMAGE 22` |
| `4010130` | `VP2_SDARS` / `DUMMY` | SiriusXM SDARS NAND assets (394 files, 4.16 MB) | `INSTALL_FS_FILES` *(NAFTA SDARS only)* |
| `4010132` | `DIAG_FGA` / `DIAG_CHR` | `ssw_DiagServer.dll` (827,904 B) | `INSTALL_FS_FILES` |
| `4010134` | `MMP_MID` | `\NAND Flash\RESFIAT\resource.file` (33.18 MB) | `INSTALL_FS_FILES` |
| `401013e` | `VP2_ECE` / `VP2_NAFTA` | `\NAND Flash2\*` (3,580 ECE / 983 NAFTA acoustic files) | `INSTALL_FS_FILES` |
| `4010140` | `MMP_MID` | Clean-hive trigger script only | `INSTALL_FS_FILES` → `SET_CLEAN_HIVE_FLAG 1` → `DELETE_EMBREG_ID 0x050080E0` |
| `4010141`–`43` | `VP2_ECE` | 11 ECE SVOX TTS/ASR zips (`eng/ged/ita/ptb`, `dun/frf/spe/trt`, `plp/ptp/rur`) | `INSTALL_FS_FILES` → `LOAD_ECU_BLOCK SUM1: 2 \SWL\*.zip` → `DELETE_FILE` |
| `4010144`–`45` | `VP2_NAFTA` | 3 NAFTA speech zips (`frc/spm`, `enu`) | `INSTALL_FS_FILES` → `LOAD_ECU_BLOCK SUM1: 2 \SWL\*.zip` → `DELETE_FILE` |
| `40101a0` | `MMP_MID` | 44 bezel key maps (`FrontVersionMappings/front_cst_*.xml`) | `VP2_COPY_FRONT_MAPPING …/front_cst_NNNN.xml` → `UPDATE_SYS_CONFIG "/NAND Flash/SSW/SysCfgConfig/"` |
| `40101a1`–`a2` | `MMP_MID` | `SWL/PreloadedApps.zip` (`UConnectApp` 3.48 MB & stub 15 KB) | `INSTALL_FS_FILES` → `LOAD_ECU_BLOCK DAL1: 2 /SWL/PreloadedApps.zip` |
| `4010439` | `DAB_HW403/404/406` | `dab_403.fli`, `dab_404.fli`, `dab_st.fli` | `LOAD_ECU_BLOCK MLD1: 2 /SWL/dab_*.fli` |
| `4010541` | `SDARS_X65H2/HA` | `C65firmware_X65H2.bin` (715 KB), `C65firmware_X65HA.bin` (813 KB) | `LOAD_ECU_BLOCK SDR1: 2 /SWL/C65firmware_*.bin` |
| `4011101` | `SiRF_III` / `SiRF_V` | `gps_firmware.bin` (541 KB), `gps_firmware5.bin` (1.43 MB) | `LOAD_ECU_BLOCK MLG1: 2 /SWL/gps_firmware*.bin` |

---

## 2. EBoot (`image_0002.bin`, 524,288 B) (**STATIC**)

- **Header (`0x00..0x2F`):** Magic `0x55AA55AA`, `image_id = 0x0002` (`0x20000` shifted), `payload_size = 0x80000`, `type = 0x0102`, PDB `ebootnor.pdb`, built **`Nov 25 2016 09:17:22`** (`Microsoft Windows CE Bootloader Common Library`).
- **Capabilities:**
  - **Ethernet / TFTP Download (`EthDown`, `EbootSimpleTFTP`):** Drives Micrel **`KS8851`** ISA debug Ethernet (`KS885xDbg_Init`), runs DHCP + Gratuitous ARP + `BOOTME` UDP broadcast, downloads `boot.bin` via TFTP (`BLKSIZE` option).
  - **Serial KITL (`KITLb: SerialInit`):** UART debug console (`g_pKitlUartRegs`).
  - **Flash / InfoLog / DPS Writer:** Opens `IIO` (`ssw_IImageIODrv`) and `INF` (`ssw_InfoLogDrv`) for `BL_BootcfgILRead`/`BLWriteBootCfg`; uses `FlashMDD_Init()` + `DPS_Read`/`DPS_Write` with bad-block relocation (`RelocateNonDPSReservedAreas`), verifying Continental `PPI` headers (`PPI Header verified successfully`).
  - **Unsigned-Only Policy:** Explicitly prints `** ERROR: This boot loader does not support signed .bin images.` and `does not support signed .nb0 images.` (consistent with OS `CertMod` being disabled in [43](43-wince-xip-hives-and-boot-configuration.md)).

---

## 3. Factory Test OS (`image_000a.bin`, 7,340,032 B) (**STATIC**)

- **Build:** `12.00.13.01-sswbuild-20160606-12:23 (GMT)`, 1 XIP region (`VA 0x80640000..0x80CCA68C`, RAM `0x80CD0000..0x8C180000`), **90 modules**, **18 files**.
- **Core Test Engine:** **`ssw_tse_Dispatcher.dll`** (**2,546,176 B**, Continental's Test Script Engine `*-TSE Scriptrecorder-*`), accompanied by `ssw_tseDABTest_DabCore.dll` (552 KB), `ssw_tse_ProxyDrvLoad.dll`, `ssw_tse_SlsStub.dll`, `ssw_DisableNodeObsDrv.dll` (disables watchdog during bench tests!), `USBCustom.dll`, `SdcCustom.dll`, and `LtBufFSD.dll`.
- **Hardware Test Capabilities (from strings):** Direct TI HECC CAN register diagnostics (`CANME`/`CANMD`/`CANTRS`/`CANBTC`/`CANGIF0`), `SPI4` (`Adc_Ltc1598::read_ad()`), `I2C1`, C64x+ DSP (`ssw_TestLibCDsp_plat.h`), DAB core test, and 3 generic sample HWInfo profiles (`HWInfo_VP2_C1_HWE_Sample_GENERIC.fli`, `D1_HWE3`, `D1_Sample_GENERIC_TSW.fli`, 131 KB each).
- **Display Test Patterns:** `Tb_alignment`, `Tb_calibration`, `Tb_flicker`, `Tb_startup`, `Tb_svscreen`, and `Tb_test24` are all standard **PNG images** (`400×240`).
- **Runtime CeLog Config (`AutoRename.cfg`, also in SWL OS & NAND):** Logs to `Hard Disk\runtimecelog`, 150 s rollover, `LogZones = 0x000102e6`.

---

## 4. SWL OS (`image_000b.bin`, 13.37 MB) & Updater Architecture (**STATIC**)

- **SWL OS XIP (`image_000b.bin` / backup `image_0018.bin`):** Build `12.00.24.01-FGA_330-uidt1324-20161125-07:15 (GMT)`, 214 modules, 23 files (`SWLKernel.fli`, `SWL_Images.fli`, `FONT_26R.bin`, `dsp_swl_app.bin` 632 KB minimal DSP image, `DeleteFolder.exe`, plus all peripheral module loaders: `apps_ModuleLoader.dll` `DAL1:`, `ssw_ModuleLoaderPic.dll` `MLP1:`, `dab_ModuleLoader.dll` `MLD1:`, `sdars_ModuleLoader.dll` `SDR1:`, `gps_ModuleLoader.dll` & `SirfVGPSModuleLoader.dll` `MLG1:`, `iboc_ModuleLoader.dll`).
- **`SSW_SWLMANAGER.DLL` (`SWL1:`, 452 KB NAND / 363 KB SWL OS):**
  - Exposes `IOCTL_SWL_SOURCE`, `IOCTL_SWL_USER_INPUT`, `IOCTL_SWL_FRAGMENT_INSTALL`, `IOCTL_SWL_FRAGMENT_UNINSTALL`, `IOCTL_SWL_SEGMENT_INSTALL`, `IOCTL_SWL_UPDATE_NAV` (`IOCTL_SWL_UPDATE_APP` prints `"Not supported anymore"` — app installs were moved to `CVTOAPPMANAGERDRV`).
  - Scans `\Hard Disk\AUTO`, `\Hard Disk\INFO`, `<src>/token.txt`, verifies `.sig` signatures (`*.frg.sig`, `*.txt.sig`, `dir.inf.sig`, `version.txt.sig`), records progress in InfoLog/EmbReg via `SWLEmbReg_*`, and triggers `Drivers\BuiltIn\DIAG_SERVER\POST_PROC` after flashing.
- **`SSW_FRAGPARSERREADER.DLL` & `SSW_FRAGREADER.DLL`:** Parse Continental `.FRG` containers (`fragValidateFragment`, `fragCheckSectionCRC`, `fragCheckSignature`, `fragGetInstallScript`, `fragDecompressData`).
- **`UPDATEVALIDATOR.DLL` (145,920 B):** Standard WinCE ImageUpdate CAB validator (`CAB_Open`, `CAB_VerifyFileSignature`, `DisableSignatureChecks`, `UpdateOrderFromPaths`, embedded `RSA1` public key).
- **`SSW_USERDATAHANDLINGSERVICE.DLL` (`UDH1:`, 51,712 B):** Coordinates factory-reset / user-profile Save/Load across subsystems via WinCE named events (`EventUdhAppLoadData`, `EventUdhAppSaveData`, `EventUdhAppResult`, `EventUdhApp_SDARS_Register`, `EventUdhApp_DAB_Register`, `EventUdhApp_AM_FM_Register`), and knows AppManager registry keys (`AppSCPosition`, `AppLabel`, `AppSWI`, `AppBIPID`, `ConflictingApps`).
- **`SSW_DRIVESERVICEAPPLICATION.DLL` (`MSD1:`, 44,544 B):** K2L ACS/MOST FBlock bridging disc eject (`EJECT.EXE`) and Disc/SD/USB mount state notifications (`DiscMountState`, `SDMountState`, `USBMountState`).

---

## 5. Dual-Architecture Companion MCU (`4010110`) & Auxiliary Firmware (**STATIC**)

Disassembly/strings of **`SSW_MODULELOADERPIC.DLL` (`MLP1:`)** (`SWLPIC_FBShadow` over K2L ACS/MOST) prove that VP2 hardware shipped with **two different companion MCU silicon revisions**, both carried inside fragment `4010110`:

| Image | ID | `MLP1:` Type Tag | MCU Architecture | Confirmed Functions (from strings & vectors) |
|---|---|---|---|---|
| `image_0100.bin` (63,984 B) | `0x0100` | `USERAPP_IMG_HC08` | **Freescale/Motorola HC08 / HCS08** (`SRS` reset reg, `AIS`/`LDHX` opcodes) | Power/sleep controller (`RTCounter POR/ILOP/wakeup`, `go into stop mode!!!`), `BCan`/`CCan`/`ONOFF`/`IGN` wake-up pins, `MAINPCB`/`AMPL` ADC thermal & `UBatt` supervision, `PWM[ch]` illumination, `NOBS` node observer watchdog, built `Jun 25 2014` |
| `image_0117.bin` (63,984 B) | `0x0117` | `SWL_IMG_HC08` | **Freescale/Motorola HC08 / HCS08** | PIC SWL bootloader (`SW_Version_BSL`, `User_Appl`, `SWL_Appl`, `SWL:FbData`, `CRC` verify), **SPI MOST-frame transport** (`WAIT_FOR_1st_FRAME`, `CLEAR_TO_SEND`, `WAIT_FOR_ACK`, `NACK_FRAME`, `RESEND_FRAME`), `jacinto_reset` |
| `image_8000.bin` (65,520 B) | `0x8000` | `USERAPP_IMG_78K0R` | **Renesas / NEC 78K0R** (`0x0000` 16-bit LE vector table, reset `0x00D8`) | Newer board revision (`MMP_MID_PIC_78K`, `SK0RT03I400EV101`) companion MCU user application |
| `image_8017.bin` (65,520 B) | `0x8017` | `SWL_IMG_78K0R` | **Renesas / NEC 78K0R** (reset `0x00D8`) | Companion 78K0R SWL / lifecycle monitor (`LC:State:AutoNode`, `LC:NOBS:AutoNode`, `MonitorOS`, `PicObsCtr_NodeHealthy`, `Shutdown Request`) |

### Auxiliary Peripheral Firmware Blobs (`4010439`, `4010541`, `4011101`)
- **DAB Coprocessor (`4010439`):** `dab_403.fli` (2.59 MB), `dab_404.fli` (2.59 MB), `dab_st.fli` (1.65 MB) — magic `0xAA55AA55`, TI DRx40x DSP (`DSPLink 1_62_02`, `PSP 1.1.4.3`, `EDMA3 1.05`, `ADE`/`AEE` instances), built `Mar 3 2016` / `Nov 4 2013`.
- **SiriusXM SDARS (`4010541`):** `C65firmware_X65H2.bin` (715 KB, `Jun 30 2010`) and `C65firmware_X65HA.bin` (813 KB, `Jun 26 2012`, C++ runtime).
- **GPS Receiver (`4011101`):** `gps_firmware.bin` (541 KB, ARM vectors `ea00003b…`, SiRF III navigation library `NL_KF_Update_NavState`) and `gps_firmware5.bin` (1.43 MB, ARM vectors `ea000046…`, SiRF V with `drvSPISLAVEInit` & NVM UTC restore).

---

## 6. Complete Catalogue of Built-In Executables in `\NAND Flash\WINDOWS\` (**STATIC**)

`\NAND Flash\WINDOWS\` ships **59 `.EXE` files total**: the 11 `udevice.exe`-style user-mode driver hosts listed here (`CVTOBTPHONE`, `CVTODAM`, `CVTOPCF`, `CVTOVF2`, `HS_VP2HSSERVICES`, `HS_VP2SPCSERVICES`, `MSFTBLUETOOTH`, `NAVTTAPPSLOADER`, `SSW_AUTOLAUNCHER`, `SSW_SWLOADING`, `SYSTEMINFORMATION`, plus XIP hosts in [43](43-wince-xip-hives-and-boot-configuration.md)) and **48 standalone/service executables** (including `SERVICESD.EXE`):

| Category | Executables & Statically Proven Functions |
|---|---|
| **Shells & Process Tools** | `CMD.EXE` (70 KB, used by AutoLauncher), `SHELL.EXE` (55 KB), `SERIALSHELL.EXE` (72 KB), `PS.EXE` (7 KB, lists processes/modules via `Toolhelp32`), `KILL.EXE` (5 KB, kills by PID), `SIXCOPY.EXE` (13 KB, recursive copy `/v /e /r /h /q /f /s`) |
| **Memory, Perf & Crash** | `MEMDUMPER.EXE` (15 KB, XML dump of process & page-pool memory), `PAGEPOOLSTATE.EXE` (6 KB), `SSW_PERFORMANCEMONITOR.EXE` (35 KB, per-thread CPU % + TCP server), `PERFMONITORCLIENT.EXE` (5 KB, toggles PerfMonitor), `AUTODW.EXE` (13 KB) & `CAPTUREDUMP.EXE` (4.6 KB, Watson crash dumps) |
| **Registry, InfoLog & SysCfg** | `EMBREGTOOL.EXE` (15 KB: `-x/-r/-w/-d` read/write/delete EmbReg IDs), `TESTEMBREG.EXE` & `TESTEMBREGSEND.EXE`, `ILTOOL.EXE` (10 KB: `-r/-d` read/delete InfoLog FileIDs), `ssw_SysCfgTestApp.exe` (8.7 KB: `-i/-s/-p/-w/-f`), `GETBUILDINFOAPP.EXE` (4.6 KB, prints `\windows\BuildInfo_MMP.txt`), `LOADBOOTCONFIG.EXE` (`\windows\defaultconfig.xml`) |
| **Log & Trace** | `SSW_LTTOOL.EXE` (64 KB: `-co File/Socket/Serial`, `-cx XML`, `-cb Path` on `LAT1:`/`LTS1:`/`ERG1:`), `SSW_LTCONFIGCONVERT.EXE` (22 KB), `SSW_LTFILECOPY.EXE` (6.6 KB) |
| **Networking** | `IPCONFIG.EXE`, `NETSTAT.EXE`, `ROUTE.EXE`, `PING.EXE`, `TRACERT.EXE`, `NDISCONFIG.EXE` (`NDS0:`), `NET.EXE`, `IPSECCFG.EXE`, `CONNMGR.EXE`, `SERVICES.EXE` (`help/list/load`), `SERVICESD.EXE`, `SERVICESSTART.EXE` |
| **AppManager, CAB & .NET** | `CLEANTOOL.EXE` (86 KB, AppManager `DAM1:` cleanup tool), `CVTOCONSOLEHMI.EXE` (119 KB, console AppManager test HMI, writes `\Applications\app_export_1.REG`), `WCELDCMD.EXE` (49 KB, CAB installer), `UNLDCMD.EXE` (12 KB, CAB uninstaller), `CGACUTIL.EXE` (22 KB, .NET CF GAC utility, logs to `\GACLOG.TXT`) |
| **Audio, Bench & Misc** | `ENTHMISERVER.EXE` (295 KB, TCP↔K2L ACS bridge for bench HMI), `EQTOOLSERVERPROD.EXE` (146 KB, TCP↔DSP/ACS EQ/crossover tuning server), `VSPSERVER.EXE` (22 KB, TCP↔DSPLink EC/NR tuning server), `IllumTest.exe` (5.6 KB, sets PWM via `SLS0:`), `WAVPLAY.EXE`, `WAVREC.EXE`, `EJECT.EXE`, `SSW_SELAPP.EXE` (`LazyBootPhaseStart`), `GPS2NAV.EXE` (3.5 KB no-op stub: `"gps2nav.exe does nothing."`) |
