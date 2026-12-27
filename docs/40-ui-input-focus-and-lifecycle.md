# 40 — UI Input, Screen Area, Focus Transitions & Lifecycle Model

> **Evidence note (review 2026-12-22):** this is offline research. Unless a line says *Device*, *DEVICE* or *VERIFIED*, read
> "CONFIRMED" and "STRONG" here as **STATIC** (found in the code), not as behaviour seen on the unit. "SAFE" and "PROVEN" are not
> hardware test results either. Current truth: [24 §0](24-evidence-and-unknowns.md).

*Detailed specification of screen geometry (`400×240` full-screen vs status-bar mode), input routing (touch, rotary encoder, hardware bezel & steering-wheel keys), screen-to-factory transitions, `AutoStart` background rules, and failure recovery across both LIVE plugins and standalone AppManager EXEs.*

---

## 1. Screen Area & Viewport Ownership (**CONFIRMED**)

- **Display Resolution:** Fixed `400 × 240` px (`Continental.GUI.Screen.ScreenWidth = 400`, `ScreenHeight = 240`).
- **Two Presentation Modes (`ApplicationManager.RequestAppView(bool isStatusBarNeeded)`):**
  1. **`APP_VIEW_FULL_SCREEN (2)` (`More3rdPartyAppFullScreen`):** The custom application owns **all `400 × 240` pixels** (`(0,0)` to `(399,239)`). **DEVICE:** the plugin screen, text and touch work (`HelloApp 0.2`). **UNKNOWN:** the visible area. The widget requests 400×240, but no photo or trace shows whether LIVE's own top bar stayed on screen (check in M1). Recommended for a coherent custom dashboard so the app controls its own unified top status bar (clock, BT, signal, audio source, volume).
  2. **`APP_VIEW_STATUS_BAR (1)` (`More3rdPartyAppStatusBarScreen`):** `HS_VP2HMI.DLL` keeps rendering `FiatStatusBarNoClimate` (clock, BT/signal/mute icons) at the top of the screen while the managed app renders below it. Exact vertical clip height on Giulietta 940 should be verified in M2 (`TENTATIVE`: ~32–40 px based on status-bar icon sizes `33×32` / `8×31` in `Continental.GUI` constants).
- **Focus Gate & No Passive Overlays:** `HS_CAFEGRAPHICSACCESSDLL.DLL` (`0x10001524`) compares the caller's `hWnd` against `getFocusedAppHandle()` on every `HMI1:` draw IOCTL (`0x11000`–`0x11009`) and returns error `4` whenever a factory screen holds focus (**CONFIRMED**). A custom UI therefore **only draws while it owns HMI focus**.

---

## 2. Clean Transitions Between Custom Screens and Factory Screens

### 2.1 Transitions Within Our Custom UI (**CONFIRMED**)
- All custom views (Dashboard, Navigation, Radio, Media, Phone Status) should live as lightweight `Widget` panels switched inside a **single persistent `Screen` / root `Widget`** using a clean in-memory navigation stack (`PushView` / `PopView` / `SwitchTab`).
- Switching tabs inside one root `Widget` triggers **zero focus transitions, zero `APP_CLEAR_CACHE` flushes, and zero `HS_VP2HMI` FSM overhead** — making internal transitions instantaneous.

### 2.2 Returning to & Invoking Factory Screens (**CONFIRMED** Static)
Disassembly of `Continental.GUI.ApplicationManager.ReleaseFocus` and `ENativeScreenID` establishes a critical boundary:

| Transition | API / Mechanism | Works? | Evidence |
|---|---|---|---|
| **Return to Factory APPS / LIVE Menu** | Hardware `Back` at root view, or `ApplicationManager.ReleaseFocus()` (standalone) / host exit (plugin) | **Expected** | **STATIC** (`ApplicationContainerScreen::ReleaseFocus`); Back and Close on HelloApp have not been checked (02 §9) |
| **Open Factory Default Screen / App List / Media Source Picker** | `ApplicationManager.ReleaseFocus(ENativeScreenID)` (`SCREEN_ID_DEFAULT_SCREEN`, `SCREEN_ID_APP_LIST`, `MEDIA_SOURCE_POPUP`) | **Yes** (3 IDs only) | **STRONG** (Static IL) |
| **Show Native Volume Overlay** | `ENativeScreens.ESCREEN_VOLUME_POPUP` (or physical volume knob) | **Yes** | **STRONG** (Static) |
| **Open Factory Trusted Bluetooth Devices Screen** | `IBluetooth.ReqShowTDScreen()` (`BTSDK_reqShowTDScreen`) | **Likely** (0 shipped callers) | **TENTATIVE** (Static, untested) |
| **Programmatically Jump to Factory Radio / Media / Phone / Settings / Trip** | **NO API EXISTS** (`ENativeScreenID` has only 3 valid IDs; `HS_VP2HMI.DLL` has no public jump-to-screen IOCTL) | **No** | **CONFIRMED** (Static) |
| **User Presses Physical Bezel Keys (`RADIO`, `MEDIA`, `SETTINGS`, `PHONE`, `APPS`)** | Intercepted directly by `HS_VP2HMI.DLL` → immediately switches to the factory screen and notifies our app via `FocusChanged` (`FLR_USER_INPUT`) | **Expected** | **STATIC**; leaving and returning to our plugin is not yet tested (M1) |

