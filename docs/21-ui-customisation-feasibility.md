# 21 — UI Customisation Feasibility Assessment

> **Evidence note (review 2026-12-22):** this is offline research. Unless a line says *Device*, *DEVICE* or *VERIFIED*, read
> "CONFIRMED" and "STRONG" here as **STATIC** (found in the code), not as behaviour seen on the unit. "SAFE" and "PROVEN" are not
> hardware test results either. Current truth: [24 §0](24-evidence-and-unknowns.md).

This chapter assesses the realistic customization ceiling of every user-interface surface on the Continental Uconnect VP2 5" (`12.00.24.01`, LIVE `5.18.2`), grounded directly in the binary architecture established in Chapters `10`–`13`.

**Guiding Principle:** Understanding how a screen is implemented does **not** mean it can be safely modified on a daily-driver vehicle. Every area below is classified across the **six customization approaches**, weighing technical requirements, dependencies, breakage risks, and factory-preservation impact.

### Approach Classification Key
1. **API Extension** — Extend through an existing supported/shipped runtime API.
2. **Independent App / Plugin** — Add a self-contained Uconnect LIVE plugin (`PLUG_*`) or standalone AppManager `.exe` (`AppSCButton2..5`).
3. **Individual Screen / App Replacement** — Replace a single app or redirect a screen transition.
4. **Shared HMI Component Modification** — Modify `HS_VP2HMI.DLL`, `Continental.GUI`, or native bridge DLLs.
5. **Resource Replacement** — Replace or modify `\ResFiat\resource.file`, icons, or fonts on NAND Flash.
6. **Firmware / Executable Patching** — Binary patch native DLLs/EXEs or repackage signed firmware fragments.

---

## 1. Master UI Customisation Feasibility Matrix

