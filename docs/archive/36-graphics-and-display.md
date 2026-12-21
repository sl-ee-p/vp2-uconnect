# 36 — Graphics and display capabilities (12.00.24.01)

Legend: doc 34 §0. Sources: `GAC_CONTINENTAL.GUI_V1_0_0_0` (typed signatures via `tools/sigdecode.py`, members via `api_dump.py`, enums via
`il_constants.py`), `IMAGING.DLL` and the OS images (strings), the shipped plugins and `UConnect.Utility` (`il_callers.py`, `il_constants.py il`).
**No benchmark of any kind exists for this hardware.** Every timing below is labelled UNK or INF.

## 1. Screen

| Item | Finding | Evidence |
|---|---|---|
| Logical size | 400×240 landscape (GUI allocates 400×240 buffers in `Screen`, `ScreenBuffer`, `MainView`, `Constants`) | STATIC (doc 19 §UI) |
| Physical panel | 5" (owner's car); pixel mapping 1:1 assumed | INF |
| Pixel formats | `PixelFormatID` enum: 16bpp RGB565/RGB555/ARGB1555, 24bpp, 32bpp RGB/ARGB/PARGB, indexed 1/4/8 bpp | STATIC (enum is the CE Imaging list, not proof of the framebuffer depth) |
| Framebuffer depth | not stated; RGB565 is typical for CE devices of this class | UNK / INF |
| Native layer | `GFX: SetOSDWINADR() Framebuffer address assigned…`, `SGB:WARN:update(): Failed to flip framebuffer` | STATIC → the native graphics layer **flips** framebuffers (double buffering at OS level) |
| Night/day | `Images_DAY` resource set; NavLink design has day/night palettes | STATIC |

## 2. Drawing API (`Continental.GUI.GraphicsContext`, STATIC typed signatures)

Public: `Clear(Color)`; `DrawImage(Image, x, y)`; **`DrawImage(Image, Rectangle dest, Rectangle src, GraphicsUnit)`** (scaling/cropping);
`DrawImage(Image, x, y, Rectangle src, GraphicsUnit)`; `DrawImage(Image, Rectangle, int,int,int,int, GraphicsUnit, ImageAttributes)`
(transparent key colour); `DrawImage(Images_DAY, Rectangle)`; `DrawLine`, `DrawLines`; `DrawString(string, Fonts, Color, RectangleF[, StringFormat
[, TextWrapModes]])`; `FillRectangle(Color, Rectangle | x,y,w,h)`; `MeasureString`; `FromImage(Image)` (draw into an off-screen bitmap);
`FromHdc`/`GetHdc` (GDI interop); `Clip`, `Offset`. **No polygon, ellipse, path, alpha-blend or transform methods.**

Text: 24 fixed `Fonts` (`FONT_xxR`, up to `FONT_118R`) via `ContiFontTypes` (doc 22). `MeasureString` takes a `System.Drawing.Font`.

## 3. Image decoding (STATIC, new in Phase AA)

- `IMAGING.DLL` (CE Imaging) lists **built-in BMP, GIF, ICO, JPEG, PNG, TIFF codecs** (strings `Built-in JPEG Codec`, `image/jpeg`, libjpeg
  error texts; `Built-in PNG Codec`, `image/png`). The package also ships a libjpeg licence text.
- `Continental.GUI.Resources.ImageLoader` (public static): `LoadImageFromStream`, `LoadImageFromFile`, `LoadDrawingImageFromStream`,
  `LoadDrawingImageFromFile`, resource-stream variants. Field `_imagingApiFactory` → CE `IImagingFactory` (INF from the name).
  `ImageResource` wraps either an Imaging `IImage` or a `System.Drawing` image and can `Draw` itself.
