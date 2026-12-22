# 11 — Shared Graphics and Rendering Framework

> **Evidence note (review 2026-12-22):** this is offline research. Unless a line says *Device*, *DEVICE* or *VERIFIED*, read
> "CONFIRMED" and "STRONG" here as **STATIC** (found in the code), not as behaviour seen on the unit. "SAFE" and "PROVEN" are not
> hardware test results either. Current truth: [24 §0](24-evidence-and-unknowns.md).

This chapter answers a core architectural question: **Does the VP2 use a unified rendering framework, or separate rendering stacks per screen, and is there a central visual layer?**

**Short answer (CONFIRMED, Static):** The VP2 has **one unified native hardware rendering & compositing layer** (**CAFE Graphics `CafeGraphics565_8` + `ILayerManager` inside `HS_VP2HMI.DLL`** over **TI Jacinto VPBE OSD0/OSD1** and `eCLIB_server.dll` `ECS1:`). Managed `.NET CF 3.5` applications (`Continental.GUI`) do **not** render directly to the display via GDI/DirectDraw — they compose off-screen and **proxy drawing primitives into `HS_VP2HMI.DLL` over `HMI1:` via `hs_CafeGraphicsAccessDLL.dll`**.

---

## 1. End-to-End Graphics Pipeline

```mermaid
flowchart TB
    subgraph ManagedApp["Managed App / Plugin (UConnectApp.exe, HelloApp 0.2)"]
        W["Continental.GUI.Widgets.Widget<br/>OnWidgetPaint(GraphicsContext)"]
        SB["Continental.GUI.Internal.ScreenBuffer<br/>& CoreGraphics (400x240)"]
        HGA["HMICoreGraphicsAccess (P/Invoke)"]
        HRA["HMICoreResourcesAccess (P/Invoke)"]
        W --> SB --> HGA
        W -. "optional resource swap" .-> HRA
    end

    subgraph ProxyDLLs["Native Bridge DLLs (in caller process)"]
        CGA["HS_CAFEGRAPHICSACCESSDLL.DLL<br/>BeginDraw, DrawImage, DrawLine, DrawString,<br/>FillRectangle, SetClipingRect, LoadImageToCache,<br/>FinishDraw (section .Drawing, hs_CGAMutex)"]
        RAD["HS_RESOURCEACCESSDLL.DLL<br/>hs_changeImgResource (0x11012),<br/>hs_discardChanges (0x11013)"]
        AFM["HS_APPFOCUSMANAGERDLL.DLL<br/>getFocusedAppHandle()"]
        CGA --> AFM
    end

    subgraph NativeHMI["HS_VP2HSSERVICES.EXE -> HS_VP2HMI.DLL (HMI1:)"]
        IOC["HMI_IOControl Dispatcher"]
        RM["RM / ResourceLoader<br/>\ResFiat\resource.file (33.18 MB)"]
        CG["core::graphics::CafeGraphics565_8<br/>cafe_begin / blit_direct / fillrect / lines / flush"]
        LMW["LMW / ILayerManager<br/>OSD0 + OSD1 + StencilColor + Alpha"]
        IOC --> CG & RM
        RM --> CG
        CG --> LMW
    end

    subgraph LowerGfx["OS / Video Memory / Hardware Display"]
        LMP["LAYERMANAGERPROXY.DLL<br/>Init / Deinit / FlipToScreen"]
        ECS["eCLIB_server.dll (ECS1:)<br/>cafeuAllocBitmap + DSPLink POOL"]
        DDI["ddi_jacinto_conti.dll + ssw_gfxInit.dll"]
        HW["TI Jacinto VPBE<br/>OSDWIN0 + OSDWIN1 + VIDWIN0 (ADV7180)<br/>-> 400x240 5-inch LCD"]
        LMW --> ECS & DDI
        LMP --> ECS
        ECS & DDI --> HW
    end

    HGA --> CGA -- "DeviceIoControl(HMI1:)" --> IOC
    HRA --> RAD -- "DeviceIoControl(HMI1:)" --> IOC
```

---

## 2. Display Hardware & Compositing Layers

