# 13 — Uconnect LIVE and Plugin Architecture

> **Evidence note (review 2026-12-22):** this is offline research. Unless a line says *Device*, *DEVICE* or *VERIFIED*, read
> "CONFIRMED" and "STRONG" here as **STATIC** (found in the code), not as behaviour seen on the unit. "SAFE" and "PROVEN" are not
> hardware test results either. Current truth: [24 §0](24-evidence-and-unknowns.md).

This chapter documents the **Uconnect LIVE 5.18.2** managed host (`\Applications\UConnectApp\PROG\UConnectApp.exe`) and its **in-process plugin framework** (`PROG\PLUG_*`), incorporating both static IL analysis of `12.00.24.01` and **live head-unit verification** from `HelloApp 0.2`. For step-by-step build and stick-installation procedures, see [02-plugin-guide.md](02-plugin-guide.md).

---

## 1. Host Components (`\Applications\UConnectApp\PROG\`)

| File | Size (B) | Role | Confidence |
|---|---:|---|---|
| `UConnectApp.exe` | 226,816 | Managed CF 3.5 host (`5.18.2.22014`): `Program.Main`, `PresenterController`, `MainView`, `InitDoneManager`, `SubscriptionManager`, menu rendering | **CONFIRMED (Static + Device)** |
| `UConnect.Utility.dll` | 247,296 | Shared SDK (`5.18.2.21993`, pinned by all factory plugins): abstract base `PlugIn`, `PluginEnumerator`, `ConnectionManager`, `BasicPcfConnection`, `JsonRequest`, `FileUploader`, `ImageGetter`, `GpsManager`, `ULogger` | **CONFIRMED (Static + Device)** |
| `UConnect.Controls.dll` | 119,808 | Shared Uconnect LIVE custom `Continental.GUI` widgets & styled controls (`5.18.2.21999`) | **CONFIRMED (Static)** |
| `UConnect.AudioService.dll` | 52,224 | Audio source switching (`Continental.Audio`), URL streaming helper, and TTS (`Continental.Speech.ITtsClient`) wrapper | **CONFIRMED (Static)** |
| `UConnect.UpdateSvc.dll` | 14,336 | OTA update notification bridge for plugins (`UpdateStarted`/`UpdateFinished`) | **CONFIRMED (Static)** |
| `PcfAuthCS.dll` | 13,824 | PCF authentication helper | **CONFIRMED (Static)** |
| `Newtonsoft.Json.Compact.dll` | 285,184 | JSON serializer/deserializer (CF 3.5) | **CONFIRMED (Static)** |
| `protobuf-net.dll` | 139,264 | Protocol Buffers serializer used to decode `PLUG_*.bin` descriptors and `Subscriptions.bin`/`LastActiveApps.bin` | **CONFIRMED (Static)** |
| `Markets.ini`, `Setup.cfg`, `UConnectApp.ver` | 111 / 42 / 22 | Market hex IDs, `ALLOWSTORAGECARD=1`, `REBOOTREQUIRED=0`, version string `UConnectApp 05182` | **CONFIRMED (Static)** |
| `<lang>\*.resources.dll` | 9 languages | Localized satellite assemblies (`de`, `en`, `es`, `fr`, `it`, `nl`, `pl`, `pt`, `tr`) | **CONFIRMED (Static)** |

---

## 2. Built-In Factory Plugins (12.00.24.01 / LIVE 5.18.2)