- **Shipped precedent for "fetch an image from the phone and draw it":** `UConnect.Utility.ConnectionUtilities.ImageGetter.DownloadImage`
  → `Connect` → `GetResponse` → reads the HTTP stream in 4,096-byte chunks → **aborts above `_maxImageSize` = 200,000 bytes** ("Image too large,
  request aborted") → `ImageLoader.LoadImageFromStream`. Used by **TuneIn, Deezer, Twitter, FbCheckIn** (cover art and avatars). This is the
  closest shipped pattern to a frame pull.
- `System.Drawing.Bitmap(Stream)` also exists in CF 3.5 (PKG: `GAC_SYSTEM.DRAWING_V3_5`). Use is UNK in shipped 12.x code. The 13.x reference
  decodes JPEG tiles into `Bitmap`s (REP).

## 4. Refresh, buffering, animation

- `Widget.InvalidateWidget()` → `OnWidgetPaint`. Shipped controls invalidate on every touch state change (STATIC).
- `Screen.SuspendScreenUpdate/ResumeScreenUpdate/Redraw` and a protected `Buffer`/`Graphics` → the GUI composes off-screen and then presents
  (STATIC; INF on exact semantics). Combined with the OS framebuffer flip, tearing is unlikely (INF).
- Animation: only `BusyIndicator` (a timer-driven widget) and button states exist. No animation framework (STATIC). Animation = repeated
  invalidate from a timer (INF).
- Refresh rate ceiling: UNK. It is bounded by decode + `DrawImage` + GUI compose + flip on an ARM9-class CPU (INF, doc 34 §2).

## 5. Input

| Input | API | Evidence |
|---|---|---|
| Touch | `Widget.OnMouseDown/Move/Up`, `OnClick`, `MouseLongDown/Up/Hold`, `DisabledMouseDown`, `TouchBeepEnabled`; GWES touch driver + calibration in OS image | STATIC |
| Multi-touch / gestures | nothing found; CE 6 touch is single-point | STATIC (absence) / INF |
| Knob | `KnobTurn` event (`KnobEventArgs`) | STATIC |
| Hard keys | `HardKeys`: Back 8, Enter 50, PresetDown 68, Preset 80, Voice 83, PresetUp 85, Seek/ScanDown 99, Seek/ScanUp 105 | STATIC (enum values) |
| Steering-wheel keys | arrive as hard keys? not traced | UNK |

## 6. Memory and performance constraints

- RAM size, CPU clock, and decode/draw time are all **UNK**. ARM9-class (INF) + managed CF code + a software JPEG decode: assume tens of ms per
  400×240 decode and similar for a scaled `DrawImage` (**INF; order-of-magnitude only, no measurement**). Whether the DSP or any hardware JPEG
  path is reachable from managed code: no evidence (UNK; `IMAGING.DLL` codecs are software, `Built-in`).
- One full 400×240 frame in memory: 188 KB (RGB565) to 375 KB (32 bpp). The plugin shares the `UConnectApp.exe` process and CE 6 gives each
  process up to 1 GB of virtual space, but physical RAM is UNK.
- Scaling inside the unit (e.g. 800×480 → 400×240) costs CPU for no benefit. **Send frames at exactly 400×240** and draw 1:1 (`DrawImage(img, x, y)`).

## 7. Answers to the seven questions

| # | Question | Answer | Confidence / evidence |
|---|---|---|---|
| 1 | Full-screen bitmap? | **Yes, by API**: a 400×240 widget painting a 400×240 image with `DrawImage` | High that the API exists (STATIC); never run (UNK on unit) |
| 2 | Update it repeatedly? | **Yes, by API**: replace the image, `InvalidateWidget()` from the HMI thread | High (STATIC, shipped controls invalidate); rate UNK |
| 3 | Continuous image stream? | **Plausible at low rates**: decode-on-worker + latest-wins paint; the 13.x reference reports ≤10 fps (REP). Sustained rate on 12.x is limited by Bluetooth (doc 40) before CPU | Medium; nothing measured |
| 4 | Scale to 400×240? | **Yes** (`DrawImage(dest, src)`), but do it on the phone | High (STATIC signature) |
| 5 | Touch events? | **Yes**: `OnMouseDown/Move/Up` with coordinates, single-point | High (STATIC + shipped use); panel presence on the owner's unit: owner to confirm |
| 6 | Forward input to phone? | **Yes in principle**: an HTTP POST or TCP message per event over PCF. The 13.x reference does it with RFB pointer events (REP) | Medium (no 12.x shipped precedent for upstream event streams; uploads exist: `FileUploader`) |
| 7 | Coexist with standard UI? | **As a LIVE app tile only.** The plugin draws inside the LIVE app; radio/media/phone screens are native and stay untouched. No API to overlay native screens or replace the home screen (doc 18) | Medium-high (STATIC absence) |

## 8. What a device test would have to measure (not run; doc 42)

Decode time of a 10 KB 400×240 JPEG via `ImageLoader` vs `Bitmap(Stream)`; `DrawImage` time; frames/s for a local loop of pre-stored JPEGs on
the USB stick (no phone, no BT); touch coordinate range and calibration; memory after 10 minutes of frame churn.
