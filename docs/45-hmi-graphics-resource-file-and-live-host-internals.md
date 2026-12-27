# 45 — HMI `0x11000`–`0x11010` Protocol, `\ResFiat\resource.file` Decode, and Managed Host IL Reference

> **Evidence note:** Every finding in this chapter is **STATIC** (ARM disassembly of `HS_CAFEGRAPHICSACCESSDLL.DLL` and `HS_VP2HMI.DLL`, binary parsing of `\ResFiat\resource.file`, and ECMA-335 IL disassembly of `UConnectApp.exe`, `UConnect.Controls.dll`, `UConnect.AudioService.dll`, `PcfAuthCS.dll`, and `UpdateManager.exe`). Live-unit verification is noted explicitly where required. Current truth: [24 §0](24-evidence-and-unknowns.md).

---

## 1. Complete `HMI1:` Graphics IOCTL Map (`0x11000`–`0x11010`) (**STATIC**)

Cross-referencing `HS_CAFEGRAPHICSACCESSDLL.DLL` (9 exports) with `HS_VP2HMI.DLL`'s switch dispatch at `0x10131404`–`0x1013141F` (`sub r2, r7, #0x11000; cmp r2, #16`) and its 17-entry 16-bit relative jump table at `0x10131420`–`0x10131441` (padded to `0x10131444`) plus `IPRH`/`PPRH` handlers:

| IOCTL | `HS_CAFEGRAPHICSACCESSDLL` Export (VA) | `HS_VP2HMI.DLL` Target (`PPRH` / `IPRH`) | Role |
|---:|---|---|---|
| **`0x11000`** | `BeginDraw` (`0x10001a6c`) | `PPRH` `0x10131444` → `0x10130960` | Begins dirty-rect frame (`PPRH:beginDraw dirty area not received`) |
| **`0x11001`** | `SetClipingRect` (`0x10001f14`) | `PPRH` `0x1013157c` | Sets clipping rect (`PPRH:handleSetClipingRect`) |
| **`0x11002`** | `DrawImage` (`0x10001b8c`) | `IPRH` (`APP_DRAW_IMAGE`) | Draws dynamic (`RGBA_5650/5658/8880/8888`) or native (`resId`) image |
| **`0x11003`** | `DrawString` (`0x10001d1c`) | Text/Font renderer | Renders UTF-16 string using `resource.file` Section 3 bitmap fonts (`0..23`) |
| **`0x11004`** | `DrawLine` (`0x10001ca0`) | `PPRH` `0x10131514` | Draws line primitive (`PPRH: APP_DRAW_LINE`) |
| **`0x11005`** | `FillRectangle` (`0x10001e98`) | `PPRH` `0x101314ac` | Fills solid rectangle (`PPRH: APP_DRAW_RECT`) |
| **`0x11006`** | `FinishDraw` (`0x1000249c`) | `PPRH` `0x101315e4` | Commits dirty rect & flips OSD (`PPRH:>finishDrawMainGui`, `FlipToScreen`) |
| **`0x11007`** | `LoadImageToCache` (`0x10001f90`) | `IPRH` (`APP_LOAD_IMAGE`) | Uploads bitmap into `HS_VP2HMI` EVRU video heap cache |
| **`0x11008`** | sent by `BeginDraw` (`0x10001b10`) when another app drew last | `IPRH` (`APP_CLEAR_CACHE`, `0x1012fcfc` → `0x100fac74`) | Flushes **all** cached 3rd-party textures (no single-image delete exists!); not at a mere focus loss (corrected 2026-12-27, [33](33-graphics-and-multimedia-performance.md) §2) |
| **`0x11009`** | `GetCacheSize` (`0x100016c0`) | `IPRH` | Returns remaining cache capacity |
| **`0x1100A`** | *(unused)* | `PPRH` default (`0x1013171c`) | Unsupported message ID |
| **`0x1100B`** | *(internal HMI sync)* | `PPRH` `0x1013164c` → `0x10131270` | Internal popup/view visibility sync |
| **`0x1100C`** | *(internal HMI sync)* | `PPRH` `0x101316c8` → `0x1012ff98` | `PPRH:handleAppViewChanged` (`APP_VIEW_STATUS_BAR` vs `FULL_SCREEN`) |
| **`0x1100D`** | *(internal HMI sync)* | `PPRH` `0x101316d8` → `0x1012fe30` | `PPRH:handleAppPopupVisibilityChanged` |
| **`0x1100E`** | *(internal HMI sync)* | `PPRH` `0x101316e8` → `0x10130fcc` | `PPRH:confirmMainGUISyncRepaint` / `SYNC 1st frame` |
| **`0x1100F`** | *(unused)* | `PPRH` default (`0x1013171c`) | Unsupported message ID |
| **`0x11010`** | *(internal HMI sync)* | `PPRH` `0x101316f8` | Focus/repaint state reset (`[r5, #0x28]`) |

---

## 2. Complete Binary Structure of `\ResFiat\resource.file` (33,184,855 B) (**STATIC**)

