# 36 — Undocumented Interface Discoveries & Shipped Application Analysis

> **Evidence note (review 2026-12-22):** this is offline research. Unless a line says *Device*, *DEVICE* or *VERIFIED*, read
> "CONFIRMED" and "STRONG" here as **STATIC** (found in the code), not as behaviour seen on the unit. "SAFE" and "PROVEN" are not
> hardware test results either. Current truth: [24 §0](24-evidence-and-unknowns.md).

*Findings from inspecting all 18 shipped managed binaries (`UConnectApp.exe`, `UConnect.*.dll`, `UpdateManager.exe`, all 8 `PLUG_*` assemblies) plus auxiliary native executables and DLLs in `12.00.24.01` (`ENTHMISERVER.EXE`, `CVTOCONSOLEHMI.EXE`, `HS_RADPICODE.DLL`, `HS_REGISTRYACCESSDLL.DLL`, `HS_RESOURCEACCESSDLL.DLL`, `GAC_IONIC.ZIP.CF`). No proprietary code is copied.*

---

## 1. Newly Discovered Undocumented / Non-Public Capabilities

### 1.1 Production App-to-App IPC via `P2PMessageQueue` (**CONFIRMED**)
Two shipped subsystems use WinCE Point-to-Point Message Queues (`P2PMessageQueue.dll`, `1.0.0.0`) for structured cross-process IPC:
- **`PLUG_NavigatorManager/NavigatorManager.dll` ↔ Native TomTom:** Opens named queues **`UC.ToTomTomNav`** and **`UC.FromTomTomNav`** (`ReadFromMsgQueueThreadProc`), exchanging packed binary structs (`CPPStructFactory`: `IPCSP_TN_COMMUNICATIONREADY`, `IPCSP_TN_CONNECTIONACTIVE` carrying proxy IP/port, `IPCSP_TN_CONNECTIONSTATUS`, `IPCSP_TN_SUBSCRIPTIONEXPIRATIONDATE`, `PopupMsg`, `NavActivityMsg`). Reads `HKLM\SOFTWARE\TomTom\ttn\uConnectAppIPCVersion`.
- **`UConnect.UpdateSvc.dll` ↔ `UpdateManager.exe`:** `OTAMessaging` + `OperationalKeepAliveManager` exchange `OTA_ProtocolVersion`, `OTA_ConfigStatusUpdate`, `OTA_SearchForUpdateCompleted`, `OTA_UpdateRequest`, `OTA_UpdateFinished`, and `OTA_ResetToFactory` over P2P message queues.
- **Reuse Potential for Custom Apps:** **HIGH (CONFIRMED Static).** If we ever pair a lightweight LIVE plugin with a standalone AppManager EXE (or two standalone EXEs), WinCE `CreateMsgQueue`/`ReadMsgQueue`/`WriteMsgQueue` (`COREDLL.dll` or `P2PMessageQueue`) is a **battle-tested, zero-registry, factory-proven IPC mechanism** on VP2.

### 1.2 Native EcoDrive Stream Driver (`ECO1:`) (**CONFIRMED**)
- `PLUG_EcoDriveApp/Continental.EcoDriveService.dll` does **not** use a GAC assembly — it P/Invokes `COREDLL!CreateFile("ECO1:")` and `DeviceIoControl` directly (`CEcoDriveServiceImpl`) to query `GetCurrentEcoIndices`, `GetAverageEcoIndices`, `GetPreviousEcoIndices`, `GetServiceStatus`, `GetMemoryStatus`, `GetDeviceStatus`, and `GetTripXVersion`.
- **Reuse Potential:** **MODERATE (Read-only only, INFERRED).** A custom dashboard could read live EcoDrive efficiency scores without calling `VehicleBus`. The data is still vehicle-derived, so this **needs an owner ruling under Hard Rule #1** (vehicle-data access). Also, exact IOCTL struct layouts are low priority unless EcoDrive metrics are desired.

