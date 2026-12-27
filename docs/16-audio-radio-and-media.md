# 16 — Audio, Radio, and Media Architecture

> **Evidence note (review 2026-12-22):** this is offline research. Unless a line says *Device*, *DEVICE* or *VERIFIED*, read
> "CONFIRMED" and "STRONG" here as **STATIC** (found in the code), not as behaviour seen on the unit. "SAFE" and "PROVEN" are not
> hardware test results either. Current truth: [24 §0](24-evidence-and-unknowns.md).

This chapter documents how radio tuners, CD playback, USB/SD/iPod/Bluetooth media, audio routing, DSP processing, volume/mute, and steering-wheel controls are partitioned across dedicated hardware, the TI C64x+ DSP, Windows CE native daemons, K2L ACS/MOST FBlocks, and the HMI.

---

## 1. End-to-End Audio, Radio, and Media Architecture

```mermaid
flowchart TB
    subgraph HMI_Layer["UI Layer"]
        HMI["HS_VP2HMI.DLL (Factory Radio / Media / Audio Settings)<br/>hs_radAmFmWrapper | hs_radDabWrapper | hs_entMediaWrapper |<br/>hs_entAudioMasterWrapper | hs_entConnMasterWrapper | hs_entSoundGenWrapper"]
        PLUG["Uconnect LIVE Plugins (TuneIn, Deezer, Custom)<br/>Continental.Audio | Continental.Media(.Streaming) | Continental.Broadcast"]
    end

    subgraph IPC_Bus["K2L ACS / MOST FBlock & Shadow Bus (ACSCLIENT / ACSMOST)"]
        ACS["Local FBlock Bus: TunerShadow | AuxiliaryInputFBlock (CD/USB/SD/BT/AUX) |<br/>AudioMaster | ConnectionMaster | SoundGen | CentralAnnouncementManager"]
    end

    subgraph NativeServices["Native Entertainment Processes (XIP Reg 2/3 & NAND)"]
        RAD["entRadio.exe<br/>RadioAppDeviceDriver (AM/FM)<br/>DABAppDeviceDriver | SDARS<br/>HS_RADPICODE.DLL (7.75 MB RDS PI)"]
        MED["entMedia.exe + ENTMEDIAAPP.DLL<br/>MEDIACORE.DLL (WinCE AutoMedia)<br/>CDROM/ATAPI | AutoUSBMsc | IPDSVC | MTPSVC | BTAVSVC"]
        AUD["entAudio.exe<br/>entAudioCore | entAudioRouter |<br/>entAVconnectionMaster | entPowerAmpDriver |<br/>entSoundGenApp (image_0016.bin chimes)"]
    end

    subgraph DSP_HW["TI C64x+ DSP & Hardware Subsystems"]
        DSP["C64x+ DSP (image_0008.bin, 3.6 MB @ 0x8E100000+)<br/>Bitstream Rings | Car EQ (AVcarEQCfgCstFile.xml) |<br/>EC/NR (VSPCfgFGA_*.bin) | Mixing & Ducking"]
        HW["AM/FM Tuner IC | PLDS/Tanashin CD Drive |<br/>USB Host | CSR BT (A2DP SBC / SCO PCM) |<br/>Power Amplifier | Cabin Speakers & Mic"]
    end

    HMI <--> ACS
    PLUG --> AUD & MED & RAD
    ACS <--> RAD & MED & AUD
    RAD & MED --> AUD
    AUD -- "DSPLink + ssw_IDarteAuDrv" --> DSP
    DSP --> HW
    RAD & MED --> HW
```

---

## 2. Subsystem Breakdown: Hardware vs. DSP vs. Services vs. HMI

### 2.1 Audio Routing, Volume, EQ, and Jingles
- **Hardware & C64x+ DSP (`image_0008.bin`, `ssw_IDarteAuDrv.dll`, `entPowerAmpDriver.dll`, `entHeadphoneAmpDriver.dll`):**
  - Real-time audio mixing, parametric car equalization (`SSW/SYSCFGCONFIG/AVcarEQCfgCstFile.xml`, 159.8 KB — vehicle-specific acoustic tuning), volume/mute ramping, and hands-free EC/NR (`CVTO/ECNR/VSPCfgFGA_*.bin` + `EcNrFGA940CfgCstFile.xml` for Giulietta 940) execute on the **TI C64x+ DSP**.
  - System chimes, warning tones, and touch beeps are MP3 files: `\NAND Flash\APPLICATIONS\SOUNDS\ALERT1.mp3`, `CONF1..3.mp3`, and two in partition **`image_0016.bin`** (fragment `4010117`, 300 KB; the rest of it is equaliser tables, [46](46-native-subsystems-speech-dsp-mcu-and-syscfg.md) §4), played by `entSoundGenApp.dll` (`hs_entSoundGenWrapper.dll` / `IJinglePlayer`).
