# Audit: moppeeer/enhance-uconnect-5

Repository: <https://github.com/moppeeer/enhance-uconnect-5> — shallow clone, commit `71313886697011e7e798bfbb3edc43f553097cda`
(2026-10-19). Paths are relative to the repo. Read-only: nothing from it was built or run, except the Python digest tool
(once, on the bytes `abc`; it matched its own test vector).

## What the repo does and does not contain

- Contains: C# .NET CF plugin source (`apps/headunit-wince/src/PhoneMirrorApp.cs`, `VehicleTelemetry.cs`), build script
  (`build.ps1`), installer (`install-phone-mirror.cmd`), AutoLauncher tooling (`usb-autolaunch/`), FRG parser and
  reconstruction scripts (`firmware/tools/`), analysis notes (`firmware/analysis/`), Android bridge and companion, ESP32 HUD.
- Does **not** contain: any Continental binary, the plugin-loader source (the author decompiled it locally; only a written
  summary is published, `firmware/analysis/spotify_headunit_feasibility.md:29-60`), or any C# tests.

## 1. AutoLauncher

- `SSW_AUTOLAUNCHER.EXE` hosts `SSW_AUTOLAUNCHER.DLL` (a CE stream driver: exports `ALA_Init/Open/Close/Read/Write/IOControl/Deinit`).
  On media attach (volume names `Hard Disk` / `Storage Card`) it reads `<volume>\AutoLaunch\Autolaunch.txt`.
- One line per command: `<64-hex digest>|<wait 0/1>|<exe path>|<arguments>` → `CreateProcessW`. `%COUNT%` expands to a 4-digit
  counter stored in `COUNT` at the volume root.
- The digest covers **only the executable** and is SHA-256 with a custom initial state
  (`72f4eae4 1c958ab6 db42f6ea 2d76ca8b 20af05d5 c60b27ac 4c5b9a1d 90db4acf`). Scripts and data files are not hashed.
- Files: `usb-autolaunch/README.md`, `firmware/analysis/autorun_analysis.md`, `usb-autolaunch/tools/autolaunch_digest.py`,
  `usb-autolaunch/tools/make_autolaunch.py`, `firmware/analysis/ssw_autolauncher_pointers.txt` (ARM instruction words).
- Separate from the update detector (`SSW_SWLMEDIADETECTOR.DLL`, which looks for `/Auto/EcuOrder.txt`).

## 2. Plugin loading (author's description, now corroborated on 12.x)

Uconnect LIVE scans `\Applications\UConnectApp\PROG` for `PLUG_*` directories, reads the protobuf descriptor
`PLUG_<name>.bin`, finds one `*app.dll` (or `*manager.dll`), `Assembly.LoadFrom`, `GetType`, `Activator.CreateInstance`
as a `UConnect.Utility.PlugIn.PlugIn`. The author found no plugin-level signature check.
The 12.00.24.01 binaries confirm the scan, the load sequence and the exception handling — see
[04](04-firmware-12.00.24.01-analysis.md) §6.

## 3. Windows CE APIs used by the plugin

All managed: `System.Net.Sockets`, `System.Threading`, `System.Drawing.Bitmap/Graphics`,
`Microsoft.WindowsCE.Forms.MessageWindow` (`VehicleTelemetry.cs:9,62`), file I/O to `\Hard Disk\…` (`PhoneMirrorApp.cs:612`).
One P/Invoke into the firmware's native `SDKVehicleAccess.dll`: `NativeReadDirectCanSignal` (`VehicleTelemetry.cs:761`).
Native processes are only the firmware's own `CMD.EXE` (installer) and `SSW_AUTOLAUNCHER`.

## 4. Framework and assemblies required

- .NET Compact Framework 3.5; compiled with the **.NET 2.0** `csc` (`v2.0.50727`) and `/nostdlib` (`build.ps1:21,88-97`).
- References (`build.ps1:69-86`): `GAC_MSCORLIB / SYSTEM / SYSTEM.CORE / SYSTEM.DRAWING / SYSTEM.WINDOWS.FORMS / MICROSOFT.WINDOWSCE.FORMS`
  `_V3_5_0_0`, `GAC_CONTINENTAL.GUI / CONFIGURATION / CONFIGURATIONLIBRARY / VEHICLEBUS_V1_0_0_0`, plus `UConnect.Utility`
  (identity in 13.00.78.01: 5.21.0.24663) extracted from `UConnectApp.CAB`.
