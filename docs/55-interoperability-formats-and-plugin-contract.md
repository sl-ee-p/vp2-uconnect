# 55 — Interoperability Binary Formats, Managed Plugin-Host Contract, PCF Proxy Contract & Giulietta 940 SysCfg Reference

> **Evidence note (Hard Rule #8):** Every claim in this specification is labeled **`STATIC`** (directly observed in extracted firmware metadata, ARM/ECMA-335 IL disassembly, registry/XML summaries, or repository tests), **`DEVICE`** (previously observed on the owner's 2016 Alfa Romeo Giulietta VP2 5" unit per [24 §0](24-evidence-and-unknowns.md)), or **`UNKNOWN`** (unverified on live hardware or unextracted from raw XML/binary payloads). **Hard Rule #7:** No proprietary binaries, VINs, or Bluetooth MAC addresses appear in this document.

This chapter consolidates the four core interoperability contracts required by the custom C#/.NET CF 3.5 plugin stack (`PluginKit`, `M2Bench`, `NavLink`) and the Android companion (`VP2Companion`):

1. **`\ResFiat\resource.file`** — 5-section binary specification (`id = 1, 3, 2, 5, 4`).
2. **`Continental.GUI` & `UConnectApp.exe`** — managed plugin-host lifecycle, navigation, geometry, input, CAFE texture cache, and SVOX TTS contracts.
3. **`PCF` Link & HTTP Proxy** — regional registry profiles, RFCOMM/SLIP/IP bring-up, `PCM1:` IOCTLs/states, `/app/properties` XML protocol, `PcfAuthCS`, and `VP2Companion` alignment.
4. **Giulietta 940 `SSW/SYSCFGCONFIG`** — front-panel key map, app-framework flags, HMI parameters, illumination-curve keys, and acoustic EC/NR tables.

---

## 1. `\ResFiat\resource.file` 5-Section Binary Specification (**STATIC**)

`\ResFiat\resource.file` (`33,184,855` bytes in firmware fragment `4010134`) is the single monolithic resource pack loaded by `HS_VP2HMI.DLL` (`ResourceLoader`, `RM::setSkin`, `RM::setLanguage`) and shared indirectly with managed plugins via `HMI1:` (`DrawImage` native `resId`s and `DrawString` font indices `0..23`).

### 1.1 Top-Level Header & Section Directory (**STATIC**)

All multi-byte integers are **little-endian unsigned 32-bit (`uint32`)**. The 48-byte top-level header (`0x00000000`–`0x0000002F`) has the layout:

```text
Offset  Size  Field                   Value in 12.00.24.01
0x00    4     uint32 version          51 (0x00000033)
0x04    4     uint32 section_count    5  (0x00000005)
0x08    40    5 × (uint32 section_id, uint32 file_offset)
```

Sections appear in the directory (and contiguously in the file) in the order **`1, 3, 2, 5, 4`**:

| Dir Index | `section_id` | Subsystem | File Offset | End Offset | Byte Size | Top Sub-Entries | Evidence |
|---:|---:|---|---:|---:|---:|---:|---|
| 0 | **`1`** | Compressed CAFE Images | `0x00000030` | `0x00C6C856` | `13,027,366` | `1` (`Sub[0]` @ `0x3C`, `2,928` bitmaps) | **STATIC** |
| 1 | **`3`** | Pre-Rasterized Bitmap Fonts | `0x00C6C856` | `0x01889124` | `12,699,854` | `24` (`FONT_118R` .. `FONT_76R`) | **STATIC** |
| 2 | **`2`** | Localized UTF-16LE String Tables | `0x01889124` | `0x0193B11D` | `729,081` | `18` (`id = 0..17`) | **STATIC** |
| 3 | **`5`** | Brand / Day-Night Skin Overrides | `0x0193B11D` | `0x01FA552D` | `6,726,672` | `1` (`Sub[0]` @ `0x193B129`, `17` skins) | **STATIC** |
| 4 | **`4`** | Global Skin / Color Metadata | `0x01FA552D` | `0x01FA5C57` | `1,834` | `1` (`0x70A`-byte descriptor) | **STATIC** |
| **Total** | — | — | `0x00000000` | `0x01FA5C57` | **`33,184,855`** | (`48` B header + 5 sections) | **STATIC** |

Each section begins with a standard sub-directory: `uint32 count`, followed by `count` × 8-byte `(uint32 id, uint32 rel_offset)` entries where `rel_offset` is relative to the start of that section (exception: Section 1's leaf image table uses 4-byte offsets relative to `Sub[0]`).

---

### 1.2 Section 1 (`id = 1`) — Image Bank (`0x00000030`–`0x00C6C856`) (**STATIC**)

#### Directory Layout & Slot Count
- Section 1 starts at `0x00000030` with `top_count = 1` and single entry `(id = 0, rel_off = 12)` → `Sub[0]` at **`0x0000003C`**.
- At `0x0000003C`, the first `uint32` is **`count = 2928 (0x00000B70)`**, immediately followed by **`2,928` × 4-byte relative offsets** (`0x00000040`–`0x00002DFF`, `11,712` bytes):
  - `slot[0] = 0x00002DC4` (`= 4 + 2928 × 4`), pointing directly to the first image header at `0x3C + 0x2DC4 = 0x00002E00`.
  - All **`2,928`** slots (`0..2927`) are valid `fmt = 4` CAFE bitmaps.
  - *(Historical note: an early automated parser dump treated `*(uint32*)0x3C = 0x0B70` as a byte offset and divided `0x0B70 / 4 = 732`, landing at `0x3C + 0xB70 = 0xBAC` inside the offset table itself; direct re-decoding against the raw binary confirmed `2,928` direct image slots — see [45 §2.1](45-hmi-graphics-resource-file-and-live-host-internals.md).)*

#### Per-Image 32-Byte Header & Zlib Payload
Every image slot resolves to a 32-byte header immediately followed by `comp_size` bytes of zlib-compressed pixel data (`HS_VP2HMI.DLL` statically links `zlib inflate 1.1.4` and `libpng 1.0.15`):

```text
RelOff  Size  Field          Observed Values / Semantics
+0x00   4     uint32 w0      Observed 1 on sampled bitmaps (exact flag semantics: UNKNOWN)
+0x04   4     uint32 w1      Observed 0 or 1 (alpha/variant indicator: UNKNOWN)
+0x08   4     uint32 fmt     4 on all 2,928 images (CAFE RGB565 / RGB565+A8)
+0x0C   4     uint32 width   Pixel width (e.g. 400, 148, 120, 30, 26)
+0x10   4     uint32 height  Pixel height (e.g. 240, 60, 120, 26, 17)
+0x14   4     uint32 csz     Compressed zlib stream byte length
+0x18   4     uint32 flag    Observed 1 on sampled images (compression flag: STATIC; exact alt values: UNKNOWN)
+0x1C   4     uint32 usz     Uncompressed pixel buffer length (width × height × 2 for RGB565; e.g. 400×240×2 = 192,000)
+0x20   csz   byte[csz]      Zlib deflate stream (0x78 ...)
```

#### Sampled Records & Dimension Distribution (**STATIC**)
- Sampled headers from Section 1 (`re_step4.txt`):
  - `0x00002E00`: `w0=1, w1=1, fmt=4, 400×240, csz=62,845, flag=1, usz=192,000`
  - `0x000123EB`: `w0=1, w1=0, fmt=4, 400×240, csz=69,614, flag=1, usz=192,000`
  - `0x0002342D`: `w0=1, w1=0, fmt=4, 400×240, csz=63,869, flag=1, usz=192,000`
  - `0x00032DFE` / `0x000399EE` / `0x000405CE`: `w0=1, w1=0, fmt=4, 382×191, csz=27,594..27,764, flag=1, usz=145,924` (`382×191×2`)
  - `0x00047266`: `w0=1, w1=0, fmt=4, 400×240, csz=58,855, flag=1, usz=192,000`
- Verified counts across all `2,928` bitmaps (cross-checked directly against the raw binary by `@re-audit` & `@verifier`):
  - `148×60`: **484** (standard bezel/menu buttons)
  - `30×26`: **108**, `26×30`: **98**, `26×17`: **96**, `17×26`: **96** (directional/status glyphs)
  - `400×240`: **70** (full-screen backgrounds; `192,000 B` uncompressed, `72 B`–`84,896 B` compressed)
  - `120×120`: **64** (large icons), `75×15`: **53**, `30×35`: **44**, `14×55`: **37**

---

### 1.3 Section 3 (`id = 3`) — All 24 Pre-Rasterized Bitmap Fonts (`0x00C6C856`–`0x01889124`) (**STATIC**)

Section 3 starts at `0x00C6C856` with `uint32 count = 24`, followed by `24 × (uint32 id, uint32 rel_off)` (`196` bytes total, so font `0` begins at `0x00C6C856 + 0xC4 = 0x00C6C91A`).

#### 24-Byte Font Header & Structural Invariant (**STATIC**)
Every one of the 24 font blocks starts with a 24-byte header:

```text
RelOff  Size  Field               Observed Pattern Across All 24 Fonts
+0x00   4     uint32 height       Rasterized cell pixel height (17 px .. 142 px)
+0x04   4     uint32 num_glyphs   2,832 or 2,836 Unicode glyphs
+0x08   4     uint32 w2           Always 0x00000000
+0x0C   4     uint32 w3           Offset/table boundary 1 (0x58B4..0x6B80; roughly, not strictly, grows with size)
+0x10   4     uint32 w4           Always 0x00000001
+0x14   4     uint32 w5           Offset/table boundary 2 — INVARIANT: w5 - w3 == 0x24 (36 bytes) on all 24 fonts!
```

*Invariant note:* Across all 24 fonts, `w5 - w3` is **identically `0x24` (`36` bytes)**, indicating a fixed 36-byte metadata/table structure between offsets `w3` and `w5` (exact per-glyph record field layout inside the glyph table and bitmap atlas: **UNKNOWN** — not directly parsed from raw bytes in this session).

#### Complete 24-Font Directory Table (**STATIC**)
Indices `0..23` map **1-to-1** to `Continental.GUI.ContiFontTypes.Fonts` (`DrawString` IOCTL `0x11003`):

| Idx | `ContiFontTypes.Fonts` | `Resources.Fonts` Alias | File Offset | Height (px) | Glyphs | `w2` | `w3` | `w4` | `w5` | `w5 - w3` |
|---:|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 0 | `FONT_118R` | — | `0x0C6C91A` | 142 | 2,832 | `0x0` | `0x6B80` | `0x1` | `0x6BA4` | `0x24` |
| 1 | `FONT_14R` | `SmallSize` | `0x0E385B7` | 17 | 2,832 | `0x0` | `0x58B4` | `0x1` | `0x58D8` | `0x24` |
| 2 | `FONT_16R` | `NormalSize` | `0x0E6BC49` | 20 | 2,832 | `0x0` | `0x58C0` | `0x1` | `0x58E4` | `0x24` |
| 3 | `FONT_18R` | `LargeSize` | `0x0EA3F3F` | 22 | 2,836 | `0x0` | `0x58EC` | `0x1` | `0x5910` | `0x24` |
| 4 | `FONT_20R` | `XLargeSize` | `0x0EE11F4` | 25 | 2,836 | `0x0` | `0x58FC` | `0x1` | `0x5920` | `0x24` |
| 5 | `FONT_22R` | `XXLargeSize` | `0x0F23556` | 27 | 2,832 | `0x0` | `0x58F0` | `0x1` | `0x5914` | `0x24` |
| 6 | `FONT_24B` | — | `0x0F69CD7` | 29 | 2,836 | `0x0` | `0x5934` | `0x1` | `0x5958` | `0x24` |
| 7 | `FONT_24R` | `XXXLargeSize`, `ListTitleSize`, `ListItemSize` | `0x0FB83A3` | 29 | 2,836 | `0x0` | `0x592C` | `0x1` | `0x5950` | `0x24` |
| 8 | `FONT_26R` | — | `0x100303B` | 32 | 2,832 | `0x0` | `0x5918` | `0x1` | `0x593C` | `0x24` |
| 9 | `FONT_28R` | — | `0x10536B0` | 34 | 2,832 | `0x0` | `0x5940` | `0x1` | `0x5964` | `0x24` |
| 10 | `FONT_30R` | — | `0x10A8F34` | 37 | 2,836 | `0x0` | `0x596C` | `0x1` | `0x5990` | `0x24` |
| 11 | `FONT_32R` | — | `0x11039AC` | 39 | 2,832 | `0x0` | `0x5960` | `0x1` | `0x5984` | `0x24` |
| 12 | `FONT_34R` | — | `0x1163587` | 41 | 2,832 | `0x0` | `0x59A0` | `0x1` | `0x59C4` | `0x24` |
| 13 | `FONT_36R` | — | `0x11C9876` | 44 | 2,832 | `0x0` | `0x59B0` | `0x1` | `0x59D4` | `0x24` |
| 14 | `FONT_38R` | — | `0x12374C3` | 46 | 2,832 | `0x0` | `0x59C4` | `0x1` | `0x59E8` | `0x24` |
| 15 | `FONT_40R` | — | `0x12AB9C1` | 49 | 2,832 | `0x0` | `0x59DC` | `0x1` | `0x5A00` | `0x24` |
| 16 | `FONT_44R` | — | `0x1325CCD` | 53 | 2,832 | `0x0` | `0x5A74` | `0x1` | `0x5A98` | `0x24` |
| 17 | `FONT_46R` | — | `0x13AA60B` | 56 | 2,832 | `0x0` | `0x5A88` | `0x1` | `0x5AAC` | `0x24` |
| 18 | `FONT_48R` | — | `0x143A56C` | 58 | 2,832 | `0x0` | `0x5AA0` | `0x1` | `0x5AC4` | `0x24` |
| 19 | `FONT_50R` | — | `0x14CE845` | 61 | 2,832 | `0x0` | `0x5AC8` | `0x1` | `0x5AEC` | `0x24` |
| 20 | `FONT_52R` | — | `0x1569A1B` | 63 | 2,832 | `0x0` | `0x5AD4` | `0x1` | `0x5AF8` | `0x24` |
| 21 | `FONT_60R` | — | `0x160C75D` | 73 | 2,832 | `0x0` | `0x5C7C` | `0x1` | `0x5CA0` | `0x24` |
| 22 | `FONT_62R` | — | `0x16C8A7B` | 75 | 2,832 | `0x0` | `0x5CF4` | `0x1` | `0x5D18` | `0x24` |
| 23 | `FONT_76R` | — | `0x1792BD0` | 92 | 2,832 | `0x0` | `0x5DB8` | `0x1` | `0x5DDC` | `0x24` |

---

### 1.4 Section 2 (`id = 2`) — 18 Language String Tables (`0x01889124`–`0x0193B11D`) (**STATIC**)

Section 2 stores **18** localized string packs (`id = 0..17`), each prefixed by a 12-byte header `(uint32 uncomp_size, uint32 comp_size, uint32 num_chunks)` followed by chunked zlib streams (decompressed in `0x10000`-byte chunks into UTF-16LE string tables by `RM::setLanguage` in `HS_VP2HMI.DLL`). Exact ISO-639 locale mapping of each numeric ID `0..17` inside Section 2 is **UNKNOWN** (not cross-indexed against `ERG_VP2_AVAILABLE_GUI_LANGUAGES` in this session).

| Lang ID | File Offset | Uncompressed (B) | Compressed (B) | `num_chunks` | Compression Ratio |
|---:|---:|---:|---:|---:|---:|
| 0 | `0x018891B8` | `103,698` | `31,042` | 1 | 29.9% |
| 1 | `0x01890B0A` | `204,132` | `40,945` | 1 | 20.1% |
| 2 | `0x0189AB0F` | `204,616` | `41,111` | 1 | 20.1% |
| 3 | `0x018A4BC2` | `222,126` | `41,949` | 1 | 18.9% |
| 4 | `0x018AEFB7` | `225,840` | `42,085` | 1 | 18.6% |
| 5 | `0x018B9430` | `215,074` | `41,374` | 1 | 19.2% |
| 6 | `0x018C35E2` | `229,894` | `43,190` | 1 | 18.8% |
| 7 | `0x018CDEAC` | `222,824` | `41,467` | 1 | 18.6% |
| 8 | `0x018D80BB` | `215,498` | `41,981` | 1 | 19.5% |
| 9 | `0x018E24CC` | `131,150` | `40,260` | 1 | 30.7% |
| 10 | `0x018EC224` | `131,040` | `40,262` | 1 | 30.7% |
| 11 | `0x018F5F7E` | `212,670` | `42,272` | 1 | 19.9% |
| 12 | `0x019004B2` | `223,110` | `44,372` | 1 | 19.9% |
| 13 | `0x0190B21A` | `206,574` | `40,257` | 1 | 19.5% |
| 14 | `0x01914F6F` | `205,212` | `40,294` | 1 | 19.6% |
| 15 | `0x0191ECE9` | `197,504` | `41,419` | 1 | 21.0% |
| 16 | `0x01928EC4` | `212,262` | `38,096` | 1 | 17.9% |
| 17 | `0x019323A8` | `208,358` | `36,201` | 1 | 17.4% |

---

### 1.5 Section 5 (`id = 5`, Skins) & Section 4 (`id = 4`, Metadata) (**STATIC**)

- **Section 5 — Skins (`0x0193B11D`–`0x01FA552D`, `6,726,672 B`):**
  - Top directory has `top_count = 1` → `(id = 0, rel_off = 12)` → `Sub[0]` at `0x0193B129`.
  - `Sub[0]` holds **`17` (`0x11`)** skin override tables loaded by `HS_VP2HMI.DLL` (`SS::loadPrim` / `SS::addSec`, selected by `sVehBrand` and `ERG_VP2_HMI_MANUAL_COLOR_SCHEME`).
  - First skin entry `SkinItem id = 1` at `0x0193B131`: `word0 = 8`, followed by words `0x00000000`, `0x00000011`, `0x000046D0`, `0x000046FC` (`re_step4.txt`). Exact per-skin override bitmap/color table format: **UNKNOWN**.
- **Section 4 — Metadata (`0x01FA552D`–`0x01FA5C57`, `1,834 B`):**
  - `top_count = 1` containing a `0x70A`-byte (`1,802 B`) global skin/color descriptor block. Internal field schema: **UNKNOWN**.

### 1.6 Verification Record (**STATIC**)
- Parser implementation & synthetic round-trip tests in [tools/vp2_platform_audit.py](../tools/vp2_platform_audit.py) and [tools/tests/test_vp2_platform_audit.py](../tools/tests/test_vp2_platform_audit.py) pass cleanly (`Ran 5 tests in 0.009s — OK`, covering `test_parse_resource_file_synthetic` and `test_parse_resource_fonts_synthetic`).
- Full binary offset/count verification against the 33,184,855 B `\ResFiat\resource.file` was cross-checked directly from extracted parser output (`re_step4.txt`) and independent raw-binary decode (`@re-audit` & `@verifier`, confirming `*(uint32*)0x3C = 2928`, `slot[0] = 0x2DC4`, all 2,928 `fmt=4` images, all 24 fonts, 18 languages, 17 skins). *(Scope note: direct shell access to `/home/sleep/research/vp2/dl/` fell outside this session's workspace permission boundary, so unextracted inner glyph/skin/metadata byte fields remain strictly labeled **UNKNOWN**.)*

---

## 2. `Continental.GUI` & `UConnectApp.exe` Plugin-Host Interoperability Contract (**STATIC**)

Derived from complete ECMA-335 IL disassembly of `UConnectApp.exe` (`5.18.2`, `il_ucapp_all.txt`), `UConnect.Utility.dll` (`5.18.2.21993`, `il_utility_all.txt`), `UConnect.AudioService.dll` (`il_audiosvc.txt`), `UConnect.Controls.dll` (`re_step6.txt`), and the 22 Continental-key GAC assemblies (`phase6_gac_complete_api.txt`).

### 2.1 Host Startup, Plugin Discovery & Descriptor Contract (**STATIC**)

#### Process Entry (`UConnectApp.Program::Main`)
1. `ULogger.Instance.SetApplicationName("\\APPLICATIONS\\UCONNECTAPP\\PROG\\UConnectApp.exe", "5.18.2")`.
2. Hooks `AppDomain.CurrentDomain.UnhandledException` (`OnUnhandledException` logs `SwVersion` + `CarLine` via `DeviceIdentification.NativeReadEmbRegCarLine` and flushes RAM log).
3. Registers with AppManager: `new ApplicationMgr().RegisterToAppManager("UConnectApp", ApplicationManager.GetAppHWnd())`.
4. Constructs `PresenterController`:
   - Sets `ServicePointManager.DefaultConnectionLimit = 20`, loads `DevSettings.ini` & `RamSettings.ini`, creates `Helper.DummyWidget`.
   - Registers AppManager watchdog (`AppLifecycle.RegisterWatchdog(hWnd, 65535)`) refreshed every **`10,000 ms`** on the HMI UI thread (`_refreshWatchDogTimer`) — **blocking the HMI thread trips the watchdog**.
   - Loads `UConnectApp.configuration` (defaults on error: `UconnectAppCode = 900100`, `ServiceHandlerUrl = "http://192.168.1.1/app/properties?"`).
   - Runs `PluginEnumerator.DiscoverInstalledPlugins(CurrentExecutablePath)` scanning `\APPLICATIONS\UCONNECTAPP\PROG\PLUG_*`.
   - Calls `UAudioManagement.Instance.InitializeAudio()`, registers `ApplicationManager.RegisterAppWndProc(OnWindowsMessageReceived)`, subscribes `ApplicationManager.FocusChanged`, starts background `ManageSubscriptions` thread.
5. Sets `ApplicationManager.StartParameters = args`, constructs `_mainView = new MainView()` (`ClientSize = 400 × 240`), sets `ApplicationManager.DefaultScreen = _mainView`.
6. Calls `PresenterController.InitializationCompletionSteps(_mainView)`:
   - Calls `_mainView.Init()` (creates `Topbar` and `Popup`), initializes `LastActiveAppsManager` (`DATA\LastActiveApps.bin`), creates starting view, calls **`LoadAlwaysAvailablePluginAssemblies()`**, then **`UpdateHomeForNotSubscriptionRelatedApps()`**, wires `ConnectionManager` & `OTAMessaging`, and spawns background `LoadAllPluginProcedure` thread (which later calls `ApplicationMgr.InitDone(hWnd)` via `InitDoneManager`).
7. Enters `Application.Run(DefaultScreen)`. On exit (`CloseUCApp`), disposes `ConnectionManager`, `InitDoneManager`, `DiagnosticManager`, `UAudioManagement`, `SubscriptionManager`, calls `ApplicationManager.Deactivate()`, and `DeregisterFromAppManager(hWnd)`.

#### `PluginInfoSet` Binary Descriptor Schema (`PluginInfoSet::FromSerializedToPluginInfoSet`) (**STATIC**)
Each `PLUG_<Name>\*.bin` file is a protobuf-serialized list of `(int Key, string Value)` pairs (`SerializedPluginInfoSet`):

| Key | Property | Type / Values | Giulietta 940 / Alfa Romeo Special Handling |
|---:|---|---|---|
| `0` | `PluginName` | `string` | If `BrandManager.CurrentBrandText == "Alfa Romeo"` and value is `"eco:Drive"`, remapped to `"Efficient Drive"` |
| `1` | `PluginID` | `uint32` (decimal string) | Unique `AppCode` (avoid `100` which triggers `FakePluginPopup`, `900100` host, `400100` NavManager, and shipped IDs) |
| `2` | `NetworkAccessRequired` | `bool` (`"True"` / `"False"`) | **`"False"`** loads synchronously at boot without cloud ACL (`LoadAlwaysAvailablePluginAssemblies`); **`"True"`** requires subscription ACL |
| `3` | `DisabledIconPath` | relative path (PNG) | Alfa Romeo remaps `ecoDrive*.png` → `efficientDrive*.png` |
| `4` | `EnabledIconPath` | relative path (PNG) | Alfa Romeo remaps `ecoDrive*.png` → `efficientDrive*.png` |
| `5` | `Category` | `string` | Menu grouping metadata |
| `6` | `PluginType` | `"APP"` → `1`, `"NAV_MANAGER"` → `2`, else `0` | Must be **`"APP"`** for LIVE menu tiles |
| `7` | `PluginInstanceName` | `Namespace.ClassName` | Exact full type name passed to `Assembly.GetType` + `Activator.CreateInstance` |
| `8` | `ApplicationOrderInUConnectApp` | `string` / sort key | Ordering in LIVE menu |
| `9,10,11` | `RectangleColor` | `R, G, B` (`0..255`) | Converted via `Color.FromArgb(R, G, B)` |
| `12` | `MainImageDisabledPath` | relative path (PNG) | Large disabled tile image |
| `101` | `en-US` / `en-GB` pronunciation | `string` (optional) | VR pronunciation (HTML accent entities `&agrave;`/`&egrave;`/`&eacute;`/`&igrave;`/`&ograve;`/`&ugrave;` decoded) |
| `102` | `it-IT` pronunciation | `string` (optional) | VR pronunciation for Italian locale |

*Discovery gating note:* `FilterDiscoveredPlugins` reads `CarLine` + `ProxiConvergenceConfiguration` (`"{CarLine}-{Proxi}"`) against `CataloguePluginList`, and `CollectMenuListData` checks `LastActiveAppsManager.CheckAppVisibility(AppCode)` (defaults visible if `LastActiveApps.bin` is absent). On live hardware, placing `NetworkAccessRequired = False` plugins under `PROG\PLUG_*` has been **DEVICE**-verified with `HelloApp 0.2`.

---

### 2.2 Exact `PlugIn` Lifecycle Call Sequence (**STATIC**; boot/tap path **DEVICE**-verified on `HelloApp 0.2`)

```mermaid
sequenceDiagram
    autonumber
    participant Host as UConnectApp.exe<br/>(PresenterController + MainView)
    participant PL as Custom PlugIn<br/>(SafePlugin subclass)
    participant Audio as UAudioManagement

    Note over Host,PL: Boot Phase (InitializationCompletionSteps, NetworkAccessRequired=False)
    Host->>PL: Assembly.LoadFrom + Activator.CreateInstance() [try/catch]
    Host->>PL: set_AppCode(PluginID)
    Host->>PL: Init() [try/catch]
    Host->>PL: add_ApplicationCommunication(AppPluginEvent)
    Host->>PL: InitOnHMIThread() [NO TRY/CATCH - MUST NOT THROW!]

    Note over Host,PL: User Taps Plugin Tile (OnNotStandardEvent code 100/122)
    Host->>Audio: ManageRejectAllTtsRequests(FocusType=2, Reject=false)
    Host->>PL: Start() [try/catch -> ShowErrorView on exception]
    PL->>Host: OnApplicationCommunication(CommunicationCode.Forward, HardBackIsManagedByApp=true)
    Host->>Host: AppPluginEvent -> HandleForward()
    Host->>PL: get_ApplicationWidget() -> ManageStatusBar(widget.Height)
    Host->>PL: set_IsAppInFocus(true)
    Host->>PL: ApplicationWidget.Location = Point(0, y)
    Host->>Host: MainView.UpdateWidgetToShow(plugin) + BringToFront()
    Host->>PL: StartReason(startReason)
    Host->>Host: CurrentView.Hide()

    Note over Host,PL: User Presses Physical Bezel BACK Key (HardKeys.Back = 8)
    Host->>Host: MainView.backLabel_HardKeyClick() -> OnStandardEvent(11)
    Host->>PL: ManageHardBack()
    PL->>Host: OnApplicationCommunication(CommunicationCode.Back)
    Host->>Host: HandleBack() -> BackProcedure() -> ShowUCMenu()
    Host->>Audio: ForceTtsStop(FocusType=2)
    Host->>PL: set_IsAppInFocus(false)
    Host->>Host: ManageStatusBar(0) [Topbar visible] + HideCurrentAppWidget()
```

#### Critical Lifecycle Rules & Host Hazards (**STATIC**)
1. **`Init()` vs `ApplicationStatus`:** Base `PlugIn.Init()` initializes `UserSettingsImpl`, calls `SetStartingLanguage()`, and sets `ApplicationStatus = 1`. Base `PlugIn.Start()` sets `ApplicationStatus = 2` (`Stop()` = `3`, `ReInit()` = `4`). Following factory `EcoDrivePlugIn`, `SafePlugin.Init()` calls `base.Init(); base.Start();` so the plugin reports ready immediately.
2. **`InitOnHMIThread()` Has NO `try/catch`:** `UpdateHomeForNotSubscriptionRelatedApps` iterates `_applicationIstancesList` and invokes `plugin.InitOnHMIThread()` directly on the HMI thread with **zero exception handling**. Any uncaught exception here crashes `UConnectApp.exe` at boot. **Rule:** perform no UI construction in `InitOnHMIThread()`; build the widget lazily on first `ApplicationWidget` / `Start()` call (as implemented in [src/PluginKit/SafePlugin.cs](../src/PluginKit/SafePlugin.cs)).
3. **Host `LaunchApplication` Failure Mode:** `Start()` and `StartReason()` are wrapped in `try/catch`; an uncaught exception displays `"NotRecoverableError"` via `ShowErrorView`.
4. **Additional `PlugIn` Virtuals / Abstracts Called by Host:**
   - `ApplicationGoTo(int where)`: called by `goBack` when restoring a previous `_navi` entry for this plugin (`IsAppInFocus = true`, `ManageStatusBar(widget.Height)`, `UpdateWidgetToShow`).
   - `PopupResponse(int buttonCode, int popupId)`: invoked by `MainViewScreen_PopupEvent` and `NotifyClosedPopup` when a plugin-owned host popup closes.
   - `UpdateLanguage()` / `UpdateDistanceUnit()` / `UpdateSubscritionStatus(bool)` / `StartOperations()` / `ReInit()` / `Stop()` / `ApplicationExit()` / `Dispose(bool)`.
   - `UpdateStarted()` / `UpdateFinished()`: called by `NotificationFromOTA` on `ConfigCustomMessage` (`Status == 2` / `Status == 1`); return `true` to trigger `SendConfigAck()`.
   - `DiagnosticProcedure()` / `AbortDiagnosticProcedure()`: called from 3 background threads in `DiagnosticManager` only if `AppToReport == true` (default `false`).

---

### 2.3 `CommunicationEventArgs` & `CommunicationCode` Transitions (**STATIC**)

#### `CommunicationEventArgs` Constructors (`il_utility_all.txt`)
All four overloads exist in `UConnect.Utility.PlugIn.CommunicationEventArgs`:

| Overload | Signature | Properties Set |
|---|---|---|
| 7-arg (Forward) | `(uint appCode, int whereinApp, ImageResource topBarImg, ImageResource backIconDown, int appLevel, CommunicationCode dirCode, object data)` | `AppCode`, `WhereinApp`, `ApplicationTopBarImage`, `BackIconDown`, `AppLevel`, `DirCode`, `Data` |
| 3-arg (Data) | `(uint appCode, CommunicationCode dirCode, object data)` | `AppCode`, `DirCode`, `Data` (+ empty `ImageResource`s) |
| 3-arg (Popup) | `(uint appCode, CommunicationCode dirCode, PopupData popupData)` | `AppCode`, `DirCode`, `PopupData` *(use explicit `(PopupData)null` cast for `Back`)* |
| 4-arg | `(uint appCode, int whereinApp, ImageResource topBarImg, CommunicationCode dirCode)` | `AppCode`, `WhereinApp`, `ApplicationTopBarImage`, `DirCode` |

Set `args.HardBackIsManagedByApp = true` before raising `OnApplicationCommunication(this, args)` on `Forward` to intercept physical bezel `Back`.

#### `PresenterController::AppPluginEvent` Dispatch Contract (**STATIC**)
1. **Thread Marshaling:** If `CurrentView == null`, logs `"CANNOT be handled"` and returns. If `CurrentView.InvokeRequired`, marshals asynchronously via `CurrentView.BeginInvoke(AppPluginEvent, sender, args)`.
2. **Focus-Release Queueing:** If `_addEventsInQueue == true` (set by `HandleClosePopup` while waiting for `ApplicationManager.ReleaseFocus()`), enqueues `args` into `_eventsOnFocusPopupClosure` instead of dispatching immediately.
3. **16-Case `switch` on `CommunicationEventArgs.DirCode` (`CommunicationCode`):**
   - The `switch` operand is `DirCode` itself (no offset). Names and values come from the Constant table of
     `UConnect.Utility.PlugIn.CommunicationCode`; the arm targets were decoded from the jump table at IL `0x01e3`
     (review 2026-12-23, **STATIC**). Any other value falls through to `ret`.

| `DirCode` | `CommunicationCode` | Handler (IL target) | Host Action Performed in `PresenterController` |
|---:|---|---|---|
| 0 | `Forward` | `HandleForward` | Updates `Topbar` image if `ApplicationTopBarImage != null`; if `DirCode == 10`, removes top `_navi` item; pushes `NavigationInfo(AppCode, WhereinApp, BackIconDown, HardBackIsManagedByApp)`; clears TTS reject (`FocusType=2, Reject=false`) when leaving LIVE menu; hides `CurrentView`; finds matching plugin, calls `ManageStatusBar(widget.Height)`, sets `IsAppInFocus = true` (false on all others), sets `ApplicationWidget.Location = Point(0, y)`, calls `UpdateWidgetToShow(plugin)` and `MainView.IsHardBackManagedByApp = args.HardBackIsManagedByApp`. |
| 1 | `Back` | `HandleBack` | Calls `OnStandardEvent(this, ApplicationEventArgs(3))` (`BackProcedure`); refreshes `MainView.IsHardBackManagedByApp` from new `_navi` top (or `false` if empty). |
| 2 | `ShowPopup` | `ManagePopupVisualization` | Adds `PopupData` to popup manager; forces previous popup closed (`NotifyClosedPopup`) if preempted; calls `ShowPopup` (hides `CurrentView`, sets `CurrentPopup.Content`, calls `ManageStatusBar(CurrentPopup.Height)`, disables `HardBackActive`, requests focus `RequestFocus(2)` if `IsFocusNeeded && !IsAppInFocus`). |
| 3 | `ClosePopup` | `HandleClosePopup` | If `ReleaseFocusNeeded && !IsFocusNeeded`, calls `ApplicationManager.ReleaseFocus()`, sets `_addEventsInQueue = true`, and enqueues `args`; otherwise calls `ManagePopupClosing` (`CurrentPopup.Visible = false`). |
| 4 | `UpdatePopup` | `ManageUpdatePopup` | Marshals via `BeginInvoke`, updates `CurrentPopup.UpdatePopup(PopupData)`, requests focus if needed. |
| 5 | `JumpHomeAndForward` | `JumpToApplicationHomeAndForward` | Resets navigation stack to application home and forwards to target view (within LIVE only; never jumps to native Radio/Phone). |
| 6 | `UpdateVisualData` | `HandleVisualData` | Wraps `args.Data as WidgetData` into `AppVisualInfo(PluginEnabled=true)` → `_model.PartialAppUpdate` and repaints LIVE menu if currently on LIVE home. |
| 7 | `TakeImageSlot` | inline: `ScreenData` + `_mainViewScreen.UpdateScreen` | Sets `ScreenData.AppSecondImage = args.Data as ImageResource` → `_mainViewScreen.UpdateScreen`. |
| 8 | `JumpUconnectApp` | `ShowUCMenu(false, true, false)` | Stops TTS (`ForceTtsStop(FocusType=2)`), clears `IsAppInFocus` on all plugins, calls `ManageStatusBar(0)` (shows topbar), restores `UconnectTitle.png`, hides `CurrentAppWidget`, sets `HardBackActive = true`, `IsHardBackManagedByApp = false`, shows LIVE menu, resets `_navi`. |
| 9 | `ShowCurrentView` | `ShowCurrentView` | Restores visibility of active view after popup dismissal. |
| 10 | `BackAndForward` | `HandleForward` (same target as 0) | Same as `Forward`, but `HandleForward` first pops the top `_navi` entry (replace-top forward). |
| 11 | `UCBack` | `HandleBack` (same target as 1) | Same as `Back`. |
| 12 | `ClosePopupCompleted` | `FocusManager.SetWaitingForClosingCompleted` / `ManagePopupClosingCompleted` | If `args.Data != null`, defers popup queue dequeue; else dequeues next pending `PopupData` or `MandatoryView`. |
| 13 | `ClearPopupQueue` | `FocusManager.Instance.Clear(AppCode)` | Removes all queued popups owned by `args.AppCode`. |
| 14 | `RemoveFromNavigation` | `RemoveFromNavigation(AppCode, WhereinApp)` | Removes matching `(AppCode, Where)` entries from `_navi`. |
| 15 | `NotificationTopBar` | *none: the arm jumps straight to `ret`* | **No effect in LIVE 5.18.2.** |

---

### 2.4 `MainView::ManageStatusBar(240)` & Screen Geometry Contract (**STATIC**)

`UConnectApp.MainView` initializes `ClientSize = 400 × 240` and owns `UConnect.Controls.Topbar` (`Widget(7)`, fixed `Width = 400`, `Height = 36`). `UConnectApp.exe` **never** calls `ApplicationManager.RequestAppView(true)` — it owns the full `400 × 240` `Screen` and renders its own topbar.

Exact IL logic of `UConnectApp.MainView::ManageStatusBar(int widgetHeight)`:

```csharp
_topbar.Visible = (widgetHeight != 240) ? true : CurrentPopup.Visible;
return (widgetHeight != 240) ? _topbar.Height : 0; // returns 0 when h == 240, else 36
```

And in `PresenterController::HandleForward`:

```csharp
int y = _mainViewScreen.ManageStatusBar(plugin.ApplicationWidget.Height);
plugin.ApplicationWidget.Location = new Point(0, y);
_mainViewScreen.UpdateWidgetToShow(plugin);
```

| Plugin `ApplicationWidget.Size` | `ManageStatusBar(h)` Return (`y`) | LIVE `Topbar` (`400 × 36`, `Y=0..35`) | Plugin Client Area | Notes |
|---|---|---|---|---|
| **`400 × 240`** (full-screen) | **`0`** | **Hidden** (unless `CurrentPopup.Visible == true`) | `(0, 0)` – `(399, 239)` (`400 × 240`) | Recommended for custom dashboards / NavLink; full 240 px height (**STATIC**; confirm visually on live car) |
| **`400 × 204`** (below topbar) | **`36`** | **Visible** (`Y = 0..35`: app logo, clock, BT/net icons) | `(0, 36)` – `(399, 239)` (`400 × 204`) | Keeps LIVE status bar visible above plugin |
| Internal `UConnectApp` views (`WidgetConst`) | `36` | Visible + 1 px `GeneralBorder` at `Y = 36` | `(0, 37)` – `(399, 239)` (`400 × 203`) | `Constants.GeneralBorder = 1`; `WidgetConst.Size = (400, 203)`, `Location = (0, 37)` |

---

### 2.5 Hardware Key & Rotary Knob Dispatch (`HardKeyDown` / `KnobTurn`) (**STATIC**)

#### `Continental.GUI.HardKeys` Enum (`key_enums.txt` / [47](47-complete-gac-enum-and-wm-message-reference.md))

| `HardKeys` Member | Value | Delivery Context | Notes |
|---|---:|---|---|
| `Back` | `8` (`0x08`) | Focused app (`MainView::backLabel_HardKeyClick`) | Intercepted by host `MainView` (see routing below) |
| `Enter` | `50` (`0x32`) | Focused app | Rotary BROWSE/ENTER push button |
| `PresetDown` | `68` (`0x44`) | Focused app | Previous preset / SWC down |
| `Preset` | `80` (`0x50`) | Background-capable | Preset key |
| `Voice` | `83` (`0x53`) | System / VR | Triggers `HS_VP2SPC` voice recognition |
| `PresetUp` | `85` (`0x55`) | Focused app | Next preset / SWC up |
| `ScanDown` / `SeekDown` | `99` (`0x63`) | Background-capable | Seek/Scan down (used by TuneIn/Deezer for track skip) |
| `ScanUp` / `SeekUp` | `105` (`0x69`) | Background-capable | Seek/Scan up |

#### Exact `Back` Key Routing (`MainView::backLabel_HardKeyClick` → `PresenterController::OnStandardEvent`)
1. `MainView` checks `e.Key == HardKeys.Back (8)` AND `HardBackActive == true` (`UpdateWidgetToShow` sets `HardBackActive = !CurrentPopup.Visible`; `ShowPopup` sets `HardBackActive = false`).
2. If `MainView.IsHardBackManagedByApp == false`: raises `StandardEvent(12)` → host closes back to LIVE menu.
3. If `MainView.IsHardBackManagedByApp == true`: raises `StandardEvent(11)` → `PresenterController.OnStandardEvent` checks `_navi` top entry:
   - If top entry is a plugin (`AppCode != UConnectAppCode`), locates plugin in `_applicationIstancesList` and invokes **`plugin.ManageHardBack()`**.
   - If top entry is `UConnectAppCode` (and `Where != 3`), re-dispatches `StandardEvent(12)`.

#### `KnobTurn` & `HardKeyDown`/`HardKeyUp` on `Widget` / `Screen`
- `Continental.GUI.Widgets.Widget` and `Screen` expose `HardKeyDown`, `HardKeyUp` (`HardKeyEventArgs.Key`), and `KnobTurn` (`KnobEventArgs.Delta`, signed detent count).
- Factory list views (`UConnectGeneralInfoView`, `UConnectSettingsView`) treat rotary knob clicks as `KnobEventArgs.Delta` (default ±1 item step), while touch Up/Down page buttons multiply by `4` (±4 items per tap).
- Always wrap `HardKeyDown`, `HardKeyUp`, `KnobTurn`, and `Mouse*` handlers with `SafePlugin.GuardEvent` so exceptions never unwind into the GWES message pump.

---

### 2.6 `ImageResourceCache` Memory Lifecycle & CAFE Bridge (`HMI1:`) (**STATIC**)

`Continental.GUI` renders every managed widget by calling `HS_CAFEGRAPHICSACCESSDLL.DLL` (9 native exports) which sends `DeviceIoControl` requests `0x11000`–`0x11009` to **`HMI1:`** (`HS_VP2HMI.DLL` jump table `0x10131420`–`0x10131441`; see [45 §1](45-hmi-graphics-resource-file-and-live-host-internals.md)):

| Managed API (`Continental.GUI.Resources.ImageResourceCache` / `GraphicsContext`) | Native Export (`HS_CAFEGRAPHICSACCESSDLL`) | `HMI1:` IOCTL | `HS_VP2HMI.DLL` Handler | Lifecycle Behavior |
|---|---|---|---|---|
| `LoadImageToCache(ImageResource)` | `LoadImageToCache` (`0x10001f90`) | `0x11007` | `IPRH` (`APP_LOAD_IMAGE`) | Uploads decoded pixels into `HS_VP2HMI` EVRU video heap (`ECS1:`) |
| `GetCacheSize()` | `GetCacheSize` (`0x100016c0`) | `0x11009` | `IPRH` | Queries remaining EVRU video-cache capacity |
| `DeleteImageFromCache(...)` | **NOT EXPORTED (DEAD P/INVOKE!)** | *(none)* | *(none)* | Calling this P/Invoke throws `MissingMethodException`! Individual textures **cannot** be evicted |
| *(none; sent by `BeginDraw`)* | `BeginDraw` (`0x10001b10`) | `0x11008` | `IPRH` (`APP_CLEAR_CACHE`, `0x1012fcfc`) | **Flushes ALL cached 3rd-party textures when another app that is not the factory's starts to draw**; `ApplicationManager_FocusedAppChanged` then clears the framework's own list (corrected 2026-12-27, [33](33-graphics-and-multimedia-performance.md) §2) |
| `GraphicsContext.DrawImage(...)` | `DrawImage` (`0x10001b8c`) | `0x11002` | `IPRH` (`APP_DRAW_IMAGE`) | Draws uncached dynamic bitmap (`RGBA_5650`/`5658`/`8880`/`8888`) or native `resId` |

**Mandatory Plugin Memory Rules (**STATIC**, live-car EVRU limit **UNKNOWN**):**
- Cache **only** a small, fixed set of static UI icons/sprites via `LoadImageToCache` (they survive an incoming call, RVC or the volume popup; `0x11008` wipes the cache only when another app that is not the factory's draws, and the framework then sends them again).
- **NEVER** pass dynamic frames (maps, turn-by-turn cards, album art, benchmark textures) to `LoadImageToCache` — because `DeleteImageFromCache` does not exist, repeated uploads leak EVRU video heap until `cafeuAllocBitmap` fails. Draw dynamic frames via uncached `DrawImage` and `.Dispose()` the `ImageResource` promptly.
- Wrap multi-primitive repaints in `SuspendWidgetUpdate()` / `ResumeWidgetUpdate()` to coalesce `BeginDraw` (`0x11000`) / `FinishDraw` (`0x11006`) IPC round-trips.

---

### 2.7 `UConnect.AudioService` (`UAudioManagement`) SVOX TTS Invocation Pattern (**STATIC**)

`UConnect.AudioService.dll` (`UAudioManagement` singleton, `il_audiosvc.txt`) serializes all TTS and streaming audio requests from LIVE plugins into `Continental.Speech.TtsAccess` (`HS_VP2SPC.DLL` → `svoxdll.dll`) and `Continental.Audio.IAudio`:

#### Initialization & Message Registration (`UAudioManagement::InitializeAudio`)
- Creates `PrompterStatusHandler`, `ConnectionStatusHandler`, `ChunkMemoryStatusHandler`.
- Starts two background threads: `DispatchTtsRequests` (thread priority `4` / `Highest`) and `AddTextAsync`.
- Registers `WindowMessagesListener` for Win32 messages `[2071, 2073, 2072, 1873, 1879]` (`WM_MEDIA_STREAM_NEW_PLAYER_STATE`, `METADATA`, `CONNECTION_STATE`, plus audio/speech state WMs) and subscribes `ApplicationManager.FocusChanged`.

#### Public Request API & Rejection Gates
- `Speak(TtsInputItem item, TtsPriority prio, uint appCode)` → enqueues `TTsRequestItem` with `ReqType = 1` (normal) or `ReqType = 9` (`item.IsContinuousSpeak == true`).
- `StopTts(uint appCode)` → enqueues `ReqType = 2`.
- `ForceTtsStop(ForceStopData)` → enqueues `ReqType = 8`.
- `ManageRejectAllTtsRequests(ForceStopData { FocusType, Reject })` → enqueues `ReqType = 10`, updating three independent rejection flags:
  - `_rejectAllDueToSystemFocus`
  - `_rejectAllDueToAppLostFocus` (cleared with `FocusType = 2, Reject = false` by `LaunchApplication` and `HandleForward`)
  - `_rejectAllDueToPowerOff` (set on power-down / standby)

#### Exact Text-to-SVOX Pipeline (`InternalPlayTts` → `AddTextToTTS` → `PrompterStatusChanged`)
1. **Owner & Priority Acquisition (`InternalPlayTts`):** Checks priority/ownership against active request; calls `ChangeTTSOwner` → `ProcessTtsStop`, waits on `_ttsIdleEvent`, invokes `CreateTts(prio)` → `TtsAccess.createClient(prio)` (unwiring old handlers and wiring the 3 callbacks on the new `ITtsClient`), waits on `_addProcessEnded` (`5,000 ms` timeout), and calls **`_ttsCLient.openPrompter(PreProcessingType.READER /* 3 */)`** (skipped if already inside a continuous-speak session `ReqType = 9`).
2. **Connection Handshake:** When `HS_VP2SPC` fires `ConnectionStatusChanged(ESTABLISHED = 1)`, `UAudioManagement` signals `addTextEvent`, waking `AddTextAsync`.
3. **Text Sanitization, Chunking & SVOX Markup (`AddTextToTTS`):**
   - Lowercases input text.
   - **`CutTooLongText`:** Caps total length at **`4,000` characters** (scanning up to `+500` chars past 4,000 for `.`, then `' '`).
   - **`BuildSentencesList`:** Splits into chunks **`<= 1,024` characters**, reserving **`56` characters** for SVOX markup tags (prefers sentence-period split, falls back to space split); applies `ReplaceStringManager` phoneme/abbreviation substitutions.
   - **`AddTtsTags`:** Wraps every chunk in exact SVOX prosody markup:
     ```xml
     <pitch level="90"><speed level="95">{0}</speed></pitch>
     ```
   - Replaces Unicode `U+25B2` (`9650`, `'▲'`) with ASCII space (`32`).
   - Calls `_ttsCLient.addTextChunk(chunk)`, throttling via `_finishedChunckEvent.WaitOne()` whenever **15 chunks** are concurrently in flight.
4. **Completion & Events (`PrompterStatusChanged`):** Switches on `PrompterStatus` (`0..9`: `UNKNOWN, INTIALIZING, ACTIVE, ABORTED, MARKER, IDLE, ENQUEUED, FINISHED, BUSY, FAILED`), raises `TtsEvent` with `TtsEventArgs.EventCode` (`1 = idle`, `2 = speaking`, `3 = done`, `4 = aborted/error`, `5 = rejected`), decrements `ChunkNumber`, and calls `_ttsCLient.closePrompter()` once `ChunkNumber <= 1 && !IsContinuousSpeak`.
5. **Entertainment Audio Source Guard (`BackToFmAudioSource` & `StartingNewPlaySession`):**
   - `BackToFmAudioSource` switches `IAudio.SetEntertainmentSource(15 /* ENTERTAINMENT_TUNER_FM */)` **only** when `CurrentEntertainmentAudioSource == 16` (`ENTERTAINMENT_STREAMING`) — it does **not** disturb FM, BT, USB, or CD playback.
   - `StartingNewPlaySession` switches to `16` only when `HKLM\Software\UConnectApp\ManualAudio\AudioFix == 1`.

*Direct SVOX Nav Alternative (**STATIC**, live-car **UNKNOWN**):* `Continental.Speech.TtsAccess` also exposes `AudioConnectionType.CONNECTION_TYPE_NAV = 0` and `PreProcessingType.NAVIGATION = 2` directly for navigation prompts (see [46 §2](46-native-subsystems-speech-dsp-mcu-and-syscfg.md)), though factory LIVE plugins go through `UAudioManagement`.

---

## 3. PCF Link & HTTP Proxy Interoperability Contract (Backing Android `VP2Companion`) (**STATIC** + **DEVICE**)

### 3.1 Regional PCF Profiles (`RegPCFDriverType0/1/2.REG`) (**STATIC**)

Fragment `4010107` ships three PCF driver registry profiles selected by `ERG_VP2_APPS_REGPCFDRIVERTYPE`:

| Parameter | Type 0 (Disabled) | **Type 1 — EU / Giulietta 940 (Active)** | Type 2 — NAFTA |
|---|---|---|---|
| Driver Load State | `Flags = 4` (`DEVFLAGS_NOLOAD`) on `PCFIAP`, `PCFLink`, `PCFConnMgr` | Loaded (`PCF1:` order `8630`, `PCM1:` order `8631`) | Loaded |
| `ProtocolName` | — | **`"com.nuance.pcf.fiat.eu.v1"`** | `"com.airbiquity.mip"` |
| MFi `BundleSeedIDPrefToken` | — | **`"J5GKH52UFY"`** | `"98UTR6NN69"` |
| Bluetooth RFCOMM UUID | — | **`{2AA1B750-4346-420E-80CF-8F38CE1AD163}`** | `{C63AD5C0-77D9-11E3-84CF-0002A5D5C51B}` |
| Unit IP (`RasIpA..D`) | — | **`192.168.1.2`** (`2, 1, 0xA8, 0xC0`) | `192.168.0.2` |
| Route Destination / Mask | — | **`192.168.1.0 / 255.255.255.224` (`/27`)** | `192.168.0.0` |
| Phone Gateway / HTTP Proxy | — | **`192.168.1.1:80`** | `192.168.0.3` |
| Extra TCP/Workaround Flags | — | `TcpWindowSize = 32768` (`default.hv`) | `WorkaroundFlags = 5`, `TcpTimedWaitDelay = 0` |

> [!CAUTION]
> **Hard Rule #6 — Never Answer `192.168.1.100:50001`:** `SSW_SWLMEDIADETECTOR.DLL` (`SWL1:`) probes `192.168.1.100:50001` (`SWLInfoServer` / SMB `SWL_SHARE`) for firmware-update packages (`STATIC`). `VP2Companion` must **only** bind/terminate `192.168.1.1:80` and must **never** respond to `192.168.1.100:50001`.

---

### 3.2 Bluetooth RFCOMM → UNIMODEM DCC → RAS SLIP → IPv4 Bring-Up (**STATIC**; RFCOMM connect **DEVICE** Stage B2)

1. **SDP & RFCOMM (`CVTOPCFLINKSRV.DLL`, `PCF1:`):** After HFP connects, `PCF1:` queries SDP on the paired phone for UUID `{2AA1B750-4346-420E-80CF-8F38CE1AD163}` (**DEVICE**: negative SDP results are cached until ignition cycle) and registers virtual serial port **`COM8:`** via `btd.dll` + `unimodem.dll`:
   - `PORTEMUPortParams`: `channel = 0xFE` (SDP-resolved), `flocal = 0` (outbound client), `uiportflags = 2` (`RFCOMM_PORT_FLAGS_ENCRYPT`).
   - `DevConfig`: 25 bytes, nominal `230400` 8N1 (actual BT HCI H4 UART on `COM3:` runs at **`3,250,000 bps`** warm / `115,200 bps` cold per `default.hv`).
2. **Optional UNIMODEM Direct-Cable-Connect (DCC) Preamble:** WinCE `unimodem.dll` default DCC handshake sends ASCII **`"CLIENT"`** and expects **`"CLIENTSERVER"`** before switching to framing (**STATIC**; whether live 12.00.24.01 sends DCC on `COM8:` is **UNKNOWN** until M3/M4 car test — `VP2Companion` `DccMode.ANSWER_BEFORE_FRAMING` safely answers `"CLIENT"` only before the first SLIP `END` byte `0xC0`, making it harmless either way).
3. **RAS SLIP Framing (`CRASClient::connect`):** Dials `COM8:` with `RASENTRY`:
   - `dwfOptions = 2` (`RASEO_SpecificIpAddr` — **plain RFC 1055 SLIP, no Van Jacobson / CSLIP header compression**),
   - `dwFrameSize = 4096`, `dwfNetProtocols = 4` (`RASNP_Ip`), `dwFramingProtocol = 2` (`RASFP_Slip`), `szDeviceType = "direct"`.
4. **IPv4 Route Patch (`RASCS_Connected`):** Assigns **`192.168.1.2`** to the RAS interface and calls `GetAdapterIndex` + `CreateIpForwardEntry` adding route **`192.168.1.0/27 → 192.168.1.1`** in `TCPSTK.DLL`.

---

### 3.3 `PCM1:` (`CVTOPCFCONNMGR.DLL`) IOCTLs, Link States & Client Registration (**STATIC**)

Managed `Continental.Communication.SDKPCFApp.IPCFClient` P/Invokes `cvtoPCFConnMgrFE.dll` → **`PCM1:`** (`CVTOPCFCONNMGR.DLL`):

#### `PCM1:` IOCTL Table (**STATIC**)

| IOCTL | Symbol / Operation | Payload / Output |
|---:|---|---|
| `0x310005` | `REGISTER_HWND` | Registers caller `HWND` for `WM_PCF_DEVICE_CONNECTION_STATE_CHANGED` |
| `0x320005` | `UNREGISTER_HWND` | Unregisters caller `HWND` |
| `0x330005` | `CONNECT_DEVICE` | Requests PCF link connect |
| `0x340005` | `DISCONNECT_DEVICE` | Requests PCF link disconnect |
| `0x350005` | `GET_LINK_STATE` | Out: 4-byte `PCF_DEVICE_CONNECTION_STATE` |
| `0x360005` | `GET_CONNECTED_DEVICE` | Out: `0x118` bytes (`uint32 type`, `uint32 state`, `uint64 btAddr`, `wchar_t name[]`) |

#### Enums & Window Message (**STATIC**, `key_enums.txt`)
- Window message: **`WM_PCF_DEVICE_CONNECTION_STATE_CHANGED = 0x0BA0` (`2976`)**.
- `PCF_DEVICE_CONNECTION_STATE`: `IDLE = 0`, `CONNECTING = 1`, `CONNECTING_FAILED = 2`, **`CONNECTED = 3`**, `DISCONNECTING = 4`, `DISCONNECTING_FAILED = 5`, `DISCONNECTED = 6`.
- `PCF_DEVICE_TYPE`: `UNKNOWN = 0`, `IPOD = 1`, `BT = 2`, `WIAP = 3`.

#### Host Single-Owner Registration (`UConnect.Utility.ConnectionManager`) (**STATIC**)
- `ConnectionManager.ctor` subscribes `WindowMessagesListener` to `[2976 (PCF), 2310 (A2DP), 2311 (HFP), 2304 (BT module)]`.
- `ConnectionManager.Init(hWnd)` calls in order: `IPCFClient.RegisterApplication(hWnd)` → `CSDKBTApp.RegisterApplication` → `CSDKPhoneApp.RegisterApplication` → `IPCFClient.Connect(hWnd)`. `Deinit` tears down in reverse order.
- **Single-Owner Rule:** None of the 8 factory LIVE plugins call `IPCFClient.RegisterApplication`. Custom plugins must **not** register a competing `PCM1:` client; they share the `192.168.1.2 ↔ 192.168.1.1:80` IP link directly via `BasicPcfConnection` / `HttpWebRequest` (or `TcpClient`).

---

### 3.4 HTTP Proxy & `BasicPcfConnection` Wire Contract (**STATIC**)

Verified from `UConnect.Utility.BasicPcfConnection::Connect`, `GetResponse`, `FillStream`, `JsonRequest`, and `ConnectionManager` (`il_utility_all.txt`):

| Wire Property | `BasicPcfConnection` (Plugins) | `ConnectionManager` (`/app/properties`) | Implication for `VP2Companion` |
|---|---|---|---|
| Proxy setting | `new WebProxy("192.168.1.1", 80)` | `new WebProxy("192.168.1.1")` | Requests arrive in **absolute-form** (`GET http://192.168.1.1/... HTTP/1.1` or `GET http://remote-host/... HTTP/1.1`); normalize per RFC 9112 §3.2 (`Target.of` in `Pcf.kt`) |
| `KeepAlive` | **`false`** (`ldc.i4.0 -> set_KeepAlive`) | Default (`true` in CF 3.5) | Support both `Connection: close` and `Connection: keep-alive` |
| `User-Agent` | `Mozilla/5.0 (Windows; U; MSIE 9.0; Windows NT 9.0; en-US)` | Standard CF 3.5 / `BasicPcfConnection` | Accept any UA |
| `Content-Type` | `application/xml` (`JsonRequest`: `application/json`) | `application/xml` | Route by path, not request `Content-Type` |
| Timeouts | `Timeout = 20,000 ms`, `ReadWriteTimeout = 120,000 ms` | `Timeout = 15,000 ms` | Always answer local routes well under 15 s |
| HTTPS rewrite | URLs starting with `"https"` are rewritten to `"http"` + header **`x-pcf-ssl: true`** | N/A (`http://192.168.1.1/...`) | Remote hosts (with or without `x-pcf-ssl: true`) are refused with HTTP `502` (no upstream internet proxy in `VP2Companion`) |
| `FillStream` gate | Reads body **only** when `HttpStatusCode == 200` | Requires HTTP `200` | Return `200 OK` on valid `/app/properties` and `/navlink/*` replies |

---

### 3.5 `/app/properties` Exact Query, XML Schema, Polling & Companion Strategy (**STATIC**)

#### Request Construction (`ConnectionManager::BuildServiceHandlerUrl`)
Base URL: `http://192.168.1.1/app/properties?` (`UConnectApp.configuration` default). Query parameters appended:
```text
[force_refresh=0&]network_type=<v>&access_token=<v>&expiration_date=<v>&current_date=<v>[&user_name=<v>][&fiat_id=<v>]&environment=PROD
```
- Internal `networkInfoNeeded` bitmask initializes to `5` (`bit 0 = user_name`, `bit 1 = force_refresh`, `bit 2 = fiat_id`). Bits `0` and `2` clear once non-empty values other than `"UNKNOWN"` or `"0"` are returned.
- **Polling cadence (`CheckServiceHandler`):**
  - Success → sleeps **`LongWait = 60,000 ms`**.
  - `GetResponse` failure (unless `PcfAclErrorFound`) → switches to **`ShortWait = 15,000 ms`** for 4 attempts (`_shortWaitCounter < 5` → logs `"Resetting Timeout after 4 attempts"` → returns to `60,000 ms`).

#### Expected XML Response Schema (`ConnectionManager::ParseServiceHandlerInfo`)
`XmlDocument` queries exact XPaths **`//results/status`** (must equal `"0"`) and **`//results/data/items/item`** (`FirstChild.InnerText` = key, `LastChild.InnerText` = value; defaults `force_refresh` to `"0"` if omitted):

```xml
<results>
  <status>0</status>
  <message></message>
  <data>
    <items>
      <item><key>network_type</key><value>6</value></item>
      <item><key>access_token</key><value></value></item>
      <item><key>expiration_date</key><value>0</value></item>
      <item><key>current_date</key><value>0</value></item>
      <item><key>user_name</key><value></value></item>
      <item><key>fiat_id</key><value></value></item>
      <item><key>environment</key><value>PROD</value></item>
      <item><key>force_refresh</key><value>0</value></item>
    </items>
  </data>
</results>
```

#### `NetworkTechnologyEnum` & Exact `IsWebConnected` Formula (**STATIC**)
From the 12.x Constant table (`UConnect.Utility.NetworkTechnologyEnum`) and `ConnectionManager::CheckServiceHandler` IL (`IL_037a`–`IL_039d`):

| Value | Enum Name | `IsWebConnected` Result |
|---:|---|---|
| **`0`** | `DataConnectivityDisabled` | **`false`** |
| `1` | `Gprs` | `true` |
| `2` | `UmtsHspa` | `true` |
| `3` | `Edge` | `true` |
| `4` | `Lte4g` | `true` |
| `5` | `WiFi` | `true` |
| **`6`** | **`NoInternetConnection`** | **`false`** |
| `7` | `Unknown` | `true` (initial default before poll) |
| `8` | `MobileDataConnectivityEnabled` | `true` |
| `9` | `Roaming` | `true` |
| `10` | `NoRoaming` | `true` |

Exact IL check: **`IsWebConnected = (NetworkTechnology != 6 && NetworkTechnology != 0)`**.
- **Why `VP2Companion` returns `network_type=6`:** `ParseServiceHandlerInfo` succeeds (`status=0`), putting `ConnectionManager` into its calm **60-second poll** (`LongWait`), while keeping `IsWebConnected == false` so `UConnectApp` does **not** flood the link with retired FCA cloud login/subscription SOAP calls (`uconnect.mobility-managed.com`). *(Live-unit popup behavior under `network_type=6` remains **UNKNOWN** until M4 car testing.)*

#### `x-pcf-code` ACL Error Rules (**STATIC**)
- On HTTP `200`: `x-pcf-code` in **`{"302", "303", "304"}`** → triggers `SendAclError()` (`"pcfACL error on http 200"`) → `PresenterController::PcfAclErrorEventCallback` shows an error popup on the HMI.
- On non-`200`: `(HTTP 403 && x-pcf-code == "909")` OR `x-pcf-code` in `{"302", "303", "304"}` → triggers `SendAclError()`.
- `DiagnosticManager` maps HTTP `400/403/404/500` → `H400/H403/H404/H500` and `x-pcf-code` `302/303/304/909` → `P002/P003/P004`.
- **Companion Rule:** Never emit `x-pcf-code` in `{"302", "303", "304", "909"}` and never return HTTP `403` on refusals (enforced by `PcfConfig.init` in [Pcf.kt](../android/VP2Companion/pcf/src/main/kotlin/com/slp/pcf/Pcf.kt)).

#### Secondary Endpoints on `192.168.1.1:80` (**STATIC**)
1. **`/app/properties?lock_superapp=0` or `1` (`ConnectionManager::LockPhone`):** Retried every `3,000 ms` while PCF is connected; answering with the standard `<results><status>0</status>...` XML satisfies it.
2. **`/app/properties?gps=1` (`ConnectionManager::GetGpsPosition` → `ParseGpsResponse`):**
   - Queries `XDocument.Parse(body).Descendants("data").Descendants("items").Descendants("value").FirstOrDefault()`.
   - Recognized values:
     - `"NO_GPS"` → `ErrorCode = 1, ErrorFIX = 3`
     - `"GPS_ERROR"` → `ErrorCode = 2, ErrorFIX = 2`
     - **`"<lat>@<lon>"`** — **`ParseGpsResponse` splits on ASCII `64` (`'@'`), NOT `','`** (`IL_00a7 ldc.i4.s 64 -> String.Split`), parsing `parts[0]` as `Latitude` and `parts[1]` as `Longitude` (`Double.Parse(..., InvariantCulture)`). If `parts.Length != 2`, sets `ErrorCode = 3, ErrorFIX = 2`.
   - *Alignment note for `VP2Companion`:* `Pcf.kt` defaults `gpsAnswer = "NO_GPS"` (fully compliant), though its KDoc comment mentions `"lat,lon"` instead of `"lat@lon"` — if phone GPS forwarding is ever enabled over `/app/properties?gps=1`, it must use `'@'`.
3. **`/authorize?clientId={0}&timestamp={1}&partnerId={2}&cToken={3}` (`PcfAuthCS.dll`):** Computes `HMAC-SHA1` over `ASCII(PartnerId + ClientId + UnixTimestampMs)`; on HTTP `419` or `400`, parses HTTP `Date` response header (seconds) to resync clock skew and retries once.
4. **Navigator Proxy Handoff (`PresenterController::UpdateNavigatorInfo`):** When `PLUG_NavigatorManager` (`400100`) is active and connected, pushes `IpProxi = [192,168,1,1]`, `PortProxy = 80`, `CommChannel = 1`.

#### `VP2Companion` & `pcf_sim.py` Alignment Summary (**STATIC**)
Cross-checking [Pcf.kt](../android/VP2Companion/pcf/src/main/kotlin/com/slp/pcf/Pcf.kt), [Http.kt](../android/VP2Companion/pcf/src/main/kotlin/com/slp/pcf/Http.kt), and [tools/pcf_sim.py](../tools/pcf_sim.py) against the IL above confirms:
- `192.168.1.1:80` addressing, `ANSWER_BEFORE_FRAMING` DCC (`"CLIENT"` → `"CLIENTSERVER"`), absolute-form URI normalization, `network_type = "6"`, `<results><status>0</status>...` XML, `ACL_CODES` (`302/303/304/909`) & non-`403` refusal (`502`) guards, and `gps = "NO_GPS"` all match the 12.00.24.01 host contract.
- `VP2Companion` also routes custom `/navlink/*` endpoints (`Cache-Control: no-store`) cleanly alongside `/app/properties` on the same `192.168.1.1:80` server.

---

## 4. Giulietta 940 `SSW/SYSCFGCONFIG` Reference Tables (**STATIC**)

`\NAND Flash\SSW\SysCfgConfig\` (base **37 XML files**, `1.57 MB`, shipped in fragment `4010107`; the 44 `FrontVersionMappings/front_cst_*.xml` files ship in fragment `40101a0`) is loaded by `ssw_ISYSCFG.DLL` (`CFG0:`, cached as `SysCfgVariantMap.dat`) into the Continental Embedded Registry (`ERG1:`, `ssw_IEmbReg.dll`). Across the directory, `SysCfgMapFile.xml` defines **`504` unique `ERG_*` keys** (including `72` `ERG_PRD_COMPACT_CODING_*` keys).

> **Boundary note:** Key names, file sizes, key counts, EmbReg hex addresses, and the exact `front_cst_000E.xml` 16-byte table below are **STATIC** (verified from `phase3_ssw_pic_embreg_acs.txt`, [10](10-hmi-and-ui-architecture.md), [18](18-storage-registry-and-persistence.md), [46](46-native-subsystems-speech-dsp-mcu-and-syscfg.md), [49](49-ssw-core-drivers-pic-protocol-embreg-and-k2l-acs.md)). Raw XML numeric payload arrays (such as individual PWM dimming curve points in `VariantCfgCstFile.xml`) were not captured in extracted summaries and were outside this session's workspace permission boundary, so those specific numeric arrays are explicitly labeled **`UNKNOWN`**.

### 4.1 Front-Panel Key ID Map (`FrontVersionMappings/front_cst_000E.xml`, `"FIAT 940 EU"`) (**STATIC**)

- **EmbReg Key:** `ERG_PRD_FRONT_KEYID_MAPPING_TABLE` (**`0x01008280`**, 16 bytes), consumed by `ssw_InputDevicesService.dll` (`IDS1:`, `ssw_GetCommonKeyIdFromKeyCode`).
- **Exact 16-Byte Table (`FIAT 940 EU`, Giulietta non-nav; identical to `330 EU w/o NAV` and `955 EU MiTo`):**
  ```text
  00 01 02 03 04 08 0B 07 0E 05 0F FF FF FF FF FF
  ```

| Slot Index | Mapped Key ID (Hex) | Active? | Role / Variant Distinction | Evidence |
|---:|---:|---|---|---|
| 0 | `0x00` | Active | Key slot 0 (physical button mapping vs bezel silk-screen: **UNKNOWN** unless noted) | **STATIC** |
| 1 | `0x01` | Active | Key slot 1 | **STATIC** |
| 2 | `0x02` | Active | Key slot 2 | **STATIC** |
| 3 | `0x03` | Active | Key slot 3 | **STATIC** |
| 4 | `0x04` | Active | Key slot 4 | **STATIC** |
| 5 | `0x08` | Active | Key slot 5 (matches `HardKeys.Back = 0x08` numerically; PIC→GWES correspondence **UNKNOWN**) | **STATIC** |
| 6 | `0x0B` | Active | Key slot 6 | **STATIC** |
| 7 | `0x07` | Active | Key slot 7 | **STATIC** |
| **8** | **`0x0E`** | **Active** | **MORE / APPS key** (non-nav EU 940/330/955; NAV variants place `0x09` NAV in slot 8) | **STATIC** |
| 9 | `0x05` | Active | Key slot 9 | **STATIC** |
| 10 | `0x0F` | Active | Key slot 10 | **STATIC** |
| 11–15 | `0xFF` | Unused | Unpopulated front-panel key slots (5 padding bytes) | **STATIC** |

---

### 4.2 App-Framework & PCF Flags (`CVTOCfgCstFile.xml` — 2,998 B, 7 ERG Keys) (**STATIC**)

| # | ERG Key Name | EmbReg Address | Value / Role | Evidence |
|---:|---|---:|---|---|
| 1 | `ERG_VP2_3RD_PARTY_APPS_FW_ENABLE` | `0x0100829D` | enables 3rd-party AppManager / Uconnect LIVE framework; package default `01` | **STATIC** (package default; the unit's coded value may differ) |
| 2 | `ERG_VP2_APPS_REGAPPMNGTYPE` | `0x0400823F` | Selects AppManager registry profile; package default `01` | **STATIC** (package default; the unit's coded value may differ) |
| 3 | `ERG_VP2_APPS_REGPCFDRIVERTYPE` | `0x0400825D` | Selects `RegPCFDriverType0/1/2.REG` (EU 940 uses Type 1 per §3.1); package default `00`, so EU units are presumably coded to `01` (INFERRED: the car's SLIP link to `192.168.1.x` matches Type 1) | **STATIC** (package default; the unit's coded value may differ) |
| 4 | `ERG_VP2_APPS_REGPCFIAPTYPE` | `0x0400825C` | Selects iAP / MFi PCF driver profile; package default `00` | **STATIC** (package default; the unit's coded value may differ) |
| 5 | `ERG_VP2_CVTO_ATF_STARTUP_WORKAROUND` | `0x04008180` | CVTO ATF startup timing workaround flag; package default `01` | **STATIC** (package default; the unit's coded value may differ) |
| 6 | `ERG_VP2_CVTO_ECODRIVE` | `0x0400811B` | Enables EcoDrive / Efficient Drive subsystem (`CVTOECODRIVESDK.DLL`); package default `00 00 00 01 00` | **STATIC** (package default; the unit's coded value may differ) |
| 7 | `ERG_VP2_PRELOADED_APPS` | `0x0400820B` | Preloaded apps manifest / enable descriptor; package default `00` | **STATIC** (package default; the unit's coded value may differ) |

---

### 4.3 HMI Screen, Language & Speech Flags (`HMICfgCstFile.xml` — 4,017 B, 9 ERG Keys) (**STATIC**)

| # | ERG Key Name | EmbReg Address | Subsystem & Role | Evidence |
|---:|---|---:|---|---|
| 1 | `ERG_PRD_HMI_SPLASHSCREEN_INDEX` | `0x01008290` | Selects boot brand splash logo (`hs_EarlySplashApp.dll` / `HS_VP2HMI.DLL`); package default `00` | **STATIC** (package default; the unit's coded value may differ) |
| 2 | `ERG_VP2_APPS_BUTTON_VISIBILITY` | `0x04008218` | Controls APPS menu / button visibility on factory HMI; package default `02` | **STATIC** (package default; the unit's coded value may differ) |
| 3 | `ERG_VP2_AVAILABLE_GUI_LANGUAGES` | `0x84008119` | Bitmask/list of enabled UI languages from `resource.file` Section 2; package default `44 55 4E 41 45 4E 55 43 …` (80 B) | **STATIC** (package default; the unit's coded value may differ) |
| 4 | `ERG_VP2_HMI_MANUAL_COLOR_SCHEME` | `0x84008189` | Manual day/night/theme skin override (`resource.file` Section 5); package default `00` | **STATIC** (package default; the unit's coded value may differ) |
| 5 | `ERG_VP2_HMI_RVC_RES_METADATA` | `0x01008292` | Rearview camera overlay resolution/metadata descriptor; package default `00 00 00 00` | **STATIC** (package default; the unit's coded value may differ) |
| 6 | `ERG_VP2_HMI_SHOW_TIME_STATUS` | `0x84008188` | Top-bar clock display toggle in factory HMI; package default `01` | **STATIC** (package default; the unit's coded value may differ) |
| 7 | `ERG_VP2_HMI_SPEECH_RESPONSE_MODE` | `0x84008184` | Speech prompt verbosity mode (`HS_VP2SPC.DLL`); package default `00` | **STATIC** (package default; the unit's coded value may differ) |
| 8 | `ERG_VP2_HMI_SPEECH_SHOW_COMMAND_LIST` | `0x84008217` | Controls VR command-list popup display on HMI; package default `02` | **STATIC** (package default; the unit's coded value may differ) |
| 9 | `ERG_VP2_HMI_TOUCHSCREEN_BEEP_2` | `0x840081B5` | Touch beep feedback toggle (`hs_entSoundGenWrapper.dll`); package default `01` | **STATIC** (package default; the unit's coded value may differ) |

---

### 4.4 Illumination Curves (`VariantCfgCstFile.xml` — 11,924 B, 19 ERG Keys) & Giulietta Acoustic EC/NR (`EcNrFGA940CfgCstFile.xml`) (**STATIC**)

`ssw_Illu.dll` (`ILM1:`) reads day/night dimming lookup tables from `ERG1:` (`VariantCfgCstFile.xml`) and drives display backlight and bezel LED PWM via `RTP1:` (PIC SPI), switching curves on CAN `LTC_EVENT_HEADLIGHT_STATE_CHANGE` (`DCAN1:`). Neither backlight nor illumination curves are exposed to `.NET CF 3.5` plugins; the driver's own commands are in [49](49-ssw-core-drivers-pic-protocol-embreg-and-k2l-acs.md) §3.

| Channel | Day Curve ERG Key (`VariantCfgCstFile.xml`) | Night Curve ERG Key (`VariantCfgCstFile.xml`) | Raw PWM Curve Array |
|---|---|---|---|
| **Display Backlight** | `ERG_PRD_ILLU_DAY_MAPP_VALUES_DISPLAY` | `ERG_PRD_ILLU_NIGHT_MAPP_VALUES_DISPLAY` | 50 B each; all `00` in the package (the real curve must come from coding on the unit) |
| **ON/OFF Power Button** | `ERG_PRD_ILLU_DAY_MAPP_VALUES_ONOFF_BUTTON` | `ERG_PRD_ILLU_NIGHT_MAPP_VALUES_ONOFF_BUTTON` | as above (50 B, all `00`) |
| **Other Front-Panel Keys** | `ERG_PRD_ILLU_DAY_MAPP_VALUES_OTHER_KEYS` | `ERG_PRD_ILLU_NIGHT_MAPP_VALUES_OTHER_KEYS` | as above (50 B, all `00`) |
| **AUX Illumination** | `ERG_PRD_ILLU_DAY_MAPP_VALUES_AUX` | `ERG_PRD_ILLU_NIGHT_MAPP_VALUES_AUX` | as above (50 B, all `00`) |

*(Review 2026-12-23: the other 11 keys of `VariantCfgCstFile.xml` are the market configuration, read from the XML; package defaults, the unit's coded values may differ.)*

| ERG Key Name | EmbReg Address | Units | Package Default |
|---|---:|---:|---|
| `ERG_PRD_MARKET_CFG_COUNTRY_CODE` | `0x01008283` | 1 | `05` |
| `ERG_PRD_MARKET_CFG_COUNTRY_DAB_AVAILABLE` | `0x01008284` | 1 | `00` |
| `ERG_PRD_MARKET_CFG_COUNTRY_ECALL` | `0x01008285` | 4 | `70 00 00 00` |
| `ERG_PRD_MARKET_CFG_COUNTRY_LANGUAGE_SET` | `0x01008286` | 4 | `02 00 00 00` |
| `ERG_PRD_MARKET_CFG_COUNTRY_LANGUAGE_TEXT` | `0x01008287` | 3 | `01 00 00 00` |
| `ERG_PRD_MARKET_CFG_COUNTRY_LANGUAGE_VR` | `0x01008288` | 4 | `07 00 00 00` |
| `ERG_PRD_MARKET_CFG_COUNTRY_LETTERS` | `0x01008289` | 4 | `38 43 4E 00` |
| `ERG_PRD_MARKET_CFG_COUNTRY_REGION` | `0x0100828A` | 4 | `02 00 00 00` |
| `ERG_PRD_MARKET_CFG_COUNTRY_TIMEFORMAT` | `0x0100828B` | 4 | `02 00 00 00` |
| `ERG_PRD_MARKET_CFG_COUNTRY_UNITS` | `0x0100828C` | 4 | `01 00 00 00` |
| `ERG_PRD_MARKET_CFG_CURRENT_COUNTRY_CODE` | `0x0100828F` | 1 | `05` |

#### Giulietta 940 Acoustic EC/NR Table (`EcNrFGA940CfgCstFile.xml` — 7,282 B, 3 ERG Keys) (**STATIC**)

| # | ERG Key Name | Subsystem | Raw Coefficients |
|---:|---|---|---|
| 1 | `ERG_CVTO_ECNR_PARAMETERS_8B` | Echo-cancellation / noise-reduction parameters for Type 940 cabin | `0x0400822A`, 240 B in the XML: `3F D3 03 00 FF FF 20 00 …` (240 B) |
| 2 | `ERG_MMP1_AMFM_DIRANA_MONOCHANNELGAIN` | NXP DIRANA AM/FM mono channel gain | `0x050000B1`, 2 B in the XML: `F9 F9` |
| 3 | `ERG_VP2_CVTO_ECNR_EQ_PARAMETERS` | Type 940 voice-call microphone/speaker EQ table | `0x040081DE`, 264 B in the XML: `00 00 00 00 65 59 BE 2B …` (264 B) |
