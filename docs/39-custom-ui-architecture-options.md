# 39 — Custom UI Architecture Options & Conceptual Wireframes

> **Evidence note (review 2026-12-22):** this is offline research. Unless a line says *Device*, *DEVICE* or *VERIFIED*, read
> "CONFIRMED" and "STRONG" here as **STATIC** (found in the code), not as behaviour seen on the unit. "SAFE" and "PROVEN" are not
> hardware test results either. Current truth: [24 §0](24-evidence-and-unknowns.md).

*Architectural comparison of the four realistic approaches to a coherent VP2 UI revamp, comparison of LIVE plugins vs standalone AppManager EXEs, shared UI framework design, evidence-based recommendation, and neutral conceptual wireframes. Offline research only — no UI implementation or visual design direction is fixed here.*

---

## 1. Comparison of Overall Architecture Options (Options A–D)

| Dimension | Option A — Custom Dashboard (Launcher Hub) | Option B — Full Custom Application Suite | **Option C — Hybrid Factory / Custom UI (RECOMMENDED)** | Option D — Factory HMI Modification |
|---|---|---|---|---|
| **User Experience** | User opens one custom Dashboard (from LIVE or `AppSCButton2`) showing Clock, Nav summary, Now Playing, BT/Phone status, and quick tiles to custom sub-views + hardware bezel keys for factory screens. | Separate matching custom apps/screens replacing Radio, Media, Phone, Navigation, and Settings in one unified visual language. | **Custom Dashboard + Navigation + Live Now-Playing/Radio/Media Control** as the primary daily driving screen, while seamlessly deferring deep/unexposed tasks (EQ/Fader, Vehicle Settings, Display Brightness, Active Phone Call handling, BCM Trip) to factory screens via Giulietta's physical bezel keys. | Alters original factory screens (`HS_VP2HMI.DLL` / `resource.file`) directly so every stock screen looks reskinned. |
| **Factory Functionality Retained** | **100%** (all DSP audio, radio, CD/USB, BT/HFP, RVC, settings, trip untouched). | **~70–80%** inside custom UI — **cannot** cover EQ/Balance/Fader (`ENTHMISERVER`), Vehicle Settings writes, Display Brightness, Active Call Accept/Hold/Mute, or BCM Trip A/B. | **100%** — design goal: nothing factory is replaced, so what our UI lacks stays in the stock HMI. Most screens have a bezel key; Trip does not. | High risk of losing HMI/RVC/boot functionality if any binary/resource edit breaks. |
| **Dependence on Unproven APIs** | **Low** (starts working immediately with `IUserSettings` + `NavLink` + `IBluetooth`/`IPhone` status; Radio/Media cards light up progressively after M2). | **High** (depends heavily on all 0-caller SDKs: `IAmFmTuner`, `IMediaPlayer`, `IMediaPlayerContentBrowser`, `IPhonebook`, `ISMS`). | **Progressive / Graceful Degradation** — starts proven on Day 1 (Dashboard + Navigation + Clock/BT) and enables Radio/Media/TTS panels only for APIs confirmed in M2. | **UNSAFE** — zero supported API; relies on binary/archive patching or unchecked `0x11012` RAM mutation. |
| **Rollback & Daily-Driver Safety** | **Highest** (USB stick removes `PLUG_*` or standalone app cleanly). | **High** (same isolation), but more maintenance surface. | **Highest** (Tier 1 `PLUG_*` now; Tier 2 standalone shortcut later). | **CRITICAL BRICK RISK** — unsuitable for a daily-use car. |

### Evidence-Based Recommendation: **Option C — Hybrid Factory / Custom UI**
Option C is the clear technical winner based strictly on binary evidence (not aesthetics):
1. **Honors hard platform boundaries:** Because `Continental.Audio` lacks EQ/Fader, `IUserSettings` is 100% read-only, Display Brightness & Climate have no SDK, `IPhone` lacks `AcceptCall`/`Hold`/`MuteMic`, and `ReleaseFocus` cannot jump directly to Factory Settings/Trip, **Option B cannot achieve 100% feature parity** without falling back to factory screens anyway.
2. **Maximizes daily driving value immediately:** The information most useful while driving is assumed to be **Navigation + Now Playing (FM/USB/BT) + Clock/Phone status** — all of which fit cleanly onto a coherent `400×240` custom Dashboard + sub-views while factory audio plays uninterrupted on the C64x+ DSP and physical bezel keys (`RADIO`, `MEDIA`, `SETTINGS`, `PHONE`, `APPS`) stay available. Trip has no bezel key.
3. **Graceful degradation:** If an uncalled SDK (e.g., `CBTMediaImpl` AVRCP track tags) proves incomplete in M2, the Hybrid UI smoothly falls back to phone-provided metadata or lets the user press `MEDIA` without breaking the dashboard.

