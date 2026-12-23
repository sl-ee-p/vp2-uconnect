# 43 — WinCE 6.0 XIP Hives, `ceconfig.h`, Driver Boot Order, and OS Trust Policy

> **Evidence note:** Every finding in this chapter is **STATIC** (extracted directly from `VP2_CO_12.00.24.01` `image_0019.bin`, `image_000b.bin`, and `image_000a.bin`). Nothing here has been verified on the live head unit unless explicitly cross-referenced as **DEVICE**. Current truth: [24 §0](24-evidence-and-unknowns.md).

This chapter resolves Priority #1 from [24-evidence-and-unknowns.md](24-evidence-and-unknowns.md) §4: full offline decompression and parsing of the Windows CE 6.0 Multi-XIP ROM registry hives (`boot.hv`, `default.hv`, `user.hv`), `ceconfig.h`, `initobj.dat`, and `nk.exe`/`filesys.dll` trust checks.

---

## 1. XIP ROM Compression & Registry Hive Formats (**STATIC**)

### 1.1 WinCE 6.0 XIP File Compression (`kernel.dll` `0x3326c` / `0x35ed4` / `0x3834c`)
Disassembly of `kernel.dll` inside `image_0019.bin` Region 1 proves that compressed XIP `FILESentry` files (`attr & 0x0800`) and compressed module sections use **standard Microsoft LZX with a 64 KB sliding window (`window_bits = 16`, 32 KB frame size)** wrapped in WinCE's 4096-byte page table:

