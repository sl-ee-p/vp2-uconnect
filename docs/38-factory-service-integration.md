# 38 — Factory-Service Integration Technical Dossier

> **Evidence note (review 2026-12-22):** this is offline research. Unless a line says *Device*, *DEVICE* or *VERIFIED*, read
> "CONFIRMED" and "STRONG" here as **STATIC** (found in the code), not as behaviour seen on the unit. "SAFE" and "PROVEN" are not
> hardware test results either. Current truth: [24 §0](24-evidence-and-unknowns.md).

*Deep static audit of the managed Continental GAC SDKs and their underlying native WinCE backend DLLs (`AMFM_SKD_API.DLL`, `ENTMEDIANATIVESDK.DLL`, `ENTAUDIOSDK_API.DLL`, `CVTOSDKAPPACCESS.DLL`, `CVTOLTMIPCSETUPWRAPPER.DLL`, `SDKCONFIGURATION.DLL`, `HS_TTSACCESSWRAPPER.DLL`, `ENTFRONTENDIPSP.DLL`, and `ECO1:`) on firmware `12.00.24.01`. Distinguishes real K2L ACS/MOST shadow implementations from stubs, missing APIs, and unverified runtime behavior.*

---

## 1. Key Architectural Finding: Uncalled SDKs Look Like Real Backends, Not Empty Stubs (**STATIC**; never called on the unit)

A critical question before designing a revamped UI was whether the SDKs absent from Uconnect LIVE 5.18.2 (`Continental.Broadcast`, `Continental.Media`, unused `Continental.Audio` & `SDKcvtoApp` methods) were empty placeholder wrappers. Native binary inspection proves the opposite:

- **`AMFM_SKD_API.DLL` (165 KB)**, **`ENTMEDIANATIVESDK.DLL` (171 KB)**, and **`ENTAUDIOSDK_API.DLL` (72 KB)** all link directly against **`ACSCLIENT.dll`**, **`ACSEVENTS.dll`**, and **`ACSMOST.dll`** — implementing full **K2L ACS/MOST Shadow Clients** that talk directly to the factory `entRadio.exe`, `entMedia.exe` (`MEDIACORE`), and `entAudio.exe` (`AM`/`CM`/`SGA`) daemons using the exact same IPC fabric that `HS_VP2HMI.DLL` uses!
- However, **zero shipped managed apps call `IAmFmTuner`, `IMediaPlayer`, or `IAudio.CurrentVolume`**, so runtime side effects (such as whether multiple ACS shadows coexist cleanly alongside `HS_VP2HMI.DLL`'s own `hs_radAmFmWrapper` / `hs_entMediaWrapper` shadows) remain **UNKNOWN until a read-only probe runs in Experiment M2**.

---

## 2. Service-by-Service Integration Specification

### 2.1 AM/FM Radio Tuner, Station Info & Presets
| Attribute | Details |
|---|---|
| **Managed Interface** | `Continental.Broadcast.IAmFmTuner` / `AmFmTuner` (`GAC_CONTINENTAL.BROADCAST_V1_0_0_0`) |
| **Native Backend** | `AMFM_SKD_API.DLL` (164,864 B, 17 exports) → K2L ACS/MOST `amFmTunerShadow` → `entRadio.exe` |
| **Plugin & Standalone Access** | **Both** (GAC assembly; uses `RegisterAmFmClient(hWnd)` for `WM_BC_AMFM` `0x0B00+` updates) |
| **Read Capabilities** | `GetStationInfo` (`PsName`, `Waveband`, `ProgramID`, `Frequency`, `Pty`, `TpInfo`), `GetRdsRadioText`, `GetSignalInfo` (`SignalStrength`, `Quality`), `GetRdsDateTime`, `GetFmStationList`, `GetFmPresetList`, `GetAmPresetList`, `AmFmTunerState` (`Tuning`/`Tuned`) |
| **Action Capabilities** | `SetFrequency`, `SetWaveband` (`FM`/`MW`/`LW`/`SW`), `Seek` (`SeekUp`/`SeekDown`), `SetPreset` (`NextPreset`/`PreviousPreset`/`Position` — note `Position` must be `> 0` per native check `"position should be more than 0"`) |
| **Safety & Factory Impact** | **Read-only calls: STATIC, side effects UNKNOWN** (0 shipped callers; even a read registers another client beside the factory HMI). Probe parked, one API at a time. Write calls (`SetFrequency`/`Seek`/`RecallPreset`) directly tune `entRadio.exe` — safe only when the user explicitly requests tuning on a custom Radio screen while FM/AM is active. |
| **Unverified** | Zero shipped callers; live ACS shadow coexistence with `HS_VP2HMI.DLL` and whether `GetStationInfo` works while another audio source (e.g. BT) is active (**UNKNOWN** — test in M2). |

### 2.2 Audio Volume, Mute, Source Switching, Jingles & Tone/EQ Gap
| Attribute | Details |
|---|---|
| **Managed Interface** | `Continental.Audio.IAudio` (`AudioCoreFactory.getAudioCoreInterface()`) + `IJinglePlayer` (`JinglePlayerFactory.getJinglePlayerInterface()`) |
| **Native Backend** | `ENTAUDIOSDK_API.DLL` (71,680 B, 26 exports) → K2L ACS/MOST `AM` (AudioMaster), `CM` (ConnectionMaster), `SGA` (SoundGenApp) → `entAudio.exe` |
| **Plugin & Standalone Access** | **Both** (GAC; `RegisterAudioClient(hWnd)` receives `WM_AUDIO` `0x0750+`: `WM_AUDIO_VOLUME_CHANGED`, `WM_AUDIO_MUTE_STATE_CHANGED`, `WM_AUDIO_ENT_SRC_CHANGED`) |
| **Read Capabilities** | `CurrentEntertainmentAudioSource` (20 `AudioSource` values: `TUNER_FM`, `TUNER_AM`, `CD`, `USB`, `BT`, `AUXIN`, `STREAMING`, etc.), `CurrentEntertainmentSourceState`, `CurrentInformationAudioSource`, `CurrentMuteState`, `CurrentVolume`, `MaxVolume`, `MaxVolumeForApps`, `GetEntertainmentSourceAvailability` |
| **Action Capabilities** | `SetEntertainmentSource`, `SetSourceActive`, `SetSourceName`, `SetVolume`, `SetMute`, `PlaySystemJingle(JingleType, JinglePrio)`, **`PlayMp3Jingle(file, prio)`** (`SGA_SDK::playJingle file:%S`), `StopJingle` |
| **Explicit Missing Capability (CONFIRMED)** | **No Bass / Midrange / Treble / Balance / Fader / Loudness / SCV API exists.** *(Corrected 2026-12-27: this is true for managed code only. `HS_ENTAUDIOMASTERWRAPPER.DLL`, which the factory HMI uses, has all of them, but only as a C++ object ([50](50-hs-radpicode-hmi-internals-display-stack-and-secret-menus.md) §2); a C# app would need a native library of ours for it. Never tried.)* |
| **Safety & Factory Impact** | `CurrentEntertainmentAudioSource`, `CurrentMuteState`, `SetEntertainmentSource`, and `PlaySystemJingle` are **CONFIRMED SHIPPED** (`UConnectApp`/`UConnect.AudioService`). `CurrentVolume`/`MaxVolume` are **STATIC** (read-only by name, runtime effect untested). Avoid calling `SetVolume` unless triggered by explicit user action. |
| **Unverified** | `CurrentVolume`, `SetVolume`, `SetMute`, `PlayMp3Jingle` have 0 shipped callers (**UNKNOWN** runtime behavior — probe read-only `CurrentVolume` in M2). |

### 2.3 CD, USB, and Bluetooth Media Playback, Track Metadata & Album Artwork
| Attribute | Details |
|---|---|
| **Managed Interface** | `Continental.Media.IMediaPlayer` (`MediaPlayer.createInstance(MediaType)`) + `IMediaPlayerContentBrowser` (`GetBrowsingControl()`) |
| **Native Backend** | `ENTMEDIANATIVESDK.DLL` (171,008 B, 41 exports) → K2L ACS/MOST `MediaCmd`/`MediaRpt` + `BrowsingCmd`/`BrowsingRpt` (`CUSBImpl`, `CSDImpl`, `CBTMediaImpl`, `CD`) → `entMedia.exe` (`MEDIACORE`) |
| **Plugin & Standalone Access** | **Both** (GAC; `RegisterMediaPlayerClient(hWnd)` receives `WM_MEDIA` `0x0800+`) |
| **Supported Media Types** | `MediaType`: `CD`, `USB_MTP_IPOD`, `USB_MTP_IPOD_2`, `ANALOGUE`, `BT_MEDIA`, `EXT_CD`, `SD_CARD` (`DeviceType` includes `BLUETOOTH`, `BLUETOOTH_10/13/14`, `MSD`, `MTP`, `IPOD`, `CD`) |
| **Read Capabilities** | `GetDeviceInfo`, `GetDeckStatus` (`PLAY`/`PAUSE`/`STOP`/etc.), `GetTrackInformation` (track count & index), `GetTimeInformation` (`TotalTrackTime`, elapsed via `GetTimePosition`), `GetRandomMode`, `GetRepeatMode`, **`GetAlbumArt` / `GetAlbumArtData`** (`AlbumArtReturn`: `DATA_PENDING`/`NO_DATA`/`SUCCESS`/`ERROR`), and via `IMediaPlayerContentBrowser`: **`GetMetaData`** (`MetaDataItem`: `TitleName`, `ArtistName`, `AlbumName`, `GenreName`, `PlaylistName`, `Podcast`), `BrowseFolderData`, `BrowseCurrentPlaylist` |
| **Action Capabilities** | `SetDeckStatus` (`PLAY`/`PAUSE`/`STOP`/FF/RW), `SetTrackPosition` (`NEXT`/`PREVIOUS`/`EXPLICIT`), `SetTimePosition`, `SetRandomMode`, `SetRepeatMode`, `PlaySelectedBrowsedItem` |
| **Confirmed Stub (Negative Finding)** | `StartSelectAuxPlayer` is explicitly unimplemented in `ENTMEDIANATIVESDK.DLL` (`CBaseImpl::startSelectAuxPlayer Warning - not implemented`). |
| **Safety & Factory Impact** | **Read-only calls: STATIC, side effects UNKNOWN** (0 shipped callers; even a read registers another client beside the factory HMI). Probe parked, one API at a time. Write actions (`SetDeckStatus`/`SetTrackPosition`) only affect the active media player. |
| **Unverified** | **All 32 methods have 0 shipped callers.** Critically, whether `CBTMediaImpl` returns AVRCP `TitleName`/`ArtistName`/`AlbumName` (vs play/pause/skip only) and how fast `GetAlbumArtData` returns USB cover art are **UNKNOWN** until M2. |

### 2.4 Bluetooth Connection, Phone State, Incoming Calls, Phonebook & SMS
| Attribute | Details |
|---|---|
| **Managed Interface** | `Continental.Communication.SDKcvtoApp`: `IBluetooth` (`CSDKBTApp`), `IPhone` (`CSDKPhoneApp`), `IPhonebook` (`CSDKPBApp`), `ISMS` (`CSDKSmsApp`) |
| **Native Backend** | `CVTOSDKAPPACCESS.DLL` (106,496 B, 42 exports) → `CVTOBTPHONE.DLL` |
| **Plugin & Standalone Access** | **Both** (GAC; `RegisterApplication(hWnd)` receives `WM_COMMUNICATION_PHONE` `0x0850+` & `WM_COMM_BT`/`PB`/`SMS` `0x0900+`) |
| **Read Capabilities** | **BT:** `HFPServiceStatus`, `MediaServiceStatus`, `LocalBTFriendlyName`, `ModuleState`, `TrustedPhoneDeviceList`, `TrustedMediaDeviceList`. **Phone:** `PhoneState` (`SignalStrength`, `BatteryLevel`, `OperatorName`, `RegistrationStatus`, `RoamingStatus`, `AvailableActions`), **`CallState` (`CallInfo`: `State`, `Direction`, `Number`, `PbName`, `CallHandle`)**, `AudioState` (`MicStates`, `PrivacyModes`), `MissedCall`. **PB/SMS:** `GetContactList`, `GetCallList`, `GetSmsList` |
| **Action Capabilities** | `DialNumber`, `HangupCall`, `SendSms`, `ReqShowTDScreen` (opens factory Trusted BT Devices screen). **Notable gap:** `IPhone` exposes **no `AcceptCall`, `RejectCall`, `Hold`, `MuteMic`, or `SendDTMF` method** (even though `PhoneAvailableActions` enumerates them). |
| **Safety & Factory Impact** | `HFPServiceStatus`, `TrustedPhoneDeviceList`, and `PhoneState` are **CONFIRMED SHIPPED** (`UConnectApp`/`UConnect.Utility`). Live `CallInfo` (`WM_CALLSTATE_PBNUMBER_UPDATE`, `WM_CALLSTATE_PBNAME_UPDATE`) is **STATIC, untested read-only** — note that on an incoming call, `HS_VP2HMI.DLL` automatically claims focus to show the factory Incoming Call popup, preserving safety. Never call `DialNumber`/`HangupCall`/`SendSms` without explicit user tap. |
| **Unverified** | `CallInfo`, `MediaServiceStatus`, `IPhonebook`, `ISMS`, and `ReqShowTDScreen` have 0 shipped callers (**UNKNOWN** live reliability — probe read-only status in M2). |

### 2.5 Clock, Units, Vehicle Settings & Device Identification
| Attribute | Details |
|---|---|
| **Managed Interface** | `Continental.ConfigurationLibrary.IUserSettings` + `Continental.Configuration` (`DeviceIdentification`, `HardwareVariantInfo`, `Proxi`, `PowernetVeh`, `PowernetNet`) |
| **Native Backend** | `CVTOLTMIPCSETUPWRAPPER.DLL` (9.2 KB) + `SDKCONFIGURATION.DLL` (41 KB, 144 exports) |
| **Plugin & Standalone Access** | **Both** (GAC; `RegisterUserSettingsClient(hWnd)` receives `WM_CONFIG_CHANGED` `0x0B50+`) |
| **Read Capabilities** | **100% READ-ONLY:** `TimeHour`, `TimeMinute`, `DateDay`, `DateMonth`, `DateYear`, `ClockMode`, `Language`, `Units`, `DistanceUnit`, `TemperatureUnit`, `ConsumptionUnit`, `KeyOffPowerDelay`, `RadioAutoOn`, `RadioOffDelay`, `SWversion`, `HWversion`, `MACaddressBT`, `CarType`, `HardwareVariantInfo` (`RAMsize`, `NANDsize`, `GPS`, `DAB`, `VideoIN`, etc.). |
| **Action Capabilities** | **NONE (CONFIRMED).** Neither `IUserSettings` nor `SDKCONFIGURATION.DLL` exposes any setter/write method (`VEHICLE_SETTING_ID` enumerates door/light/clock IDs internally, but `CVTOLTMIPCSETUPWRAPPER.DLL` only exports `CVTO_getSettingDiscrete`/`Contiguous`). |
| **Safety & Factory Impact** | **Shipped callers exist (lower risk); untested from our code.** `Proxi`, VIN and `Powernet*` reads **needs an owner ruling under Hard Rule #1** (vehicle-data access). (11/16 `IUserSettings` methods are actively used by `UConnectApp`/`UConnect.Controls.Topbar`.) |

### 2.6 Factory SVOX Text-to-Speech (`ITtsClient`) & Voice Recognition
| Attribute | Details |
|---|---|
| **Managed Interface** | `Continental.Speech.TtsAccess.ITtsClient` (`TtsAccess.createClient()`) + `Continental.Speech.DialogInterface.SpeechDialogService` |
| **Native Backend** | `HS_TTSACCESSWRAPPER.DLL` (24.5 KB, 12 exports) & `HS_DIALOGACCESSWRAPPER.DLL` (25 KB, 65 exports) → `SPC1:` (`HS_VP2SPC.DLL`) |
| **Plugin & Standalone Access** | **Both** (GAC) |
| **Capabilities** | `openPrompter` → `addTextChunk` (UTF-16 text string) → `closePrompter` / `abortPrompter`, with status callbacks (`TTSS_CONNECTING`, `TTSS_SPEAKING`, `TTSS_FREE`, `TAPS_ENQUEUED`). Expected to duck entertainment audio via `SPC1:`/`entAudio.exe` (STATIC, not observed). |
| **Safety & Factory Impact** | **CONFIRMED SHIPPED** (`UConnect.AudioService.dll` calls 10/14 `ITtsClient` methods for reading alerts aloud). High-value candidate for spoken turn-by-turn prompts without BT A2DP. |
| **Unverified** | Exact language-selection behavior and whether a custom plugin calling `ITtsClient` competes cleanly with `UConnect.AudioService.dll`'s own TTS client (**TENTATIVE** — test parked in M2/M4). |

### 2.7 Audio Streaming (`IUrlStreamPlayer` & `IStreamPlayer`) and EcoDrive (`ECO1:`)
- **`Continental.Media.Streaming` (`ENTFRONTENDIPSP.DLL`, 16 KB):** `UrlStreamPlayer` is **CONFIRMED SHIPPED** (`UConnect.AudioService`); `IStreamPlayer` (raw buffer push `WriteToBuffer`/`Play`/`Pause`/`Stop`) is **STRONG** (full IOCTL client in `ENTFRONTENDIPSP.DLL`, 0 callers).
- **`Continental.EcoDriveService.dll` (`ECO1:`):** **CONFIRMED SHIPPED** inside `PLUG_EcoDriveApp` (read-only EcoIndices; no direct CAN calls, but the data is vehicle-derived, so use **needs an owner ruling under Hard Rule #1** (vehicle-data access)); low priority for initial UI revamp.
- **`Continental.VehicleBus`:** **EXCLUDED / FORBIDDEN by Hard Rule #1** (no CAN access).