---

## 2. Extension Route Comparison: `PLUG_*` Plugin vs. Standalone AppManager EXE (Area F)

| Dimension | Route 1: Uconnect LIVE Plugin (`PROG\PLUG_*`) | Route 2: Standalone AppManager EXE (`\Applications\<Name>\PROG\`) |
|---|---|---|
| **Entry Point in UI** | Inside `APPS` → `Uconnect LIVE` submenu (2 taps; tile `50×50`/`101×101` PNG + RGB) | Directly in factory `APPS` menu (`AppSCButton2..5`, 1 tap; `100×30` `_SC`/`_SCD` PNG + label) |
| **UI & Rendering Capabilities** | **Identical `400×240` `Continental.GUI.Widget`** (plus free access to `UConnect.Controls.dll`, `Newtonsoft.Json.Compact`, `protobuf-net` in host `PROG\`) | **Identical `400×240` `Continental.GUI.Widget`** (uses GAC assemblies only; full control over `APP_VIEW_FULL_SCREEN` vs `APP_VIEW_STATUS_BAR` and `EManagedPriorities` popups) |
| **Factory Service Access** | **Identical** — full access to all 19 GAC `Continental.*` assemblies + `192.168.1.1:80` PCF route | **Identical** — full access to all 19 GAC `Continental.*` assemblies + `192.168.1.1:80` PCF route + optional own `PCM1:` registration |
| **Input Handling** | Touch, rotary `KnobEventArgs`, `HardKeys` (`Back` returns to LIVE menu) | Touch, rotary `KnobEventArgs`, `HardKeys` (`Back` returns directly to factory APPS menu) |
| **Lifecycle & Failure Isolation** | Runs **in-process** inside `UConnectApp.exe` (65.5 s host watchdog; `SafePlugin` `try/catch` mandatory) | Runs in **separate OS process** (`AutoStart=0`: not started at boot; registry entries are still read at boot; watchdog opt-in) |
| **Installation & Rollback** | **SAFEST KNOWN:** Copy files into `PROG\PLUG_*` via AutoLauncher stick (inside Hard Rule #5 only for `PLUG_Hello*` names). Install is DEVICE-proven; removal is not. Delete `.bin` + folder to remove. | **UNTESTED & HIGHER RISK:** Requires writing `HKLM\Applications` + `HKLM\Application_Manifests` + `.reg` persistence (outside Hard Rule #5); requires verified two-layer rollback; unsigned `.exe` launch still **UNKNOWN** on live unit. |
| **Unified Dashboard Suitability** | **Best starting host** (proven on unit today; 1 extra tap via LIVE) | **Best long-term 1-tap host** once live `.reg` dump & unsigned `.exe` test are proven safe |

### Shared UI Framework Across Both Routes (**CONFIRMED** Architecturally)
Yes — a single shared CF 3.5 class library (`VP2.UI.dll` + `NavLink.Core.dll`) built **strictly against GAC assemblies** (`mscorlib`, `System`, `System.Drawing`, `System.Windows.Forms`, `Continental.GUI`, `Continental.ConfigurationLibrary`, `Continental.Audio`, `Continental.Broadcast`, `Continental.Media`, `Continental.Communication.SDKcvtoApp`, `Continental.Speech`) can run **identically** inside:
- **Thin Adapter 1 (`PLUG_*`):** Subclasses `PluginKit.SafePlugin` and mounts `DashboardRootWidget` inside `UConnectApp.exe`.
- **Thin Adapter 2 (Standalone EXE):** Runs `ApplicationMgr.RegisterToAppManager` → `Application.Run(DefaultScreen)` and mounts the **exact same `DashboardRootWidget`**.
A common UI framework inside `VP2.UI.dll` provides unified typography (`ContiFontTypes.Fonts`), theme token structs (colors/spacing/day-night palette), cached icon registry, navigation stack (`PushView`/`PopView`), rotary focus ring, and safe hardware `Back` handling — zero duplicated UI code.

---

## 3. Conceptual Wireframes (Non-Prescriptive Layout & Hierarchy Examples)

> **NOTE:** These ASCII wireframes are **strictly conceptual examples** illustrating `400 × 240` pixel budgets, touch target ergonomics (minimum ~44–50 px hit targets matching `UConnect.Controls`), and information hierarchy. They do **not** prescribe colors, branding, or final visual design, and do **not** represent implemented software.

### 3.1 Conceptual Home / Dashboard (`400 × 240`, Full-Screen Mode)
```text
+--------------------------------------------------+ 0 px
| 14:32   [BT] [Sig] [Bat]       [Vol 14]  [Phone] | 32 px  (Custom Status Strip)
+--------------------------------------------------+
| +-----------------------+ +--------------------+ |
| |  NAVIGATION CARD      | |  NOW PLAYING CARD  | |
| |  [Turn Arrow 48x48]   | |  FM 102.5 / USB    | |
| |  250 m  Via Roma      | |  Station / Track   | | 158 px (Primary Live Area)
| |  ETA 14:51  (8.4 km)  | |  Artist / RDS Text | |
| |  (Tap -> Nav View)    | |  [|<]  [>||]  [>|] | |
| +-----------------------+ +--------------------+ |
+--------------------------------------------------+ 190 px
| [ HOME ]  [ NAV ]  [ RADIO ]  [ MEDIA ]  [EXIT] | 50 px  (Bottom Tab Bar: 5x80px)
+--------------------------------------------------+ 240 px
```

### 3.2 Conceptual Custom Radio Screen (`400 × 240`, `IAmFmTuner` + `IAudio`)
```text
+--------------------------------------------------+ 0 px
| [< Back]  RADIO (FM)      14:32     [Vol] [Mute] | 36 px
+--------------------------------------------------+
|          102.5 MHz   RDS PS NAME                 |
|       "RDS RadioText scrolling / info"           | 104 px (Station + Signal)
|  [<< Seek]   [ FM / AM ]   [List]   [Seek >>]    |
+--------------------------------------------------+ 140 px
|  [P1: ... ] [P2: ... ] [P3: ... ]                | 50 px  (Preset Row 1)
|  [P4: ... ] [P5: ... ] [P6: ... ]                | 50 px  (Preset Row 2)
+--------------------------------------------------+ 240 px
```

### 3.3 Conceptual Custom Media Screen (`400 × 240`, `IMediaPlayer` + `IMediaPlayerContentBrowser`)
```text
+--------------------------------------------------+ 0 px
| [< Back]  MEDIA: USB / CD / BT    [Source] 14:32 | 36 px
+--------------------------------------------------+
| +-----------+  Track Title (FONT_24R)            |
| | Album Art |  Artist Name (FONT_18R)            | 114 px (Art + Metadata)
| |  96 x 96  |  Album Name  (FONT_16R)            |
| |  (if any) |  01:42 [====>-------] 03:55        |
| +-----------+                                    |
+--------------------------------------------------+ 150 px
| [Browse]  [|< Prev]  [>|| Play]  [Next >|] [Rnd] | 50 px  (Transport Controls)
| [ HOME ]  [ NAV ]   [ RADIO ]   [ MEDIA ] [EXIT] | 40 px  (Unified Tab Bar)
+--------------------------------------------------+ 240 px
```

### 3.4 Conceptual Navigation Screen (`400 × 240`, `NavLink` + Optional Cropped Map + SVOX TTS)
```text
+--------------------------------------------------+ 0 px
| 14:32  [GPS OK] [BT]  [TTS On]  FM 102.5 (mini)  | 30 px  (Compact Status + Mini Audio)
+--------------------------------------------------+
| +--------------------+ +-----------------------+ |
| |  [Turn Icon 64x64] | |                       | |
| |  250 m             | |  Optional Cropped Map | |
| |  Via Roma          | |  Snapshot (190 x 160) | | 166 px (Split Turn + Map
| |  Next: Left 600 m  | |  0.5-1 Hz JPEG q50    | |         or Full Turn Card)
| |  ETA 14:51  8.4 km | |  (or Lane Guidance)   | |
| +--------------------+ +-----------------------+ |
+--------------------------------------------------+ 196 px
| [< Home]   [Mute TTS]   [Map On/Off]   [Radio]   | 44 px  (Quick Actions)
+--------------------------------------------------+ 240 px
```
