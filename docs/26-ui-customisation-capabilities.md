# 26 — Graphics and UI Customisation Capabilities

> **Evidence note (review 2026-12-22):** this is offline research. Unless a line says *Device*, *DEVICE* or *VERIFIED*, read
> "CONFIRMED" and "STRONG" here as **STATIC** (found in the code), not as behaviour seen on the unit. "SAFE" and "PROVEN" are not
> hardware test results either. Current truth: [24 §0](24-evidence-and-unknowns.md).

*Deep technical analysis of the VP2 shared graphics pipeline (`HS_VP2HMI.DLL`, `HS_CAFEGRAPHICSACCESSDLL.DLL`, `HS_APPFOCUSMANAGERDLL.DLL`, `HS_RESOURCEACCESSDLL.DLL`, `LAYERMANAGERPROXY.DLL`, `GAC_CONTINENTAL.GUI_V1_0_0_0`, `IMAGING.DLL`, and `\ResFiat\resource.file`).*

---

## 1. Unified Rendering Architecture & Hard Focus Gate (**CONFIRMED**)

Every managed application on the VP2 (`UConnectApp.exe`, LIVE plugins, `UpdateManager.exe`, and any future standalone AppManager app) renders through **`Continental.GUI`** → **`HS_CAFEGRAPHICSACCESSDLL.DLL`** → **`DeviceIoControl("HMI1:")`** → **`HS_VP2HMI.DLL` (`CafeGraphics565_8`)** → **TI Jacinto VPBE `OSDWIN0`/`OSDWIN1`**.

### Complete `HMI1:` CAFE Graphics IOCTL Map (**CONFIRMED**)
Disassembled from `HS_CAFEGRAPHICSACCESSDLL.DLL` and `HS_RESOURCEACCESSDLL.DLL`:

| Native Export | `HMI1:` IOCTL | Focus Gate (`0x10001524`)? | Purpose |
|---|---:|---|---|
| `BeginDraw` | `0x11000`, before it `0x11008` if another app drew last | **Yes** | Acquires `hs_CGAMutex`, verifies caller owns focus, empties the image cache if another app drew last ([33](33-graphics-and-multimedia-performance.md) §2), begins CAFE draw transaction |
| `SetClipingRect` | `0x11001` | **Yes** | Sets hardware/CAFE clipping rectangle |
| `DrawImage` | `0x11002` | **Yes** | Draws `APP_IMG_NATIVE`, `BUFFER_BGRA`, `BUFFER_BGRX`, `WINCTRL`, or `CACHED` bitmap |
| `DrawString` | *(proxied via `HMI1:`)* | **Yes** | Renders UTF-16 text using `HS_VP2HMI.DLL`'s 24 pre-rasterized bitmap fonts |
| `DrawLine` | `0x11004` | **Yes** | Draws 2D line segments |
| `FillRectangle` | `0x11005` | **Yes** | Fills solid RGB/RGBA rectangle |
| `LoadImageToCache` | `0x11007` | **Yes** | Uploads decoded texture buffer into `HS_VP2HMI` CAFE texture cache |
| `GetCacheSize` | `0x11009` | No | Queries remaining CAFE texture cache capacity |
| `FinishDraw` | *(commits dirty rects)* | **Yes** | Commits dirty rectangles and triggers OSD framebuffer flip |
| `hs_changeImgResource` | `0x11012` | No (uses `initResourceAccess(hWnd)`) | Sends `RM::handleSDKEvent: ChangeImgRes` to `HS_VP2HMI.DLL` (**unused/experimental**) |
| `hs_discardChanges` | `0x11013` | No | Reverts resource overrides in `HS_VP2HMI.DLL` |

### Proof of Focus Enforcement (`0x10001524`) (**CONFIRMED**)
Every drawing function in `HS_CAFEGRAPHICSACCESSDLL.DLL` begins by calling `0x10001524`:
- It compares the caller's window handle (`r1`) against `getFocusedAppHandle()` (`0x10001544: cmp r1, r3; bne #0x10001574`).
- On mismatch, it immediately returns error code `4` (`ECGAErrorCode`) without issuing any `HMI1:` draw IOCTL.
- **Consequence:** A background custom application **cannot silently paint overlays on top of active factory Radio, Media, Phone, or Settings screens**.

---

## 2. What a Custom Managed Application CAN Draw