| UI Area | Best Realistic Approach | Supported API? | Technical Requirements | Breakage Risk & Factory Impact | Confidence | Verdict |
|---|---|---|---|---|---|---|
| **Custom Infotainment Screens / Nav / Dashboards** *(inside LIVE)* | **#2 Independent Plugin (`PLUG_*`)** | **Yes** (`UConnect.Utility.PlugIn` + `Continental.GUI`) | C# CF 3.5 DLL + `.bin` + 3 PNGs in `PROG\PLUG_<Name>\`; install via AutoLauncher `vp2plug.py` | **Low** (`SafePlugin` guards lifecycle overrides only; paint, input, timers and threads need their own guards). Zero changes to factory HMI; removable by deleting `.bin`. | **CONFIRMED (Device — HelloApp 0.2)** | **RECOMMENDED / PROVEN** |
| **Top-Level APPS Menu** (`MorePlusAppMgrMain`) | **#2 Independent Standalone AppManager EXE** (`AppSCButton2..5`) | Partial (AppManager registry + `Continental.AppManagement`) | Standalone CF 3.5 `.exe` + `HKLM\Applications` & `Application_Manifests` + `.reg` persistence + `_SC`/`_SCD` PNGs | **Medium–High:** requires live `HKLM` + `.reg` edits (outside Rule #5); malformed registry could break APPS menu / LIVE launch. | **STRONGLY SUPPORTED (Static, untested)** | **FEASIBLE LATER (Needs live `.reg` readback first)** |
| **Home Screen** | **#2 In-App Dashboard only** (not true replacement) | **No** (no API to replace `HS_VP2HMI` boot/home landing screen) | True home replacement would require **#4/#6** patching `HS_VP2HMI.DLL` (`SystemOn` / `FindDomainAfterSleep`) | **Very High (Brick risk):** `HS_VP2HMI.DLL` owns anti-theft, RVC, focus, and CAFE rendering for all apps. | **CONFIRMED (Static)** | **IN-APP ONLY (Do not replace native home)** |
| **Radio Screens (AM/FM)** | **#2 Alternative UI inside Plugin/App** (factory screen untouched) | `Continental.Broadcast.IAmFmTuner` (**API-ONLY**, untested) | Custom `Continental.GUI` screen calling `IAmFmTuner`; factory Radio bezel button still opens `HS_VP2HMI` | **Medium:** tuning writes mutate tuner state; factory screen remains intact unless replaced via #4/#6 (unsafe). | **HYPOTHESIS (API-ONLY)** | **COMPANION UI POSSIBLE (Unverified)** |
| **Media Screens (USB / CD / BT)** | **#2 Alternative UI inside Plugin/App** (factory screen untouched) | `Continental.Media.IMediaPlayer` (**API-ONLY**, untested) | Custom `Continental.GUI` screen calling `IMediaPlayer` (`GetTrackInformation`, `GetAlbumArt`, `SetDeckStatus`) | **Medium:** unproven whether `IMediaPlayer` exposes active BT/USB metadata to plugins; `SetEntertainmentSource` exit quirks (returns to FM). | **HYPOTHESIS (API-ONLY)** | **READ-ONLY PROBE FIRST** |
| **Bluetooth & Phone Screens** | **#2 Status/Companion View only** | `SDKcvtoApp` (`IBluetooth`/`IPhone` status *SHIPPED*; dial/PB/SMS *API-ONLY*) | Read-only status via `CSDKBTApp`/`CSDKPhoneApp`; richer phone notifications via Android Companion over PCF | **High for call control:** interfering with HFP call routing risks breaking hands-free calling. Never replace native Phone screens. | **CONFIRMED (Status) / HYPOTHESIS (Control)** | **READ-ONLY STATUS + PCF NOTIFICATIONS** |
| **General & Audio Settings** | **#1/#2 Read-Only Mirror** | `Continental.Configuration` (read-only); `Continental.Audio` (`SetVolume/Mute` *API-ONLY*) | Read user units/language/clock via `IUserSettings` to match car preferences inside custom plugins | **Low** for read-only; **High** if attempting to override native settings or `EmbReg`. | **CONFIRMED (Static)** | **READ-ONLY INTEGRATION** |
| **Trip Computer & Vehicle Info** | **#2 Custom Dashboard** *(read-only, currently excluded by Rule #1)* | `Continental.VehicleBus` (`RegisterSignal` *SHIPPED* in MyCar) | Only if owner explicitly lifts Rule #1 for read-only signal subscriptions; Giulietta Class-B scaling unknown | **Medium–High** if misconfigured (overload CAN stack or touch Tx APIs); factory Trip screen stays untouched. | **STRONGLY SUPPORTED (Mechanism) / UNKNOWN (Signals)** | **BLOCKED BY HARD RULE #1** |
| **Popups & Notifications** | **#1 API Extension** (inside focused managed app) | **Yes** (`Continental.GUI.Templates.MessageBox`, `OptionsPopup`, `ESCREEN_VOLUME_POPUP`, `MEDIA_SOURCE_POPUP`; `AppLow/Mid/HighPrioPopup`) | Shown when `UConnectApp.exe` holds focus; whether `AppHighPrioPopupRequested` can overlay native Radio/Media screens from a background app is **UNKNOWN** | **Low** inside plugin; **Medium** if attempting focus-stealing background popups (driver distraction & focus deadlock risk). | **CONFIRMED (In-app) / UNKNOWN (Background overlay)** | **SAFE IN-APP; BACKGROUND OVERLAY UNVERIFIED** |
| **Icons, Fonts, Colours & Backgrounds (Per-Plugin)** | **#1/#2 Native Plugin Assets** | **Yes** (descriptor RGB + `ICONS\*.png` + `GraphicsContext` + `ImageLoader`) | Control of every pixel the host leaves to the plugin's 400×240 `Widget` (visible area not yet documented); can render custom bitmap fonts/sprites as PNGs if 24 built-in fonts are insufficient | **Low** (confined to plugin folder). | **CONFIRMED (Device)** | **FULL CONTROL INSIDE PLUGIN** |
| **Global Visual Appearance (System-Wide Themes / Fonts / Skins)** | **#5 Resource Replacement (`\ResFiat\resource.file`)** or **`EmbReg` Color Scheme** | **No public API** *(note: internal `hs_changeImgResource` IOCTL `0x11012` exists, scope UNKNOWN)* | Replacing `\ResFiat\resource.file` (33.2 MB) requires exact reverse-engineering of its compression + all 5 sections; changing `ERG_VP2_HMI_MANUAL_COLOR_SCHEME` selects built-in FCA brand skins only | **CRITICAL (Brick Risk):** A malformed `resource.file` crashes `HS_VP2HMI.DLL` on boot — black screen, broken CAFE Graphics for ALL apps, no proven offline recovery if AutoLauncher cannot run. | **CONFIRMED (Structure) / UNKNOWN (Recovery)** | **DO NOT MODIFY ON DAILY UNIT** |

