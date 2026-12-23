# 47 — Complete GAC Assembly Inventory, Exact `WM_DEF_VP2_SDK` Messages, and Enum Reference

> **Evidence note:** Every assembly name, `PublicKeyToken`, constant name, and numeric value in this chapter is **STATIC** — extracted directly from `mainos/default.hv` and ECMA-335 Constant tables of all 21 `GAC_CONTINENTAL.*.DLL` assemblies in `VP2_CO_12.00.24.01`. Runtime behavior of uncalled APIs remains **UNKNOWN** until tested on the unit. Current truth: [24 §0](24-evidence-and-unknowns.md).

---

## 1. Complete Non-Microsoft WinCE GAC Inventory (`default.hv`) (**STATIC**)

All 23 Continental and third-party assemblies registered in `HKLM\SOFTWARE\Microsoft\.NETCompactFramework\Installer\Assemblies\Global` on `12.00.24.01` (21 `Continental.*` totaling **4,660** ECMA-335 `Constant` definitions + `P2PMessageQueue` [25] + `Ionic.Zip.CF` [189]; note earlier docs counted 19 by grouping `Configuration`/`ConfigurationLibrary` and omitting `iPhoneAvailibility`):

| # | Assembly Name | Version | `PublicKeyToken` | Size (B) | Enum/Const Count |
|---:|---|---|---|---:|---:|
| 1 | `Continental.AppManagement` | `1.0.0.0` | `C4B9ED7874F8DF06` | 12,288 | 84 |
| 2 | `Continental.AppManagement.OTA` | `1.0.0.0` | `C4B9ED7874F8DF06` | 8,192 | 72 |
| 3 | `Continental.Audio` | `1.0.0.0` | `C4B9ED7874F8DF06` | 12,288 | 102 |
| 4 | `Continental.Broadcast` | `1.0.0.0` | `C4B9ED7874F8DF06` | 24,576 | 100 |
| 5 | `Continental.Broadcast.DAB` | `1.0.0.0` | `C4B9ED7874F8DF06` | 24,576 | 85 |
| 6 | `Continental.Broadcast.SDARS` | `1.0.0.0` | `C4B9ED7874F8DF06` | 10,240 | 55 |
| 7 | `Continental.Communication.SDKcvtoApp` | `1.0.0.0` | `C4B9ED7874F8DF06` | 45,056 | 305 |
| 8 | `Continental.Communication.SDKPCFApp` | `1.0.0.0` | `C4B9ED7874F8DF06` | 8,704 | 51 |
| 9 | `Continental.Configuration` | `1.0.0.0` | `C4B9ED7874F8DF06` | 81,920 | 146 |
| 10 | `Continental.ConfigurationLibrary` | `1.0.0.0` | `C4B9ED7874F8DF06` | 15,360 | 198 |
| 11 | `Continental.Crypto` | `1.0.0.0` | `C4B9ED7874F8DF06` | 9,216 | 91 |
| 12 | `Continental.General.Logger` | `1.0.0.0` | `C4B9ED7874F8DF06` | 8,192 | 36 |
| 13 | `Continental.GUI` | `1.0.0.0` | `C4B9ED7874F8DF06` | 2,273,280 | 1,735 |
| 14 | `Continental.iPhoneAvailibility` | `1.0.0.0` | `C4B9ED7874F8DF06` | 6,144 | 41 |
| 15 | `Continental.Lifecycle` | `1.0.0.0` | `C4B9ED7874F8DF06` | 4,608 | 0 |
| 16 | `Continental.Media` | `1.0.0.0` | `C4B9ED7874F8DF06` | 32,768 | 181 |
| 17 | `Continental.Media.Streaming` | `1.0.0.0` | `C4B9ED7874F8DF06` | 15,872 | 105 |
| 18 | `Continental.PosDllWrapper` | `1.0.0.0` | `C4B9ED7874F8DF06` | 9,728 | 66 |
| 19 | `Continental.Speech` | `1.0.0.0` | `C4B9ED7874F8DF06` | 57,344 | 103 |
| 20 | `Continental.VehicleBus` *(FORBIDDEN — Rule #1)* | `1.0.0.0` | `C4B9ED7874F8DF06` | 73,728 | 1,061 |
| 21 | `Continental.VehicleFunctions` | `1.0.0.0` | `C4B9ED7874F8DF06` | 7,680 | 43 |
| 22 | `P2PMessageQueue` | `1.0.0.0` | `C4B9ED7874F8DF06` | — | — |
| 23 | `Ionic.Zip.CF` | `1.9.1.9` | `EDBE51AD942A3F5C` | — | — |

*(Plus 18 standard `.NET Compact Framework 3.5` Microsoft GAC assemblies, `PublicKeyToken=969DB8053D3322AC`, including `mscorlib`, `System`, `System.Core`, `System.Drawing`, `System.Windows.Forms`, `Microsoft.WindowsCE.Forms`, `System.Xml`, `System.Xml.Linq`, `System.Data`, `System.Runtime.Serialization`, `System.ServiceModel`, `System.Messaging`, `Microsoft.WindowsMobile.DirectX`.)*

---

## 2. Exact `WM_DEF_VP2_SDK` Window Message ID Catalogue (`0x0600`–`0x0BFF`) (**STATIC**)

Every `WM_*` message constant compiled into the 12.00.24.01 GAC SDKs:

### 2.1 AppManagement (`0x0600`–`0x064F`) & GUI FocusManager (`0x0650`–`0x0699`)
| Hex | Dec | Constant Name | Assembly / Enum |
|---|---:|---|---|
| `0x0600` | 1536 | `WM_APPMGR_POWER_STATUS` | `AppMgrTypes/WM_APP_MANAGEMENT` |
| `0x0601` | 1537 | `WM_APPMGR_CLAMP_STATUS` | `AppMgrTypes/WM_APP_MANAGEMENT` |
| `0x0602` | 1538 | `WM_APPMGR_SUPPLY_STATUS` | `AppMgrTypes/WM_APP_MANAGEMENT` |
| `0x0603` | 1539 | `WM_APPMGR_THERMAL_STATUS` | `AppMgrTypes/WM_APP_MANAGEMENT` |
| `0x0604` | 1540 | `WM_APPMGR_STOP_APP` | `AppMgrTypes/WM_APP_MANAGEMENT` |
| `0x0628` | 1576 | `WM_APPMGR_STATE_OTA` | `AppMgrOTATypes/WM_APP_OTA_MGMT` |
| `0x0629` | 1577 | `WM_APPMGR_APPLIST_UPDATE_OTA` | `AppMgrOTATypes/WM_APP_OTA_MGMT` |
| `0x0650` | 1616 | `WM_GUI_FM_SET_VISIBLE` | `AppFocusManagerTypes/EWM_MAIN_GUI_ID` |
| `0x0651` | 1617 | `WM_GUI_FM_SET_INVISIBLE` | `AppFocusManagerTypes/EWM_MAIN_GUI_ID` |
| `0x0652` | 1618 | `WM_GUI_FM_SET_FOCUS` | `AppFocusManagerTypes/EWM_MAIN_GUI_ID` |
| `0x0653` | 1619 | `WM_GUI_FM_REMOVE_FOCUS` | `AppFocusManagerTypes/EWM_MAIN_GUI_ID` |
| `0x0654` | 1620 | `WM_GUI_FM_MAP_SCREEN_VISIBLE` | `AppFocusManagerTypes/EWM_MAIN_GUI_ID` |
| `0x0655` | 1621 | `WM_GUI_FM_FULL_SCREEN_VISIBLE` | `AppFocusManagerTypes/EWM_MAIN_GUI_ID` |
| `0x0656` | 1622 | `WM_GUI_FM_SET_FOCUS_NOT_ALLOWED` | `AppFocusManagerTypes/EWM_MAIN_GUI_ID` |
| `0x0657` | 1623 | `WM_GUI_FM_APP_VIEW_STATUS_BAR_VISIBLE` | `AppFocusManagerTypes/EWM_MAIN_GUI_ID` |
| `0x0658` | 1624 | `WM_GUI_FM_APP_VIEW_FULL_SCREEN_VISIBLE` | `AppFocusManagerTypes/EWM_MAIN_GUI_ID` |
| `0x0659` | 1625 | `WM_GUI_FM_FOCUS_REQUEST_REASON` | `AppFocusManagerTypes/EWM_MAIN_GUI_ID` |
| `0x065A` | 1626 | `WM_GUI_FM_FOCUSED_APP_TYPE_CHANGED` | `AppFocusManagerTypes/EWM_MAIN_GUI_ID` |

### 2.2 Audio (`0x0750`–`0x0757`) & Media / Streaming (`0x0800`–`0x081A`)
| Hex | Dec | Constant Name | Hex | Dec | Constant Name |
|---|---:|---|---|---:|---|
| `0x0750` | 1872 | `WM_AUDIO_NEW_JINGLE_STATUS` | `0x0808` | 2056 | `WM_MEDIA_CTRL_TIME_POSITION` |
| `0x0751` | 1873 | `WM_AUDIO_ENT_SRC_CHANGED` | `0x0809` | 2057 | `WM_MEDIA_CTRL_MEDIA_EVENT` |
| `0x0752` | 1874 | `WM_AUDIO_ENT_SRC_NOT_CHANGED` | `0x080A` | 2058 | `WM_MEDIA_CTRL_ERROR` |
| `0x0753` | 1875 | `WM_AUDIO_ENT_SRC_STATE_CHANGED` | `0x080B` | 2059 | `WM_MEDIA_CTRL_DEVICE_ERROR` |
| `0x0754` | 1876 | `WM_AUDIO_INFO_SRC_CHANGED` | `0x080C` | 2060 | `WM_MEDIA_CTRL_SCAN_MODE` |
| `0x0755` | 1877 | `WM_AUDIO_INFO_SRC_STATE_CHANGED` | `0x080D` | 2061 | `WM_MEDIA_CTRL_SELECT_AUX_PLAYER` |
| `0x0756` | 1878 | `WM_AUDIO_VOLUME_CHANGED` | `0x080E` | 2062 | `WM_MEDIA_CTRL_ALBUM_ART` |
| `0x0757` | 1879 | `WM_AUDIO_MUTE_STATE_CHANGED` | `0x080F` | 2063 | `WM_MEDIA_BROWSE_CAPABILITIES` |
| `0x0800` | 2048 | `WM_MEDIA_CTRL_DEVICE_STATUS` | `0x0810` | 2064 | `WM_MEDIA_BROWSE_FOLDER_DATA` |
| `0x0801` | 2049 | `WM_MEDIA_CTRL_DECK_STATUS` | `0x0811` | 2065 | `WM_MEDIA_BROWSE_META_DATA` |
| `0x0802` | 2050 | `WM_MEDIA_CTRL_DECK_EVENT` | `0x0812` | 2066 | `WM_MEDIA_BROWSE_CURRENT_PLAYLIST` |
| `0x0803` | 2051 | `WM_MEDIA_CTRL_TRACK_POSITION` | `0x0813` | 2067 | `WM_MEDIA_BROWSE_SELECTED_ITEM` |
| `0x0804` | 2052 | `WM_MEDIA_CTRL_TRACK_INFORMATION` | `0x0814` | 2068 | `WM_MEDIA_BROWSE_SORTING_ORDER` |
| `0x0805` | 2053 | `WM_MEDIA_CTRL_RANDOM_MODE` | `0x0815` | 2069 | `WM_MEDIA_BROWSE_ERROR` |
| `0x0806` | 2054 | `WM_MEDIA_CTRL_REPEAT_MODE` | `0x0816`–`0x0819` | 2070–2073 | `WM_MEDIA_STREAM_NEW_{BUFFER_STATE,PLAYER_STATE,CONNECTION_STATE,METADATA}` |
| `0x0807` | 2055 | `WM_MEDIA_CTRL_TIME_INFORMATION` | `0x081A` | 2074 | `WM_MEDIA_CTRL_SET_TIME_POSITION` |

### 2.3 Phone (`0x0850`–`0x0865`), BT (`0x0900`–`0x0907`), SMS (`0x0915`–`0x091A`), Phonebook (`0x0930`–`0x0936`)
| Hex | Constant Name | Hex | Constant Name |
|---|---|---|---|
| `0x0850` | `WM_PHONE_START` | `0x0860` | `WM_CALLSTATE_PBNAME_UPDATE` |
| `0x0851` | `WM_PHONE_ERROR` | `0x0861` | `WM_AUDIO_PRIVACYMODE_UPDATE` |
| `0x0852` | `WM_PHONE_MISSED_CALL` | `0x0862` | `WM_AUDIO_RINGTONETYPE_UPDATE` |
| `0x0853` | `WM_PHONE_CALLDURATION_UPDATE` | `0x0863` | `WM_AUDIO_MICSTATE_UPDATE` |
| `0x0854` | `WM_PHONE_PHONEHANDLE_UPDATE` | `0x0864` | `WM_AUDIO_MICVOLUME_UPDATE` |
| `0x0855` | `WM_PHONE_SIGNALSTRENGTH_UPDATE` | `0x0865` | `WM_PHONE_CAPAPBILITIES_UPDATE` |
| `0x0856` | `WM_PHONE_ROAMINGSTATUS_UPDATE` | `0x0900` | `WM_COMM_BT_MODULE_STATE_CHANGED` |
| `0x0857` | `WM_PHONE_REGSTATUS_UPDATE` | `0x0901`/`0x0902` | `WM_COMM_BT_NEW_TRUSTED_{PHONE,MEDIA}_DEVICE_LIST` |
| `0x0858` | `WM_PHONE_BATTERYLEVEL_UPDATE` | `0x0903` | `WM_COMM_BT_NEW_LOCAL_BT_FRIENDLY_NAME` |
| `0x0859` | `WM_PHONE_OPERATORNAME_UPDATE` | `0x0904`/`0x0905` | `WM_COMM_BT_FAVORITE_{PHONE,MEDIA}_DEVICE_CHANGED` |
| `0x085A` | `WM_PHONE_AVAILABLEACTIONS_UPDATE` | `0x0906`/`0x0907` | `WM_COMM_BT_{A2DP,HFP}_DEVICE_CONNECTION_STATUS` |
| `0x085B` | `WM_CALLSTATE_CALLHANDLE_UPDATE` | `0x0915`–`0x091A` | `WM_COMM_SMS_{DOWNLOAD_STATUS,AVAILABLE_STATUS,NEW_MESSAGE,SENT,ERROR,CAPABILITIES_UPDATE}` |
| `0x085C`–`0x085F` | `WM_CALLSTATE_{STATE,DIRECTION,MODE,PBNUMBER}_UPDATE` | `0x0930`–`0x0936` | `WM_COMM_PB_{DOWNLOAD_STATUS,AVAILABLE,UNAVAILABLE,LIST_AVAILABLE,REQUEST_FINISHED,LIST_ERROR,CAPABILITIES_UPDATE}` |

### 2.4 Nav (`0x0950`–`0x0951`), Vehicle/Misc (`0x0A00`–`0x0A50`), Broadcast (`0x0B00`–`0x0B3A`), Config (`0x0B50`), PCF (`0x0BA0`)
| Hex | Dec | Constant Name | Subsystem |
|---|---:|---|---|
| `0x0950` / `0x0951` | 2384 / 2385 | `WM_NAV_POSITION_UPDATE` / `WM_NAV_SATELLITE_UPDATE` | `PosDllWrapper` |
| `0x0A00` | 2560 | `WM_VEHICLE_MESSAGE_UPDATE` *(FORBIDDEN — Rule #1)* | `VehicleBus` |
| `0x0A26` | 2598 | `WM_MISC_IPHONE_AVALIABILITY` | `iPhoneAvailibility` |
| `0x0A50` | 2640 | `WM_CAR_IN_MOTION_CHANGED` *(needs Rule #1 ruling)* | `VehicleFunctions` |
| `0x0B00`–`0x0B07` | 2816–2823 | `WM_AMFM_{TUNER_STATE,STATION_INFO,STATION_LIST}_CHANGED`, `WM_{AM,FM}_PRESET_LIST_CHANGED`, `WM_AMFM_{FREQUENCY,SIGNAL_INFO}_CHANGED`, `WM_FM_RADIO_TEXT_CHANGED` | `Broadcast` (AM/FM) |
| `0x0B1B`–`0x0B1F` | 2843–2847 | `WM_DAB_{TUNER_STATE,SERVICE_INFO,SERVICE_LIST,ENSEMBLE_LIST,PRESET_LIST}_CHANGED` | `Broadcast.DAB` |
| `0x0B36`–`0x0B3A` | 2870–2874 | `WM_SDARS_{TUNER_STATE,CHANNEL_INFO,CHANNEL_LIST,PRESET_LIST,SIGNAL_INFO}_CHANGED` | `Broadcast.SDARS` |
| `0x0B50` | 2896 | `WM_CONFIG_CHANGED_SETTINGS` | `ConfigurationLibrary` |
| `0x0BA0` | 2976 | `WM_PCF_DEVICE_CONNECTION_STATE_CHANGED` | `SDKPCFApp` |

---

## 3. Core Implementation Enum Tables (**STATIC**)

- **`LifecyclePowerState`:** `SLEEP=0`, `SECURITY_CHECK=1`, `IDLE=2`, `FULL_OPERATIONAL=3`, `TIMED_ON_ENTERTAINMENT_PHONE=4`, `TIMED_ON_PHONE_DELAY=5`, `SHIPPING_MODE=6`, `TIMED_ON_POWER_DOWN=7`, `PERMANENT_ON=8`, `STANDBY=9`.
- **`LifecycleClampState`:** `UNKNOWN=0`, `INVALID=1`, `OFF=2`, `RADIO=3`, `ON=4`, `ENGINE_START=5`.
- **`LifecycleSupplyState`:** `UNKNOWN=0`, `FATAL_HIGH=1`, `CRITICAL_HIGH=2`, `DEGRADED_HIGH=3`, `NORMAL=4`, `DEGRADED_LOW=5`, `CRITICAL_LOW=6`, `FATAL_LOW=7`.
- **`LifecycleThermalState`:** `UNKNOWN=0`, `FATAL_HIGH=1`, `CRITICAL_HIGH=2`, `DEGRADED_HIGH3=3`, `DEGRADED_HIGH2=4`, `DEGRADED_HIGH1=5`, `NORMAL=6`, `DEGRADED_LOW=7`, `CRITICAL_LOW=8`, `FATAL_LOW=9`.
- **`AudioSource` (19 values):** `UNKNOWN=0`, `JINGLE=1`, `PDC=2`, `TA=3`, `TEL=4`, `TEL_RING=5`, `SPEECH_PROMPT=6`, `ENTERTAINMENT_DAB=7`, `ENTERTAINMENT_SDARS=8`, `ENTERTAINMENT_USB=9`, `ENTERTAINMENT_CD=10`, `ENTERTAINMENT_BT=11`, `ENTERTAINMENT_AUXIN=12`, `ENTERTAINMENT_USB_2=13`, `ENTERTAINMENT_TUNER_AM=14`, `ENTERTAINMENT_TUNER_FM=15`, `ENTERTAINMENT_STREAMING=16`, `ENTERTAINMENT_SD_CARD=17`, `ENTERTAINMENT_VIA_MOBILE=18`.
- **`JingleType` (14 values):** `Unknown=0`, `Conf1..3=1..3`, `Alert1..4=4..7`, `PDC=8`, `JINGLE=9`, `Signal1..4=10..13`. `JinglePrio`: `HIGH=0`, `MEDIUM=1`, `LOW=2`.
- **`MediaType` (8 values):** `CD=0`, `USB_MTP_IPOD=1`, `USB_MTP_IPOD_2=2`, `ANALOGUE=3`, `BT_MEDIA=4`, `EXT_CD=5`, `SD_CARD=6`, `UNKNOWN=255`.
- **`DeckStatus`:** `PLAY=0`, `STOP=1`, `PAUSE=2`, `LOAD_CONNECT=3`, `UNLOAD_DISCONNECT=4`, `SEARCH_FORWARD=5`, `SEARCH_BACKWARD=6`, `FAST_FORWARD=7`, `FAST_BACKWARD=8`, `STOP_FFRW=34`, `MEDIA_TIMEOUT=80`, `READ_ANALYSIS=81`.
- **`HardKeys` (10) & `HardKeysInBackground` (5):** `Back=8`, `Enter=50`, `PresetDown=68`, `Preset=80` *(bg)*, `Voice=83`, `PresetUp=85`, `ScanDown/SeekDown=99` *(bg)*, `ScanUp/SeekUp=105` *(bg)*.
- **`LanguageSelection` (17 values):** `ITALIAN=1`, `GERMAN=2`, `ENGLISH=3`, `SPANISH=4`, `FRENCH=5`, `PORTUGUESE=6`, `POLISH=7`, `DUTCH=8`, `BRAZILIAN=9`, `TURKISH=10`, `MEXICAN=11`, `ENGLISH_US=12`, `CANADIAN=13`, `RUSSIAN=14`, `CHINESE=15`, `JAPANESE=16`, `KOREAN=17`.
- **`PCF_DEVICE_CONNECTION_STATE`:** `IDLE=0`, `CONNECTING=1`, `CONNECTING_FAILED=2`, `CONNECTED=3`, `DISCONNECTING=4`, `DISCONNECTING_FAILED=5`, `DISCONNECTED=6`. `PCF_DEVICE_TYPE`: `UNKNOWN=0`, `IPOD=1`, `BT=2`, `WIAP=3`.
- **`ContiImagesTypes/Images_DAY`:** **1,072** symbolic native HMI image IDs (`0..1071`, starting with `IMAGE_DAY_BACKGROUNDS_BACKGROUND_KONTEXT = 0`). Direct numeric equivalence with `\ResFiat\resource.file` Section 1 slots (`2,928` base slots + skin overrides in Section 5) is **INFERRED** and must be verified before calling `DrawImage(Images_DAY)` on the unit.
