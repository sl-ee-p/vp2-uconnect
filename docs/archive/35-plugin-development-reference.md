# 35 — Plugin development reference (12.00.24.01 host)

Developer reference consolidating docs 04 §6, 06, 11, 17 and 33, plus the Phase AA additions (threading, focus, timers, a persistent
projection app). Legend: doc 34 §0. **Nothing here has run on a head unit**: every item is PKG/STATIC/REP/INF, never DEVICE.

## 1. Discovery and folder layout (STATIC, doc 17 #1)

```
\Applications\UConnectApp\PROG\
  PLUG_<Name>\
    PLUG_<Name>.bin        protobuf descriptor (doc 11 §2)
    <Name>App.dll          name must match *app.dll (or *manager.dll)
    ICONS\<Name>.png  <Name>_Disabled.png (50×50)  <Name>_MainImageDisabled.png (101×101)
```

`PluginEnumerator::DiscoverInstalledPlugins` → `PresenterController::LoadAppAssemblyInstance`: `Assembly.LoadFrom` → `GetType(key 7)` →
`Activator.CreateInstance` → `PlugIn.Init` → subscribe to `ApplicationCommunication`. Separate catch blocks log "The app will not be active".
No signature, strong-name or ID allow-list applied (absence INF from heuristic call scan). Install route on a unit: AutoLauncher + `CMD.EXE`
copy (doc 33), **never executed**.

## 2. Descriptor (STATIC, docs 06, 11 §2)

Protobuf list of `{1: key varint, 2: string}`. Keys: 0 name, 1 ID, 2 network-required, 3/4 icons, 6 type (`APP`/`NAV_MANAGER`), 7 class,
8 menu letter, 9–11 RGB, 12 disabled main image, 101/102 pronunciations. `tools/make_hello_assets.py` re-encodes all 8 factory descriptors
byte-for-byte (TEST-like self-check). IDs to avoid: 100100…400100 (installed), 300400/300600 (catalogue), **900100** (host constant).
Use network flag `False` to avoid the subscription gate (`HandleSubscriptionForAlwaysAvailableApps`) — but then the plugin is not tied to
PCF availability; it must handle "no phone" itself.

## 3. Assembly requirements (STATIC, docs 11, 12)