| Capability | API / Mechanism | Evidence Status | Notes & Limits |
|---|---|---|---|
| **Full-Screen Custom Canvas** | `400 × 240` `Continental.GUI.Widgets.Widget` (`OnWidgetPaint(GraphicsContext)`) | **DEVICE (screen) / UNKNOWN (visible area)** | **DEVICE:** the plugin screen, text and touch work (`HelloApp 0.2`). **UNKNOWN:** the visible area. The widget requests 400×240, but no photo or trace shows whether LIVE's own top bar stayed on screen (check in M1). |
| **Solid Backgrounds & Rectangles** | `GraphicsContext.Clear(Color)`, `FillRectangle(Color, Rectangle)` | **CONFIRMED (Device)** | Used in `HelloApp 0.2` (`FillRectangle`). |
| **Lines & Vector Wireframes** | `GraphicsContext.DrawLine`, `DrawLines` | **CONFIRMED (Static)** | **No polygon, ellipse, arc, Bezier path, or rotation primitives** in `GraphicsContext`. Complex arrows/gauges must be pre-rendered PNGs or drawn into an off-screen `System.Drawing.Bitmap` via `Graphics.FromImage`. |
| **Bitmaps, Icons & Scaling** | `GraphicsContext.DrawImage(Image, x, y)`, `DrawImage(Image, destRect, srcRect, Pixel)`, `ImageAttributes` (color-key transparency); `ImageLoader.LoadImageFromFile/Stream` | **CONFIRMED (Static)** | `IMAGING.DLL` (`IImagingFactory`) provides software **JPEG, PNG, BMP, GIF, ICO, TIFF** codecs. Shipped `ImageGetter` caps downloads at 200 KB. Pre-scale images to exact `400×240` on phone to avoid CPU scaling cost. |
| **Color Formats & Alpha** | Native CAFE pipeline is **RGB565 + 8-bit Alpha (`CafeGraphics565_8`)**. Managed `EImageFormat`: `RGBA_5650 (0)`, `RGBA_5658 (1)`, `RGBA_8880 (2)`, `RGBA_8888 (3)`. | **CONFIRMED (Static)** | Supports transparent PNGs (`APP_IMG_BUFFER_BGRA`) and per-pixel alpha compositing inside the app's own screen. |
| **Fonts & Typography** | 24 pre-rasterized bitmap fonts (`ContiFontTypes.Fonts`: `FONT_14R`..`FONT_118R`, ~2,832 glyphs each in `resource.file` Section 3) + `DrawString` with wrapping & alignment. | **CONFIRMED (Device)** | `FONT_26R` and `FONT_24R` verified on live unit (`HelloApp 0.2`). Custom font styles can also be drawn via PNG sprites or `System.Drawing.Bitmap` using `ARIAL.TTF`/`GUI.TTF`. |
| **Reusable Factory Widgets & Templates** | `Button`, `Label`, `ImageBox`, `ListBox`, `ButtonStrip`, `Keyboard`, `ABCJump`, `BusyIndicator`; Templates: `MessageBox`, `ListScreen`, `OptionsPopup`, `NumpadScreen`, `AlphanumericInputScreen`, `ABCJumpScreen`; 266 built-in `Resources.Images`. | **CONFIRMED (Static; `Button` Device)** | Matches factory Uconnect styling automatically with touch beep (`TouchBeepEnabled`). |
| **Animations & Continuous Redraw** | `System.Windows.Forms.Timer` / worker thread + `BeginInvoke` + `Widget.InvalidateWidget()` (`Screen.SuspendScreenUpdate`/`ResumeScreenUpdate`). | **STRONG (Static)** | No built-in animation/tween framework; double-buffered OSD flip prevents tearing. Actual sustained FPS at `400×240` on DRA44x is **UNKNOWN** (Experiment M2). |

---

## 3. View Modes, Overlays, and Displaying Info During Factory Radio/Media

### 3.1 Two Supported View Modes (`EAppView`) (**CONFIRMED**)
Managed applications can toggle between two native container states via `ApplicationManager.RequestAppView(bool isStatusBarNeeded)` (`HS_VP2HMI.DLL` states confirmed):
1. **`APP_VIEW_FULL_SCREEN (2)` → `More3rdPartyAppFullScreen`:** App owns the entire `400×240` viewport (`WM_GUI_FM_APP_VIEW_FULL_SCREEN_VISIBLE = 0x658`).
2. **`APP_VIEW_STATUS_BAR (1)` → `More3rdPartyAppStatusBarScreen`:** Factory top status bar (clock, BT/signal/audio indicators) stays rendered by `HS_VP2HMI.DLL`, with the managed app below (`WM_GUI_FM_APP_VIEW_STATUS_BAR_VISIBLE = 0x657`).

