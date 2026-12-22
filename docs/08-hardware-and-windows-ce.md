# 08 — Hardware Architecture and Windows CE 6.0 Internals

> **Evidence note (review 2026-12-22):** this is offline research. Unless a line says *Device*, *DEVICE* or *VERIFIED*, read
> "CONFIRMED" and "STRONG" here as **STATIC** (found in the code), not as behaviour seen on the unit. "SAFE" and "PROVEN" are not
> hardware test results either. Current truth: [24 §0](24-evidence-and-unknowns.md).

This chapter documents the TI Jacinto DRA44x hardware platform, memory map, flash partition architecture, boot sequence, Windows CE 6.0 Multi-XIP configuration, and kernel/user-mode driver model.

---

## 1. Hardware Platform (TI Jacinto DRA44x)

### 1.1 Main SoC & Subsystem Chips

| Component | Identification | Primary Evidence (12.00.24.01) | Confidence |
|---|---|---|---|
| **Main SoC** | **TI Jacinto DRA44x** (`J1-DDR` BSP) | Build paths `C:\WINCE600\platform\J1-DDR\…`; drivers `nor_jacinto.dll`, `nand_jacintopdd.dll`, `usbh_jacinto.dll`, `usbfn_jacinto.dll`, `jacinto_usbotg_light.dll`, `sdhc_jacinto.dll`, `edma_jacinto.dll`, `buses_jacinto.dll`, `dspload_jacinto.dll`, `serial_jacinto.dll`, `serdma_jacinto.dll`, `ddi_jacinto_conti.dll`; DSP strings `DRA44XGEM`. | **CONFIRMED (Static)** |
| **ARM Core** | 32-bit ARM (`PE machine 0x01C2`, ARM/Thumb interworking) | Every native `.exe`/`.dll` inspected via `tools/pe_info.py`. ARM926EJ-S class is typical for DRA44x/DM644x, but exact core stepping and MHz clock are not explicitly stated in binaries. | **CONFIRMED (ISA) / HYPOTHESIS (ARM9 clock)** |
| **Audio/Voice DSP** | **TI C64x+ DSP** | `dsplinkapi.dll`, `dspbioslink.dll`, `dspload_jacinto.dll`, and standalone DSP image `4010109/image_0008.bin` (3,601,080 B, header `"Conti\0"`, segments targeting `0x8e100000`–`0x8e870000`, strings `bitstream_ring0..2`, `EVRU_VERSION`, `agcMax_TargetDeviation*`). | **CONFIRMED (Static)** |
| **Display Engine** | **TI VPBE OSD** (`OSDWIN0`, `OSDWIN1`, video plane) driving 5" **400×240** panel | `image_0019.bin` Region 2/3 register strings `OSDWIN0MD/1MD`, `OSDWIN0ADR/1ADR`, `OSDWIN0XP/YP/XL/YL`, `OSDWIN1XP/YP/XL/YL`, `ddi_jacinto_conti.dll`, `ssw_gfxInit.dll`; `Continental.GUI` & `resource.file` native frame size `400×240` (`0x190 × 0xF0`). | **CONFIRMED (Static)** |
| **Video Decoder (RVC)** | **Analog Devices ADV7180** | `ADV7180.exe`, `ADV7180.dll` in XIP Region 2 (`ADV7180 32-lead and 48-Lead devices only`). Handles composite Rearview Camera input. | **CONFIRMED (Static)** |
| **Vehicle/Power MCU** | **PIC / Renesas 78K** companion microcontroller | Fragment `4010110` (`MMP_MID` & `MMP_MID_PIC_78K`, `UPDATE_PIC 0x100/0x117` & `0x8000/0x8017`, 64 KB blocks); `image_0001.bin` SPI protocol (`BL_SPI`, `Init PIC SPI comunication`, `bl_send_pic_req_sleep`/`restart`); `ssw_ModuleLoaderPic.dll`. | **CONFIRMED (Static)** |
| **CAN Controller** | **TI Jacinto HECC1** | `image_0001.bin` (`IRQ_HECC1_INT0`, `IRQ_HECC1_INT1`, `ssw_CANDispatcherInitBoot`), `ssw_ICanDrvProd.dll`. | **CONFIRMED (Static)** |
| **Bluetooth Radio** | **CSR** controller over **H4 UART** | `SSW_BTHCSRUART.DLL` (`HCI:h4:*`, CSR BCCMD/PS keys, `coldbaud` 115200), `BTHCSR.DLL`, `BTHUART.DLL`, `BTHUNIV.DLL`. SCO voice defaults to PCM (`MapSCOOverPCM`). | **CONFIRMED (Static)** |
| **Non-Volatile Storage** | **NOR Flash** (bootloaders, Multi-XIP OS, EmbReg/Infolog) + **NAND Flash** (TFAT filesystem) | `nor_jacinto.dll` (XIP Region 1, `NOR_ReadFlashPageModeDMA_TL`), `nand_jacintopdd.dll`, `AutoFlashMDD.dll`, `AutoFlashPart.dll`. Live listing (`I1_PROG.TXT`) showed 82.6 MB free on the applications/NAND volume. | **CONFIRMED (Static + Device)** |
| **Optical / USB / SD** | **PLDS / Tanashin** CD mechanism (`ssw_A2I_PLDS.dll`, `ssw_A2I_tanashin.dll`, `atapi.dll`, `cdrom.dll`), Jacinto USB Host/OTG (`usbh_jacinto.dll`, `jacinto_usbotg_light.dll`), SDHC (`sdhc_jacinto.dll`) | Present in `image_0019.bin` Region 2 & 3. | **CONFIRMED (Static)** |
| **Optional Tuners / GPS** | **DAB** (`4010439`, `DAB_HW403/404/406`), **SDARS** (`4010541`, `X65H2/HA`), **GPS** (`4011101`, `SiRF_III`/`SiRF_V`) | Not fitted on owner's EURO non-nav, non-DAB Giulietta (dummy fragments selected during update). | **CONFIRMED (Device + Static)** |
| **Debug / Bench Ethernet** | SMSC LAN9118 (`Smsc9118.dll`), SMSC LAN9500 USB-Eth (`smsc9500.dll`), Micrel KS8851 ISA (`KS8851ISA.dll`, EBoot `KS885xDbg_Init`), USB RNDIS (`rndisfn.dll`) | Present in `image_0002.bin`, `image_000b.bin`, `image_0019.bin`, `\WINDOWS\`. Used for factory/bench KITL/TFTP/debugging; not exposed externally in vehicle harness. | **CONFIRMED (Static)** |

---

## 2. Memory Map and RAM Architecture

Extracted directly from the Windows CE `ROMHDR` structures using `tools/vp2_platform_audit.py xip` and `image_0008.bin` segment headers (**CONFIRMED, Static**):

| Image / Partition | Virtual Address Range (`physFirst..physLast`) | WinCE OS RAM Window (`ramStart..ramEnd`) | Free RAM at Boot (`ramFree`) | Notes |
|---|---|---|---|---|
| **SecBL (`image_0001.bin`)** | `0x80100000`–`0x80161A38` (391 KB) | `0x80200000`–`0x80640000` (4.25 MB) | `0x80210000` | Primary/Backup Secure Bootloader (`0x01`/`0x0D`) |
| **EBoot (`image_0002.bin`)** | `0x80100000`–`0x8017CEFC` (500 KB) | `0x82640000`–`0x82E40000` (8.00 MB) | `0x82A03000` | Ethernet/KITL/TFTP bootloader (`0x02`) |
| **Main OS XIP Reg 1 (`image_0019.bin` @ `0x160`)** | `0x80640000`–`0x80A4FA74` (4.06 MB) | `0x81950000`–`0x8C07E000` (**167.18 MB**) | `0x819C3000` | XIPKERNEL: `nk.exe`, `kernel.dll`, `coredll`, `filesys`, `device`, `nor_jacinto`, `boot.hv` |
| **Main OS XIP Reg 2 (`image_0019.bin` @ `0x420160`)** | `0x80A60000`–`0x810B2180` (6.32 MB) | *(shared: `0x81950000`–`0x8C07E000`)* | — | Fast-boot drivers, splash, CAN, audio, lifecycle, DSPLink, `ceconfig.h`, `initobj.dat` |
| **Main OS XIP Reg 3 (`image_0019.bin` @ `0xA80160`)** | `0x810C0000`–`0x81949C14` (8.54 MB) | *(shared: `0x81950000`–`0x8C07E000`)* | — | `gwes.dll`, `ddi_jacinto_conti.dll`, media/radio/CD/USB/MTP/iPod, `default.hv`, `user.hv` |
| **SWL OS (`image_000b.bin`)** | `0x80640000`–`0x811FF938` (11.75 MB) | `0x81200000`–`0x8C180000` (**175.50 MB**) | `0x81270000` | Single-region Software Loading & Recovery OS (`0x0B`/`0x18`) |
| **Test/Mfg OS (`image_000a.bin`)** | `0x80640000`–`0x80CCA68C` (6.42 MB) | `0x80CD0000`–`0x8C180000` (**180.69 MB**) | `0x80D3F000` | Factory test OS (`401010b`, build `12.00.13.01`, `HWInfo_*.fli`, `Tb_*`) |
| **C64x+ DSP (`image_0008.bin`)** | Load addresses `0x8E100000`–`0x8E870000` | — | — | Loaded into upper SDRAM (`0x8E000000`+) for DSP execution & DSPLink POOL/MSGQ |

- **Physical DDR RAM deduction:** The WinCE ARM cached virtual window (`0x80000000` base) extends to `0x8C07E000` (`~192.5 MB`) in Main OS and `0x8C180000` (`193.5 MB`) in SWL/Test OS, while the C64x+ DSP image (`image_0008.bin`) loads at `0x8E100000`–`0x8E870000` (`225–232 MB` offset from `0x80000000`). This **STRONGLY SUPPORTS** a **256 MB physical DDR** configuration (`0x80000000`–`0x90000000`), partitioned roughly into ~192 MB ARM/WinCE (XIP + ~167 MB usable OS RAM), ~31 MB shared/video/DMA/DSPLink pool (`0x8C07E000`–`0x8E000000`), and ~32 MB C64x+ DSP code/data (`0x8E000000`–`0x90000000`). Live `GlobalMemoryStatus` readback on the unit has not yet been performed (*Physical RAM exact size: STRONGLY SUPPORTED, unverified on live unit*).

---

## 3. Boot Sequence and Startup Architecture

```mermaid
sequenceDiagram
    participant PIC as PIC MCU (78K)
    participant BL as SecBL (image_0001 / 000d)
    participant XIP1 as WinCE XIP Reg 1 (Kernel)
    participant XIP2 as WinCE XIP Reg 2 (Early Boot)
    participant XIP3 as WinCE XIP Reg 3 (Main OS)
    participant NAND as NAND Flash (\WINDOWS & \Applications)

    PIC->>BL: Power-on / CAN wakeup / SPI handshake
    BL->>BL: OEMPlatformInit, NOR_InitFlash, HwInfo, Infolog, SHM
    BL->>BL: ssw_CANDispatcherInitBoot (HECC1 CAN Alive NM)
    BL->>BL: Check BootMode (Normal vs SWL) & BL_get_nofBootfailure
    BL->>XIP1: NOR_ReadFlashPageModeDMA_TL -> Load Multi-XIP 0x19 (or SWL 0x0B)
    XIP1->>XIP1: nk.exe, kernel.dll, filesys.dll (boot.hv), device.dll, VP2_BusEnum
    XIP1->>XIP2: Chain XIP Reg 2 (0x80A60000)
    XIP2->>XIP2: ssw_gfxInit + hs_EarlySplashApp (Brand logo on OSD)
    XIP2->>XIP2: sswSysLifecycle, entAudio, dspload_jacinto (DSP image_0008), CAN, Touch/Input, ADV7180
    XIP2->>XIP3: Chain XIP Reg 3 (0x810C0000)
    XIP3->>XIP3: Mount default.hv/user.hv, start GWES, ddi_jacinto_conti, NAND TFAT, Media/Radio/CD/USB
    XIP3->>NAND: Launch user-mode driver hosts & services
    NAND->>NAND: HS_VP2HSSERVICES (HS_VP2HMI.DLL -> HMI1:), HS_VP2SPCSERVICES, CVTODAM (DAM1:), CVTOBTPHONE, CVTOPCF, SSW_AUTOLAUNCHER
    NAND->>NAND: AppManager dam_initThread -> AutoStart UpdateManager (prio 90) & UConnectApp.exe (prio 50)
    NAND->>NAND: UConnectApp.exe -> PluginEnumerator scans PROG\PLUG_* -> Loads offline plugins (EcoDrive, HelloApp 0.2)
