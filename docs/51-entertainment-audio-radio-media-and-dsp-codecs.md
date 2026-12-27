# 51 — Entertainment Stack: Audio, Radio, DAB, Media, Streaming & C64x+ DSP Codecs

> **Evidence note:** All findings below are **STATIC** extractions from decompressed XIP modules (`image_0019.bin`) and NAND binaries (`4010107`). Uncalled radio/media/audio SDKs remain unverified on the live head unit (see [24 §0](24-evidence-and-unknowns.md)).

---

## 1. End-to-End Audio Pipeline (`entAudio.exe` + C64x+ DSP) (**STATIC**)

All entertainment, phone, speech, chime, and streaming audio converges on **`entAudio.exe`** (`ProcGroup`) and the **TI C64x+ DSP** (`image_0008.bin`, `0x8E100000`–`0x8E86DEAC`):

| Component | Device / Location | Exact Proven Responsibilities |
|---|---|---|
| **`entProdAudioApp.dll`** (696 KB XIP) | `AMA1:` | Top-level Audio Master (`AMA_Volume`, `AMA_BalanceFader`, `AMA_TEL_VOL_STEPS_CHANGED_EV`). Subscribes to `ERG1:` coding (`CAudioCodingTable`), `DCAN1:`, `SGA1:`, `CMA1:`, and `eAudAmpCtrlListener`. Runs startup audio diagnostics (`AUD_DIAG_EQ_CURVE_CHANGED`, `AUD_DIAG_SIG_DET_RDY`). |
| **`entAVconnectionMaster.dll`** (345 KB XIP) | `CMA1:` | Audio/Video source arbitration (`CAVConnectionMaster`, `SourceMgrQueue`, `CMfblock`/`CMshadows`, `CM PERSONALIZATION STATE`). Arbitrates active entertainment source (`AM/FM`, `DAB`, `SDARS`, `CD`, `USB1/2`, `SD`, `BT`, `AUX`, `IPSP/LIVE`) vs interrupt/ducking sources (`PHONE`, `SPEECH_PROMPT`, `NAV`, `JINGLE`, `TA/PTY`). |
| **`entAudioCore.dll`** (116 KB XIP) | `ACO` | Controls DSP **APPE** (`IDspAppeSetParameters`) over DSPLink: Bass/Midrange/Treble curves (`CAudioDynamicCtrl`), Loudness, Dynamic Compression, Volume/Mute fade times, Front/Rear Fader, **6-channel speaker gain offsets**, source scaling, AuxIn gain, and DC filter. |
| **`entAudioRouter.dll`** (57 KB XIP) | `ARE` (`DMT1:`) | Controls DSP **ARE** (`IDspAreSet`, `AreProxy`) routing matrix: binds input sources to internal DSP/MOST channels (`mono -> stereo`, `TC9 Left to MOST Mic Beamformer Sink`), manages DSP audio watchdog (`Disable/EnableDspAudioWatchdog`) via `NOH0:`. |
| **`entSoundGenApp.dll`** (239 KB XIP) | `SGA1:` | Chime/Jingle/Beep/PDC generator (`CSoundGenApp`, `ChimeCore Pdc`). Plays MP3 chimes: `\APPLICATIONS\SOUNDS\Warning.mp3` / `Notif.mp3` / `ALERT1.mp3` / `CONF1..3.mp3` via DirectShow **`Async Reader` → `ADE MP3 Decoder`**, plus diagnostic sine-tone generation (`IOCTL_DIAGPS Freq:%dHz`). `image_0016.bin` holds mostly equaliser tables and only two chimes ([46](46-native-subsystems-speech-dsp-mcu-and-syscfg.md) §4). |
| **`entPowerAmpDriver.dll`** (66 KB XIP) | `APA1:` | Power amplifier & NXP Dirana mute/diag controller (`DIRANA_MUTE/UNMUTE`, `DSP_MUTE/UNMUTE`, `TURN_ON_DIAG`, `OPEN_LOAD_DIAG`, `DC_OFFSET_DIAG`, `AC_TWEETER_DIAG`, `PERMANENT_DIAG`, `EXCESS_TEMPERATURE`). |
| **`entHeadphoneAmpDriver.dll`** (25 KB XIP) | `AHP` | I2C headphone/line-out amplifier driver (`ENT_AUDIO_AHP_CTRL`, reads gain/config from `ERG1:`). |
| **`wavedev2_champ.dll`** (40 KB XIP) | `WAV1:` (WinCE WaveAPI) | Bridges WinCE `waveOut`/`waveIn` directly into DSP **DSPLink RingIO** (`Ade_To_Appe_Rio_z%d`, waits for `DSP/UpAndRunning`). Exposes **7 output devices** (`STEREO_1`, `STEREO_2`, `STEREO_3`, `STD`, `CHIME`, `SAPI`, `TEST`) and **8 input devices** (`ECREF`, `BARGE_IN`, `BFP12`, `BFP34`, `BFS12`, `BFS34`, `MOST`, `MIC12`, `SAPI`). |

---

## 2. Broadcast Tuners & Antenna Diagnostics (`entRadio.exe`) (**STATIC**)