### 3.2 Can a Custom App Display Information While Radio or Media Screens Are Active?
- **Passive transparent overlay over Radio/Media:** **NO** (**CONFIRMED**). `HS_CAFEGRAPHICSACCESSDLL.DLL` (`0x10001524`) rejects all draw calls whenever `HS_VP2HMI.DLL` (`APP_TYPE_MAIN_GUI`) holds focus.
- **Priority Interrupting Popups (`EManagedPriorities`):** **STRONG (Static), UNVERIFIED (Device).**
  - `ApplicationManager.RequestFocus(EManagedPriorities)` accepts `APP_MANUAL_START (0)`, `APP_PRIO1 (1)` (low), `APP_PRIO2 (2)` (mid), and `APP_PRIO3 (3)` (high), mapping directly to `HS_VP2HMI.DLL` states `AppLowPrioPopupRequested/Shown`, `AppMidPrioPopupRequested/Shown`, and `AppHighPrioPopupRequested/Shown` (`FMCtrl::confirm3rdPartyPopupVisible`).
  - However, this **takes focus away** from the Radio/Media screen (interruptive popup, not a non-intrusive HUD bar) and can be rejected (`WM_GUI_FM_SET_FOCUS_NOT_ALLOWED = 0x656`) during calls, RVC, anti-theft, or when `IsStartedInBackground` blocks it.
- **Practical Way to Combine Custom UI + Radio/Media:** Radio, CD, USB, and Bluetooth audio continue playing uninterrupted in the background (`entAudio.exe` / `entRadio.exe` / `entMedia.exe`) while a custom app holds screen focus (**CONFIRMED** — audio is independent of screen focus unless a plugin explicitly calls `SetEntertainmentSource`). Thus, a **custom dashboard or navigation screen** can stay on screen while factory FM/BT/CD/USB plays, and optionally display media/radio status if read-only `IMediaPlayer`/`IAmFmTuner` probes succeed.

---

## 4. Factory HMI Extension Points & Customization Boundary

### 4.1 Discovered Experimental Hook: `ImageResource.replaceNativeImage` (`hs_changeImgResource`)
- **Static Finding (**CONFIRMED**):** `Continental.GUI.Resources.ImageResource.replaceNativeImage` locks a managed `IImage` or `Bitmap` and calls `HS_RESOURCEACCESSDLL.DLL::hs_changeImgResource` (`HMI1:` IOCTL `0x11012` → `HS_VP2HMI.DLL` `RM::handleSDKEvent: ChangeImgRes`).
- **Caveat:** **Zero shipped callers** exist across `UConnectApp.exe`, `UConnect.Utility.dll`, `UConnect.Controls.dll`, and `UpdateManager.exe`. Its permitted `resId` range, memory lifetime, and crash safety were unknown at this stage. Later disassembly ([31](31-hmi-extension-point-catalogue.md) §2) found a RAM-only override with no bounds checks: **do not call**.

### 4.2 Clear Boundary: Independent Customization vs. Factory Modification

| Interface Element | Independent Customization Possible? | Requires Modifying Factory Binaries/Resources? | Evidence Status |
|---|---|---|---|
| **Custom screens, dashboards, navigation UI, widgets, colors, icons, custom PNG fonts** (inside LIVE plugin or standalone app) | **YES — 100% independent** | **No** | **CONFIRMED (Device for LIVE plugin; STRONG for standalone)** |
| **Top-level APPS menu button (`AppSCButton2..5`)** (`100×30` PNG + label) | **YES** (via AppManager registry) | **No** (`HS_VP2HMI.DLL` untouched) | **STRONG (Static, untested)** |
| **LIVE submenu tile** (`50×50` & `101×101` PNG + name + RGB) | **YES** (via `PLUG_*.bin`) | **No** | **CONFIRMED (Device)** |
| **Volume / Media Source popups triggered from custom app** | **YES** (`ENativeScreens.ESCREEN_VOLUME_POPUP`, `ENativeScreenID.MEDIA_SOURCE_POPUP`) | **No** | **STRONG (Static)** |
| **Factory Home, Radio, Media, Phone, Settings, Trip, Climate screens & global theme/skin/fonts** | **NO** | **YES** (`HS_VP2HMI.DLL` and/or `\ResFiat\resource.file` + `EmbReg`) — **unacceptable brick risk** | **CONFIRMED (Static)** |
