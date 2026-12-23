# 54 — All 8 Factory Uconnect LIVE Plugins, Configs & Complete 22-Assembly GAC API Catalogue

> **Evidence note:** Every class, interface, method, P/Invoke, URL, and `#US` string in this chapter is **STATIC** ECMA-335 CLR metadata extracted directly from the `UConnectApp 5.18.2` CAB tree, `UpdateManager 5.4.1`, and the 22 GAC assemblies signed with Continental's key (21 `Continental.*` + `P2PMessageQueue`) in `VP2_CO_12.00.24.01` (`4010107`). Uncalled GAC SDKs remain unverified on the live unit (see [24 §0](24-evidence-and-unknowns.md)).

---

## 1. LIVE 5.18.2 & UpdateManager 5.4.1 Configuration & Backend URLs (**STATIC**)

- **`UConnectApp/PROG/Setup.cfg`:** `ALLOWSTORAGECARD = 1`, `REBOOTREQUIRED = 0`. **`UConnectApp.ver`:** `UConnectApp  05182`.
- **`Markets.ini`:** 28 enabled market hex codes (`64, B1, 47, 05, 07, 81, 15, 08, 8C, DC, 9E, 9D, 38, BB, 46, 5C, 37, AB, 50, 62, 33, 36, 41, 6F, 74, 7B, A1, AC`).
- **`EnvUrls/PROD_urls.ini`** (plus 7 non-prod profiles `DEV1`, `INT1`, `INT_PI`, `PRE_PROD`, `SIT1`, `SIT2`, `SYS1`):
  - `NuanceServerURL`: `https://nuance-prd-an-services.tweddletech.com/api-1.0/` (`NuancePartnerId`: `1EDEE8E4-C71D-4AFB-8385-65668BB7D83C`)
  - `GetACLUrl` / `NewRetrieveSubscriptionUrl`: `https://uconnect.mobility-managed.com/mms/uconnect/ws/...`
  - `MyCarUrl` / `EcodriveUrl` / `DiagnosticUrl`: `https://uconnect.mobility-managed.com/mms/uconnect/m2m/multipart/sec/1.0.0`
  - `NotificationUrl` / `HuReplacementUrl` / `RetrieveFbCkInMessagesUrl`: `https://uconnect.mobility-managed.com/mms/uconnect/rest/...`
- **`UpdateManager/PROG/OtaEnvUrls/PROD_urls.ini`** (`UpdateManager 05041`, `DebugSettings.ini`: `EnableUsbTransferLogs=true`):
  - `RetrieveUpdateURL` (`ws/device-manager/sec/1.0.0`), `RetrieveLatestApplicationsURL` (`ws/retrieve-application-process/sec/1.0.0`), `UploadLogURL` (`m2m/multipart/sec/1.0.0`).
- **`UConnectApp/PROG/uninstall/uninstall.amf`:** Manifest `v2.0` (`appName="UConnectApp"`, `appSWI=a00`, `appBIPID=UConnect`, `appVersion=65500`, `autoInstall=deinstall`, `startAllowedWhileCarInMotion=true`, `requiredRAM=1`, `requiredFlash=1`, `requiredMIPS=1`, `hashkeyOfCAB=845911FA...`) paired with `uninstall.amf.sig` (128 B RSA) and `uninstall.CAB`.

---

## 2. Reverse Engineering of All 8 Shipped Uconnect LIVE Plugins (`PLUG_*`) (**STATIC**)

All 8 plugins share the host's MVP (`ModelViewPresenter`) architecture from `UConnect.Controls.dll` and `UConnect.Utility.dll`:

