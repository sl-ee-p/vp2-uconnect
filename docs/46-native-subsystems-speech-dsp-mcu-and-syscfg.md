# 46 — Native SDK Backends, Speech/SVOX (`SPC1:`), C64x+ DSP, Jingles, PIC MCU, and `SysCfgConfig`

> **Evidence note:** All findings in this chapter are **STATIC** binary inspections of `VP2_CO_12.00.24.01` native DLLs, DSP/MCU/Jingle images, and XML configuration files. None of the uncalled native SDKs have been invoked from custom code on the live unit. Current truth: [24 §0](24-evidence-and-unknowns.md).

---

## 1. Complete Native SDK Backend Audit (9 DLLs) (**STATIC**)

| Native DLL | Size (B) | Exports | Key Imports | Underlying IPC / Bus | State-Mutation & Safety Notes |
|---|---:|---:|---|---|---|
| **`AMFM_SKD_API.DLL`** | 164,864 | 17 | `ACSCLIENT`, `ACSEVENTS`, `ACSMOST`, `ssw_TraceClient`, `COREDLL` | K2L ACS/MOST `amFmTunerShadow` → `entRadio.exe` | Real ACS shadow client (`FiatSDK_RegisterAmFmClient` → `amFmTunerShadowStartup`). 0 shipped callers; shadow coexistence with `HS_VP2HMI` is **UNKNOWN** until M2b. |
| **`ENTMEDIANATIVESDK.DLL`** | 171,008 | 41 | `ACSCLIENT`, `ACSEVENTS`, `ACSMOST`, `ssw_TraceClient`, `COREDLL` | K2L ACS/MOST Media & Browsing shadows → `entMedia.exe` | Real ACS shadow client (`AddShadow`, `InitializeMOSTElement`) for CD/USB/SD/BT (`CBTMediaImpl`). 0 shipped callers; **UNKNOWN** coexistence until M2b. |
| **`ENTAUDIOSDK_API.DLL`** | 71,680 | 26 | `ACSCLIENT`, `ACSEVENTS`, `ACSMOST`, `ssw_TraceClient`, `COREDLL` | K2L ACS/MOST `AM`/`CM`/`SGA` shadows → `entAudio.exe` | Partially **SHIPPED** (`SetEntertainmentSource`, `CurrentMuteState`, `PlaySystemJingle`); `CurrentVolume`/`PlayMp3Jingle` uncalled (**UNKNOWN** until M2b). |
| **`CVTOSDKAPPACCESS.DLL`** | 106,496 | 42 | `COREDLL`, `ssw_TraceClient`, `OLEAUT32` | IPC to `CVTOBTPHONE.DLL` (`BPM1:`) | Partially **SHIPPED** (`HFPServiceStatus`, `PhoneState`, `TrustedPhoneDeviceList`); `CallInfo`/PB/SMS uncalled (**UNKNOWN** until M2b). |
| **`HS_TTSACCESSWRAPPER.DLL`** | 24,576 | 12 | `COREDLL`, `ssw_TraceClient` | `SPC1:` (`HS_VP2SPC.DLL`) | **SHIPPED** (10/14 methods called by `UConnect.AudioService.dll`). Supports `CONNECTION_TYPE_NAV` + `PreProcessingType.NAVIGATION`. |
| **`SDKCONFIGURATION.DLL`** | 40,960 | 144 | `COREDLL`, `ssw_TraceClient` *(opens `ERG1:`/`DCAN1:` via `CreateFile`)* | Read-only EmbReg / HwInfo / Proxi bridge | **100% READ-ONLY** (`DeviceIdentification` & `HardwareVariantInfo` shipped; `Proxi`/VIN/`Powernet*` need owner ruling under Hard Rule #1). |
| **`SDKLIFECYCLE.DLL`** | — | — | `L7e_ssw_sysLifecycle.dll` | `SLS0:` lifecycle service | 0 shipped callers; `Continental.AppManagement.AppLifecycle` (`DAM1:`) is preferred & shipped. |
| **`ENTFRONTENDIPSP.DLL`** | ~16 KB | — | `COREDLL` | `IPS` (`entBackendIPSP.dll`, `entIPSP.exe`) | `IUrlStreamPlayer` **SHIPPED** (TuneIn/Deezer); `IStreamPlayer` (raw buffer push) uncalled. |
| **`CVTOECODRIVESDK.DLL`** | 350,208 | 5 (`ECO_*`) | `COREDLL`, `ssw_TraceClient`, `ole32`, `OLEAUT32`, `EcoTripDll_WinCe5` *(statically links `ProdVehicleAccess` & opens `DCAN1:`)* | Stream driver `ECO1:` (`cvtoVF2.exe`, Order `4880`) | **CONFIRMED STATIC:** Directly calls `ssw_VecAccAddEventNotification` (`ProdVehicleAccess` CAN signal registration) and opens `DCAN1:`. Therefore **`ECO1:` is CAN-backed** and requires an explicit owner ruling under Hard Rule #1. *(Review 2026-12-23: the DLL also contains a CAN **write** path, `ssw_VehicleNetworkSendSignal()`, so `ECO1:` must not be treated as read-only.)* |

---

## 2. Speech Engine & SVOX TTS (`HS_VP2SPC.DLL`, `SPC1:`) (**STATIC**)

- **Binary:** `HS_VP2SPC.DLL` (4,689,408 B, `Order = 5120`, hosted in `HS_VP2SPCSERVICES.EXE`, `ProcGroup 0x00B1`).
- **Dependencies:** `ACSCLIENT.dll`, `ACSEVENTS.dll`, `ACSMOST.dll`, **`svoxdll.dll`** (SVOX Pico/Automotive TTS engine), `MMTimer.dll`, `dsplinkapi.dll`.
- **Audio Ducking Architecture:** Contains `Speech::Audio::ConnectionControlFactory` connected to `entAudio.exe` via K2L ACS/MOST (`SPEECH_PROMPT` audio source = `6`).
- **Managed TTS Navigation Mode (`Continental.Speech.TtsAccess.Types`):**
  - `AudioConnectionType`: **`CONNECTION_TYPE_NAV (0)`**, `CONNECTION_TYPE_TEXTREADER (1)`, `CONNECTION_TYPE_APP_LOW (2)`, `CONNECTION_TYPE_APP_NORMAL (3)`, `CONNECTION_TYPE_APP_HIGH (4)`.
  - `PreProcessingType`: `NONE (0)`, `DIALOG (1)`, **`NAVIGATION (2)`**, `READER (3)`.
  - `Priority`: `INFO (2)`, `ANNOUNCEMENT (3)`, `EMERGENCY (4)`.
  - *(Using `ITtsClient` from our own plugin — especially language selection and audio ducking over FM/BT — remains **UNVERIFIED on the unit** and must be tested parked in M2b/M4.)*
- **Installed ECE Speech/TTS Language Packs (mounted on NAND `Part02 = \SpeechSrc`):**
  - `4010141` (51.2 MB): `eng.zip`, `ged.zip`, `ita.zip`, `ptb.zip`
  - `4010142` (49.8 MB): `dun.zip`, `frf.zip`, `spe.zip`, `trt.zip`
  - `4010143` (47.0 MB): `plp.zip`, `ptp.zip`, `rur.zip`
  - `401013e` (13.3 MB): 4,569 acoustic/grammar files (`.isu`, `.lcf`, `.dcb`).

---

## 3. TI C64x+ DSP Firmware (`image_0008.bin`, 3,601,080 B) (**STATIC**)

- **Outer Continental Flash Header (`0x00..0x2F`, 48 B):** Magic `0x55AA55AA`, `image_id = 0x0008`, `payload_size = 0x36F2B8`, `type = 0x0102`.
- **Inner `"Conti\0"` DSP Loader Header (`0x30..0x43`):** Magic `"Conti\0"`, format version `0x0031`, payload length `0x36F286`, **DSP entry point `0x8E869500`**.
- **Load Segment Table (`0x44+`, 12-byte records):** Loads code & initialized data into upper DDR **`0x8E100000`–`0x8E86DEAC`**:
  - Primary code/DSP-BIOS segment: `0x8E100000`, size `0x2D5EA0` (**2,973,344 B**).
  - Secondary data/table segments: `0x8E791138` (`0x49D49` B), `0x8E800688` (`0xFC64` B), `0x8E810300` (`0x7CC0` B), `0x8E8271E0` (`0x6480` B), `0x8E838140` (`0x44E0` B), `0x8E844620` (`0x3360` B), etc.
- **Confirmed Subsystems Running on the C64x+ DSP:**
  - `AudioRouter` & `ADE` (`ADE Instance Has to be handled in audio_main` — audio decode engine: MP3/AAC/WMA/SBC; `WMA8ENC_TII_ENCODER Rev 1.13.10 C64XPLUS`).
  - `CVsp` hands-free Voice Signal Processing (`ProcessBluetooth`, `ProcessEcnr`, `ProcessUpsample`, `BWE_High_Freq_Gain`, Uplink EQ, `CPU_VSP_min/avg/max`).
  - Speech ASR front-end audio capture (`OnRecognizerAudioFetchFrame`, `ASR pointer`).

---

## 4. Car Equaliser Tables and Two Chimes (`image_0016.bin`, 300,492 B) (**STATIC**)

- **Outer Header (`0x00..0x2F`):** Magic `0x55AA55AA`, `image_id = 0x0016`, build date `20160524`.
- **Contents (corrected 2026-12-27):** **90 tables of 3,080 bytes** (`0x60`–`0x43B30`, 52 of them different) with the filters of the car's equaliser: each entry is on/off, frequency in Hz, gain in dB and Q, for example 95 Hz −7 dB Q 2, 275 Hz −12 dB Q 3, 1,300 Hz −12 dB Q 5. The header at `0x30` gives their size (`0x0C08`) and number (`0x5A`). Then **two MP3 chimes** (`ID3` tags at `0x43B64` and `0x4645C`). Before, this said "raw PCM blocks" and "10 MP3 chimes"; the ten `LAME` marks lie inside the two files.
- `IJinglePlayer.PlaySystemJingle` (`JingleType` `1..13`) goes to `entSoundGenApp.dll` (`SGA1:`). Which program reads this image was not traced.

---

## 5. Companion PIC / Renesas 78K MCU (`4010110`) (**STATIC**)

Fragment `4010110` (`MMP_MID` & `MMP_MID_PIC_78K`, identical payloads) carries four `0x55AA55AA`-wrapped 64 KB flash blocks flashed over SPI by `ssw_ModuleLoaderPic.dll` (`MLP1:`):

| Image | Size (B) | ID | Role (from binary strings) |
|---|---:|---|---|
| `image_0100.bin` | 63,984 | `0x0100` | **PIC User Application:** Power/sleep state machine (`RTCounter POR/ILOP reset`, `RTCounter wakeup`, `no wake up reason, go into stop mode!!!`), `BCan`/`CCan` wake-up supervision, `MAINPCB temperature too low, ADC` thermal monitor |
| `image_0117.bin` | 63,984 | `0x0117` | **PIC Bootloader / SWL App:** `SW_Version_BSL`, `User_Appl`, `SWL_Appl`, `SWL:getOpMode` |
| `image_8000.bin` | 65,520 | `0x8000` | Companion 78K image (`SK0RT03I400EV101`, slot 0) |
| `image_8017.bin` | 65,520 | `0x8017` | Companion 78K image (`SK0RT03I400EV101`, slot 1) |

---

## 6. `SSW/SysCfgConfig` & `40101a0/FrontVersionMappings` (**STATIC**)

- **`\NAND Flash\SSW\SYSCFGCONFIG\`:** Contains XML configuration/map pairs for Audio/EQ (`AVCfgCstFile.xml` 22.7 KB, `AVcarEQCfgCstFile.xml` 159.8 KB `ENT_FILTER_PROPERTIES`), CVTO (`CVTOCfgCstFile.xml` 3.1 KB: `ERG_VP2_CVTO_ATF_STARTUP_WORKAROUND`, `ERG_VP2_CVTO_ECODRIVE`, `ERG_VP2_3RD_PARTY_APPS_FW_ENABLE`), HMI (`HMICfgCstFile.xml`), Variant (`VariantCfgCstFile.xml`), System (`SysCfgCstFile.xml`), and per-carline EC/NR tables (`EcNrFGA940CfgCstFile.xml` for Giulietta 940, `EcNrFGA330*`, etc.).
- **`40101a0/FrontVersionMappings/`:** Contains 30+ `front_cst_XXXX.xml` tables mapping the 16-byte `ERG_PRD_FRONT_KEYID_MAPPING_TABLE` (`0x01008280`). Giulietta 940 EU (`front_cst_000E.xml`) maps `00 01 02 03 04 08 0B 07 0E 05 0F FF FF FF FF FF` (slot 8 = `0x0E` MORE/APPS; NAV variants use `0x09`; SDARS/other variants use `0x0D` or `0x2B`).
