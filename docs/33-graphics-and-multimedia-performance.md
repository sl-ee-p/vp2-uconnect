# 33 — Graphics and Multimedia Performance Analysis

> **Evidence note (review 2026-12-22):** this is offline research. Unless a line says *Device*, *DEVICE* or *VERIFIED*, read
> "CONFIRMED" and "STRONG" here as **STATIC** (found in the code), not as behaviour seen on the unit. "SAFE" and "PROVEN" are not
> hardware test results either. Current truth: [24 §0](24-evidence-and-unknowns.md).

*Hardware, driver, and codec pipeline analysis of `HS_IMAGEDECODER.DLL`, `HS_CAFEGRAPHICSACCESSDLL.DLL`, `LAYERMANAGERPROXY.DLL`, `HS_VP2HMI.DLL` (`CafeGraphics565_8`, `PPRH`, `IPRH`, `RiCHeap`), `GAC_CONTINENTAL.GUI`, `image_0019.bin`, and `tools/frame_budget.py`. Theoretical estimates are explicitly labeled and separated from unmeasured live-unit figures.*

---

## 1. End-to-End Rendering & Decoding Architecture (**CONFIRMED**)

```mermaid
flowchart LR
    A["Managed Plugin / App<br/>(CF 3.5, 400×240 Widget)"] -->|"PNG / JPEG bytes"| B["ImageLoader / IMAGING.DLL<br/>(IImagingFactory, software CPU decode)"]
    B -->|"ARGB32 / RGB565 pixel buffer"| C["Continental.GUI.GraphicsContext<br/>(ImageResourceCache)"]
    C -->|"P/Invoke + Focus Gate 0x10001524"| D["HS_CAFEGRAPHICSACCESSDLL.DLL<br/>(HMI1: IOCTL 0x11000..0x11009)"]
    D -->|"IPC copy into HS_VP2HSSERVICES"| E["HS_VP2HMI.DLL<br/>(PPRH / IPRH / CafeGraphics565_8)"]
    E -->|"eCLIB_AddCommand + DSPLink POOL"| F["eCLIB_server (ECS1:)<br/>EVRU Video Heap"]
    F -->|"VPSS_LAYER_MODE_RGB565_A4_RGB888_YCBCR422"| G["TI Jacinto DRA44x VPBE<br/>OSDWIN0 / OSDWIN1 (400×240)"]
```

### 1.1 JPEG & PNG Decoding Paths (**CONFIRMED**)
- **Managed Apps (`Continental.GUI.Resources.ImageLoader`):** Uses COM **`IImagingFactory`** (`IMAGING.DLL` in XIP Region 3) — pure **ARM software decoding** (WinCE built-in libjpeg/libpng/GIF/BMP/ICO/TIFF). Note: `HS_IMAGEDECODER.DLL` (8.7 KB, used by `HS_VP2HMI.DLL` for AppManager shortcut PNGs) uses the exact same COM pipeline (`CoInitializeEx` → `CoCreateInstance(IImagingFactory)` → `CreateImageDecoder` → `CreateNewBitmap` → `BeginDecode`).
- **Native HMI Static Assets (`HS_VP2HMI.DLL`):** Embeds static `libpng` (`"Ignoring PLTE chunk in grayscale PNG"`) and `zlib inflate 1.1.4` for decompressing `\ResFiat\resource.file` Section 1 bitmaps into CAFE textures.
- **No Hardware JPEG/PNG Accelerator:** TI Jacinto DRA44x has no hardware JPEG/PNG decode block wired to WinCE `IMAGING.DLL`; all image decoding runs on the ARM CPU (**CONFIRMED** Static).