- **Native Services (`entAudio.exe`, `entAudioCore.dll`, `entAudioRouter.dll`, `entAVconnectionMaster.dll`, `entProdAudioApp.dll`):**
  - Started in **XIP Region 2** (fast boot) so radio/chimes work before GWES/HMI finishes booting.
  - Arbitrate audio source focus across 20 `AudioSource` types (`TUNER_FM`, `TUNER_AM`, `ENTERTAINMENT_DAB`, `USB`, `CD`, `BT (=11)`, `AUXIN`, `SD_CARD`, `STREAMING`, `VIA_MOBILE`, `JINGLE`, `TEL`, `SPEECH_PROMPT`).
  - Handle hardware volume knob, mute button, speed-dependent volume, phone/PDC/TTS ducking, and thermal protection (`AmplifierHotPopup`).
- **HMI (`HS_VP2HMI.DLL`):** Displays `VolumePopupActive`, `AudioMute`, and `AudioSettings` (bass/mid/treble, balance/fade, loudness, speed volume) via `hs_entAudioMasterWrapper.dll` and `hs_entConnMasterWrapper.dll`.

### 2.2 Radio Tuner (AM/FM, DAB, SDARS)
- **AM/FM (`entRadio.exe`, `RadioAppDeviceDriver.dll`, `AMFM_SKD_API.DLL`, `ANTENNADIAGNOSIS.DLL`):**
  - Hardware tuner controlled by `RadioAppDeviceDriver.dll` (XIP Region 2 for fast audio startup).
  - Supports FM/AM bands, RDS PS/RT/RT+, AF (Alternative Frequency), REG (Regional), TP/TA (Traffic Announcements via `CentralAnnouncementManager`), PTY, presets, and station list scanning (`amFmTuner*` API in `hs_radAmFmWrapper.dll`).
  - **`HS_RADPICODE.DLL` (7,754,752 B):** Exports `GetStationNameForDynVocab` — RDS PI-code database used by speech recognition (`HS_VP2SPC.DLL`) for voice tuning.
- **DAB (`DABAppDeviceDriver.dll`, `DABSDKNATIVE.DLL`, fragment `4010439`) & SDARS (`SDARS_AUDIOSOURCE.DLL`, fragment `4010541`):**
  - Present in software image; inactive/dummy on owner's EURO non-DAB, non-SDARS Giulietta.

### 2.3 CD Playback
- **Hardware Drivers:** Optical drive mechanisms `ssw_A2I_PLDS.dll` and `ssw_A2I_tanashin.dll` (XIP Region 3) + `atapi.dll`, `cdrom.dll`, `cdfs.dll`, `cdtextprovider.dll`.
- **Media Stack:** `MEDIACORE.DLL` (`CCDAudioSourceClass`, `GetProperties`, `CD-Text`) + `ENTMEDIAAPP.DLL` (`configureInternalCD`, `AuxiliaryInputFBlockApp`). Eject handled by `SSW_DRIVESERVICEAPPLICATION.DLL` (`Eject Set`, `DiscMountState`).
- **HMI:** `HS_VP2HMI.DLL` states `IpcDomainDiscOk`, `IpcDomainDiscNoDisc`, `DiscHotPopup`, `DiscKOPopup`.

