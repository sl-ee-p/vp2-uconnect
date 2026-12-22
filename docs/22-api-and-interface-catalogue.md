# 22 — API and Interface Catalogue

> **Evidence note (review 2026-12-22):** this is offline research. Unless a line says *Device*, *DEVICE* or *VERIFIED*, read
> "CONFIRMED" and "STRONG" here as **STATIC** (found in the code), not as behaviour seen on the unit. "SAFE" and "PROVEN" are not
> hardware test results either. Current truth: [24 §0](24-evidence-and-unknowns.md).

Consolidated technical reference of managed assemblies, native stream-driver device interfaces, native wrapper DLLs, Windows messages, and network/companion endpoints on VP2 firmware `12.00.24.01` / Uconnect LIVE `5.18.2`.

---

## 1. Managed GAC Assemblies (`\NAND Flash\WINDOWS\GAC_CONTINENTAL.*.DLL`, CF 3.5)

| Assembly | Size (B) | Key Public Types & Methods | Native Backend | Usage Status | Confidence |
|---|---:|---|---|---|---|
| `Continental.GUI` | 2,273,280 | `Screen`, `Widget`, `Button`, `Label`, `ImageBox`, `ListBox`, `ButtonStrip`, `Keyboard`, `BusyIndicator`, `MessageBox`, `OptionsPopup`, `NumpadScreen`, `GraphicsContext`, `ImageLoader`, `ApplicationManager`, `ContiFontTypes.Fonts` (24), `HardKeys`, `KnobEventArgs` | `hs_CafeGraphicsAccessDLL.dll`, `hs_AppFocusManagerDll.dll`, `hs_ResourceAccessDll.dll`, `hs_RegistryAccessDLL.dll`, `IMAGING.DLL` | **SHIPPED & VERIFIED (Device)** | **CONFIRMED** |
| `Continental.AppManagement` | 12,288 | `IApplicationMgr` / `ApplicationMgr` (`RegisterToAppManager`, `DeregisterFromAppManager`, `InitDone`), `IAppLifecycle` / `AppLifecycle` (`RegisterWatchdog`, `RefreshWatchdog`, `DeregisterWatchdog`, `GetPowerState`, `GetClampState`, `GetSupplyState`, `GetThermalState`, `SetKeyOffDelay`) | `CVTOAPPMGRFENATIVE.DLL` (`DAM1:`) | **SHIPPED** (`UConnectApp.exe`, `UpdateManager.exe`) | **CONFIRMED** |
| `Continental.AppManagement.OTA` | 8,192 | `IAppOTAMgmt` / `AppOTAMgmt` (`getAppListStates`, `startOTAUpdate`, `get_appListCount`, `get_appMgrState`, `get_appTotalFlashLeft`) | `CVTOAPPMGRFENATIVE.DLL` (`DAM1:`) | **SHIPPED** (`UpdateManager.exe`) | **CONFIRMED** |
| `Continental.Audio` | 12,288 | `IAudio` (`SetEntertainmentSource`, `GetEntertainmentSourceAvailability`, `RegisterAudioClient`, `SetVolume`, `SetMute`), `IJinglePlayer` (`PlaySystemJingle`, `PlayMp3Jingle`, `StopJingle`), `AudioSource` (20 values, `ENTERTAINMENT_BT=11`) | `ENTAUDIOSDK_API.DLL` | `SetEntertainmentSource`/`PlaySystemJingle` **SHIPPED**; `SetVolume`/`SetMute` **API-ONLY** | **CONFIRMED** |
| `Continental.Broadcast` | 24,576 | `IAmFmTuner` (`GetStationInfo`, `GetRdsRadioText`, `SetFrequency`, `Seek`, presets) | `AMFM_SKD_API.DLL` | **API-ONLY** | **CONFIRMED** |
| `Continental.Broadcast.DAB` | 24,576 | `IDabTuner` / `DabTuner` (22 methods: ensemble/service/component/preset lists) | `DABSDKNATIVE.DLL` | **API-ONLY** (no DAB HW on unit) | **CONFIRMED** |
| `Continental.Broadcast.SDARS` | 10,240 | `SdarsTypes` / SiriusXM tuner interface | `SDARSSDKNATIVE.DLL` | **API-ONLY** (NAFTA only) | **CONFIRMED** |
| `Continental.Communication.SDKcvtoApp` | 45,056 | `CSDKBTApp`/`IBluetooth` (`get_HFPServiceStatus`, `get_TrustedPhoneDeviceList`, `ReqShowTDScreen`), `CSDKPhoneApp`/`IPhone` (`get_PhoneState`, `DialNumber`, `HangupCall`), `CSDKPBApp`/`IPhonebook`, `CSDKSmsApp`/`ISMS` | `CVTOSDKAPPACCESS.DLL` → `CVTOBTPHONE.DLL` | Status reads **SHIPPED**; control/PB/SMS **API-ONLY** | **CONFIRMED** |
| `Continental.Communication.SDKPCFApp` | 8,704 | `CSDKPCFApp` / `IPCFClient` (`RegisterApplication`, `Connect`, `Disconnect`, `get_PCFConnectedDevice`, `get_PCFLinkState`) | `CVTOPCFCONNMGRFE.DLL` (`PCM1:`) | **SHIPPED** (`UConnect.Utility.ConnectionManager`) | **CONFIRMED** |
| `Continental.Configuration` + `.ConfigurationLibrary` | 81,920 + 15,360 | `IDeviceIdentification` (`SWversion`, `HWversion`, `SerialNumber`, `MACaddressBT`, `CarType`, `VIN`, `MarketConfiguration`), `IUserSettings` (`Language`, `ClockMode`, `DistanceUnit`, `TemperatureUnit`, `ConsumptionUnit`, `KeyOffPowerDelay`) | `SDKCONFIGURATION.DLL` | **SHIPPED** (read-only queries) | **CONFIRMED** |
| `Continental.Crypto` | 9,216 | Managed crypto wrapper | `SDKCRYPTOACCESS.DLL` → `DEVDRIVSDKCRYPTO.DLL` | **API-ONLY** | **CONFIRMED** |
| `Continental.General.Logger` | 8,192 | Continental Log & Trace managed wrapper | `SSW_LOGGERWRAPPER.DLL` → `ssw_TraceClient.dll` | **SHIPPED** | **CONFIRMED** |
| `Continental.IphoneAvailibility` | 6,144 | iPhone/iAP availability check | `SSW_IPHONEAVAILABILITY.DLL` | **SHIPPED** | **CONFIRMED** |
| `Continental.Lifecycle` | 4,608 | `GetActualPowerState`, `IncreaseShutdownDelay` | `SDKLIFECYCLE.DLL` → `L7e_ssw_sysLifecycle.dll` | **API-ONLY** | **CONFIRMED** |
| `Continental.Media` | 32,768 | `IMediaPlayer` (`GetTrackInformation`, `GetTimeInformation`, `GetAlbumArt`, `SetDeckStatus`, content browser) | `ENTMEDIANATIVESDK.DLL` | **API-ONLY** | **CONFIRMED** |
| `Continental.Media.Streaming` | 15,872 | `IUrlStreamPlayer` (`SetUrl`, `Play/Pause/Stop`, metadata, custom headers) | Native streaming player | **SHIPPED** (`TuneInApp`, `DeezerApp`) | **CONFIRMED** |
| `Continental.PosDllWrapper` | 9,728 | `getPosInfo`, `getGpsInfo`, `getGpsSatellites` | `POSDLL.DLL` | **SHIPPED** (`GpsManager`, falls back to phone GPS) | **CONFIRMED** |
| `Continental.Speech` | 57,344 | `ITtsClient` (`openPrompter`, `addTextChunk`), VR dialog callbacks | `HS_TTSACCESSWRAPPER.DLL`, `HS_DIALOGACCESSWRAPPER.DLL` | **SHIPPED** (`UConnect.AudioService`) | **CONFIRMED** |
| `Continental.VehicleBus` | 73,728 | `VehicleSignal` (`InitCanNetwork`, `RegisterSignal`, `UnRegisterSignal`, `GetDirectCanSigValueBySigId`, **`SetSignalValue` [FORBIDDEN]**) | `SDKVEHICLEACCESS.DLL` → `DEVDRIVVEHICLEACCESS.DLL` | Read-only **SHIPPED** (`MyCarApp`); **excluded by Hard Rule #1** | **CONFIRMED** |
| `Continental.VehicleFunctions` | 7,680 | `IVehicleFunctions.GetCarInMotionState` | `CVTOVEHFUNCPROV.DLL` → `CVTOVEHFUNCDEVICE.DLL` | **SHIPPED** (host + plugins) | **CONFIRMED** |