Decoded directly from all 8 factory `PLUG_*.bin` protobuf descriptors via `tools/decode_desc.py` (**CONFIRMED, Static**; presence of all 8 folders also verified on the owner's unit in stage-3 listing `I1_PROG.TXT`):

| Folder | ID (Key 1) | Display Name (Key 0) | Net Req (Key 2) | Type (Key 6) | Managed Entry Class (Key 7) | Order (Key 8) | RGB (Keys 9–11) | Primary Capabilities / Platform APIs Used |
|---|---:|---|---|---|---|---|---|---|
| `PLUG_EcoDriveApp` | `100100` | `eco:Drive` *(shown as "Efficient Drive" on Alfa Romeo)* | **`False`** | `APP` | `EcoDriveApp.EcoDrivePlugIn` | `A` | `84,196,234` | Offline! Uses `Continental.EcoDriveService.dll` → `CVTOECODRIVESDK.DLL`; `Init()` calls `base.Init(); base.Start();` |
| `PLUG_MyCarApp` | `100200` | `my:Car` | `True` | `APP` | `MyCarApp.MyCarPlugIn` | `Z` | `0,170,128` | Reads cluster/warning signals via `Continental.VehicleBus` (`RegisterSignal`), handles `WM_CAR_IN_MOTION_CHANGED` |
| `PLUG_FacebookApp` | `200100` | `Facebook \| Check In` | `True` | `APP` | `FbCheckInApp.FbCheckInPlugin` | `D` | `59,89,152` | Uses `GpsManager.GetLocation`, `ImageGetter`, `BasicPcfConnection`, motion-lock UI |
| `PLUG_TwitterApp` | `200200` | `Uconnect for Twitter` | `True` | `APP` | `TwitterApp.TwitterPlugin` | `E` | `85,172,238` | Uses `BasicPcfConnection`, `ImageGetter`, `UConnect.AudioService` (TTS read-aloud) |
| `PLUG_ReutersApp` | `200300` | `Reuters` | `True` | `APP` | `ReutersApp.ReutersPlugin` | `V` | `245,136,49` | Uses `BasicPcfConnection`, `UConnect.AudioService` (TTS read-aloud) |
| `PLUG_TuneInApp` | `300100` | `TuneIn` | `True` | `APP` | `TuneInApp.TuneInPlugIn` | `B` | `54,180,167` | Uses `IUrlStreamPlayer`, `IAudio.SetEntertainmentSource`, `ImageGetter`, `BasicPcfConnection` |
| `PLUG_DeezerApp` | `300200` | `Deezer` | `True` | `APP` | `DeezerApp.DeezerPlugin` | `C` | `34,35,50` | Uses `IUrlStreamPlayer`, `IAudio.SetEntertainmentSource`, `ImageGetter`, worker threads |
| `PLUG_NavigatorManager` | **`400100`** | `NavigatorManager` | **`False`** | `NAV_MANAGER` | *(manager DLL)* | — | — | TomTom IPC bridge (`SDKcvtoApp`, `SOFTWARE\TomTom\ttn`). **Avoid ID `400100` (collides with 13.x reference)!** |
| **Custom: `PLUG_Hello2`** *(installed on owner's unit)* | **`990100`** | `Hello` | **`False`** | `APP` | `HelloApp.HelloPlugin` | `F` | Custom | **VERIFIED ON UNIT:** menu tile, screen, Tap counter, step trace (`HelloTrace.txt`). |

*Reserved IDs to avoid:* `100100`, `100200`, `200100`, `200200`, `200300`, `300100`, `300200`, `300400`, `300600`, `400100`, `900100`.

---

## 3. Plugin Discovery, Loading, and Lifecycle

```mermaid
sequenceDiagram
    participant Host as UConnectApp.exe (PresenterController)
    participant Enum as PluginEnumerator
    participant Plug as PlugIn / SafePlugin (e.g. HelloApp 0.2)
    participant View as MainView (HMI Thread)

    Host->>Enum: DiscoverInstalledPlugins(PROG\PLUG_*)
    Enum->>Enum: Read PLUG_<Name>.bin (protobuf) & find first *app.dll
    Host->>Plug: LoadAlwaysAvailablePluginAssemblies (networkRequired == False)
    Note over Host: Try/Catch per step; exception logs & SILENTLY DROPS plugin!
    Host->>Plug: Assembly.LoadFrom -> GetType(key 7) -> CreateInstance -> set_AppCode(ID)
    Host->>Plug: Init()  [SafePlugin: base.Init(); base.Start(); OnInit();]
    Host->>Host: HandleSubscriptionForAlwaysAvailableApps -> add to LastActiveApps
    Host->>Plug: UpdateHomeForNotSubscriptionRelatedApps -> EnableLoadedApp + InitOnHMIThread()
    Note over Host,Plug: NO TRY/CATCH in InitOnHMIThread loop! SafePlugin keeps it no-op.
    View->>View: InitializeApplicationsInfo / CheckAppVisibility (must be in LastActiveApps)
    Note over View: Tile shown in LIVE menu (even without LIVE account/phone)
    View->>Plug: User taps tile -> LaunchApplication -> Start()
    Plug->>Plug: Lazy CreateWidget() (400x240 Continental.GUI.Widget)
    Plug->>Host: Raise OnApplicationCommunication(Forward, HardBackIsManagedByApp=true)
    Host->>View: MainView.HandleForward -> read ApplicationWidget -> display
    View->>Plug: Touch (OnMouseDown/Click), KnobTurn, HardKeys, OnMsgReceived(WM_*)
    View->>Plug: User taps Close or Back -> ManageHardBack()
    Plug->>Host: Raise OnApplicationCommunication(Back) -> return to LIVE menu
```

### Verified Runtime Behavior on the Giulietta (CONFIRMED, Device)
- **HelloApp 0.2 (`PLUG_Hello2`):** Verified on 2026-12-21 via `docs/assets/helloapp-s5/HelloTrace.txt` and owner observation:
  - Sequence logged: `ctor` → `Init appCode=990100` → `Init done` → `InitOnHMIThread` (1 s later) → `Start` (on user tap) → `widget created` → `Start done`, zero exceptions.
  - Pick-up occurred in the **same minute** as the AutoLauncher install without requiring an ignition cycle (owner observed LIVE taking longer to open, inferring a host rescan/restart after AutoLauncher).
  - **SafePlugin / PluginKit (`src/PluginKit/SafePlugin.cs`):** Encapsulates all proven 0.2 rules (`Init()` calls `base.Init(); base.Start();`, no-op `InitOnHMIThread()`, lazy `CreateWidget()`, exception guards on its lifecycle overrides (not on widget paint, clicks, timers or threads), bounded 16 KB dual trace to `\Applications\UConnectApp\DATA\<Name>Trace.txt` + `\Hard Disk\<Name>Trace.txt`). HelloApp 0.3.0 compiles cleanly on `PluginKit` via `tools/vp2plug.py` (offline-tested, not yet installed).

---

## 4. Capabilities, Extension Points, and Limitations

### What a Plugin CAN Do
1. **Interactive Graphics (400×240 requested; visible area not yet documented on the unit):** Custom `Continental.GUI.Widgets.Widget` with `GraphicsContext` (`FillRectangle`, `DrawLine`, `DrawImage` with scaling/cropping, `DrawString` using all 24 `ContiFontTypes.Fonts`), plus standard Uconnect widgets (`Button`, `Label`, `ImageBox`, `ListBox`, `Keyboard`, `MessageBox`, `OptionsPopup`). (*CONFIRMED Static + Device for `FillRectangle`/`DrawString`/`Button`.*)
2. **Image Decoding:** Software JPEG/PNG/BMP/GIF/ICO/TIFF decode via `ImageLoader.LoadImageFromStream/File` (`IMAGING.DLL`). (*CONFIRMED Static; speed UNKNOWN.*)
3. **Touch, Hard Keys, and Rotary Knob:** Single-point touch (`OnMouseDown/Move/Up/Click`), `KnobTurn`, `HardKeys`, and `ManageHardBack()`. (*CONFIRMED Static; tap verified on Device; hardware-back unverified on Device.*)
4. **Network I/O to Phone Companion:** HTTP/1.1 via `BasicPcfConnection`/`HttpWebRequest` over `192.168.1.1:80` (and `System.Net.Sockets.TcpClient` exists in CF 3.5, though unused by shipped 12.x code). (*CONFIRMED Static; live PCF reachability with LIVE installed is next experiment M3.*)
5. **Background Worker Threads:** Plugins appear to remain instantiated for the lifetime of `UConnectApp.exe` (no foreground-exit `Stop()` caller was found other than `ChangeLanguageProcedure`). Worker threads can maintain persistent state/connections if strictly guarded with top-level `try/catch` and `BeginInvoke` for HMI updates. (*STRONGLY SUPPORTED Static.*)
6. **Platform GAC APIs:** Access to `Continental.Audio` (`SetEntertainmentSource`, `IJinglePlayer`), `Continental.Speech` (`ITtsClient`), `Continental.Media.Streaming` (`IUrlStreamPlayer`), `Continental.Configuration` (read-only settings/device ID), `Continental.VehicleFunctions` (`GetCarInMotionState`), and API-ONLY media/radio/phone interfaces (untested). (*CONFIRMED Static.*)

### Exact Limitations of the Plugin Framework
1. **Menu Placement:** Cannot appear in the top-level factory APPS menu (`MorePlusAppMgrMain`); always nested inside Uconnect LIVE.
2. **No Native Screen Override:** Cannot overlay or modify factory Radio, Media, Phone, Settings, Climate, or Home screens.
3. **Shared Process & Watchdog:** Runs inside `UConnectApp.exe`. Blocking the HMI thread triggers the 65.5 s AppManager watchdog; an uncaught exception on a worker thread or `InitOnHMIThread` crashes all of LIVE.
4. **Host Logging Inaccessible at Ignition-Off:** `UConnectApp.exe` keeps `ULogger` in RAM and only flushes `snapshot_*.log` on `WM_APPMGR_STOP_APP` / dev menu — never at ignition off (*CONFIRMED Device*). Plugins must maintain their own file trace (`PluginTrace`).
5. **Assembly Version Pinning & Upgrade Hygiene:** Always use versioned folder & DLL names (`PLUG_<Name>_vM_m_p`, `<Name>_vM_m_pApp.dll`, as implemented in `tools/vp2plug.py`) so a DLL already mapped in memory by `UConnectApp.exe` never shadows an upgraded build.