### 1.2 Pixel Formats, Alpha Blending & Hardware vs. Software Acceleration (**CONFIRMED**)
- **Display Hardware Layer Mode (`HS_VP2HMI.DLL` string confirmed):** Defaults to **`VPSS_LAYER_MODE_RGB565_A4_RGB888_YCBCR422`** (OSD0 = 16-bit RGB565, OSD1 = RGB888/4-bit global/per-pixel alpha, VID = YCbCr422 for RVC `ADV7180`).
- **CAFE Internal Rendering Pipeline (`CafeGraphics565_8`):**
  - Native framebuffer/surface format is **16-bit RGB565 + separate 8-bit Alpha plane (`LUM8`)**, converted to hardware 3/4-bit OSD alpha when needed (`cafe_int_blit_utility_alpha8_to_alpha3`).
  - `EImageFormat` BPP table in `HS_VP2HMI.DLL` (`0x1044c88c`):
    - `RGBA_5650 (0)` = **2 B/px** (opaque RGB565 — **fastest, zero alpha overhead**, 192,000 B for `400×240`)
    - `RGBA_5658 (1)` = **3 B/px** (RGB565 + 8-bit alpha — native CAFE transparent format, 288,000 B for `400×240`)
    - `RGBA_8880 (2)` = **4 B/px** (32-bit BGRX, 384,000 B for `400×240`)
    - `RGBA_8888 (3)` = **4 B/px** (32-bit BGRA with alpha, 384,000 B for `400×240`)
  - **`IPRH` Format Check (`HS_VP2HMI.DLL` string confirmed):** `"IPRH: inputFormat < RGBA_8880"` shows dynamic images uploaded from `Continental.GUI` go through format validation/conversion into CAFE RGB565(+A8) textures.
  - **EVRU / eCLIB Command Buffer (`LAYERMANAGERPROXY.DLL` & `HS_VP2HMI.DLL`):** Uses `eCLIB_AddCommand` (`cafe_fillrect`, `cafe_lines`, `cafe_blit_direct`, `cafe_set_cliprect`, `cafe_set_rs_fgcolor`) backed by a dedicated video memory heap managed by `ECS1:` (`IOCTL_ECS_EVRU_GET_FREE_HEAP_SIZE`, `cafeuAllocBitmap`) and `dsplinkapi.dll` (`POOL_open`/`POOL_translateAddr`). On DRA44x (which lacks a PowerVR SGX 3D GPU), EVRU/CAFE executes 2D raster/blit commands via DMA/software rasterizer into contiguous `DSPLink POOL` buffers (**STRONG**).
- **Double Buffering & Dirty-Rect Redraw (`PPRH`):**
  - Every paint cycle is bracketed by `BeginDraw` (`0x11000`, passes dirty rectangle: `"PPRH:beginDraw dirty area not received"`) → draw commands → `FinishDraw` (`"PPRH:>finishDrawMainGui"`), which commits dirty rects and flips with the layer manager built into `HS_VP2HMI.DLL`. Thus rendering is **tear-free** (**CONFIRMED**). *(Corrected 2026-12-27: `LAYERMANAGERPROXY.DLL` holds the same kind of code, but nothing in the firmware loads it.)*
  - **Scaling & Interpolation:** `GraphicsContext.DrawImage(img, destRect, srcRect, Pixel)` supports scaling, but `CafeGraphics565_8` / `IMAGING.DLL` software scaling on ARM wastes CPU cycles and IPC bandwidth. **Always pre-scale map images/icons to exact target pixel dimensions on the Android phone before transmission** (**STRONG**).

---

## 2. Graphics Memory, Texture Cache Lifetime & Widget Costs (**CONFIRMED**)

- **Server-Side CAFE Texture Cache (`ImageResourceCache` + `IPRH`):**
  - `Continental.GUI.Resources.ImageResourceCache` uploads decoded images into `HS_VP2HMI.DLL`'s video heap via `LoadImageToCache` (`0x11007`) and queries remaining capacity via `GetCacheSize` (`0x11009`).
  - **When the cache is emptied (corrected 2026-12-27, STATIC):** there is **one cache for all apps that are not the factory's**. It is emptied (`0x11008`, `APP_CLEAR_CACHE`) only when **another such app starts to draw**: `BeginDraw` compares its window with the one that drew last, kept in a memory section shared by all processes (`.Drawing`, `HS_CAFEGRAPHICSACCESSDLL` `0x10001ae0`–`0x10001b18`); no other sender was found. The framework keeps step: `ImageResourceCache.ApplicationManager_FocusedAppChanged` forgets its list only when the focused app is of type `APP_TYPE_3RD_PARTY` and is not ours. **So Radio, Phone or the volume popup leave our images in place; changing between MEDIA, DRIVE and Uconnect LIVE does not.** (Before, this said that every loss of focus empties it.)
  - **Negative Finding — Dead P/Invoke (`CONFIRMED`):** `Continental.GUI.HMICoreGraphicsAccess` declares `DeleteImageFromCache`, but **`HS_CAFEGRAPHICSACCESSDLL.DLL` does NOT export `DeleteImageFromCache`** (only 9 exports exist). *(Corrected 2026-12-26, STATIC: an app cannot remove one image, but the HMI does it by itself: it keeps at most 50 images and 5 MB, `GetCacheSize` always answers 50, and a new image replaces the one not drawn for the longest time; docs/64 F11. The rest of this paragraph overstates the danger.)* Individual texture eviction by the app is unsupported — only bulk `APP_CLEAR_CACHE` exists, so continuously calling `LoadImageToCache` with unique names for dynamic map frames would exhaust `ECS1:` video heap (`cafeuAllocBitmap: error - not enough video memory`)! **Dynamic map/camera frames MUST be drawn as uncached dynamic bitmaps (`DrawImage`) rather than cached via `LoadImageToCache`, while static UI icons/arrows SHOULD be cached once** (**STRONG**).