| Plugin Folder & DLL | Size (B) | Types | External APIs / Transport | Exact Functional Summary |
|---|---:|---:|---|---|
| **`PLUG_TuneInApp`** (`TuneInApp.dll` + local `PcfAuthCS.dll`) | 196,096 | 67 | `Continental.Media.Streaming` (`IUrlStreamPlayer`), `UConnect.AudioService`, `http://192.168.1.1:80` proxy + `PCF-Access-Token` | Internet radio browser/player (`Browse.ashx`, `search.ashx`), parses XML (`//results/data`), caches station icons (`ImagesCache`) & browse pages (`PageCache`), plays PLS/HTTP streams through `IUrlStreamPlayer` (`entIPSP.exe`). |
| **`PLUG_DeezerApp`** (`DeezerApp.dll`) | 332,288 | 105 | `Continental.Media.Streaming` (`IUrlStreamPlayer`), `UConnect.AudioService`, `https://api.deezer.com/...&output=xml` | Music streaming client (Library, Artists, Albums, Playlists, Radios, Charts, Recommendations, Radio Skips). Contains `CryptoUtil` for encrypted stream URLs, XML API parsing, album-art cache, and `DynamicPlayingWidget`. |
| **`PLUG_EcoDriveApp`** (`EcoDriveApp.dll` + `Continental.EcoDriveService.dll` 12 KB) | 218,624 | 52 + 25 | Direct P/Invoke `CreateFile("ECO1:")` + `DeviceIoControl` (20 `ECO_DRIVE_SERVICE_IOCTL` opcodes), `Ionic.Zip.CF`, `Continental.Configuration`, `Continental.ConfigurationLibrary` | Displays real-time & previous-trip Eco/EfficientDrive histograms (`ecoDrive` vs Alfa `efficientDrive` icons), manages USB vs Cloud recording (`RecOnUSB`/`RecOnCloud`), zips `\CVTO\ecoDrive\iFiat\ecoDrive\Data\edd.*` via `Ionic.Zip.CF` for upload (`ecoConfig.settings`). **CAN-backed via `ECO1:`.** |
| **`PLUG_MyCarApp`** (`MyCarApp.dll`) | 162,816 | 88 | `Continental.VehicleBus` (`IVehicleSignal`), `Continental.VehicleFunctions`, `Continental.Configuration`, `Continental.Speech` (`ITtsClient`), `Ionic.Zip.CF` | Reads vehicle CAN signals (`CanManager`: fuel level, autonomy distance, days/distance to service, active telltales/warnings), renders Green/Yellow/Red `MyCare` status & warning dictionary (`*_{0}_{1}.xml`), speaks warnings via SVOX TTS (`<play file="..."/>`), zips telemetry under `\APPLICATIONS\UConnectApp\DATA\plug_mycarapp\MyCar_signal_list_*`. **CAN-backed.** |
| **`PLUG_TwitterApp`** (`TwitterApp.dll`) | 75,264 | 30 | `Continental.VehicleFunctions` (`GetCarInMotionState`), `Continental.Speech` (`ITtsClient`), `UConnect.AudioService`, Nuance/Tweddle XML API | Reads timeline/user summary (`//results/data/tweets`), supports Retweet/Unretweet, locks text reading while in motion (`GetCarInMotionState`) and reads tweets aloud via SVOX TTS (`TweetTtsWidget`, `WavFiles\at.wav`, `hash.wav`). |
| **`PLUG_ReutersApp`** (`ReutersApp.dll`) | 78,848 | 40 | `Continental.VehicleFunctions`, `Continental.Speech`, `Continental.Configuration`, `Continental.ConfigurationLibrary`, Nuance/Tweddle XML API | Region (`GLO/ITA/DEU/GBR/ESP/FRA`) and category news reader (`//results/data/articleList`, `articleDetailsList`), caches state to `\Applications\UConnectApp\DATA\reuters_plugin\last{Region,Categories}.bin`, supports TTS read-aloud (`TtsWidget`). |
| **`PLUG_FacebookApp`** (`FbCheckInApp.dll`) | 69,632 | 35 | `Continental.VehicleFunctions`, `Continental.Configuration`, `Continental.ConfigurationLibrary`, Nuance/Tweddle XML API | Facebook Check-In (`//results/data/places`, `PlacesView`, `MessagesView`, `RetrieveFbCkInMessagesUrl` predefined templates). |
| **`PLUG_NavigatorManager`** (`NavigatorManager.dll`) | 24,064 | 15 | `GAC_P2PMESSAGEQUEUE`, `Continental.Communication.SDKcvtoApp`, `SOFTWARE\TomTom\ttn` | Headless background plugin bridging Uconnect LIVE PCF connectivity & Live Services subscription dates to TomTom `ttn.exe` over WinCE P2P message queues **`UC.ToTomTomNav`** and **`UC.FromTomTomNav`** (`IPCSP_TN_COMMUNICATIONREADY`, `CONNECTIONACTIVE`, `CONNECTIONSTATUS`, `SUBSCRIPTIONEXPIRATIONDATE`, `POPUP`, `NAVACTIVITY`). |