- Target CF 3.5 (`v2.0.50727`), C# 2.0 syntax for `csc` 2.0 compatibility; `mcs` builds are deterministic (HelloApp `17aeba95…47af`).
- References: `UConnect.Utility` (host build **5.18.2.21993 is pinned by every factory plugin**; the owner's actual LIVE version is unread),
  `Continental.GUI`, `System`, `System.Drawing`, `System.Windows.Forms`, `mscorlib`; optional `Continental.*` GACs.
- No P/Invoke needed for UI, HTTP or image decode (all managed APIs exist; doc 36). P/Invoke into native DLLs is possible in CF but adds risk.

## 4. Lifecycle (STATIC, doc 17 #3; Phase AA additions)

```
LoadFrom → ctor → Init() ─► InitOnHMIThread()   (called from host home-screen update — HMI thread)
                   │
 EnableApplications ─► StartOperations()        (subscription/ACL or always-available)
 user taps tile    ─► ApplicationGoTo/Start → plugin raises OnApplicationCommunication(Forward) to show its widget
 Back / exit       ─► ManageHardBack() / ApplicationExit()
 language change   ─► UpdateLanguage(); ChangeLanguageProcedure → ManageStartedAppsStopAndResume → Stop()/ReInit()
 OTA               ─► UpdateStarted/UpdateFinished
 messages          ─► OnMsgReceived(WM_*) e.g. WM_CAR_IN_MOTION_CHANGED, WM_AUDIO_MUTE_STATE_CHANGED
 StopApplications  ─► Stop()
```

- **Phase AA:** the only caller of `ManageStartedAppsStopAndResume` found in the 12.x host is `PresenterController::ChangeLanguageProcedure`
  (STATIC). So no code was found that stops a plugin merely because it left the foreground. A plugin object probably **lives as long as
  `UConnectApp.exe`** (INF). Background threads in a plugin therefore keep running while the user is on radio/media screens (INF).
  This makes a persistent connection possible, and it also means a misbehaving thread costs CPU everywhere.
- Focus/visibility: `Continental.GUI.ApplicationManager` exposes `IsAppInFocus`, `IsAppVisible`, `FocusChanged`, `VisibilityChanged`,
  `FocusLostReason` (`FLR_USER_INPUT`, `FLR_POPUP_DELETED`, `FLR_POPUP_QUEUED`, `FLR_OTHER`), `RequestFocus`/`ReleaseFocus`,
  `EFocusedAppType` with **`APP_TYPE_3RD_PARTY` = 2** (STATIC). Which object a plugin obtains it from is not traced (UNK).
- Car in motion: the host and MyCar/Twitter/Reuters/FbCheckIn handle `WM_CAR_IN_MOTION_CHANGED` + `GetCarInMotionState` (STATIC). FbCheckIn
  changes its UI while moving. Whether the host **forces** a lockout on a third-party plugin is UNK. A projection plugin must lock out
  interaction while moving on its own.

## 5. UI registration and drawing (STATIC)

- `get_ApplicationWidget` returns a `Continental.GUI.Widgets.Widget` (derives from `System.Windows.Forms.Control`). Paint in
  `OnWidgetPaint(WidgetPaintEventArgs)` via `GraphicsContext`. Request a repaint with `InvalidateWidget()` (shipped controls do this).
- `Screen` (a `Form`) has a protected `Buffer`/`Graphics`, `SuspendScreenUpdate`/`ResumeScreenUpdate`, `Redraw` → the GUI draws into an
  off-screen buffer. Details and the image path: doc 36.
- Standard widgets: `Button`, `Label`, `ImageBox`, `ListBox`, `ButtonStrip`, `Keyboard`, `BusyIndicator`, templates (`MessageBox`,
  `ListScreen`, `OptionsPopup`, `NumpadScreen`).

## 6. Threading (STATIC + INF)

- Widgets must be created and touched on the HMI thread (`InitOnHMIThread`). From worker threads use `Widget.Invoke`/`BeginInvoke`
  (inherited from `Control`, CF 3.5).
- Network I/O must **never** run on the HMI thread: the host registers a watchdog (doc 17 #6). `BasicPcfConnection` defaults are
  20 s connect / 120 s read-write timeouts (doc 37 §2). A blocked HMI thread for that long would freeze the whole LIVE UI.
- Timers: `System.Threading.Timer` and `System.Windows.Forms.Timer` exist in CF 3.5. Shipped plugins start worker threads ("Thread
  started" in Deezer). Recommended pattern: one worker thread owns the network; it hands complete decoded frames to the HMI thread with
  `BeginInvoke` and drops frames if the previous one is still being painted (latest-wins).

## 7. Resources and memory

- Images: `ImageLoader.LoadImageFromFile/Stream`, `LoadDrawingImageFromStream` (doc 36 §3). Icons via descriptor paths.
- Memory: no per-plugin cap found; host `requiredRAM 19000` (units UNK); device RAM UNK. One 400×240 RGB565 frame = 187.5 KB; a
  `System.Drawing.Bitmap` of 400×240 at 16 bpp ≈ 188 KB, at 24/32 bpp 281/375 KB (arithmetic). Keep at most two frame bitmaps alive,
  `Dispose()` them explicitly (CF GC + native bitmap memory).

## 8. Communication APIs (STATIC, doc 19; doc 37)

`UConnect.Utility`: `BasicPcfConnection` (HTTP GET/POST via the phone at 192.168.1.1, `x-pcf-*` headers), `JsonRequest`, `FileUploader`,
`ConnectionManager` (`PcfChanged`), `ImageGetter` (download + decode, 200,000-byte cap). Raw `System.Net.Sockets` exists in CF but **no
shipped 12.x code uses `TcpClient`/`Socket`** (STATIC grep, Phase AA). The 13.x reference does (REP).

## 9. Error handling and coexistence

- Host wraps load/Init in try/catch (STATIC). Exceptions on plugin **worker** threads are not caught by the host. In CF 3.5 an unhandled
  exception on any thread terminates the process (INF from CF behaviour), i.e. all of Uconnect LIVE. Every worker loop needs a top-level catch.
- Eight factory plugins coexist; no count cap found; menu capacity UNK. Same process: a crash or leak in one plugin affects all.

## 10. Minimum viable persistent projection application

| # | Requirement | Mechanism | Status |
|---|---|---|---|
| 1 | Loads and shows a tile | descriptor + `*app.dll`, network flag False | STATIC; never run |
| 2 | Full-screen widget at 400×240 | `ApplicationWidget` + `OnWidgetPaint` | STATIC (size: doc 19 §UI) |
| 3 | Worker thread with its own lifetime | `Thread` started in `StartOperations`, stopped in `Stop` | INF (no foreground-stop found) |
| 4 | Network to phone | `HttpWebRequest` to 192.168.1.1 (shipped pattern) or raw TCP (REP 13.x only) | STATIC / REP |
| 5 | Decode JPEG/PNG from a stream | `ImageLoader.LoadImageFromStream` (used by shipped `ImageGetter`) | STATIC |
| 6 | Paint latest frame, scaled | `GraphicsContext.DrawImage(img, dest, src, Pixel)` | STATIC |
| 7 | Touch input → phone | `OnMouseDown/Move/Up` → queued HTTP/TCP message | STATIC (events) / INF (forwarding) |
| 8 | Motion lockout | `WM_CAR_IN_MOTION_CHANGED` + `GetCarInMotionState` | STATIC |
| 9 | Never block HMI thread; catch everything | design rule | — |
| 10 | Back key exits cleanly | `ManageHardBack` → `OnApplicationCommunication(Back)` | STATIC (HelloApp pattern) |

The skeleton of HelloApp covers 1, 2, 9, 10. NavLink's portable core covers the protocol and state machine for 4 (structured data). Items 3, 5–8
are new code for later milestones (doc 42). **HelloApp and NavLink were not changed in Phase AA.**