```

### Key Boot Mechanisms (CONFIRMED, Static)

1. **Primary & Backup Bootloaders (`0x01` and `0x0D`):** `4010101` and `401010d` carry identical 458,752-byte `image_0001.bin` and `image_000d.bin` binaries (`SECURE_INSTALL_BL 0x1 0xd 1/2`), providing redundant bootloader slots.
2. **Early CAN & PIC Supervision:** `image_0001.bin` initializes HECC1 CAN (`BL_CanAliveSent`) and PIC SPI heartbeats *before* Windows CE starts, so the head unit satisfies vehicle CAN Network Management wake-up timing independently of OS boot latency.
3. **Fast-Boot Multi-XIP Staging:**
   - **Region 1** (`26` modules) brings up the kernel, NOR flash, and `boot.hv` registry hive.
   - **Region 2** (`99` modules) starts **early audio** (`entAudio.exe`, `RadioAppDeviceDriver.dll`), **early rearview camera** (`ADV7180.exe`/`dll`), **early brand splash** (`ssw_gfxInit.dll`, `hs_EarlySplashApp.dll`), **early CAN/vehicle functions** (`ssw_ICanDrvProd.dll`, `cvtoVF.exe`, `cvtoAntiTheft.dll`), and **DSP loading** (`dspload_jacinto.dll`) *before* full GWES, NAND Flash, and .NET CF are ready.
   - **Region 3** (`96` modules) brings up **GWES**, `ddi_jacinto_conti.dll`, NAND Flash (`nand_jacintopdd.dll`, `AutoFlashMDD.dll`, `exfat.dll`), media/USB/CD/iPod/MTP stacks, and `default.hv`/`user.hv`.
4. **Boot-Failure Counter:** `image_0001.bin` tracks boot failures via Infolog (`BL_get_nofBootfailure`). Exact failover threshold and whether it forces SWL OS (`0x0B`) boot are **HYPOTHESIS** (`BL_FallbackEval` shows a path to `BM_SWL`, [35](35-failure-isolation-and-recovery.md) §1; not exercised, never rely on it).

---

## 4. Windows CE 6.0 Configuration, Isolation, and Constraints

| Aspect | Architecture & Constraints | Evidence | Confidence |
|---|---|---|---|
| **OS Version & Kernel** | Windows CE 6.0 (`subsys 9`, `subver 6.0`, `C:\WINCE600\platform\J1-DDR\…`), unified 2 GB user / 2 GB kernel virtual address space per process (CE 6.0 architecture, removing CE 5.0's 32-process / 32 MB slot limit). | PE headers, `kernel.dll`, `oalioctl.dll`, `udevice.exe`, build paths. | **CONFIRMED (Static)** |
| **Driver Isolation (`k.*.dll` vs user-mode)** | Kernel-mode drivers load into `nk.exe` (prefixed `k.*` or kernel-hosted in `device.dll`); user-mode stream drivers run inside `udevice.exe` or Continental's dedicated 14,336 B user-mode host executables (`HS_VP2HSSERVICES.EXE`, `CVTODAM.EXE`, `CVTOBTPHONE.EXE`, `CVTOPCF.EXE`, `SSW_AUTOLAUNCHER.EXE`, etc.). | XIP module list (`k.coredll.dll`, `k.dsplinkapi.dll`, `k.ACSMOSTDriver.dll`, `udevice.exe`) + 11 identical-size host EXEs in `\WINDOWS\`. | **CONFIRMED (Static)** |
| **Managed Runtime** | .NET Compact Framework 3.5 (`MSCOREE.DLL`, `MSCOREE3_5.DLL`, `NETCFAGL3_5.DLL`, `NETCFD3DM3_5.DLL`, `GAC_*_V3_5_0_0`), supporting C# 2.0/3.0 IL targeting CLR `v2.0.50727`. | `\WINDOWS\GAC_*.DLL`; verified executing `mcs`-compiled `Hello2App.dll` on the live unit. | **CONFIRMED (Static + Device)** |
| **OS Loader / Code Signing** | Unsigned CF 3.5 DLLs (`Hello2App.dll`) load via `Assembly.LoadFrom` on the live unit. Whether WinCE `CreateProcessW` enforces Authenticode/trust policy on unsigned native/managed `.exe` files under `\Applications\` is **UNKNOWN** (untested on live unit). | Live `HelloApp 0.2` run; `devauthkey.dat`/`devauthsig.dat` present in XIP Region 3. | **CONFIRMED (DLL) / UNKNOWN (EXE)** |
| **Compression** | XIP ROM files (`boot.hv`, `default.hv`, `ceconfig.h`, `initobj.dat`) are stored in 4 KB pages using WinCE `CECompress` (`cecompr.dll` / `XPR_DecompressDecode`). | `image_0019.bin` `FILESentry` headers + `cecompr.dll` exports. | **CONFIRMED (Static)** |
| **Watchdogs & Lifecycle** | System lifecycle (`sswSysLifecycle.exe`, `L7e_ssw_sysLifecycle.dll`) and AppManager (`CVTOAPPMANAGERDRV.DLL`) supervise native services (`WDOG: ProcessWatchdogStart2`) and managed apps (`RegisterWatchdog`, `StartTimeout`, `ExtendedInit`). | Disassembly of `CVTOAPPMANAGERDRV.DLL`; strings in `CVTOBTPHONE.DLL` and `image_0019.bin`. | **CONFIRMED (Static)** |
| **Resource Constraints** | ~167 MB WinCE RAM at boot (shared by OS, GWES, `HS_VP2HMI` + 33 MB `resource.file` cache, `HS_VP2SPC` + SVOX, `MEDIACORE`, `UConnectApp.exe`, plugins); ~82.6 MB free on NAND flash volume observed post-LIVE. | `ROMHDR` (`image_0019.bin`); live `dir` output (`I1_PROG.TXT`). | **CONFIRMED (Static + Device)** |

---

## 5. What Is Missing / Unverified

- **Decompressed `default.hv` / `boot.hv` / `ceconfig.h`:** Compressed inside `image_0019.bin` (487 KB `default.hv`, 90 KB `boot.hv`, 27 KB `ceconfig.h`). Writing a full `CECompress` decompressor would expose the exact `HKLM\Init` launch order, `HKLM\Drivers\BuiltIn` priorities, and warm Bluetooth UART `baud` rate statically without touching the unit.
- **Exact CPU Clock & Live Free RAM:** Not printed in static binaries; measurable only via a read-only plugin/probe on the unit.
