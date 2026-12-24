# 31 — Factory HMI Extension-Point Catalogue

> **Evidence note (review 2026-12-22):** this is offline research. Unless a line says *Device*, *DEVICE* or *VERIFIED*, read
> "CONFIRMED" and "STRONG" here as **STATIC** (found in the code), not as behaviour seen on the unit. "SAFE" and "PROVEN" are not
> hardware test results either. Current truth: [24 §0](24-evidence-and-unknowns.md).

*Exhaustive disassembly-backed catalogue of every externally accessible interface exposed by `HS_VP2HMI.DLL`, `HS_CAFEGRAPHICSACCESSDLL.DLL`, `HS_APPFOCUSMANAGERDLL.DLL`, `HS_RESOURCEACCESSDLL.DLL`, `HS_REGISTRYACCESSDLL.DLL`, `HS_IMAGEDECODER.DLL`, `LAYERMANAGERPROXY.DLL`, and `Continental.GUI` on firmware `12.00.24.01`. Complements [docs/10](10-hmi-and-ui-architecture.md), [docs/11](11-graphics-and-rendering-framework.md), and [docs/26](26-ui-customisation-capabilities.md).*

---

## 1. Complete `HMI1:` IOCTL Map (`HS_VP2HMI.DLL::HMI_IOControl`, `0x100f6438`)

Disassembly of `HMI_IOControl` (`0x100f6438`–`0x100f6644`) proves there are **exactly six** IOCTL ranges accepted by `HMI1:` (**CONFIRMED**):