- **Widget Creation/Destruction & CF 3.5 GC Costs:**
  - Every `Continental.GUI.Widgets.Widget` allocation creates managed objects plus event hooks; creating/destroying widgets per frame triggers .NET CF 3.5 stop-the-world GC pauses (`UConnectApp.exe` even has `HandleMemoryConsumerSimulation` because memory pressure causes GC stalls).
  - **Best Practice:** Build a single persistent `400×240` custom `Widget` (like `HelloApp 0.2`) and paint directly inside `OnWidgetPaint(GraphicsContext)` using `Screen.SuspendScreenUpdate()` / `ResumeScreenUpdate()` + `InvalidateWidget(dirtyRect)`. Dispose every temporary `Bitmap` / `IImage` deterministically (`using` / `.Dispose()`) to avoid leaking native `IMAGING.DLL` COM memory (**CONFIRMED**).
- **Font Rendering Cost:**
  - `GraphicsContext.DrawString` uses `HS_VP2HMI.DLL`'s **24 pre-rasterized bitmap fonts** (`resource.file` Section 3, `FONT_14R`..`FONT_118R`). Zero TrueType outline rasterization occurs — each glyph is a fast alpha-masked bitmap blit directly inside `HS_VP2HMI.DLL` (**CONFIRMED**).
- **Audio/Media Playback Isolation (STATIC / INFERRED):**
  - FM/AM tuner (`entRadio.exe`), CD/USB/BT audio decoding (MP3 and the ADE SBC decoder link to DSP message queues; which SBC path is used live is UNKNOWN), EQ, and mixing are attributed to the **dedicated TI C64x+ DSP (`image_0008.bin`, `0x8E100000+`)** and separate `entAudio.exe` / `entMedia.exe` processes.
  - Consequently, ARM CPU spikes during UI rendering are **not expected to glitch FM radio or DSP mixing** (INFERRED, untested). However, sustained 100% ARM CPU saturation can starve `btd.dll` (Bluetooth HCI/A2DP feeding over H4 UART) or USB bulk transfers — keep managed UI frame pacing disciplined (**STRONG**).

---

## 3. Theoretical Performance Estimates vs. Unmeasured Limits

> **IMPORTANT:** All throughput and FPS numbers below are **THEORETICAL ESTIMATES** derived from DRA44x hardware specs (~300–450 MHz ARM926EJ-S), `tools/frame_budget.py` Bluetooth H4 UART math, and WinCE `IMAGING.DLL` software decode complexity. **ZERO FPS or decode-ms measurements have been taken on the live head unit yet (Experiment M2 required).**

| Workload (`400 × 240` Viewport) | Primary Bottleneck | Theoretical Estimate (**INFERRED**) | Practical Verdict for VP2 |
|---|---|---|---|
| **Vector/Text Turn-by-Turn NavLink UI** (`FillRectangle`, `DrawLine`, `DrawString` + cached 64×64 PNG turn icons) | Only `HMI1:` IPC (~10–25 primitives/frame); ~0.6 KB/s BT payload | **10–20+ fps** easily achievable; 1–2 Hz updates use `<2%` CPU | **HIGHLY REALISTIC — Primary recommended UI** |
| **Smooth Animated Indicators** (pulsing GPS dot, lane highlight, progress bar via `Timer` + dirty-rect `InvalidateWidget`) | Partial-rect `BeginDraw`/`FinishDraw` + `FlipToScreen` | **5–15 fps** on small dirty rects (`<80×80` px) | **REALISTIC** (test exact timer jitter in M2) |
| **Static / Periodic Cropped Map Snapshots** (150×180 or 220×200 JPEG q50, ~4–8 KB each, updated every 1–3 s or on turn/heading change) | BT H4 link (transfer time **UNKNOWN**: warm baud and car throughput unmeasured) + ARM software JPEG decode (~30–120 ms est.) + `HMI1:` pixel copy (60–170 KB) | **UNKNOWN** (earlier fps figures assumed an unsupported baud rate and are withdrawn) | **CANDIDATE**, only if measured throughput allows; updated on-demand (1 Hz / 0.5 Hz) and pre-cropped on phone |
| **Full-Screen `400×240` Scrolling Map Tiles / Live Mirroring** (~15–25 KB JPEG/frame + 192–384 KB IPC copy/frame) | BT link (warm baud and headroom **UNKNOWN**) + ARM decode + `HMI1:` copy | **UNKNOWN** (earlier figures withdrawn) | **Not a planning basis:** heaviest option, with A2DP stutter risk |
| **RAM Budget (`400×240` buffers)** | 167.18 MB total WinCE RAM (`0x81950000`–`0x8C07E000`); `UConnectApp.exe` shares heap with 8 factory plugins | One `400×240` ARGB32 bitmap = **384 KB**; RGB565 = **192 KB**; keep active custom working set **< 4 MB** | **COMFORTABLE** if images are disposed promptly (measure free RAM in M2 via `GlobalMemoryStatus`) |