- **`RadioAppDeviceDriver.dll` (1,484,800 B XIP, `RAT:`):**
  - Hosts the AM/FM/RDS tuner (`AmFmTuner` K2L ACS/MOST FBlock + `AVConnectionMaster` Shadow, `rad_WavebandFacade`, `rad_BackgroundFacade`).
  - Controls the **NXP Dirana** tuner/DSP chipset (`ContinueAfterDiranaReset`, `GPI1:`, `APA1:`), manages background FM station list scanning, AF/TA/PTY/RT+, and runs a dedicated microcontroller watchdog thread (`radRadioCore_MC_THREAD`).
  - Exposed to `HS_VP2HMI` via `HS_RADAMFMWRAPPER.DLL` (43 exports) and to managed apps via `Continental.Broadcast.AmFmTuner` → `AMFM_SKD_API.DLL` (17 exports, 0 shipped callers).
- **`DABAppDeviceDriver.dll` (1,187,840 B XIP, `DAB:` — plus `DABAppDeviceDriver_DTC.dll` 1.24 MB):**
  - Hosts the DAB/DAB+ tuner FBlock (`BcastDABAppStarterThread`), ensemble/service/component/PTY/DLS/SLS lists, announcements, and diagnostic BER/signal quality reporting (`CDABDiagnosis`). Exposed to managed apps via `Continental.Broadcast.DabTuner` → `DABSDKNATIVE.DLL`.
- **`ANTENNADIAGNOSIS.DLL` (92,672 B NAND, `ADC1:`):**
  - Monitors phantom antenna supply current (`I = %c%d.%02d [mA]`) via PIC (`picInitPicAccess`), detecting `Normal`, `Open`, `OverCurrent`, and `Shortcut to GND` (even on `KeyOFF`), logging DTCs via `ssw_ErrorLogServer_use_io.dll`.

---

## 3. Media Playback, Streaming & DSP-Accelerated Codecs (`entMedia.exe`, `entIPSP.exe`) (**STATIC**)

- **`ENTMEDIAAPP.DLL` (995,840 B NAND, `MEA1:`, hosted in `entMedia.exe`):**
  - Registers **7 K2L ACS/MOST AuxiliaryInput FBlock applications**: `InternalCD`, `USB1`, `USB2`, `SD`, `BT`, `AuxAnalog`, and `ViaMobile`.
  - Wraps **Microsoft Automotive Media (`MEDIACORE.DLL`, 1,419,264 B, 133 exports)**, `ArbitratorApi.dll`, `BTAVAPI.dll` (A2DP/AVRCP), `MTPAPI.dll` (`MTPSVC.DLL` 219 KB), and `IPDAPI.dll` (`IPDSVC.DLL` 330 KB + `ENTIPODDRM.DLL` `ICI1:` Apple auth coprocessor over I2C).
  - `MEDIACORE.DLL` handles media indexing/metadata browsing (`GetFirstCategory`/`GetMetaData`/`GetMediaFileCount`), Bluetooth AV reconnection (`CBTAVConnectionMgr`), and even retains stock Microsoft Auto CD-ripping code (`CCDAudioSourceClass::CreateRipEngine`).
  - Optical CD drive drivers in XIP: `ssw_A2I_PLDS.dll` (131 KB, PLDS mechanism), `ssw_A2I_tanashin.dll` (117 KB, Tanashin mechanism), `ssw_VirtualAtaDriver.dll`, `cdrom.dll`, `cdfs.dll`, `cdtextprovider.dll`.
- **`ENTBACKENDIPSP.DLL` (213,504 B NAND, `IPS1:`, hosted in `entIPSP.exe`):**
  - DirectShow asynchronous HTTP/buffer streaming engine (`CAsyncReader`, `CAsyncOutputPin`, `CRingBuffer` with `fillerThreadFunction`) backing `Continental.Media.UrlStreamPlayer` (used by TuneIn & Deezer) and `Continental.Media.StreamPlayer` (raw buffer push, uncalled).
  - Feeds DirectShow (`quartz.dll`, 606 KB) filter graphs into the **4 C64x+ DSP-accelerated ADE decoders**:
    - **`ADEAACDECODER.DLL`** (57 KB, + `ADEAACFILEREADER.DLL` 48 KB)
    - **`ADEMP3DECODER.DLL`** (56 KB)
    - **`ADEWMADECODER.DLL`** (57 KB, + `AEEWMADMO.DLL` 32 KB encoder)
    - **`ADESBCDMO.DLL`** (33 KB, + `k.ADESBCDMO.DLL` Bluetooth A2DP SBC decode on DSP!)
  - All 4 ADE codecs attach to the DSP via `dspmanager.dll` (`DSPAttach`/`DSPDetach`) and `dsplinkapi.dll`, sharing 3 DSPLink input instances (**`ade_input_MsgQ_inst0..2`**, **`ade_inrio_inst0..2`**) and 3 return queues (**`ade_gpp_msgq1..3`**).

---

## 4. Factory Bench Tuning Servers in `\WINDOWS\` (**STATIC**)

Three standalone TCP server executables are shipped in `\NAND Flash\WINDOWS\` (not auto-started at normal boot):
- **`EQTOOLSERVERPROD.EXE` (146,944 B):** TCP server bridging PC acoustic tuning tools directly to DSPLink & K2L ACS (`set/get CROSSOVER`, `get FILTER` freq/gain/Q/type, `flushInfoLog`).
- **`VSPSERVER.EXE` (22,528 B):** TCP server for Bluetooth hands-free Voice Signal Processing (EC/NR) tuning via `dsplinkapi.dll` (stores presets under `\Hard Disk\vsp`, uses `\NAND Flash\CVTO\ECNR\VSPCfgFGA_*.bin`).
- **`ENTHMISERVER.EXE` (295,936 B):** TCP-to-K2L ACS bridge for bench testing entertainment FBlocks without the full HMI.