| IOCTL Range | Dispatcher VA | Target Subsystem inside `HS_VP2HMI.DLL` | Purpose & Behavior | Caller Tier |
|---|---|---|---|---|
| **`0x00000100`–`0x0000010D`** | `0x100f6450` → `0x1011dfe4` (ev `0x12`) | `handleDiagRequest` + sync wait `0x100f5f84` (4 × 2000 ms) | Diagnostic / factory test jobs (`0x0E` codes). Returns `0x21` if HMI not initialized. | **3 — Native Factory / Diag Only (FORBIDDEN — Hard Rule #1)** |
| **`0x000FFF00`** | `0x100f64c8` → `0x1011dfe4` (ev `0x0A`, cmd `0x10BC`) | **Clear Personal Data** (log `HMI_AccLib: Clear Personal Data recv:%d`, re-read 2026-12-24) | Single-byte argument passed with event `(0x0A, 0x10BC)`. **FORBIDDEN: never call.** | **3 — Native Factory Only** |
| **`0x00011000`–`0x00011010`** | `0x100f6550` → `0x1011d940` (`PPRH` / `IPRH` / `CGA`) | `CafeGraphics565_8` managed-GUI drawing proxy (17 codes: `BeginDraw`, `SetClipingRect`, `DrawImage`, `DrawString`, `DrawLine`, `FillRectangle`, `LoadImageToCache`, `GetCacheSize`, `FinishDraw`, `APP_CLEAR_CACHE`, etc.) | Proxies all `Continental.GUI` drawing onto the focused `More3rdPartyApp*` screen. Enforced by focus gate `0x10001524` in `HS_CAFEGRAPHICSACCESSDLL.DLL`. | **1 & 2 — Plugins & Standalone Apps (via `Continental.GUI`)** |
| **`0x00011012`–`0x00011013`** | `0x100f6590` → `0x10100428` (`RM::handleSDKEvent`) | `ResourceManager` volatile in-RAM image override map (`RM + 0x1b4`) | `0x11012` (`hs_changeImgResource` / `ChangeImgRes`) & `0x11013` (`hs_discardChanges`). **See §2 below.** | **4 — Present & Callable, Unproven / High-Risk** |
| **`0x001110FD`–`0x001110FF`** | `0x100f65d4` → `0x1011dfe4` (ev `0x0A`) | Internal HMI event router | Reads 32-bit LE `uint32` payload and posts directly to HMI event queue `0x0A`. | **3 — Native Factory Only** |
| **`0x01000000`–`0x010000C6`** | `0x100f6614` → `0x100f616c` | `HS_VP2SPC` Speech/VR bridge: `0x00..0xB3` = 180 `SPC CMD`s; `0xB4..0xC6` = 19 `SPC MSG`s (`0xB8`, `0xB9`, `0xBE`, `0xC2`, **`0xC4` = `SIOCC_GET_FEATURE_VARIATION_FLAGS`**) | Speech dialog screen control & feature-flag query (`0x010000C4` returns 4-byte variation bitmask from `0x101055a8`). | **3 — Native Factory (`SPC1:`); `0x010000C4` is read-only (Tier 4 unproven)** |

---

## 2. Deep Disassembly Discovery: `RM::handleSDKEvent` (`0x10100428`, IOCTLs `0x11012` / `0x11013`) (**CONFIRMED**)

Previously marked UNKNOWN in [docs/26](26-ui-customisation-capabilities.md), full ARM disassembly of `0x10100428`–`0x10100774` and `0x1012c2ec`–`0x1012c3e0` reveals **exactly** how `Continental.GUI.Resources.ImageLoader.replaceNativeImage` / `hs_changeImgResource` works:

1. **Volatile RAM-Only Override (`std::map` at `RM + 0x1b4`):**
   - `0x11012` (`ChangeImgRes`) parses `pBufIn` (`dwLenIn > 16`):
     - `[0..3]`: `uint32 resId`
     - `[4..15]`: `uint32 formatIdx` (`0..3`, mapped via BPP table `0x1044c88c = [2, 3, 4, 4]` corresponding to `RGBA_5650`, `RGBA_5658`, `RGBA_8880`, `RGBA_8888`), `uint32 width`, `uint32 height`
     - `[16..16 + W*H*bpp]`: raw pixel data, copied into a `new[]` heap buffer inside `HS_VP2HMI.DLL` (`0x10100544`)
     - Following pixels: `uint32 extraCount`, `extraCount * 4` bytes, `uint32 flags`.
   - Calls `0x1012c2ec` to insert/replace `resId` in an **in-RAM override map** (cleanly freeing any prior override buffer at `0x1012c33c`–`0x1012c35c`) and invalidates resource cache entry `0x04300000 | resId` (`0x1010066c` → `0x100ffe38`).
   - `0x11013` (`hs_discardChanges`) stores an empty record via `0x1012c398` for `resId` and invalidates `0x04300000 | resId`, restoring the original `\ResFiat\resource.file` asset.
2. **Never Touches Flash or `resource.file`:** All overrides live solely in `HS_VP2HSSERVICES.EXE` RAM and vanish on reboot.
3. **Why It Remains Unsafe / Unproven (Tier 4 — DO NOT CALL on Daily Unit):**
   - **Zero shipped callers** across all 18 managed binaries in `UConnectApp` and `UpdateManager`.
   - **No input bounds validation** in `0x10100520`–`0x101005b4`: an out-of-range `formatIdx` or truncated `dwLenIn` will read past `pBufIn` or overflow `W*H*bpp` directly inside the factory `HS_VP2HSSERVICES.EXE` process, crashing the entire HMI.
   - Only affects images (`0x04300000 | resId`) — **cannot** override strings, fonts, colors, or screen layouts.

---

## 3. Complete Focus, View Mode, Popup, and Native-Screen Interfaces

### 3.1 `HS_APPFOCUSMANAGERDLL.DLL` (37 Native Exports) (**CONFIRMED**)
Shared cross-process state lives in named memory sections `.GUIData` and `.FMListe` (protected by mutex).

| Export Group | Functions | Managed Exposure (`Continental.GUI`) | Notes |
|---|---|---|---|
| **Focus Arbitration** | `registerFocusListener`, `unregisterFocusListener`, `requestFocus`, `releaseFocus`, `notifyAppFocusStatus`, `onFocusedAppChanged`, `getFocusedAppHandle`, `getRequestedFocusAppHandle`, `getAppFocusState`, `getAppPrevFocusState`, `getAppFocusPriority`, `getFocusLostReason`, `setFocusLostReason`, `isFocusReleaseRequest`, `isHandleRegistered` | `ApplicationManager.RequestFocus(EManagedPriorities)`, `ReleaseFocus()`, `FocusChanged`, `FocusRequestRejected`, `FocusedAppChanged`, `FocusLostReason` (`FLR_USER_INPUT`, `FLR_POPUP_DELETED`, `FLR_POPUP_QUEUED`, `FLR_OTHER`) | Note: `Continental.GUI.AppFocusManager` declares a P/Invoke to **`releaseFocusSync`**, which is **NOT exported** by `HS_APPFOCUSMANAGERDLL.DLL` (**CONFIRMED negative finding** — calling it would throw `MissingMethodException`). |
| **View Modes** | `requestAppView`, `getAppViewState`, `notifyBackgroundScreenActivated` | `ApplicationManager.RequestAppView(bool isStatusBarNeeded)` → `EAppView.APP_VIEW_STATUS_BAR (1)` / `APP_VIEW_FULL_SCREEN (2)` | Switches between `More3rdPartyAppStatusBarScreen` (top factory bar preserved) and `More3rdPartyAppFullScreen` (full `400×240`). |
| **Navigation View Hooks** | `getNavViewState`, `requestNavView`, `getRegisteredNavHandle` | **Not exposed** in `Continental.GUI` | Reserved for native TomTom (`APP_TYPE_NAV`). |
| **Context & Introspection** | `hs_getFocusedAppType`, `hs_getActiveContext`, `hs_getAppName`, `hs_setFocusedAppType`, `hs_setActiveContext`, `hs_setAppName`, `hs_addFocusManagerListener`, `hs_registerForFocusManagerEvents`, `hs_unregisterForFocusManagerEvents`, `hs_notifyListeners`, `getAppHandleByName`, `getNumOfRegisteredApps`, `getAppType`, `getAppRequestedScreen`, `getAppMainThreadHandle`, `setMainGUIWindowHandle` | Read-only subset (`hs_getFocusedAppType`, `hs_getActiveContext`, `hs_getAppName`) P/Invoked internally by `Continental.GUI.AppFocusManager` | `set*` mutators are internal to `HS_VP2HMI.DLL` — never call from third-party code. |

### 3.2 Native Screen Transitions & Modal Popups (`Continental.GUI`) (**CONFIRMED**)
- **Priority / Modal Popups (`EManagedPriorities`):** `APP_MANUAL_START (0)`, `APP_PRIO1 (1)`, `APP_PRIO2 (2)`, `APP_PRIO3 (3)` map to `HS_VP2HMI.DLL` states `AppLowPrioPopup*`, `AppMidPrioPopup*`, `AppHighPrioPopup*`. Interruptive (steals focus; cannot render transparently over Radio/Media).
- **Native Factory Screens Callable from Managed Apps:**
  - `ENativeScreens.ESCREEN_VOLUME_POPUP` (native volume overlay)
  - `ENativeScreenID.SCREEN_ID_DEFAULT_SCREEN`, `SCREEN_ID_APP_LIST`, `MEDIA_SOURCE_POPUP` (triggers native Media Source selector popup)
  - `IBluetooth.ReqShowTDScreen` (`cvtoSDKAppAccess.dll::BTSDK_reqShowTDScreen`) — opens factory Trusted Bluetooth Devices screen (**API-only, uncalled**).
- **Custom Screen Registration (Negative Finding — CONFIRMED):** Neither `HS_VP2HMI.DLL` nor `Continental.GUI` exposes any mechanism to register new FSM states into `HS_VP2HMI.DLL`'s 917-state machine or inject widgets into factory Radio/Media/Home/Settings/Trip screens.

### 3.3 `HS_REGISTRYACCESSDLL.DLL` — Cross-Process HMI Preference Bus (**CONFIRMED**)
Disassembly (`0x100019a8`–`0x10001e10`) + `Continental.GUI.ERARegistryType` proves this DLL is a **2-slot shared-memory preference notifier** (`hs_RAMutex` + 16 named events `hs_RAEvent0..15`), NOT a WinCE Registry wrapper:
- Slot `0`: **`ERA_TOUCH_SCREEN_BEEP`** (whether factory touch beep is enabled)
- Slot `1`: **`ERA_SHOW_TIME_STATUS`** (whether clock is displayed in status bar)
`HS_VP2HMI.DLL` calls `setRegValue`; `Continental.GUI` calls `getRegValue` and `registerCallback` (`HMICoreRegistryListener`) to stay in sync.

---

## 4. Hardware Button, Rotary, and Touch Input Routing (**CONFIRMED**)

- **Touch Input:** WinCE `gwes.dll` dispatches touch coordinates (`0..399, 0..239`) to the focused `Continental.GUI.Screen` (`WM_LBUTTONDOWN`/`WM_MOUSEMOVE`/`WM_LBUTTONUP`), translated into `Widget` `OnMouseDown`/`OnMouseUp`/`OnClick`/`OnMouseLongDown`/`OnMouseLongHold`/`OnDoubleClick`.
- **Hardware Front-Panel & Steering-Wheel Keys (`Continental.GUI.HardKeys`):** Routed to the focused app as `HardKeyEventArgs` (`OnHardKeyDown` / `OnHardKeyUp`):
  - **`Back`**, **`Enter`**, **`ScanUp`**, **`ScanDown`**, **`SeekUp`**, **`SeekDown`**, **`Voice`**, **`Preset`**, **`PresetUp`**, **`PresetDown`**.
  - **Giulietta 940 Front Bezel (`front_cst_000E.xml`):** 11 hardware keys; `RADIO`, `MEDIA`, `SETTINGS`, `PHONE`, `APPS` (`0x0E`), mute and power (labels read from the owner's photo; there is **no `TRIP` key**) are, by static reading, intercepted by `HS_VP2HMI.DLL` first (triggering focus release `FLR_USER_INPUT` if the user leaves the app). `Back`, `Enter` (BROWSE/ENTER push), and steering-wheel `Seek`/`Preset` reach the focused managed app.
- **Rotary Encoder (`BROWSE/ENTER` knob):** Routed to the focused managed widget via `KnobEventArgs` (`Delta` signed step count; used extensively by `UConnect.Controls.ListExImproved` and `MenuList` via `RaiseKnobTurn`).

---

## 5. Master HMI Extension-Point Capability Matrix

| Capability / Interface | Owning Binary / Symbol / IOCTL | Tier 1: LIVE Plugin | Tier 2: Standalone App | Tier 3: Native Factory Only | Tier 4: Present / Unproven |
|---|---|---|---|---|---|
| **Full `400×240` Custom Canvas (`GraphicsContext` / `Widget`)** | `Continental.GUI` → `HS_CAFEGRAPHICSACCESSDLL` → `HMI1:` `0x11000`–`0x11009` | **YES (screen: Device; full visible area: UNKNOWN)** | **YES (Strong)** | — | — |
| **Factory Top Status Bar Toggle (`APP_VIEW_STATUS_BAR` vs `FULL_SCREEN`)** | `ApplicationManager.RequestAppView` → `HS_APPFOCUSMANAGERDLL` | **YES (Strong)** | **YES (Strong)** | — | — |
| **Touch, Rotary (`KnobEventArgs`), & `HardKeys` (`Back`/`Enter`/`Seek`/`Preset`)** | `Continental.GUI` → `HS_VP2HMI.DLL` | **YES (Touch Confirmed; Knob/Keys Strong)** | **YES (Strong)** | — | — |
| **Built-in Factory Widgets, Templates & 266 `Resources.Images`** | `GAC_CONTINENTAL.GUI` + `UConnect.Controls.dll` | **YES (Confirmed)** | **YES (Confirmed; `UConnect.Controls` plugin-only unless private copy)** | — | — |
| **24 Pre-Rasterized HMI Bitmap Fonts (`FONT_14R`..`FONT_118R`)** | `ContiFontTypes.Fonts` → `resource.file` Sec 3 | **YES (Device Confirmed)** | **YES (Strong)** | — | — |
| **Touch Beep & Clock-Visible Preference Sync** | `HS_REGISTRYACCESSDLL.DLL` (`ERA_TOUCH_SCREEN_BEEP`, `ERA_SHOW_TIME_STATUS`) | **YES (via `Continental.GUI`)** | **YES (via `Continental.GUI`)** | Write (`setRegValue`) | — |
| **Interrupting Priority Popups (`APP_PRIO1..3`)** | `ApplicationManager.RequestFocus(EManagedPriorities)` | **Strong (via host)** | **YES (Strong)** | — | Unverified on live car |
| **Trigger Native Volume / Media Source / BT Trusted Devices Screen** | `ENativeScreens` / `ENativeScreenID` / `IBluetooth.ReqShowTDScreen` | **Strong** | **Strong** | — | Unverified on live car |
| **Passive Transparent Overlay over Radio/Media/Home** | Blocked by `HS_CAFEGRAPHICSACCESSDLL` `0x10001524` | **NO (CONFIRMED)** | **NO (CONFIRMED)** | `HS_VP2HMI` only | — |
| **Volatile In-RAM Native Image Override (`0x11012` / `0x11013`)** | `HS_RESOURCEACCESSDLL` → `HMI1:` `RM::handleSDKEvent` | **Callable, NOT SAFE** | **Callable, NOT SAFE** | — | **Tier 4 — Zero callers, no bounds checks** |
| **Custom Factory Strings / Fonts / Colors / Layouts / New HMI FSM States** | `HS_VP2HMI.DLL` + `\ResFiat\resource.file` | **NO (CONFIRMED)** | **NO (CONFIRMED)** | Factory build only | — |
| **Read Feature Variation Bitmask (`0x010000C4`)** | `HMI1:` `SIOCC_GET_FEATURE_VARIATION_FLAGS` | No managed wrapper | No managed wrapper | `HS_VP2SPC` | **Tier 4 — Read-only, unverified** |
| **Diag (`0x100`–`0x10D`), `0xFFF00`, `0x1110FD..FF`, `SPC CMD` (`0x01000000+`)** | `HMI_IOControl` | **NO** | **NO** | **Factory Only (DO NOT CALL)** | — |