---

## 3. Shared Host Libraries (`UConnect.Controls.dll` & `UConnect.UpdateSvc.dll`) (**STATIC**)

- **`UConnect.Controls.dll` (119,808 B, 58 types):** Ships reusable `Continental.GUI`-based widgets and MVP base classes (`ModelViewPresenter.{Model, Presenter, ApplicationView, ViewData}`, `Topbar`, `NofiticationTopBar`, `StatusBar`, `MenuList`, `ListExImproved`, `ListExBigTopbar`, `ListItemImproved`, `MainItemList`, `SecondaryItemList`, `UButtonStrip`, `BaseButton`, `CustomButton`, `CustomButtonEx`, `UToggleButton`, `UMultiStateButton`, `UDoubleButton`, `BlinkButton`, `BackButton`, `SettingsButton`, `ArrowUpButton`, `ArrowDownButton`, `UScrollingLabel`, `UImageWidget`, `Popup`, `YesNoPopup`, `LoadingWidget`, `PlainLoadingView`, `ErrorView`, `ImageErrorView`).
- **`UConnect.UpdateSvc.dll` (14,336 B, 6 types):** `P2PMessageQueue` IPC client (`OTAMessaging`, `OperationalKeepAliveManager`) exchanging `OTA_UpdateRequest`, `OTA_ConfigStatusUpdate`, `OTA_UpdateFinished`, and `OTA_SearchForUpdateCompleted` between `UConnectApp.exe` and `UpdateManager.exe`.

---

## 4. API & P/Invoke Catalogue of the 22 Continental-Key GAC Assemblies (**STATIC**)