- **Page Offset Table:** 3-byte little-endian `orig_total`, followed by `ceil(orig_total / 4096)` 3-byte little-endian cumulative chunk end offsets.
- **Per-Page Header (`0x3834c`–`0x383e8`):** `uint32 window_bits` (validated `15 <= window_bits <= 21`; `16` in all 12.00.24.01 files), `uint32 total_uncomp`, followed by one or more `(uint32 comp_size, uint32 uncomp_size, byte[comp_size] lzx_payload)` blocks (`0x381c8` sets frame size `mov r5, #32768`).
- *(Note: `cecompr.dll` in Region 1 separately implements plain MS-XPRESS LZ77 `XPR_DecompressDecode` at `0x1230`–`0x19e8` for IMGFS/storage, whereas XIP ROM files use `kernel.dll`'s LZX-16 decoder.)*

### 1.2 WinCE 6.0 `MIKE` (`FSREGHIVE`) Binary Hive Format
All six decompressed hives (`mainos` and `swlos`: `boot.hv`, `default.hv`, `user.hv`) begin with magic `0x00000400, 0x00000000, "EKIM"` (`0x4d494b45` = `'MIKE'`) and store `FSHEAP` records with 12-byte headers `(type_nibble<<28 | payload_size, reserved, id)`:
- `0xB`: Root table (hive root handles for `HKCR`, `HKLM`/`HKU`)
- `0xC`: Key node (`next_sibling`, `first_child`, `first_value`, `name_len`, UTF-16LE name)
- `0xD`: Value node (`next_value`, `uint16 reg_type`, `uint16 data_len`, `uint16 name_len`, UTF-16LE name, inline data)

*Reproduce (review 2026-12-23):* `tools/wince_xip_extract.py extract <image> <dir outside the repo>` then `tools/vp2_platform_audit.py hive <dir>/*.hv`. An independent decoder gives the same bytes for all 16 + 23 files and the counts below. The LZX Intel **E8 translation must be undone**: skipping it corrupts every value containing byte `0xE8` (hive handles break, 12 + 101 keys go unreachable, `HCIWriteTimeout` reads 734696 instead of 65000).

| OS Image | Hive | Decompressed Size | Keys Parsed | Values Parsed |
|---|---|---:|---:|---:|
| Main OS (`image_0019.bin`) | `boot.hv` | 90,112 B | 179 / 179 | 922 |
| Main OS (`image_0019.bin`) | `default.hv` | 487,424 B | 2,174 / 2,174 | 4,477 |
| Main OS (`image_0019.bin`) | `user.hv` | 32,768 B | 47 / 47 | 64 |
| SWL OS (`image_000b.bin`) | `boot.hv` | 77,824 B | 161 / 161 | 757 |
| SWL OS (`image_000b.bin`) | `default.hv` | 139,264 B | 369 / 369 | 1,434 |
| SWL OS (`image_000b.bin`) | `user.hv` | 28,672 B | 8 / 8 | 5 |

---

## 2. Major Previously-Unknown Findings Resolved Statically

### 2.1 Bluetooth CSR H4 UART Warm Baud Rate = `3,250,000 bps` (**STATIC**)
Previously marked **UNKNOWN** across [docs/14](14-bluetooth-and-phone-integration.md), [docs/24](24-evidence-and-unknowns.md), [docs/32](32-pcf-protocol-deep-analysis.md), and [docs/33](33-graphics-and-multimedia-performance.md). Extracted verbatim from `mainos/default.hv` `[HKLM\SOFTWARE\Microsoft\Bluetooth\Transports\BuiltIn\1]`:

| Key | Value | Meaning |
|---|---|---|
| `name` | `"COM3:"` | Backed by `ssw_SerDma2.dll` (`Serial3`, Order `720`, DMA-accelerated UART) |
| `driver` | `"ssw_bthcsruart.dll"` | Continental CSR H4 UART transport driver |
| **`baud`** | **`3250000`** (`3.25 Mbps`) | **Warm H4 UART baud rate** (~325 KB/s raw 8N1 serial ceiling) |
| `coldbaud` | `115200` | Initial power-on / reset baud rate |
| `MapSCOOverPCM` | `1` | HFP voice SCO audio routed over hardware PCM, off the H4 UART |
| `PSKEY_PCM_FORMAT` | `100` | CSR PCM format PS key |
| `PSKEY_PCM_CONFIG32` | `142606340` (`0x08800004`) | CSR PCM configuration PS key |
| `resetdelay` / `HCIWriteTimeout` | `2000` ms / `65000` ms | Controller reset wait & HCI write timeout |
| `sys\HCIPriority256` | `132` | Real-time WinCE thread priority for BT HCI |
| `device\DefaultMtu` / `Auth` / `Encrypt` | `1024` / `1` / `1` | Mandatory BT authentication & encryption |
| `l2cap\NoRoleSwitch` / `LinkPolicy` / `RetransmissionAndFlowControl` | `1` / `5` / `1` | L2CAP policy (`ConnectPacketType = 0xCC18`) |
| `rfcomm\timeout` / `DiscT1` | `0` / `5` | RFCOMM timeout parameters |

**Implication:** The H4 UART (`3.25 Mbps` ≈ 325 KB/s) is **not** a bottleneck relative to A2DP SBC (~45 KB/s). However, **actual car-side PCF throughput and A2DP coexistence under load remain UNKNOWN** until measured on the unit (radio/EDR contention, WinCE `TCPSTK`/SLIP CPU overhead, and CSR controller buffering are not captured by UART baud alone).

### 2.2 No Windows CE 6.0 Trust Module in the Image (**STATIC**; enforcement **INFERRED**)
Previously marked **UNKNOWN** in [docs/08](08-hardware-and-windows-ce.md), [docs/12](12-appmanager-and-installation.md), and [docs/24](24-evidence-and-unknowns.md):
1. `mainos/ceconfig.h` does **not** define `CE_MODULES_CERTMOD`, `CE_MODULES_LVMOD`, or `SYSGEN_TRUST` (only `SYSGEN_CERTS` for crypto/TLS root stores).
2. Neither `image_0019.bin` (all 3 XIP regions) nor `\NAND Flash\WINDOWS\` contains `CertMod.dll` or `LVMod.dll`.
3. `filesys.dll` (`image_0019.bin` Region 1) checks `RequireCertMod` and loads `CertMod.dll` only if configured; `boot.hv` and `default.hv` contain **no** `RequireCertMod` key and **no** `HKLM\Security\Policies` loader restrictions (`HKLM\Security\Policy\APIs` only configures `ConnAPI`/`ExTAPI`/`RIL`/`SMS` telephony APIs).
4. `nk.exe` contains no `OEMCertifyModule` / `CertMod` strings. *(Review 2026-12-23: weak evidence. The OAL's certify hook is a
   function pointer, not a string, so its absence from the strings proves nothing. Items 1–3 and 5 carry the conclusion.)*
5. `devauthkey.dat` (170 B) and `devauthsig.dat` (128 B) in XIP Region 3 are **100% all-zero bytes**.

**Verdict:** The trust module and its registry switch are **absent** from the image (STATIC). It follows, but is only **INFERRED**, that `CreateProcessW` on 12.00.24.01 runs an unsigned `.exe` without an OS-level signature check. **Must still be verified on the unit** before relying on any standalone EXE architecture.

### 2.3 Exact Display, Graphics, TCP/IP, Watchdog, Storage & Services Configuration (**STATIC**)

| Subsystem | Hive Key | Exact Values in `12.00.24.01` |
|---|---|---|
| **Display (`GDI`)** | `HKLM\System\GDI\Drivers` | `Display = "ddi_jacinto_conti.dll"`, `UseVPBEInstance = 1`, `VPBETiming = 8`, `MemBase = 0x80140000`, `MemLen = 0x500000` (5 MB) |
| **Early GFX** | `HKLM\Drivers\BuiltIn\GfxInit` | `ssw_gfxInit.dll` (`GFI1:`, Order `304`), `IoBase = 0x80140000`, `FrameSize = 5242880` (5 MB), `UseVPBEInstance = 1` |
| **LayerManager** | `HKLM\System\Graphic\LayerManager` | **`SwapOSDLayers = 1`**, **`UseCafeFlush = 1`** |
| **TCP/IP Stack** | `HKLM\Comm\Tcpip\Parms` | **`TcpWindowSize = 32768`**, `IpEnableRouter = 0`, `EnableDHCP = 1`, `SendThreadWakeupInterval = 4`, `EnhanceTCPSend = 1`, `AttemptFastPath = 1` |
| **PCF Defaults** | `HKLM\Drivers\BuiltIn\PCFLink` / `PCFConnMgr` / `PCFIAP` | EU Type 1 baked into `default.hv`: UUID `{2AA1B750-4346-420E-80CF-8F38CE1AD163}`, `192.168.1.2` → `192.168.1.0/27` via `192.168.1.1`, `AutoStartOn = 1`, `ProtocolName = "com.nuance.pcf.fiat.eu.v1"` |
| **OS Watchdog (`NOH`)** | `HKLM\Drivers\BuiltIn\NOH` | `ssw_NodeObserverHost.dll` (`NOH0:`, Order `448`, `sswSysLifecycle.exe`): `StartTimeout = 180`, `RestartTimeout = 120`, `Heartbeat2Pic_RefreshTimeout = 1144`, `Config = 1020` |
| **Lifecycle (`SLS`)** | `HKLM\Drivers\BuiltIn\SLS` | `L7e_ssw_sysLifecycle.dll` (`SLS0:`, Order `320`, `sswSysLifecycle.exe`): `SLS_RestartDelay = 10`, `PMC_Config = 1`, `PLS_Config = 828`, `PMC_ConfigTimeouts = 3315250` |
| **RTP Watchdog** | `HKLM\Drivers\BuiltIn\RTP` | `ssw_PowerIcc2.dll` (`RTP1:`, Order `416`, `ssw_NetworkProt.exe`): `RTP_WDogTrigPercentage = 66`, `RTP_WDogTrigPeriodLazy = 30000`, `RTP_WDogTrigPeriodHeavy = 8000` |
| **NAND Storage** | `HKLM\System\StorageManager\Profiles\NandFlashDisk` | `Autoflashmdd.dll` (`DSK2:`) + `Autoflashpart.dll`, `EXFAT` + `FormatTfat = 1`, `FormatClusterSize = 4096`. `Part00`: unmounted; **`Part01`**: **`\NAND Flash`** (`MountAsBootable = 1`, `MountAsRoot = 1`); **`Part02`**: **`\SpeechSrc`** (`AutoMount = 1`) |
| **Removable Media** | `HKLM\System\StorageManager\Profiles\*` | `USBHDProfile` → **`\Hard Disk`** (`BufferSize = 256`); `SDMemory` → **`\SD_Card`**; `MMC` → **`\MMC_Card`**; `PCMCIA` → `\Storage Card`; `CDProfile` → `\CDROM Drive` |
| **WinCE Services** | `HKLM\Services\*` | **Disabled (`Flags = 4`):** `TELNETD`, `FTPD`. **Enabled:** `HTTPD` (`Order = 8`, `NTLM = 1`, `Basic = 0`, `VROOTS / = \windows\`, `/WebAdmin = httpdadm.dll`), `OBEX`, `SyncMGRSvc`, `MAPMGRSvc`, `MNSSvc`, `OPPSvc`, `SMSRouter`, `SMD` (`ssw_SWLMediaDetector.dll`), `CFG` (`ssw_ISysCfg.dll`), `SNApi`, `ssupdate` |

---

## 3. Exact `HKLM\Init` & 24-Process `UserProcGroup` Architecture (**STATIC**)

### 3.1 `HKLM\Init` Launch Sequence
| OS | Key | Executable | Dependency |
|---|---|---|---|
| Main OS (`default.hv`) | `Launch30` | `gwes.dll` | `Depend30 = 0x000a` |
| Main OS (`default.hv`) | `Launch40` | `device.dll` | `Depend40 = 0x001e` (`Launch30`) |
| Main OS (`default.hv`) | `Launch50` | `gps2nav.exe` | `Depend50 = 0x0028` (`Launch40`) |
| Main OS (`default.hv`) | `Launch60` | `servicesStart.exe` | `Depend60 = 0x0028` (`Launch40`) |
| Main OS (`default.hv`) | `Launch100` | `GetBuildInfoApp.exe` | `Depend100 = 0x0014` |
| Main OS (`default.hv`) | `Launch300` | `ssw_SELApp.exe` | *(none)* |
| SWL OS (`default.hv`) | `Launch20/30/60/100` | `device.dll` → `gwes.dll`, `servicesStart.exe`, `GetBuildInfoApp.exe` | `0x0014` (`Launch20`) |

### 3.2 Complete `Drivers\ProcGroup_*` Table (24 Dedicated User-Mode Hosts)
| ProcGroup Hex (Dec) | Host Executable | Hosted Stream Drivers (`Prefix`, `Order`) |
|---|---|---|
| `0x0002` (2) | `servicesd.exe` | WinCE Services (`HTTPD`, `OBEX`, `SMD`, `CFG`, `MAPMGRSvc`, …) |
| `0x0003` (3) | `udevice.exe` (boot) / `msftBluetooth.exe` (default) | `WSS1` (4352), `BTP1` (4432), `BTM1` (4448), `HFP1` (4496), `SMS1` (4592), `CRD0` (8576) |
| `0x0006` (6) | `ssw_NetworkProt.exe` | `RTP1` (`ssw_PowerIcc2.dll`, 416) |
| `0x0007` (7) | `systemServices.exe` | `TDS1` (438), `ILM1` (439), `RTC1`, `DSR1` (773), `LTM1` (4128), `DMP1`/`DAD1` (4144), `DHK0` (4147), `MSD1` (4160), `APD0` (4320), `MSD2` (4640), `SEL1` (8960) |
| `0x0013` (19) | `ADV7180.exe` | Rearview camera decoder (`ADV7180.dll`) |
| `0x0016` (22) | `sswProtocols.exe` | Low-level protocol host |
| `0x0017` (23) | `ssw_SwLoading.exe` | `MLP1` (`ssw_ModuleLoaderPic.dll`, 4656), `SWL1` (`ssw_SWLManager.dll`) |
| `0x001B` (27) | `sswSysLifecycle.exe` | `SLS0` (`L7e_ssw_sysLifecycle.dll`, 320), `NOH0` (`ssw_NodeObserverHost.dll`, 448), `DMT1` (`ssw_DspMonitor.dll`, 480) |
| **`0x0020` (32)** | **`ssw_AutoLauncher.exe`** | **`ALA1` (`ssw_AutoLauncher.dll`, Order `4280`)** |
| `0x0050` (80) | `entRadio.exe` | `DAB1` (4108), `SDR1` (4108), `RCD1` (4149), `ADC1` (4151) |
| `0x0051` (81) | `entAudio.exe` | `ACO1` (512), `ARO1` (528), `CMA` (544), `AMA1` (560), `SGA1` (576), `AHP1` (704) |
| `0x0052` (82) | `entVideo.exe` | `VCE` (`entVideoAppCE.dll`, 688) |
| `0x0053` (83) | `entMedia.exe` | `ARB1` (4560), `MEA` (`entMediaApp.dll`, 4565) |
| `0x0054` (84) | `entVideoSink.exe` | `VSK` (`entVideoSink.dll`, 680) |
| `0x0073` (115) | `entIPSP.exe` | `IPS` (`entBackendIPSP.dll`, 4566) |
| `0x0090` (144) | `cvtoBTPhone.exe` | `BRI1` (4240), `BPM1` (`cvtoBTPhone.dll`, 4865) |
| `0x0091` (145) | `cvtoVF.exe` | Early Vehicle Functions host |
| `0x0092` (146) | `cvtoVF2.exe` | `VEH1` (4197), `HVA1` (4199), `ECO1` (`cvtoEcoDriveNative`/`SDK`, 4880) |
| **`0x0093` (147)** | **`cvtoDAM.exe`** | **`DAM1` (`cvtoAppManagerDrv.dll`, Order `8640`)** |
| `0x0095` (149) | `cvtoPCF.exe` | `PCF1` (`cvtoPCFLinkSrv.dll`, 8630), `PCM1` (`cvtoPCFConnMgr.dll`, 8631) |
| **`0x00B0` (176)** | **`hs_vp2HSServices.exe`** | **`HMI1` (`hs_vp2HMI.dll`, Order `4208`)** |
| `0x00B1` (177) | `hs_vp2SPCServices.exe` | `SPC1` (`hs_vp2SPC.dll`, Order `5120`) |
| `0x00C0` (192) | `navTTappsLoader.exe` | `TTN1` (8448), `SCM1` (8464) |
| `0x00D0` (208) | `systemInformation.exe` | `SID0` (`si_SystemInformationDriver.dll`, 8704) |

---

## 4. Complete Driver Boot-Order Architecture (`Order 1` → `8960`, **STATIC**)

Key milestone ordering from `boot.hv` + `default.hv`:
1. **Early Kernel & NOR (`Order 1–257`):** `NOR1` (`1`, `nor_jacinto.dll`) → `SNC1` (`16`) → `LTS1` (`24`) → `EDM1` (`32`, EDMA) → `SHM1` (`40`) → `DAR` (`48`) → `TMR1` (`56`) → `IIO1` (`160`) → `HWI1` (`176`) → `GPI1` (`192`) → `WTI1` (`208`) → `VLO1` (`224`) → `ERG2`/`ERG1` (`256`/`257`, Embedded Registry).
2. **Early Display, Lifecycle, Audio, UART, NAND (`Order 304–773`):** `GFI1` (`304`, `ssw_gfxInit`) → `SLS0` (`320`) → `ATF1`/`PER1`/`ICD1`/`SET1` (`339`–`345`) → `RTP1` (`416`) → `TDS1`/`ILM1` (`438`/`439`) → `NOH0` (`448`) → `PWM1` (`453`) → `RAT1` (`464`, AM/FM) → `DMT1` (`480`) → `ACO1`/`ARO1`/`CMA`/`AMA1`/`SGA1` (`512`–`576`, Audio) → `IDS1` (`549`, Input) → `SPI3` (`584`) → `ECS1` (`592`, `eCLIB_server`) → `VSK`/`VCE` (`680`/`688`) → `VPE1` (`709`) → `COM3/4/6/7` (`720`, `COM3` = BT CSR!) → `WAV1` (`738`) → `DSK2` (`768`, `Autoflashmdd.dll` NAND) → `DSR1` (`773`, DiagServer).
3. **USB, Media, Input, HMI & AutoLauncher (`Order 4080–4280`):** `POS` (`4080`) → **`HCD1` (`4096`, `usbh_jacinto.dll` USB Host!)** → `DAU`/`DSK7` (`4103`/`4104`) → `TSD1` (`4110`, Touch) → `IDG1` (`4111`, Input GWES) → `VEH1`/`HVA1` (`4197`/`4199`) → **`HMI1` (`4208`, `hs_vp2HMI.dll`)** → **`ALA1` (`4280`, `ssw_AutoLauncher.dll`)**.
4. **Networking, Bluetooth, Media, Speech (`Order 4320–5632`):** `NDIS` (`4336`) → `AFD` (`4368`) → `BTP1`/`BTM1`/`BTA1`/`HFP1`/`IPD1`/`MTP1` (`4432`–`4528`) → `MEA` (`4565`, MediaApp) → `IPS` (`4566`, IPSP) → `BPM1` (`4865`, `cvtoBTPhone`) → `ECO1` (`4880`, EcoDrive) → `SPC1` (`5120`, Speech).
5. **TAPI/PPP, VehicleAccess, PCF, AppManager (`Order 8448–8960`):** `TTN1`/`SCM1` (`8448`/`8464`) → `TAPI`/`PPP` (`8528`/`8544`) → `VAC1` (`8608`, `DevDrivVehicleAccess`) → `PIP1`/`PCF1`/`PCM1` (`8629`/`8630`/`8631`) → **`DAM1` (`8640`, `cvtoAppManagerDrv.dll`)** → `IPA1` (`8641`) → `SID0` (`8704`) → `SEL1` (`8960`).

**Architectural Safety Observation (**STATIC**):** Because `HCD1` (USB, `4096`) and `ALA1` (AutoLauncher, `4280`, in isolated `ssw_AutoLauncher.exe`) initialize **long before** `DAM1` (`8640`, `cvtoDAM.exe`) and in a separate process from `HMI1` (`4208`), failures isolated to `DAM1` or managed apps under `\Applications\` do not block USB or AutoLauncher startup in the boot order. *(Must still be treated cautiously — never rely on unverified recovery behavior; Hard Rules #4 and #5 remain binding.)*

---

## 5. `ceconfig.h` & `initobj.dat` Highlights (**STATIC**)

- **`ceconfig.h` (26,939 B):** Confirms `NETCFV35_MODULES_DOTNETV35`, `FILESYS_FSREGHIVE`, `SYSGEN_EXFAT`/`SYSGEN_TFAT`, `GDIEX_MODULES_IMAGING` (software PNG/JPEG/GIF/BMP encoders & decoders), `SYSGEN_BTH*` (HCI, A2DP, AVDTP, AVCTP, AVRCP), `MMP_MODULES_SSW_BTHCSRUART`, `SERVERS_MODULES_HTTPD`/`HTTPDADM`/`FTPD`/`TELNETD`. Confirms **no** `CERTMOD` / `LVMOD`.
- **`initobj.dat` (52,784 B, UTF-16LE):** Creates `\Windows\www\wwwpub\default.htm`, `\Applications\Startup`, and the `\NAV\*` directory tree (populated only on nav-equipped units).
