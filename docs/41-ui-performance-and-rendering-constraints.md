# 41 — UI Performance, Memory & Rendering Constraints

> **Evidence note (review 2026-12-22):** this is offline research. Unless a line says *Device*, *DEVICE* or *VERIFIED*, read
> "CONFIRMED" and "STRONG" here as **STATIC** (found in the code), not as behaviour seen on the unit. "SAFE" and "PROVEN" are not
> hardware test results either. Current truth: [24 §0](24-evidence-and-unknowns.md).

*Engineering constraints for building a responsive custom UI on the TI Jacinto DRA44x / Windows CE 6.0 / .NET CF 3.5 VP2 head unit. Explicitly separates **CONFIRMED** static/hardware facts from **INFERRED** theoretical estimates and **UNKNOWN** values requiring controlled hardware benchmarking (Experiment M2/M3).*

---

## 1. Confirmed Hardware & Graphics Pipeline Constraints (**CONFIRMED**)

| Resource / Subsystem | Verified Specification | Engineering Rule for Custom UI |
|---|---|---|
| **CPU & OS** | TI Jacinto DRA44x (ARM926EJ-S) running WinCE 6.0 (2 GB per-process virtual address space; **167.18 MB** physical OS RAM window `0x81950000`–`0x8C07E000` in `image_0019.bin`) + .NET CF 3.5 | Avoid per-frame heap allocations to prevent CF 3.5 stop-the-world GC pauses; reuse one persistent root `Widget` and pre-allocated buffers/strings. |
| **Audio / Media DSP Isolation** | Separate TI C64x+ DSP (`image_0008.bin`, `0x8E100000+`) handles FM/AM, CD/USB/BT decode, EQ, and audio mixing; separate `entAudio`/`entRadio`/`entMedia` processes | Normal UI rendering is not expected to affect FM radio or DSP mixing (INFERRED, untested); avoid sustained 100% ARM CPU load so `btd.dll` (BT H4 UART) is never starved. |
| **Display & Color Pipeline** | `400 × 240`, `VPSS_LAYER_MODE_RGB565_A4_RGB888_YCBCR422`, `CafeGraphics565_8` (16-bit RGB565 + 8-bit Alpha), double-buffered dirty-rect `BeginDraw`/`FinishDraw` → `FlipToScreen` | Tear-free by design; opaque `RGBA_5650` (2 B/px, 192 KB full-screen) is half the IPC copy size of `RGBA_8888` (4 B/px, 384 KB). |
| **Zero-Copy Factory Assets** | **1,020+ `IMAGE_DAY_*` native IDs** in `Continental.GUI` + **24 pre-rasterized bitmap fonts** (`FONT_14R`..`FONT_118R`, ~2,832 glyphs each in `resource.file` Sec 3) | Rendering factory icons by `NativeId` and text via `DrawString` should need no image decoding or pixel transfer by our app (STATIC). IDs exist in `Continental.GUI`, but the count does not match the 732+ images found in `resource.file` Section 1 ([11](11-graphics-and-rendering-framework.md) §3); which IDs resolve on this unit is UNKNOWN. `DrawString` is DEVICE-proven for two fonts. |
| **Dynamic Image Decoding** | WinCE `IMAGING.DLL` (`IImagingFactory`) — **pure ARM software** JPEG/PNG/BMP/GIF decode (no hardware JPEG/PNG accelerator) | Pre-size every dynamic image (map snapshot, album art, turn icon) to exact display pixels on the phone or at build time; **never scale on the VP2**. |
| **CAFE Texture Cache Trap** | `ImageResourceCache` uploads via `LoadImageToCache` (`0x11007`), **one cache for all apps that are not the factory's, emptied when another of them draws** (`APP_CLEAR_CACHE`; not at every focus loss, corrected 2026-12-27, [33](33-graphics-and-multimedia-performance.md) §2), and **`DeleteImageFromCache` is NOT exported** by `HS_CAFEGRAPHICSACCESSDLL.DLL`! | **CRITICAL RULE:** Cache only small, fixed static UI icons/arrows once (`LoadImageToCache`); **NEVER pass dynamic map frames or album art to `LoadImageToCache`**, or you will leak `ECS1:` video heap until `cafeuAllocBitmap` fails! Draw dynamic frames via uncached `DrawImage` and `.Dispose()` immediately. |
| **Memory Budget Target** | Shared `UConnectApp.exe` process hosts 8 factory plugins alongside custom plugin; one `400×240` ARGB32 bitmap = 384 KB | Target **`< 4 MB` active working set** for custom UI (both managed heap and native `IMAGING.DLL` bitmaps); deterministically `.Dispose()` every temporary `Bitmap`/`IImage`/`Stream`. |

---

## 2. Theoretical Performance Estimates vs. Unmeasured Reality

> **CAUTION:** Every timing and FPS figure in the table below is a **THEORETICAL ESTIMATE (INFERRED)** from hardware architecture and `tools/frame_budget.py` link math. **None of these values have been measured on the actual VP2 head unit yet.**