### 2.4 USB, SD, iPod, AUX, and Bluetooth Media Playback
- **Core Engine:** **`MEDIACORE.DLL`** (1,419,264 B, Microsoft Windows Embedded Automotive `automedia\mediaplayer\core`) + **`ENTMEDIAAPP.DLL`** (995,840 B, `CMediaComponentsHandler` configuring `InternalCD`, `USB1`, `USB2`, `SD`, `BT`, `AuxAnalog` FBlocks) + `METADATAPARSER.DLL` + `MP4PARSER.DLL` + `GENSRCRDR.DLL`.
- **Codec Modules (`\WINDOWS\`; `ADEMP3DECODER` and `ADESBCDMO` carry DSP message-queue strings, so they look like DSP front-ends, while `SBC`/`SBCDMO` do not):** `ADEMP3DECODER.DLL` (MP3), `ADEAACDECODER.DLL` + `ADEAACFILEREADER.DLL` (AAC), `ADEWMADECODER.DLL` + `AEEWMADMO.DLL` (WMA), `ADESBCDMO.DLL` + `SBCDMO.DLL` + `SBC.DLL` (Bluetooth A2DP SBC), `quartz.dll` (DirectShow).
- **Transport Protocols:**
  - **USB Mass Storage:** `usbh_jacinto.dll` → `autousbmsc.dll` / `autousbdisk6.dll` → `exfat.dll` / FAT32 (`\Hard Disk`).
  - **MTP:** `MTPSVC.DLL`, `MtpProtocol.dll`, `MtpUsbTransport.dll`, `MtpApi.dll`.
  - **iPod / iAP:** `IPDSVC.DLL`, `IPDApi.dll`, `IPDACPAPI.dll` (Apple Auth Coprocessor), `ENTIPODDRM.DLL`, `IPDHID.dll`.
  - **Bluetooth A2DP / AVRCP:** `BTAVSVC.DLL` → `MEDIACORE.DLL` (`CBTAVSourceClass`) → `ENTMEDIAAPP.DLL` (`configureBT`).
- **Album Art:** Decoded for HMI via `HS_IMAGEDECODER.DLL` (`IImagingFactory`).

### 2.5 Steering-Wheel & Hardware Controls
- Front-panel volume/tune knobs and Radio/Media/Mute bezel keys (`front_cst_000E.xml`) feed `ssw_InputDevicesService.dll`; Steering-Wheel Controls (SWC) arrive over CAN (`ssw_ICanDrvProd.dll`). Volume and mute are intercepted directly by `entAudio` / `HS_VP2HMI`, while track seek/preset/back events route to the active entertainment source or focused `APP_TYPE_3RD_PARTY` managed app via `HardKeys` (`SeekUp=105`, `SeekDown=99`, `PresetUp=85`, `PresetDown=68`, `Voice=83`). (*Static: CONFIRMED for bezel & managed `HardKeys`; CAN SWC routing STRONGLY SUPPORTED.*)

---

## 3. Managed Media & Audio APIs (Plugin Accessibility)

| Assembly | Key Interfaces & Methods | Shipped Usage vs. Risk | Confidence |
|---|---|---|---|
| `Continental.Audio` | `IAudio` (`SetEntertainmentSource`, `GetEntertainmentSourceAvailability`, `RegisterAudioClient`, `SetVolume`, `SetMute`); `IJinglePlayer` (`PlaySystemJingle`, `PlayMp3Jingle`) | `SetEntertainmentSource` & `PlaySystemJingle` are **SHIPPED** (`UConnect.AudioService`, `Continental.GUI`). Note: shipped streaming exit code switches back to **`TUNER_FM`**! `SetVolume`/`SetMute` are **API-ONLY** (untested). | **CONFIRMED (Static)** |
| `Continental.Media.Streaming` | `IUrlStreamPlayer` (`SetUrl`, `Play/Pause/Stop`, metadata, custom headers) | **SHIPPED** in `TuneInApp` & `DeezerApp`. | **CONFIRMED (Static)** |
| `Continental.Speech` | `ITtsClient` (`openPrompter`, `addTextChunk`) | **SHIPPED** in `UConnect.AudioService` (Reuters/Twitter read-aloud). | **CONFIRMED (Static)** |
| `Continental.Media` | `IMediaPlayer` (`GetTrackInformation`, `GetTimeInformation`, `GetAlbumArt`, `SetDeckStatus`, content browser) | **API-ONLY** — zero callers in shipped LIVE plugins. Whether a plugin can read active USB/BT track metadata safely is **UNKNOWN**. | **CONFIRMED (Absence of callers)** |
| `Continental.Broadcast` | `IAmFmTuner` (`GetStationInfo`, `GetRdsRadioText`, `SetFrequency`, `Seek`, presets), `IDabTuner` | **API-ONLY** — zero callers in shipped LIVE plugins; tuning writes mutate unit state. | **CONFIRMED (Absence of callers)** |