### 1.3 Reusable Rich UI Controls in `UConnect.Controls.dll` (**CONFIRMED**)
`UConnect.Controls.dll` (loaded right in `UConnectApp\PROG\`, automatically resolvable by any `PLUG_*` plugin) provides **production-tested factory Uconnect widgets** far richer than raw `Continental.GUI`:
- **`Topbar`**: Auto-subscribes to `IUserSettings` (clock) and `ConnectionManager` (BT/Web/signal/battery icons) with `UpdateTime`, `ConnectionSpeedImage`, `BatteryLevel`.
- **`MenuList`, `ListExImproved`, `ListExBigTopbar`**: Full rotary-knob (`KnobTurnDelta`, `RaiseKnobTurn`) + `HardKeys` + touch-scroll list controllers with focus-change handling.
- **`UButtonStrip`, `UDoubleButton`, `UMultiStateButton`, `BlinkButton`, `CodedCustomButton`, `BackButton`**: Pre-styled Uconnect buttons with long-press (`OnMouseLongDown`/`Hold`/`Up`) and blink timers.
- **`Popup`**: Auto-closing modal overlay widget (`AutoCloseTimer_Tick`, `PopupClickEventArgs`).
- **`PlainLoadingView` & `ImageErrorView`** (`UConnect.Patterns`): Standard busy/error screens.
- **Reuse Potential:** **HIGH for LIVE plugins** (already in host `PROG\`), **LOW for standalone EXEs** (would require copying vendor DLLs — avoid; standalone apps should rely solely on GAC `Continental.GUI`).

### 1.4 Hidden Developer Settings Inside `UConnectApp.exe` (**CONFIRMED**)
CLR metadata of `UConnectApp.exe` reveals two compiled-in developer screens behind `SettingsListCode.Devel`:
- **`UConnectDevSettingsView`**: Displays live IP (`_ipLabel`), credentials (`_credentialLabel`), log priority (`_logPrioLabel`), and has a **`_copyFileButton`** (`CopyFileButton_Click`) and `moreButton`.
- **`UConnectDevSettingsViewMore`**: Exposes **`_enableDisableWDOG`** (toggles `DebugSettings.Instance.WatchdogEnabled`), `_selectLogPrio`, `_selectSub`, and **`_crashButton`** (`_crashButton_Click`), plus `HandleMemoryConsumerSimulation` (allocates RAM to test OOM/GC behavior).
- **`UConnectAppConfiguration`**: Loads `UconnectAppCode`, `RetrieveSubscriptionUrl`, and `ServiceHandlerUrl` (`LoadConfigSerializedInfo`).
- **Reuse Potential:** **NONE / DO NOT USE on daily unit** (diagnostic/QA artifact; disabling `UConnectApp` watchdog or triggering `_crashButton` provides no benefit for a custom app).

### 1.5 Factory Utility & Native Helper Discoveries (**CONFIRMED**)
- **`GAC_IONIC.ZIP.CF_V1_9_1_9_CNEUTRAL_1.DLL`:** Shipped in the WinCE GAC! Any CF 3.5 plugin or standalone app gets full ZIP/zlib compression & extraction (`DotNetZip`) for free without bundling its own library (**CONFIRMED**).
- **`Newtonsoft.Json.Compact.dll` & `protobuf-net.dll`:** Shipped in `UConnectApp\PROG\` (and `protobuf-net.dll` in `UpdateManager\PROG\`), usable by LIVE plugins (though `NavLink.Core` already uses zero-dependency parsing to stay self-contained) (**CONFIRMED**).
- **`UConnect.AudioService.dll`:** Cleanly wraps `Continental.Audio.IAudio`, `Continental.Media.UrlStreamPlayer`, and `Continental.Speech.TtsAccess.ITtsClient` — confirms exact calling sequences for SVOX spoken navigation prompts and audio focus handling (**CONFIRMED**).
- **`HS_REGISTRYACCESSDLL.DLL`:** Confirmed to be a 2-slot shared-memory notifier (`hs_RAMutex`, `hs_RAEvent0..15`) for `ERA_TOUCH_SCREEN_BEEP (0)` and `ERA_SHOW_TIME_STATUS (1)` only (**CONFIRMED**).
- **`ENTHMISERVER.EXE` (296 KB):** Native entertainment-to-HMI audio/tone bridge (`setBass`/`getBass`, `setMidrange`, `setTreble`, `setBalance`, `setFader`, `setVolume`, `setLoudness`, `setSCV`); internal IPC server, **not directly callable by managed apps** (**CONFIRMED**).
- **`CVTOCONSOLEHMI.EXE` (119 KB):** Continental factory engineering console client for AppManager (`\Applications\app_export_1.REG`, `APP:UTIL:MANRDR`), unused in normal operation (**CONFIRMED**).
- **`HS_RADPICODE.DLL` (7.75 MB):** Single export `GetStationNameForDynVocab` — static RDS PI-code-to-station-name lookup database for voice recognition (**CONFIRMED**).
- **`NAVTTAPPSLOADER.EXE` & `SYSTEMINFORMATION.EXE` (14,336 B each):** Standard 14 KB WinCE user-mode stream-driver host stubs (identical template to `HS_VP2HSSERVICES.EXE`/`CVTODAM.EXE`) (**CONFIRMED**).

---

## 2. Explicit Negative Findings (Suspected Capabilities That Do NOT Exist or Are Broken)

| Suspected Capability | What Binary Evidence Proves | Classification |
|---|---|---|
| **Dynamic AppManager Registration without Registry Writes** | `DAM_IOControl` (`0x10028c9c`) jump tables & branches cover every valid IOCTL (`0x01`–`0x2C`, `0x40`–`0x45`, `0x100`–`0x102`, `0x10000`). None registers a runtime app in RAM. | **CONFIRMED ABSENT** |
| **Passive Transparent HUD Overlay over Radio/Media** | `HS_CAFEGRAPHICSACCESSDLL.DLL` (`0x10001524`) rejects every CAFE draw call (`0x11000`–`0x11009`) with error `4` whenever caller `hWnd != getFocusedAppHandle()`. | **CONFIRMED BLOCKED** |
| **Individual CAFE Texture Eviction (`DeleteImageFromCache`)** | Declared via P/Invoke in `Continental.GUI.HMICoreGraphicsAccess`, but **`HS_CAFEGRAPHICSACCESSDLL.DLL` does NOT export `DeleteImageFromCache`** (only 9 exports). Calling it throws `MissingMethodException`. | **CONFIRMED DEAD P/INVOKE** |
| **Synchronous Focus Release (`releaseFocusSync`)** | Declared via P/Invoke in `Continental.GUI.AppFocusManager`, but **`HS_APPFOCUSMANAGERDLL.DLL` does NOT export `releaseFocusSync`** (37 exports). Calling it throws `MissingMethodException`. | **CONFIRMED DEAD P/INVOKE** |
| **Server-Push / WebSocket / Inbound Socket in Uconnect LIVE** | `UConnect.Utility.dll` uses strictly outbound client-polled HTTP/1.1 (`ConnectionManager.CheckServiceHandlerProcedure` 60 s/15 s poll); zero push/WebSocket/SSE code exists. | **CONFIRMED ABSENT** |
| **Display Brightness / Backlight / Day-Night SDK** | Absent from all 19 `GAC_CONTINENTAL.*` assemblies, `HS_REGISTRYACCESSDLL.DLL`, and `HMI1:` SDK IOCTLs. The driver `ILM1:` itself has commands for it, the headlight state among them ([49](49-ssw-core-drivers-pic-protocol-embreg-and-k2l-acs.md) §3; never called). | **CONFIRMED ABSENT** (as an SDK) |
| **Climate (HVAC) Live Status / Control SDK** | Absent from all 19 `GAC_CONTINENTAL.*` assemblies (`PowernetVeh.HVAC_CONFIG` is only a static factory build flag). | **CONFIRMED ABSENT** |
| **Safe Runtime Skin / String / Font / Layout Override** | `HMI1:` `0x11012` (`RM::handleSDKEvent`) overrides **images only** in RAM, has zero shipped callers, and lacks input bounds checks inside `HS_VP2HSSERVICES.EXE`. No runtime override exists for strings, fonts, colors, or layouts. | **CONFIRMED UNSAFE / ABSENT** |