| UI Element / Workload | Dominant Bottleneck | Theoretical Estimate (**INFERRED**) | Verdict for Custom UI |
|---|---|---|---|
| **Static Dashboard / Radio / Media / Turn Card Redraw** (`FillRectangle` + `DrawLine` + `DrawString` + cached 48×48–64×64 PNG icons) | `HMI1:` IOCTL batching (~15–30 calls/frame), zero pixel decode | **10–20+ fps** peak; typical event-driven 1 Hz redraw uses **< 2–5% ARM CPU** | **HIGHLY PRACTICAL** — fast, crisp, zero A2DP impact |
| **Subtle UI Animations** (progress bar, active button highlight, pulsing GPS dot via `Timer` + partial dirty-rect `InvalidateWidget(rect)`) | Small dirty-rect `BeginDraw` → `FlipToScreen` cadence | **5–15 fps** on small regions (`< 80 × 80` px) | **PRACTICAL** — avoid full-screen 30 fps transitions/fade animations |
| **Custom Static PNG Icons & Buttons** (e.g., 20–30 icons `32×32` to `64×64`, decoded once on first screen open) | One-time `IMAGING.DLL` PNG decode (~5–20 ms each est.); `< 500 KB` RAM total | **~150–500 ms** cold screen init (lazy-loaded on tap, **never at boot!**) | **PRACTICAL** — load lazily inside `Start()`, never in `InitOnHMIThread()` |
| **Album Art (`96×96` JPEG/PNG from USB via `IMediaPlayer.GetAlbumArtData`)** | Infrequent (once per track change); software decode of `96×96` (~5–25 ms est.) | **Negligible** steady-state load (track changes every ~3 min) | **PRACTICAL** — decode on worker thread, dispose previous bitmap |
| **Cropped Map Snapshots (`190×160` JPEG q50, ~4–8 KB, 0.5–1 Hz via PCF)** | BT link bandwidth (warm baud and headroom **UNKNOWN**) + ARM software JPEG decode (~25–80 ms est.) + `HMI1:` copy (~60–120 KB) | **UNKNOWN** (earlier figures assumed SDARS-driver baud values and are withdrawn) | **CONDITIONAL** — viable as optional toggleable split-pane preview if M2 decode time and a later M4 throughput test allow it |
| **Full-Screen `400×240` Live Scrolling Map / Phone Mirroring** (~15–25 KB JPEG/frame + 192–384 KB IPC copy) | BT H4 UART saturation + A2DP competition + ARM JPEG decode | **UNKNOWN**; heaviest option, with audio stutter risk | **NOT A PLANNING BASIS** — do not base the UI on full-screen video/map streaming |

---

## 3. Coexistence with Factory Audio, Bluetooth & Phone Operation (**CONFIRMED** / **STRONG**)

- **FM/AM Radio, CD, USB Playback:** Runs on separate processes (`entRadio`, `entMedia`, `entAudio`) and the C64x+ DSP — expected to be unaffected by normal UI redraws (INFERRED; USB and BT data still pass through the ARM side).
- **Bluetooth A2DP Music + Custom UI + NavLink v1 JSON (~0.6 KB/s):** Negligible BT impact (~1.4% of A2DP's ~45 KB/s). Adding periodic cropped map JPEGs **must** be rate-limited (e.g., max 1 snapshot per 2 s, or disabled while A2DP is active, depending on throughput measured in M4).
- **Bluetooth HFP Voice Calls:** Incoming call immediately shifts HMI focus to the factory Phone screen; our UI pauses timers cleanly on `FocusChanged` and never interferes with call audio (SCO runs over hardware PCM `MapSCOOverPCM`).

---

## 4. Controlled Hardware Measurements Required Before Committing to Final UI Design

Every item below is **UNKNOWN** today and requires a later controlled, owner-approved parked car test (**Experiment M2** for local rendering/APIs, **Experiment M3** for passive PCF):

1. **Free RAM & Heap Headroom (M2):** Call `GlobalMemoryStatus` + `GetSystemMemoryDivision` inside `UConnectApp.exe` at idle and with `400×240` bitmaps loaded.
2. **Real Decode & Blit Timings (M2):** Measure exact ms for `ImageLoader.LoadImageFromStream` on `64×64` PNG, `190×160` JPEG q50, and `400×240` JPEG q50, plus `GraphicsContext.DrawImage` + `InvalidateWidget` sustained FPS (full-screen vs `80×80` dirty rect).
3. **`GetCacheSize` (`0x11009`) & Status-Bar Geometry (M2):** Log exact `GetCacheSize()` return value in bytes and verify `APP_VIEW_STATUS_BAR` exact usable pixel Y-offset on Giulietta 940.
4. **Live Read-Only Factory Service Probes (M2):** Confirm whether `IAmFmTuner.GetStationInfo()`, `IMediaPlayer.GetTrackInformation()` / `GetMetaData()` / `GetAlbumArtData()`, `IAudio.CurrentVolume`, `IPhone.CallState`, and `ITtsClient` work cleanly from a custom `PLUG_*` plugin without disturbing `HS_VP2HMI.DLL`.
5. **Live Post-LIVE PCF & H4 Throughput (M3, then M4):** M3 only listens, so it cannot measure throughput. Confirm `192.168.1.1:80` TCP SYN with LIVE 5.18.2 installed, then measure real-car PCF KB/s idle vs with A2DP playing to determine whether optional cropped map snapshots are viable alongside music.