---

## 2. Special Architectural Findings Affecting UI Customization

### 2.1 The `HS_RESOURCEACCESSDLL.DLL` (`hs_changeImgResource`) Discovery
Static analysis uncovered an internal bridge (`Continental.GUI.Resources.HMICoreResourcesAccess` → `HS_RESOURCEACCESSDLL.DLL` → `HMI1:` IOCTL `0x11012` / `0x11013` → `HS_VP2HMI.DLL` `RM::handleSDKEvent: ChangeImgRes(...)`).
- **What this proves:** `HS_VP2HMI.DLL` contains a runtime mechanism to swap an image resource in memory and discard changes without modifying `\ResFiat\resource.file` on flash.
- **What this does NOT prove:** Which `resId`s are accepted, whether it works outside `More3rdPartyAppStatusBarScreen` (e.g., to update a status-bar icon vs. arbitrary factory screen graphics), or whether bad parameters crash `HS_VP2HMI.DLL`.
- **Update:** later disassembly ([31](31-hmi-extension-point-catalogue.md) §2) shows a RAM-only image override with no bounds checks: **do not call**.
- **Earlier classification:** **HYPOTHESIS** — interesting for future offline disassembly of `RM::handleSDKEvent`, **not** safe for live experimentation without full disassembly first.

### 2.2 Why Patching Factory Binaries (#4 / #6) Is Unacceptable on This Unit
1. **Single Point of Failure:** `HS_VP2HMI.DLL` is not "just the radio UI" — it is the display server, focus manager, CAFE Graphics backend for `UConnectApp.exe`, rearview camera/thermal supervisor, and anti-theft PIN host. Breaking it breaks *everything*.
2. **No Hardware Recovery Path:** Under Hard Rule #3 (do not open the unit / no JTAG / no bench flasher), AutoLauncher only runs *after* Windows CE finishes booting. If a bad NAND system file or hive change hangs boot before `ALA1:` starts, **no recovery route is known**.
3. **Signed Firmware Updates:** Firmware fragments are RSA-1024 signed; modified fragments cannot be installed via SWL.

---

## 3. Maximum Realistic Customisation Strategy (Preserving 100% Factory Functionality)

| Tier | Capability | Risk | Prerequisites |
|---|---|---|---|
| **Tier 1 (Proven Today)** | Rich custom 400×240 applications inside Uconnect LIVE (`PluginKit` + `SafePlugin`), including **NavLink turn-by-turn navigation**, custom dashboards, clock/status screens, and phone-paired companion features over PCF (`192.168.1.1:80`). | **Low** | Complete M1/M3/M2/M4 milestones; keep all writes strictly inside `PROG\PLUG_<Name>_v*`. |
| **Tier 2 (High-Value Future Option)** | Dedicated top-level **APPS** menu shortcut (`AppSCButton2..5`) launching an isolated standalone CF 3.5 `.exe` (1 tap instead of APPS → LIVE → tile, plus process isolation from `UConnectApp.exe`). | **Medium–High** | Read-only dump of live `\Applications\*.reg` first; verify OS EXE loader policy; design verified two-layer rollback (live `HKLM` + `.reg`); explicit owner lift of Rule #5. |
| **Tier 3 (Experimental Read-Only APIs inside Tier 1/2)** | Optional media/radio/BT status overlays inside our own custom UI via `IMediaPlayer`, `IAmFmTuner`, `IBluetooth`, `IUserSettings`. | **Low–Medium** | Read-only probe plugin verifying which API-ONLY interfaces return real data on 12.00.24.01. |
| **Tier 4 (Avoid on Daily Unit)** | Replacing `\ResFiat\resource.file`, patching `HS_VP2HMI.DLL`, or editing `EmbReg` brand/splash tables. | **Critical** | Bench spare VP2 unit with known recovery procedure (not applicable to owner's daily car). |