Header: `uint32 version = 51 (0x33)`, `uint32 section_count = 5`, followed by 5 `(uint32 section_id, uint32 file_offset)` directory entries. All sub-directories use `uint32 count` followed by `count` 8-byte `(uint32 id, uint32 rel_offset)` entries (except Section 1's leaf image table which uses 4-byte offsets).

### 2.1 Section 1 — Image Bank (`0x00000030`–`0x00C6C856`, 13,027,366 B)
- `Sub[0]` at `0x3C` contains **2,928** (`0x0B70`) 4-byte relative offset slots (`slot[0] = 0x2DC4 = 4 + 2928 × 4`, pointing directly to the first bitmap at `0x2E00`). All **2,928** slots (`0..2927`) are valid `format = 4` (CAFE RGB565 / RGB565+A8) graphics assets.
- Header per image: `(uint32 w0, uint32 w1, uint32 fmt=4, uint32 width, uint32 height, uint32 comp_size, uint32 flag=1, uint32 uncomp_size)`.
- Dimension distribution across all 2,928 assets: **70** full-screen `400×240` backgrounds (`192,000 B` uncompressed, `72 B`–`84,896 B` compressed), **484** `148×60` buttons, **108** `30×26`, **98** `26×30`, **96** each of `26×17` and `17×26`, **64** `120×120` icons, **53** `75×15`, **44** `30×35`, **37** `14×55`, etc.

### 2.2 Section 3 — All 24 Pre-Rasterized Bitmap Fonts (`0x00C6C856`–`0x01889124`, 12,699,854 B)
Maps **1-to-1** with `Continental.GUI.ContiFontTypes.Fonts` (`0..23`):

| Index | `ContiFontTypes.Fonts` Name | File Offset | Pixel Height | Glyph Count |
|---:|---|---:|---:|---:|
| 0 | `FONT_118R` | `0x0C6C91A` | 142 px | 2,832 |
| 1 | `FONT_14R` | `0x0E385B7` | 17 px | 2,832 |
| 2 | `FONT_16R` | `0x0E6BC49` | 20 px | 2,832 |
| 3 | `FONT_18R` | `0x0EA3F3F` | 22 px | 2,836 |
| 4 | `FONT_20R` | `0x0EE11F4` | 25 px | 2,836 |
| 5 | `FONT_22R` | `0x0F23556` | 27 px | 2,832 |
| 6 | `FONT_24B` | `0x0F69CD7` | 29 px | 2,836 |
| 7 | `FONT_24R` | `0x0FB83A3` | 29 px | 2,836 |
| 8 | `FONT_26R` | `0x100303B` | 32 px | 2,832 |
| 9 | `FONT_28R` | `0x10536B0` | 34 px | 2,832 |
| 10 | `FONT_30R` | `0x10A8F34` | 37 px | 2,836 |
| 11 | `FONT_32R` | `0x11039AC` | 39 px | 2,832 |
| 12 | `FONT_34R` | `0x1163587` | 41 px | 2,832 |
| 13 | `FONT_36R` | `0x11C9876` | 44 px | 2,832 |
| 14 | `FONT_38R` | `0x12374C3` | 46 px | 2,832 |
| 15 | `FONT_40R` | `0x12AB9C1` | 49 px | 2,832 |
| 16 | `FONT_44R` | `0x1325CCD` | 53 px | 2,832 |
| 17 | `FONT_46R` | `0x13AA60B` | 56 px | 2,832 |
| 18 | `FONT_48R` | `0x143A56C` | 58 px | 2,832 |
| 19 | `FONT_50R` | `0x14CE845` | 61 px | 2,832 |
| 20 | `FONT_52R` | `0x1569A1B` | 63 px | 2,832 |
| 21 | `FONT_60R` | `0x160C75D` | 73 px | 2,832 |
| 22 | `FONT_62R` | `0x16C8A7B` | 75 px | 2,832 |
| 23 | `FONT_76R` | `0x1792BD0` | 92 px | 2,832 |

*(Note: `Continental.GUI.Resources.Fonts` maps semantic sizes directly to these indices: `SmallSize = 1` (`FONT_14R`), `NormalSize = 2` (`FONT_16R`), `LargeSize = 3` (`FONT_18R`), `XLargeSize = 4` (`FONT_20R`), `XXLargeSize = 5` (`FONT_22R`), `XXXLargeSize / ListTitleSize / ListItemSize = 7` (`FONT_24R`).)*

### 2.3 Sections 2, 5, and 4
- **Section 2 — 18 Language Tables (`0x01889124`, 729,081 B):** 18 `(id 0..17, rel_off)` entries; uncompressed sizes range from `103,698 B` (id 0) and `131 KB` (ids 9–10, CJK/short tables) to `197–230 KB` (European languages, compressed `31–44 KB` each).
- **Section 5 — 17 Skins (`0x0193B11D`, 6,726,672 B):** `Sub[0]` contains **17 (`0x11`)** skin override tables (brand/day/night themes).
- **Section 4 — Metadata (`0x01FA552D`, 1,834 B):** Global skin/color descriptor block (`0x70A` B).

---

## 3. Managed Host (`UConnectApp.exe` 5.18.2) Exact IL Discoveries (**STATIC**)

### 3.1 Exact Topbar Visibility Rule (`MainView::ManageStatusBar` + `UConnect.Controls.Topbar`)
Previously **UNKNOWN** ("did HelloApp cover LIVE's top bar?"). Exact IL of `UConnectApp.MainView::ManageStatusBar(int widgetHeight)` and `UConnect.Controls.Topbar::.ctor`:
- **`UConnect.Controls.Topbar`** has fixed dimensions **`400 × 36` px** (`ldc.i4.s 36 -> set_Height`, `ldc.i4 400 -> set_Width`).
- **`MainView::ManageStatusBar(int h)`**:
  ```csharp
  _topbar.Visible = (h != 240) ? true : CurrentPopup.Visible;
  return (h != 240) ? _topbar.Height : 0; // returns 0 if h == 240, else 36
  ```
- **Implication for Plugin Design (**STATIC**, still verify on the session 2 photo):**
  - Setting `ApplicationWidget.Size = new Size(400, 240)` **hides** Uconnect LIVE's 36 px topbar and gives the plugin the full **`400 × 240`** screen (`Y = 0..239`).
  - Setting `ApplicationWidget.Size = new Size(400, 204)` **keeps** LIVE's 36 px topbar visible at `Y = 0..35` (clock, BT/network icons) and places the plugin at `Y = 36..239`.
- `UConnectApp.exe` never calls `ApplicationManager.RequestAppView(true)` — it owns its full `400×240` `Screen` and draws `UConnect.Controls.Topbar` itself.

### 3.2 Hard-Back Routing (`MainView::backLabel_HardKeyClick`)
Checks `e.Key == HardKeys.Back (8)` and `HardBackActive`:
- If `IsHardBackManagedByApp == true`: dispatches event `11` to `PresenterController` → calls `PlugIn.ManageHardBack()`.
- If `IsHardBackManagedByApp == false`: dispatches event `12` → returns directly to the LIVE menu.

### 3.3 Subscription Failure Popups & Companion Answer-Mode Design (`PresenterController::SubscriptionDownloadError`)
- If `UConnectApp.exe` receives a non-empty error string during cloud subscription retrieval, `SubscriptionDownloadError` calls **`CreateErrorPopup(..., "Uconnect LIVE", 0)`**, which pops up an error dialog on the HMI.
- `DiagnosticManager` maps HTTP status codes `400/403/404/500` → `H400/H403/H404/H500` (other → `H000`) and `x-pcf-code` `302/303/304/909` → `P002/P003/P004`.
- **Design guidance for M4 (`VP2 Companion` 0.5.0):** Returning `network_type=6` (`NoInternetConnection`) in `/app/properties` keeps `UConnectApp` from expecting live FCA cloud access. **Exact live-unit popup behavior when answering `/app/properties` must still be verified on the car in M4.**

### 3.4 `UConnect.AudioService.dll` Exact Audio-Restore & TTS Lifecycle
- `UAudioManagement::BackToFmAudioSource`: Checks `CurrentEntertainmentAudioSource == 16` (`ENTERTAINMENT_STREAMING`); if true, switches unconditionally to `15` (`ENTERTAINMENT_TUNER_FM`). (Does **not** touch audio source if the user was on `BT`, `USB`, `CD`, or `FM`!)
- `UAudioManagement::ForceTtsStop` / `PresenterController::HandlePowerStatusForTts`: Aborts active TTS cleanly when power state leaves operational mode.

### 3.5 `PcfAuthCS.dll` (`Nuance.PcfAuth`) Exact Algorithm
- Computes **`HMAC-SHA1`** (`KeyedHashAlgorithm`) over `ASCII(PartnerId + ClientId + UnixTimestampMs)`.
- On HTTP `419` or `400` response, parses the HTTP `Date` response header to resynchronize timestamp skew and retries once.

### 3.6 `UpdateManager.exe` (5.4.1) — Exact Minimal Standalone AppManager EXE Blueprint
Disassembly of `UpdateManager.Program::Main` proves the shortest factory-shipped AppManager startup/shutdown sequence (10 calls, **no `InitDone`, no watchdog**):
1. `ApplicationMgr mgr = new ApplicationMgr();`
2. `mgr.RegisterToAppManager("UpdateManager", ApplicationManager.GetAppHWnd());`
3. `ApplicationManager.StartParameters = args;`
4. `ApplicationManager.DefaultScreen = new UpdateManagerForm();`
5. `Application.Run(ApplicationManager.DefaultScreen);`
6. `ApplicationManager.Deactivate();`
7. `mgr.DeregisterFromAppManager(ApplicationManager.GetAppHWnd());`

When needing user attention, `UpdateManagerForm` checks `ApplicationManager.IsAppInFocus` and calls `ApplicationManager.RequestFocus(EManagedPriorities.APP_PRIO1)` (value `1`).