**Design Implication:** A custom dashboard cannot act as an OS-level "launcher" that opens Factory Settings via a touch button, **but it does not need to** — the Giulietta's physical bezel keys (`RADIO`, `MEDIA`, `SETTINGS`, `PHONE`, `APPS`, plus back, mute, brightness and eject in the photo `assets/helloapp-s4/02-efficient-drive.jpg`) are expected to switch straight to those factory screens. **There is no `TRIP` key:** Trip is not one press away, and its menu path on this car is not recorded.

---

## 3. Input Routing Matrix (Touch, Rotary Encoder & Physical Controls)

| Physical Control | Routed to Focused Custom App? | Event / API (`Continental.GUI`) | Recommended Navigation Role | Evidence |
|---|---|---|---|---|
| **Resistive Touchscreen (`400×240`)** | **Yes** | `OnMouseDown`, `OnMouseMove`, `OnMouseUp`, `OnClick`, `OnDoubleClick`, `OnMouseLongDown/Hold/Up` | Primary interaction; use ≥44–50 px hit targets for driving ergonomics | **CONFIRMED (Device)** |
| **BROWSE/ENTER Rotary Knob (Turn)** | **Yes** | `Screen.KnobTurn` / `Widget.OnKnobTurn(KnobEventArgs e)` (`e.Delta` signed ticks) | Move focus ring across dashboard cards, presets, or media list items without touching screen | **STRONG** (`UConnect.Controls.MenuList`/`ListExImproved` ship this) |
| **BROWSE/ENTER Knob (Push)** | **Yes** | `HardKeys.Enter` (`OnHardKeyDown` / `OnHardKeyUp`) | Activate currently focused card/item | **STRONG** |
| **Hardware `BACK` Button** | **Yes** | `HardKeys.Back` | Pop internal view stack (`Nav`/`Radio`/`Media` → `Dashboard`); at root `Dashboard`, release focus back to LIVE/APPS menu | **STRONG** |
| **Steering-Wheel / Bezel `SeekUp` / `SeekDown` / `ScanUp` / `ScanDown` / `Preset` / `PresetUp` / `PresetDown`** | **Yes (when focused)** | `HardKeys.SeekUp/Down`, `ScanUp/Down`, `Preset`, `PresetUp/Down` | Next/previous track or FM seek/preset when Radio/Media view is focused; **or leave unhandled / forward carefully so factory audio controls stay intuitive** | **STRONG** (verify exact Giulietta SWC key delivery in M2!) |
| **Steering-Wheel `Voice` (`VR`)** | **Intercepted / Shared** | `HardKeys.Voice` (plus `HS_VP2SPC` VR session) | Let factory Speech/VR handle unless explicitly integrating `SpeechDialogService` | **TENTATIVE** |
| **Bezel `RADIO`, `MEDIA`, `SETTINGS`, `PHONE`, `APPS`, mute, power, volume knob** | **Owned by `HS_VP2HMI.DLL`** | Triggers `FocusChanged` (`FLR_USER_INPUT`) or native Volume overlay | Expected way out of the custom UI | **STATIC** (test in M1) |

*(Note: Touch-beep audio feedback automatically stays synced with factory Settings via `HS_REGISTRYACCESSDLL.DLL` `ERA_TOUCH_SCREEN_BEEP` inside `Continental.GUI`.)*

---

## 4. Focus Arbitration, `AutoStart`, Shutdown & Recovery Rules (**CONFIRMED**)

1. **Can a Custom App Auto-Launch as the Boot Home Screen?**
   - Technically, setting `AutoStart = 1` in a standalone AppManager manifest causes `CVTOAPPMANAGERDRV.DLL` to launch the `.exe` at boot with argument `"AUTO"`.
   - However, `Continental.GUI.ApplicationManager.set_StartParameters` sees `"AUTO"` and sets `IsStartedInBackground = true`, which causes `ApplicationContainerScreen.RequestFocus()` to **reject focus requests** (`"app started from background, rejected"`) unless `RequestFocus` explicitly overrides background state.
   - **Safety Rule:** **Always use `AutoStart = 0` and `RunstateOnShutdown = 0`** for any custom standalone app so the app does not run during vehicle boot, factory splash, RVC camera readiness, or `UConnectApp.exe` startup!
2. **Focus Preemption & Recovery (RVC, Incoming Call, Volume Popup):**
   - Factory RVC (`ADV7180` video layer), incoming HFP phone calls, and anti-theft screens **always preempt** custom apps (`HS_APPFOCUSMANAGERDLL` revokes focus). Cached images survive this; only another app that is not the factory's empties the cache when it draws (corrected 2026-12-27, [33](33-graphics-and-multimedia-performance.md) §2).
   - When `FocusChanged` / `VisibilityChanged` reports loss of focus: immediately pause non-essential animation/poll timers, do not issue draw calls, and keep state in memory.
   - When focus returns: force `InvalidateWidget()` and resume timers; the framework sends images again where needed.
3. **Clean Termination & Watchdog Safety:**
   - **LIVE Plugin (`PluginKit.SafePlugin`):** Wrap every lifecycle override (`Init`, `InitOnHMIThread`, `Start`, `Stop`, `Deinit`) and paint/input handler in `try/catch`; never block the UI thread (host watchdog is `65.5 s`, 2 retries max).
   - **Standalone EXE:** Handle `WM_APPMGR_STOP_APP (0x0604)` in `RegisterAppWndProc` by stopping timers, disposing bitmaps/SDK handles, calling `ApplicationManager.Deactivate()`, and `ApplicationMgr.DeregisterFromAppManager(hwnd)`. Never hold open writes to NAND during ignition off.