- All of them come from the firmware; none are in the repo.

## 5. How the tile registers

`build.ps1:112-152` writes the descriptor as a protobuf list of `{key, value}` messages (field 1 = key varint, field 2 = string):

| Key | Value in the repo's plugin | Meaning (author's table; confirmed by comparison with 12.x descriptors) |
|---|---|---|
| 0 | `Phone Mirror` | name |
| 1 | `400100` | plugin / subscription ID |
| 2 | `True` | network access required |
| 3 / 4 | `\\ICONS\\PhoneMirror_Disabled.png` / `…PhoneMirror.png` | icons (50×50) |
| 6 | `APP` | plugin type |
| 7 | `PhoneMirrorApp.PhoneMirrorPlugin` | managed class |
| 8 | `D` | menu order |
| 9–11 | `33`,`150`,`243` | tile RGB |
| 12 | `\\ICONS\\PhoneMirror_MainImageDisabled.png` | disabled main image (101×101) |
| 101 / 102 | `Phone Mirror` | speech pronunciations |

Class contract: `PhoneMirrorApp.cs:24-117` — subclass `PlugIn`, 12 abstract members, static `OnLoadInfo()`.
UI: a `Continental.GUI.Widgets.Widget` drawn in `OnWidgetPaint(GraphicsContext)`; exit via
`OnApplicationCommunication(... CommunicationCode.Back ...)` and `ManageHardBack()` (`:72-81`).

## 6. Communication with the Android app

The unit sees the phone as `192.168.1.1` over the existing Bluetooth PCF/SLIP link. Video: RFB with Tight/JPEG to
`192.168.1.1:5900` (`PhoneMirrorApp.cs:218`); touch is sent back as RFB pointer events (`:493-515`). Telemetry:
HTTP POST to `192.168.1.1:80 /uconnect/vehicle-signals` (`VehicleTelemetry.cs:543,612`). Not needed for a minimal plugin.

## 7. Components specific to firmware 13.00.78.01

- `CMD.EXE` custom digest `8e075651…` (`build.ps1:205,212`) — **differs from 12.00.24.01** (see [05](05-compatibility-matrix.md)).
- `UConnect.Utility` 5.21.0.24663 (differs from 12.x: 5.18.2.21993).
- Plugin ID `400100` (collides with `PLUG_NavigatorManager` in 12.x).
- The signal catalogue and the check for CAN network `NetIdFgaClassB` (`VehicleTelemetry.cs:153`) — vehicle-specific, telemetry only.
- PCF/RFB protocol with the Android bridge, `SDKVehicleAccess` signal IDs.

## 8. Installation and recovery as documented

- `apps/headunit-wince/install-phone-mirror.cmd`: `md`/`copy` five files into
  `\Applications\UConnectApp\PROG\PLUG_PhoneMirrorApp\` (DLL, `.bin`, 3 PNGs), verify with `if not exist`, log to the USB stick,
  `del` the previous runtime log **on the USB stick**. No backup of anything, no uninstaller.
- README: "experimental… without warranty… could cause hangs, crashes… or an unusable unit; recovery is not guaranteed".
  "Do not try to recover by flashing individually reconstructed fragments."
- `docs/TROUBLESHOOTING.md`: only device tests validate touch, CAN and audio; no recovery section.
- `docs/VALIDATION.md`: end-to-end vehicle behaviour **"Not retested"** in the publication pass; Android build "Blocked".
- `firmware/analysis/spotify_headunit_feasibility.md:233-250`: even the author notes a missing prerequisite — a harmless
  internal-storage write probe — and says that if it fails, repacking the signed CAB would not work (SHA-1 + 128-byte signature).

## Assessment

The architecture is real and clearly described, and the plugin source is a usable template. Evidence of it working on hardware
is one author's report on one firmware (13.00.78.01). It is not independently replicated.