*(Counts used across docs 24/47/54: 21 `Continental.*` assemblies; 22 signed with Continental's key `C4B9ED7874F8DF06` (adds `P2PMessageQueue`); 23 non-Microsoft (adds `Ionic.Zip.CF`). See [47](47-complete-gac-enum-and-wm-message-reference.md) §1.)*

Every `GAC_CONTINENTAL.*.DLL` (21 assemblies) plus `GAC_P2PMESSAGEQUEUE` (exact count of classes/interfaces, `System.Enum` + `System.ValueType` structs, and native P/Invoke targets): *(Review 2026-12-23: sizes and P/Invoke counts checked against the metadata; the class vs enum/struct split was corrected in 6 rows, where internal structs had been counted as classes.)*

| GAC Assembly | Size (B) | Types (Cls/Ifc / Enum+Struct) | P/Invoke Target DLL (# calls) | Key Public Interfaces & Classes |
|---|---:|---:|---|---|
| **`Continental.AppManagement`** | 12,288 | 7 / 7 | `cvtoAppMgrFENative.dll` (12) | `IApplicationMgr` (`RegisterToAppManager`, `DeregisterFromAppManager`, `InitDone`), `IAppLifecycle` (`Register/Refresh/DeregisterWatchdog`, `GetPower/Clamp/Supply/ThermalState`, `SetKeyOffDelay`) |
| **`Continental.AppManagement.OTA`** | 8,192 | 4 / 5 | `cvtoAppMgrFENative.dll` (6) | `IAppOTAMgmt` (`startOTAUpdate`, `getAppListStates`, `appListCount`, `appMgrState`, `appTotalFlashLeft`) |
| **`Continental.Audio`** | 12,288 | 9 / 9 | `entAudioSDK_API.dll` (25) | `IAudio` (`SetVolume`, `SetMute`, `SetEntertainmentSource`, `CurrentVolume`, `CurrentMuteState`, `CurrentEnt/InfoAudioSource`), `IJinglePlayer` (`PlaySystemJingle`, `PlayMp3Jingle`, `StopJingle`) |
| **`Continental.Broadcast`** | 24,576 | 4 / 21 | `AmFm_Skd_API.dll` (17) | `IAmFmTuner` (`GetStationInfo`, `GetAm/FmPresetList`, `GetFmStationList`, `GetSignalInfo`, `SetPreset`, `SetFrequency`, `SetWaveband`, `Seek`, `GetRdsRadioText`, `GetRdsDateTime`) |
| **`Continental.Broadcast.DAB`** | 24,576 | 4 / 19 | `DABSDKNative.dll` (22) | `IDabTuner` (`GetEnsembleList`, `GetServiceListAll/PerEnsemble`, `GetComponentList*`, `GetCurrentService/ComponentInfo`, `TuneService/Component`, `Seek`, `SetPreset`, `GetSignalInfo`) |
| **`Continental.Broadcast.SDARS`** | 10,240 | 4 / 12 | `SDARSSDKNative.dll` (12) | `ISdarsTuner` (`GetChannelInfo`, `GetChannelList`, `GetPresetList`, `SetChannel`, `SetPreset`, `Seek`, `GetSignalInfo`) |
| **`Continental.Communication.SDKcvtoApp`** | 45,056 | 18 / 60 | `cvtoSDKAppAccess.dll` (36) | `IPhone` (`DialNumber`, `HangupCall`, `PhoneState`, `CallState`, `AudioState`, `MissedCall`), `IBluetooth` (`TrustedPhone/MediaDeviceList`, `HFP/MediaServiceStatus`, `ReqShowTDScreen`), `IPhonebook`, `ISMS` |
| **`Continental.Communication.SDKPCFApp`** | 8,704 | 5 / 6 | `cvtoPCFConnMgrFE.dll` (6) | `IPCFClient` (`RegisterApplication`, `Connect`, `Disconnect`, `PCFConnectedDevice`, `PCFLinkState`) |
| **`Continental.Configuration`** | 81,920 | 15 / 29 | `SDKConfiguration.dll` (145) | Read-only `IDeviceIdentification` (`SW/HWversion`, `SerialNumber`, `MAC`, `VIN`, `CarType`, `MarketConfiguration`), `IHardwareVariantInfo` (21 HW flags), `IProxi` (34 getters), `IPowernetNet` (55 ECU presence flags), `IPowernetVeh` (31 vehicle flags), `IPowernetEcu` (3) |
| **`Continental.ConfigurationLibrary`** | 15,360 | 5 / 3 | `cvtoLtmIpcSetupWrapper.dll` (4) | `IUserSettings` (read-only `Language`, `ClockMode`, `Units`, `Distance/Temperature/ConsumptionUnit`, `TimeHour/Minute`, `Date*`, `KeyOffPowerDelay`, `RadioAutoOn/OffDelay`) |
| **`Continental.Crypto`** | 9,216 | 3 / 1 | `SDKCryptoAccess.dll` (4) | `ICryptography` (`CertAdd/Delete/SerializeCertificateStoreElement`, `GetRandomKey`) |
| **`Continental.General.Logger`** | 8,192 | 2 / 4 | `ssw_TraceClient.dll` (2), `ssw_LoggerWrapper.dll` (1), `coredll.dll` (1) | `Logger` (`WriteLine`, `WriteProfilingLine`, `ZoneMask`), `LtCore` (`Lt_Init`, `Lt_PrvTrace`, `RETAILMSG`) |
| **`Continental.GUI`** | 2,273,280 | 101 / 63 | `hs_CafeGraphicsAccessDLL.dll` (10, 1 dead), `hs_AppFocusManagerDll.dll` (12, 1 dead), `hs_RegistryAccessDLL.dll` (3), `hs_ResourceAccessDll.dll` (3), `coredll.dll` (20) | `ApplicationManager`, `Screen`, `GraphicsContext`, `AppFocusManager`, `ImageLoader`, `ImageResource` / `ImageResourceCache`, `Images` (264 native IDs), `Fonts`, `WidgetBackgrounds`, 20+ `Widgets.*` (`Widget`, `Button`, `Label`, `ImageBox`, `ListBox`, `ButtonStrip`, `BusyIndicator`, `Keyboard`, `InputBar`, `ABCJump`, `ExitButton`, `StatusBar`), 5 `Templates.*` (`MessageBox`, `ListScreen`, `OptionsPopup`, `NumpadScreen`, `AlphanumericInputScreen`, `ABCJumpScreen`) |
| **`Continental.iPhoneAvailibility`** | 6,144 | 4 / 2 | `ssw_IPhoneAvailability.dll` (2) | `IiPhoneAvailability` (`Register`, `Unregister`) |
| **`Continental.Lifecycle`** | 4,608 | 2 / 0 | `SDKLifecycle.dll` (3) | `ILifecycle` (`IncreaseShutdownDelay`, `GetShutdownDelay`, `GetActualPowerState`) |
| **`Continental.Media`** | 32,768 | 7 / 36 | `entMediaNativeSDK.dll` (37) | `IMediaPlayer` (`GetDeviceInfo`, `TrackPosition`, `DeckStatus`, `Random/RepeatMode`, `Time/TrackInformation`, `GetAlbumArt`, `StartSelectAuxPlayer`), `IMediaPlayerContentBrowser` (folder/metadata/playlist browsing) |
| **`Continental.Media.Streaming`** | 15,872 | 7 / 11 | `entFrontendIPSP.dll` (47) | `IUrlStreamPlayer` (`SetUrl`, `SetProxy`, `SetCustomHeader`, `SetUserAgent`, `Play/Pause/Stop`, `GetMetadata`, `StreamBufferLevel`), `IStreamPlayer` (`WriteToBuffer`, `ResetBuffer`, buffer watermarks) |
| **`Continental.PosDllWrapper`** | 9,728 | 9 / 14 | `PosDll.dll` (7) | `IPosition` (`CurrentPosition`, `GpsInfo`, `GpsSatellites` — NAV/GPS units only) |
| **`Continental.Speech`** | 57,344 | 53 / 15 | `hs_ttsaccesswrapper.dll` (12), `hs_dialogaccesswrapper.dll` (68) | `ITtsClient` (`openPrompter`, `addTextChunk`, `abortPrompter`, `closePrompter`, `requestLastMarker`, `requestChunkMemoryStatus`), `SpeechDialogService` (`RegisterClient`, `SetGlobalGrammar`), `IDialogConfigurator`, `NotificationService` |
| **`Continental.VehicleBus`** | 73,728 | 8 / 21 | `SDKVehicleAccess.dll` (19) | `IVehicleSignal` (`GetActualCANNetworkID`, `GetSignalValue`, `GetDirectCanSigValueBySigId`, `SetSignalValue`, `RegisterSignal`, filter/notify settings — **Hard Rule #1: do not use**) |
| **`Continental.VehicleFunctions`** | 7,680 | 5 / 3 | `cvtoVehFuncProv.dll` (3) | `IVehicleFunctions` (`GetCarInMotionState`, `register/unregisterVehicleFunctionClient` — **needs owner ruling under Hard Rule #1**) |
| **`P2PMessageQueue`** | 24,576 | 4 / 3 | `coredll.dll` (8 WinCE MsgQueue APIs) | `System.MessagingCE.P2PMessageQueue` (`OpenExisting`, `Send`, `Receive`, `DataOnQueueChanged`) |

*(Note: `GAC_IONIC.ZIP.CF_V1_9_1_9` — 231,936 B DotNetZip — is also installed in the GAC and used by `EcoDriveApp` and `MyCarApp`.)*
