# 29 — Recommended System Architecture for Custom Infotainment & Navigation

> **Evidence note (review 2026-12-22):** this is offline research. Unless a line says *Device*, *DEVICE* or *VERIFIED*, read
> "CONFIRMED" and "STRONG" here as **STATIC** (found in the code), not as behaviour seen on the unit. "SAFE" and "PROVEN" are not
> hardware test results either. Current truth: [24 §0](24-evidence-and-unknowns.md).

*Synthesizes Chapters `06`–`28` into a concrete, phased architecture delivering a custom dashboard, phone-assisted navigation (turn arrows, distance, road names, status, optional static map tiles), and a realistic path to direct factory APPS-menu shortcuts — while preserving 100% of factory Radio, Bluetooth, CD, USB, Phone, and Vehicle functionality.*

---

## 1. Standalone AppManager App vs. Uconnect LIVE Plugin

| Capability / Criterion | Uconnect LIVE Plugin (`PROG\PLUG_*`) | Standalone AppManager App (`AppSCButton2..5`) |
|---|---|---|
| **Menu Entry** | Inside **APPS → Uconnect LIVE → Tile** (2 taps) | Directly in **factory APPS menu** (`AppSCButton2..5`, 1 tap) |
| **Factory HMI (`HS_VP2HMI.DLL`) Unchanged?** | **Yes** | **Yes** |
| **Drawing & UI Surface** | Full `400×240` `Continental.GUI.Widget` (`GraphicsContext`, 24 fonts, JPEG/PNG, touch, knob, hard keys) | Identical `400×240` `Continental.GUI.Screen` + explicit `APP_VIEW_FULL_SCREEN` / `APP_VIEW_STATUS_BAR` & `EManagedPriorities` popups |
| **Process Isolation** | **Shared** with `UConnectApp.exe` (uncaught worker-thread exception kills LIVE) | **Isolated OS process** (crash never affects `UConnectApp.exe` or boot when `AutoStart=0`) |
| **PCF Network Access (`192.168.1.1:80`)** | **Yes** (shared WinCE IP route via `HttpWebRequest`/`BasicPcfConnection`) | **Yes** (shared WinCE IP route + optional direct `IPCFClient` status listener) |
| **Radio / BT / CD / USB Preservation** | **100% preserved** (never touch `SetEntertainmentSource`) | **100% preserved** (never touch `SetEntertainmentSource`) |
| **Install & Rollback Risk** | **Low (PROVEN on unit):** folder copy via AutoLauncher; rollback = delete `.bin` | **Medium–High (UNTESTED):** requires live `HKLM\Applications` + `Application_Manifests` + `.reg` persistence writes (outside Rule #5) |
| **Unsigned Code Execution on Unit** | **CONFIRMED (Device — `HelloApp 0.2`)** | **UNKNOWN** (OS `CreateProcessW` policy on unsigned `.exe` under `\Applications\` not yet tested) |
| **Readiness Today** | **Ready now** (`PluginKit` + `vp2plug.py` built & unit-tested) | **Blocked on prerequisites** (needs read-only `\Applications\*.reg` dump, rollback design, owner lift of Rule #5) |

### What NEITHER Approach Can Safely Do
- **Replace the factory Home / Boot landing screen** or **modify factory Radio, Media, Phone, Settings, Climate, or Trip screens** (all compiled natively inside `HS_VP2HMI.DLL` + `\ResFiat\resource.file`).
- **Render non-interruptive transparent overlays on top of active Radio/Media screens** (blocked by `HS_CAFEGRAPHICSACCESSDLL.DLL` focus gate `0x10001524`).
- **Touch CAN transmit, UDS diagnostics, or PROXI coding** (Hard Rule #1).

---

## 2. Recommended Dual-Adapter Architecture ("Build Once, Host Twice")

Because **both** a Uconnect LIVE plugin and a standalone AppManager `.exe` target the **exact same `.NET CF 3.5` runtime, `Continental.GUI` widget tree, `400×240` `GraphicsContext`, and `192.168.1.1:80` PCF HTTP transport**, we should design **one shared UI + protocol core** behind two thin host adapters:

```mermaid
flowchart TB
    subgraph Phone["Android Phone — VP2 Companion (Kotlin, v0.5.0+)"]
        OSM["OsmAnd (AIDL V2)<br/>[Future: Nav SDK / NotifListener]"]
        NLE["NavLink v1 Engine<br/>Maneuver, Distance, Street, ETA, Status<br/>+ Optional Static 400x240/200x160 Map Tile"]
        PCF["Guarded PCF Stack (SLIP / IPv4 / TCP / HTTP)<br/>ALLOW ONLY 192.168.1.1:80<br/>DROP 192.168.1.100 & port 50001"]
        BT["Secure RFCOMM Server (UUID 2AA1B750)<br/>FGS: specialUse | connectedDevice"]
        OSM --> NLE --> PCF --> BT
    end

    subgraph SharedCore["Shared Portable C# Core (CF 3.5, Zero Host Coupling)"]
        CORE["NavLink.Core.dll<br/>Protocol Client + State Machine + Cache<br/>(Unit-tested on Mono, 46/46 passing)"]
        UI["VP2Dashboard.UI (Continental.GUI.Widgets.Widget, 400x240)<br/>Home/Dashboard Tab | Nav Turn-by-Turn View |<br/>Optional Map Tile Pane | Status Bar (Clock/BT/Units)"]
        CORE --> UI
    end

    subgraph Adapters["Two Thin Host Adapters (Choose by Milestone)"]
        A1["Adapter 1 (NOW — Proven Safe):<br/>Uconnect LIVE Plugin (PluginKit.SafePlugin)<br/>PROG\\PLUG_VP2Nav_vM_m_p\\"]
        A2["Adapter 2 (LATER — Direct APPS Shortcut):<br/>Standalone AppManager EXE (AutoStart=0)<br/>\\Applications\\VP2Dash\\PROG\\VP2Dash.exe<br/>AppSCButton2 (100x30 PNG)"]
        UI --> A1 & A2
    end

    subgraph Factory["100% Untouched Factory Subsystems"]
        FM["Radio (FM/AM) | CD | USB | BT A2DP Audio |<br/>HFP Calls | Vehicle Settings | Trip | RVC"]
    end

    BT <== "RFCOMM + SLIP (192.168.1.1 <-> 192.168.1.2)" ==> CORE
    OSM -. "Voice guidance via standard Phone A2DP" .-> FM
    A1 & A2 -. "Audio & CAN untouched; focus yields cleanly<br/>to calls, RVC, volume, and hard bezel keys" .-> FM
```

---

## 3. Feature-by-Feature Design

### 3.1 Custom Home / Dashboard Experience (400×240)
- **Layout:** Clean, high-contrast Alfa-friendly dark/red or day/night palette drawn in `OnWidgetPaint(GraphicsContext)` using built-in `ContiFontTypes.Fonts` (`FONT_18R`–`FONT_48R`):
  - **Top strip:** Clock (`DateTime.Now`), Bluetooth/PCF link pill, Day/Night toggle, Back/Close button.
  - **Primary pane:** Active Navigation card (maneuver arrow, next distance, road name, ETA) OR Dashboard view (large clock, trip/session timer, read-only car units from `Continental.Configuration.IUserSettings`, and — if Experiment M2 proves `IMediaPlayer` works read-only — current BT/USB track title without ever mutating audio state).
  - **Bottom action bar:** Touch-friendly 44 px buttons (`Nav`, `Map`, `Dash`, `Close`) + full rotary knob (`KnobTurn`) and `HardKeys.Back` support; automatic touch lockout on `WM_CAR_IN_MOTION_CHANGED` while keeping display readable.

### 3.2 Phone-Assisted Turn-by-Turn Navigation (Tier 1 — NavLink v1)
- **Structured Data (~0.6 KB/s):** Phone polls OsmAnd AIDL V2 (`ADirectionInfo`), serves compact JSON at `http://192.168.1.1/navlink/v1/state` (1 Hz).
- **Rendering:** Pre-bundled crisp PNG maneuver arrows (stored locally on unit in plugin folder — zero network transfer!) + `GraphicsContext.DrawString` for distance (`350 m`), street name (`Via Roma`), remaining distance/ETA, and status (`Navigating`, `Rerouting`, `Arrived`, `No Phone`).
- **Voice Guidance:** First version: phone Bluetooth A2DP. Known gap: prompts sent over phone A2DP are expected to be heard only when Bluetooth is the active source (INFERRED), so FM/CD/USB listeners would miss them. Factory TTS is the candidate fix (STATIC, untested).

### 3.3 Optional Static Map Tiles / Snapshot (Tier 1.5 — Gated by M2 and a later throughput test)
- **Design:** Instead of continuous full-screen video mirroring (which competes heavily with A2DP on the unmeasured H4 UART), fetch a **compact cropped JPEG map tile** (e.g. `180×160` or `200×180`, 6–12 KB, JPEG Q60) on a dedicated low-rate endpoint (`/navlink/v1/tile`) every **2–5 seconds** (or only when heading/position changes) alongside the 1 Hz structured turn banner.
- **Decoding:** Worker thread downloads tile (<200 KB cap), decodes via `ImageLoader.LoadImageFromStream` (`IMAGING.DLL`), hands `ImageResource` to HMI thread via `BeginInvoke`, disposes previous bitmap immediately (≤2 bitmaps in RAM).
- **Gate:** Only enable after **M2** measures real DRA44x JPEG decode time and a guarded answering test (after M3, which only listens) measures live car PCF throughput with A2DP playing.

### 3.4 Direct Factory APPS-Menu Shortcut (Tier 2 — Standalone AppManager Adapter)
- Once the shared UI + NavLink core is proven inside Uconnect LIVE (Adapter 1), wrap the **exact same `VP2Dashboard.UI` widget** in Adapter 2 (`StandaloneApp` implementing `UpdateManager.exe`'s minimal `RegisterToAppManager` + `AutoStart = 0` + `ExtendedInit = 0` + `WM_APPMGR_STOP_APP` + `ReleaseFocus(SCREEN_ID_APP_LIST)`).
- Register it in a verified free slot (`AppSCButton2..5`) with `32×32` and `100×30` RGBA PNG icons **only after** live `\Applications\*.reg` readback confirms exact key structure, OS unsigned-EXE loading is understood, a two-layer rollback is tested, and the owner explicitly approves lifting Hard Rule #5.

---

## 4. Phased Implementation Roadmap (Safety-Gated)

| Phase | Deliverable | Host Mode | Key Risk Gate |
|---|---|---|---|
| **Phase 1 (Offline)** | Decompress `default.hv`/`ceconfig.h` (`image_0019.bin`); disassemble `BL_get_nofBootfailure` & `RM::handleSDKEvent`; build guarded `VP2Companion 0.5.0` (`192.168.1.1:80` allowlist) and rehearse on Pi. | Offline | Zero device risk |
| **Phase 2 (Passive Car — M3 + Reg Readback)** | (a) Passive Observe ignition cycle with LIVE 5.18.2 installed to confirm `192.168.1.1:80` SYN; (b) Read-only stick copying `\Applications\*.reg` + `dir /s \Applications`. | Read-only | Explicit owner go; zero writes to unit |
| **Phase 3 (LIVE Plugin — M1 + M2)** | Deploy `HelloApp 0.3` via `vp2plug.py` (verify Back/Close/ignition cycle), then M2 benchmark plugin (local JPEG/PNG decode fps, `GlobalMemoryStatus`, touch coords, read-only `IMediaPlayer`/`IUserSettings` probe). | Adapter 1 (`PLUG_*`) | Writes strictly inside `PROG\PLUG_*` |
| **Phase 4 (LIVE Navigation — M4)** | Deploy `VP2Nav` (Adapter 1 + `NavLink.Core` + OsmAnd via guarded Companion 0.5.0): parked replay, then passenger road test; add optional 2–5 s static map tile only if the M2 decode and measured throughput budgets allow. | Adapter 1 (`PLUG_*`) | Proven plugin rollback (`.bin` delete) |
| **Phase 5 (Direct APPS Shortcut — Optional)** | Wrap proven `VP2Dashboard.UI` in Adapter 2 (`VP2Dash.exe`, `AutoStart=0`) on `AppSCButton2..5`. | Adapter 2 (AppManager) | Live `.reg` schema verified + two-layer rollback + explicit owner lift of Rule #5 |