| Parameter | Finding | Evidence | Confidence |
|---|---|---|---|
| **Logical Resolution** | **400 × 240** pixels (landscape, origin `(0,0)` top-left) | `Continental.GUI` `Screen`/`ScreenBuffer`/`MainView`; `RESFIAT/resource.file` full-screen background bitmaps (`0x0190 × 0x00F0` = 400×240, 192,000 B RGB565). | **CONFIRMED (Static + Device)** |
| **Pixel Formats** | Internal CAFE pipeline: **RGB565 + 8-bit Alpha (`CafeGraphics565_8`)**. Managed `EImageFormat` enum: `RGBA_5650 (0)`, `RGBA_5658 (1)`, `RGBA_8880 (2)`, `RGBA_8888 (3)`. | `HS_VP2HMI.DLL` (`core::graphics::CafeGraphics565_8`); `GAC_CONTINENTAL.GUI` `AppRenderingTypes/EImageFormat`. | **CONFIRMED (Static)** |
| **Hardware OSD Planes** | Two VPBE OSD windows (**`OSDWIN0`** and **`OSDWIN1`**) plus composite video layer (**`ADV7180`** RVC). Registry `\System\Graphic\LayerManager` supports `SwapOSDLayers` and `UseCafeFlush`. | `image_0019.bin` (`OSDWIN0MD/1MD`, `OSDWIN0ADR/1ADR`, `OSDWIN0XP..1YL`); `HS_VP2HMI.DLL` (`LM: InitLayermanagerInstance() OSD0/OSD1`, `LMW::setLayerStencil`, `ILayerManager_LayerSetAlpha`); `LAYERMANAGERPROXY.DLL`. | **CONFIRMED (Static)** |
| **Video Memory Allocation** | Allocated from shared DSP/video heap via **`ECS1:`** (`Drivers\BuiltIn\EclibServer`, `eCLIB_server.dll`, `IOCTL_ECS_EVRU_GET_FREE_HEAP_SIZE`) and translated with **DSPLink** `POOL_translateAddr`. | `LAYERMANAGERPROXY.DLL` & `HS_VP2HMI.DLL` PE imports + strings (`cafeuAllocBitmap`). | **CONFIRMED (Static)** |
| **Double Buffering / Flip** | Hardware framebuffer address flip (`GFX: SetOSDWINADR()`, `SGB:WARN:update(): Failed to flip framebuffer`, `LAYERMANAGERPROXY::FlipToScreen`) combined with `Screen.SuspendScreenUpdate`/`ResumeScreenUpdate`. | `image_0019.bin` strings; `LAYERMANAGERPROXY.DLL`; `Continental.GUI`. | **CONFIRMED (Static)** |
| **Direct3D Mobile / DirectX** | `GAC_MICROSOFT.WINDOWSMOBILE.DIRECTX_V3_5` and `NETCFD3DM3_5.DLL` exist in `\WINDOWS\`, paired with `DDI_NOP.DLL`; **no shipped caller** found in factory HMI or LIVE plugins. | Package inventory + IL scan (archive/34, 36). | **CONFIRMED (Presence) / UNKNOWN (HW Accel)** |

---

## 3. Binary Format of `\ResFiat\resource.file` (33,184,855 B)

Parsed by `tools/vp2_platform_audit.py resfile` and cross-checked with `ResourceLoader` strings in `HS_VP2HMI.DLL` (**CONFIRMED, Static**):

- **File Header:** `uint32 version = 0x33 (51)`, `uint32 section_count = 5`, followed by 5 `(uint32 section_id, uint32 file_offset)` directory entries.

| Index | Section ID | File Offset | Size (Bytes) | Top Count | Content & Internal Structure | Confidence |
|---:|---:|---:|---:|---:|---|---|
| 0 | `1` | `0x00000030` | 13,027,366 | `1` | **Image / Texture Bank:** Contains 732+ offset-indexed graphics assets (`0x0B70 / 4 = 732` entries in sub-table 0). Each image header carries `(flags, flags2, format=4, width, height, compressed_size, flag=1, uncompressed_size)`. E.g. assets 1 & 2 are `400×240` RGB565 (`192,000 B` uncompressed → `62.8 KB` / `69.6 KB` compressed). | **CONFIRMED (Static)** |
| 1 | `3` | `0x00C6C856` | 12,699,854 | `24` | **24 Pre-Rasterized Bitmap Fonts:** Indexed `0..23`, matching `Continental.GUI.ContiFontTypes.Fonts` (`FONT_118R` index 0 through `FONT_76R` index 23). Each font header begins with `(uint32 pixel_height, uint32 glyph_count)` — e.g. font 0 = `142 px` / `2,832 glyphs`; font 1 = `17 px` / `2,832 glyphs`; font 2 = `20 px` / `2,832 glyphs`; font 3 = `22 px` / `2,836 glyphs`; font 4 = `25 px` / `2,836 glyphs`; font 5 = `27 px` / `2,832 glyphs`. | **CONFIRMED (Static)** |
| 2 | `2` | `0x01889124` | 729,081 | `18` | **18 Localized UI String Tables:** Indexed `0..17` (matching `ConfigurationTypes.LanguageSelection` 18 values). Chunk-compressed UTF-16LE tables (e.g. lang 0: `103,698 B` uncompressed → `31,042 B` compressed in `0x10000`-byte chunks). | **CONFIRMED (Static)** |
| 3 | `5` | `0x0193B11D` | 6,726,672 | `1` | **Primary & Secondary Skins (`SS::loadPrim` / `SS::addSec`):** Contains **17 (`0x11`)** skin override tables mapping brand/color-scheme variants (Fiat, Alfa Romeo, Lancia, Jeep, Chrysler, Dodge, Abarth, day/night) over base assets. | **CONFIRMED (Static)** |
| 4 | `4` | `0x01FA552D` | 1,834 | `1` | **Skin & Resource Metadata Table:** Small global descriptor / color-table metadata block (`0x70A` B). | **STRONGLY SUPPORTED (Static)** |

Additional loose visual assets on NAND Flash:
- `\NAND Flash\RESFIAT\FiatLogo` (28,932 B) & `FiatLogo_bw` (3,868 B) — RLE-like logo bitmaps (`0x01E0` = 480 run words).
- `\NAND Flash\WINDOWS\ARIAL.TTF` (134,200 B) & `GUI.TTF` (194,004 B) — TrueType fonts for WinCE GDI/WinForms (`mgtt_o.dll`).
- `\ResFiat\digits\0.PNG`–`9.PNG` and `\ResFiat\SlideShow.txt` — referenced by `HS_VP2HMI.DLL` (not present in `4010107` NAND extract; optional/debug or runtime-loaded).

---

## 4. Managed UI Framework (`Continental.GUI 1.0.0.0`)

`GAC_CONTINENTAL.GUI_V1_0_0_0_CNEUTRAL_1.DLL` (`2,273,280 B`) provides the shared UI framework used by `UConnectApp.exe`, `UpdateManager.exe`, and all Uconnect LIVE plugins.

### 4.1 Core Classes & Drawing Primitives

| Component | Classes & Key APIs | Underlying Mechanism | Confidence |
|---|---|---|---|
| **Containers & Screens** | `Screen` (`: Form`), `ApplicationContainerScreen`, `ApplicationManager` (`DefaultScreen`, `GetAppHWnd`, `RegisterAppWndProc`, `RequestFocus`, `ReleaseFocus`, `IsAppInFocus`, `IsAppVisible`) | Hosts widgets inside 400×240 form; coordinates focus with `HS_APPFOCUSMANAGERDLL.DLL`. | **CONFIRMED (Static + Device)** |
| **Widgets (Reusable Controls)** | `Widget` (`: Control`), `Button` (`ButtonStyles`, `ButtonTypes`, `ButtonStates`), `Label`, `ImageBox`, `ListBox`, `ButtonStrip`, `Keyboard`, `ABCJump`, `BusyIndicator`, `SolidColorWidgetBackground`, `WidgetBackgrounds` (27 styles) | Inherit `System.Windows.Forms.Control`; invalidate via `InvalidateWidget()`; touch beep via `Continental.Audio` (`Internal.Jingle`). | **CONFIRMED (Static + Device)** |
| **Screen Templates** | `MessageBox`, `ListScreen`, `OptionsPopup`, `NumpadScreen`, `AlphanumericInputScreen`, `ABCJumpScreen` | Pre-built full-screen/popup `Screen` subclasses matching factory Uconnect look-and-feel. | **CONFIRMED (Static)** |
| **Drawing Context** | `GraphicsContext`: `Clear`, `FillRectangle`, `DrawLine`, `DrawLines`, `DrawImage` (raw, cropped, scaled, `ImageAttributes`, `Images_DAY`), `DrawString(string, ContiFontTypes.Fonts, Color, RectangleF, …)`, `MeasureString`, `Clip`, `Offset`, `FromImage`, `FromHdc`/`GetHdc` | Proxies into `HS_CAFEGRAPHICSACCESSDLL.DLL` (`BeginDraw` → `DrawImage`/`DrawLine`/`DrawString`/`FillRectangle`/`SetClipingRect` → `FinishDraw`) via `HMI1:` when app holds focus! **No polygon, ellipse, path, or arbitrary rotation API.** | **CONFIRMED (Static + Device)** |
| **Image Decoding & Caching** | `ImageLoader` (`LoadImageFromFile/Stream`, `LoadDrawingImageFromFile/Stream`), `ImageResource`, `ImageResourceCache`, `Images` (266 built-in properties) | Uses WinCE `IMAGING.DLL` COM `IImagingFactory` (BMP, GIF, ICO, JPEG, PNG, TIFF software codecs); caches textures in `HS_VP2HMI` via `LoadImageToCache`. | **CONFIRMED (Static)** |
| **Runtime Resource Access** | `Continental.GUI.Resources.HMICoreResourcesAccess` (internal) → `HS_RESOURCEACCESSDLL.DLL` (`initResourceAccess`, `hs_changeImgResource` IOCTL `0x11012`, `hs_discardChanges` IOCTL `0x11013`) | Sends `ChangeImgRes` SDK event to `HS_VP2HMI.DLL` `RM::handleSDKEvent: ChangeImgRes(...)`. Exact scope (which `resId`s can be swapped and whether changes affect factory screens or only status bar/popup icons) is **HYPOTHESIS** (untested, internal class). | **CONFIRMED (IOCTL) / HYPOTHESIS (Scope)** |
| **Animation Support** | None built-in beyond `BusyIndicator` (timer-driven frame swap) and button pressed states. | Custom animation requires a `Timer` + `InvalidateWidget()`. Refresh rate ceiling on real hardware is **UNKNOWN** (M2 experiment). | **CONFIRMED (Static)** |

---

## 5. Does a Central Visual Layer Exist for System-Wide Customization?

- **Yes architecturally, No via supported APIs:**
  - Every pixel drawn by both the factory HMI (`HS_VP2HMI.DLL`) and managed apps (`Continental.GUI`) ultimately passes through **`HS_VP2HMI.DLL` (`CafeGraphics565_8` + `RM` + `ILayerManager`)** and uses the **24 bitmap fonts and image/skin tables in `\ResFiat\resource.file`**.
  - However, `HS_VP2HMI.DLL` exposes **no public theming or global-override API**. The only runtime resource-override hook discovered (`hs_ResourceAccessDLL.dll` → `hs_changeImgResource`, IOCTL `0x11012`) is an `internal` helper inside `Continental.GUI` whose exact permitted `resId` scope and safety are unverified.
  - System-wide skinning (colours, icons, fonts across Radio/Media/Phone/Settings) therefore lives exclusively inside `\ResFiat\resource.file` (Section `id=1`, `id=3`, `id=5`) and `HS_VP2HMI.DLL`'s `ERG_VP2_HMI_MANUAL_COLOR_SCHEME` / `sVehBrand` skin selector — none of which should be modified on a daily-driver unit without a proven recovery path. See [21-ui-customisation-feasibility.md](21-ui-customisation-feasibility.md) for the complete feasibility and risk breakdown.