*(Additional managed host SDK: `UConnect.Utility.dll` 5.18.2.21993 — `PlugIn`, `PluginEnumerator`, `BasicPcfConnection`, `JsonRequest`, `FileUploader`, `ImageGetter`, `ConnectionManager`, `GpsManager`, `ULogger`.)*

---

## 2. Native Stream-Driver Device Interfaces

| Device Prefix | Implementing DLL | Host Process | Primary IOCTLs / Role | Confidence |
|---|---|---|---|---|
| **`HMI1:`** | `HS_VP2HMI.DLL` | `HS_VP2HSSERVICES.EXE` | Factory HMI master driver; CAFE drawing (`hs_CafeGraphicsAccessDLL`), resource swap (`0x11012` `hs_changeImgResource`, `0x11013` `hs_discardChanges`), focus notifications, Speech commands (`SPC CMD/MSG`), Diag messages | **CONFIRMED (Static)** |
| **`SPC1:`** | `HS_VP2SPC.DLL` | `HS_VP2SPCSERVICES.EXE` | Voice recognition & SVOX TTS dialog controller | **CONFIRMED (Static)** |
| **`DAM1:`** | `CVTOAPPMANAGERDRV.DLL` | `CVTODAM.EXE` | AppManager: `0x18` `getAppSCList`, `IOCC_AM_START_APP`, `RegisterToAppManager`, `InitDone`, watchdog, OTA/USB/PLA scans | **CONFIRMED (Static)** |
| **`ECS1:`** | `eCLIB_server.dll` | XIP / Driver | Graphics video heap & CAFE bitmap allocation (`IOCTL_ECS_EVRU_GET_FREE_HEAP_SIZE`) | **CONFIRMED (Static)** |
| **`PCM1:`** | `CVTOPCFCONNMGR.DLL` | `CVTOPCF.EXE` | PCF connection manager policy engine (`BT_HFP`/`IAP`/`WIAP`) | **CONFIRMED (Static)** |
| **`COM8:`** | `BTD.DLL` + `UNIMODEM.DLL` | `CVTOPCF.EXE` / `MSFTBLUETOOTH.EXE` | Virtual Bluetooth RFCOMM serial port for PCF SLIP (`0x1B0060` channel poll) | **CONFIRMED (Static)** |
| **`ALA1:`** | `SSW_AUTOLAUNCHER.DLL` | `SSW_AUTOLAUNCHER.EXE` | USB AutoLauncher (`\Hard Disk\AutoLaunch\Autolaunch.txt`, custom-IV SHA-256) | **CONFIRMED (Static + Device)** |
| **`SWL1:`** | `SSW_SWLMANAGER.DLL` | `SSW_SWLOADING.EXE` | Software Loading / firmware update manager | **CONFIRMED (Static)** |
| **`DSR1:`** | `ssw_DiagServer.dll` | XIP / Diag | AUTOSAR UDS ISO-14229 CAN diagnostic server (**FORBIDDEN — Hard Rule #1**) | **CONFIRMED (Static)** |
| **`DAL1:`** | Preloaded App Loader | SWL OS | `LOAD_ECU_BLOCK DAL1: 2 /SWL/PreloadedApps.zip` | **CONFIRMED (Static)** |

---

## 3. Window Message Ranges (`WM_DEF_VP2_SDK`)

Extracted from `Continental.WM_MESSAGE_DEFINITION/WM_DEF_VP2_SDK` (**CONFIRMED, Static**):

| Range (Hex) | Range (Dec) | Subsystem | Notable Messages |
|---|---|---|---|
| `0x0600`–`0x0627` | 1536–1575 | `WM_APP_MANAGEMENT` | `0x0600` Power, `0x0601` Clamp, `0x0602` Supply, `0x0603` Thermal, `0x0604` `WM_APPMGR_STOP_APP` |
| `0x0628`–`0x064F` | 1576–1615 | `WM_APP_MANAGEMENT_OTA` | OTA status & error notifications |
| `0x0650`–`0x0699` | 1616–1689 | `WM_GUI` | Focus, visibility, native GUI notifications |
| `0x0700`–`0x0749` | 1792–1865 | `WM_SPEECH` | TTS & VR dialog events |
| `0x0750`–`0x0799` | 1872–1945 | `WM_AUDIO` | `WM_AUDIO_MUTE_STATE_CHANGED`, source state |
| `0x0800`–`0x0849` | 2048–2121 | `WM_MEDIA` | Playback/track/browse state |
| `0x0850`–`0x0899` | 2128–2201 | `WM_COMM_PHONE` | Call state / audio state |
| `0x0900`–`0x0949` | 2304–2377 | `WM_COMM_BT` / `SMS` / `PB` | BT HFP/A2DP status, SMS inbox, phonebook sync |
| `0x0950`–`0x0999` | 2384–2457 | `WM_NAV` | Navigation IPC |
| `0x0A00`–`0x0A99` | 2560–2713 | `WM_VEHICLE` / `MISC` / `VEHICLE_FUNC` | `WM_CAR_IN_MOTION_CHANGED`, CAN signal updates |
| `0x0B00`–`0x0B4F` | 2816–2895 | `WM_BC_AMFM` / `DAB` / `SDARS` | Tuner station/RDS/seek notifications |
| `0x0B50`–`0x0B99` | 2896–2969 | `WM_CONFIG_CHANGED` | User settings / language / unit changes |
| `0x0BA0`–`0x0BFF` | 2976–3071 | `WM_COMM_PCF` | `WM_PCF_LINK_DEVICE_CONNECT`, `WM_PCF_LINK_DEVICE_DISCONNECT` |

---

## 4. Communication & Companion HTTP Endpoints

| Endpoint | Direction | Protocol / Format | Status & Safety Rule |
|---|---|---|---|
| `BT RFCOMM UUID 2AA1B750-4346-420E-80CF-8F38CE1AD163` | Unit (client) → Phone (server) | Encrypted Classic RFCOMM + RFC 1055 SLIP | **CONFIRMED (Device)** |
| `http://192.168.1.1:80/app/properties?...` | `UConnectApp.exe` → Phone | HTTP/1.1 absolute-form proxy GET → XML (`//results/status=0`) | **CONFIRMED (Static)**; untested on live unit post-LIVE (M3) |
| `http://192.168.1.1:80/navlink/v1/hello` & `/state` | Custom Plugin → Phone | HTTP/1.1 JSON (NavLink v1 spec) | **CONFIRMED (Offline Test)**; planned M4 |
| `192.168.1.100:50001` (TCP) | `SSW_SWLMEDIADETECTOR` → Phone | SWL / Log & Trace SMB probe | **CONFIRMED (Device) — HARD RULE #6: NEVER ANSWER** |
| `https://uconnect.mobility-managed.com/...` | `UConnectApp` / `UpdateManager` → Proxy (`x-pcf-ssl: true`) | Retired FCA cloud SOAP/REST endpoints | **CONFIRMED (Static)** — refuse cleanly on companion |
