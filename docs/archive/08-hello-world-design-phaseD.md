# Minimal Hello World plugin: design and dependencies

Goal: the smallest plugin that would prove custom managed code runs inside Uconnect LIVE on the original hardware. **Design only — nothing
has been compiled or run.** This is designed against the 12.x APIs; its validity for the Giulietta's 5.9.6 is UNKNOWN.

## What it must do (from the question list)

| Requirement | Mechanism (CONFIRMED to exist on 12.x unless noted) |
|---|---|
| Load via the existing plugin architecture | `PLUG_HelloApp\` with `PLUG_HelloApp.bin` descriptor and `HelloApp.dll` (name must match `*app.dll`); class derives from `UConnect.Utility.PlugIn.PlugIn` |
| Show a simple custom screen | a `Continental.GUI.Widgets.Widget` returned by `ApplicationWidget`; hand the UI over with `CommunicationEventArgs(AppCode, 1, null, null, 0, CommunicationCode.Forward, null)` as PhoneMirror does |
| Text and basic graphics | `Button.Text`; `GraphicsContext.FillRectangle`, `DrawLine`, `DrawString` (3 overloads), `DrawImage` in `OnWidgetPaint` |
| Respond to input | touch: `MouseDown/Up` and `Button.Click`; hard keys: `HardKeyDown/Up`; rotary knob: `KnobTurn` |
| Exit cleanly | a Close `Button` and `ManageHardBack()` → `OnApplicationCommunication(this, new CommunicationEventArgs(AppCode, CommunicationCode.Back, (PopupData)null))` |

Deliberately excluded: sockets, PCF, threads, telemetry, P/Invoke, `Continental.VehicleBus`, `SDKVehicleAccess` (no CAN access of any kind).

## Skeleton (from `PhoneMirrorApp.cs`, reduced; not compiled)

- `HelloPlugin : PlugIn` — overrides the 12 abstract members with empty bodies except `ApplicationWidget`, `GetInfo` (returns `new AppVisualInfo(new WidgetData(), AppCode)`),
  `InitOnHMIThread` (creates the widget on the HMI thread), `ManageHardBack` (calls the Back communication), `Start` (Forward handoff).
  `Init()` must stay trivial: no UI, no threads (the reference author's own `Init` "enters without creating UI controls").
- `HelloWidget : Widget` — fixed 400×240 `Size`, a `Button` ("Close", `ButtonStyles.FixedHeight44WithShadow`), `OnWidgetPaint` draws a rectangle and a string.
- `public static string OnLoadInfo() { return "HelloApp.HelloPlugin"; }` (same convention as `DeezerApp.DeezerPlugin`).

## Descriptor (`PLUG_HelloApp.bin`) fields

`0` Hello · `1` unique ID (**not** 400100 — NavigatorManager; not 300200/300100/100100/100200/200100/200200/200300 either) · `2` `False` ·
`3`/`4` `\\ICONS\\Hello_Disabled.png`/`\\ICONS\\Hello.png` · `6` `APP` · `7` `HelloApp.HelloPlugin` · `8` an unused menu letter (12.x use A,B,C,D,E,V,Z) ·
`9`–`11` RGB · `12` `\\ICONS\\Hello_MainImageDisabled.png` · `101`/`102` text. Encoder: same varint scheme as `build.ps1`
(a Python equivalent is a few lines; `tools/decode_desc.py` shows the format). Icons: two 50×50 PNGs, one 101×101 PNG.

Whether a plugin with network flag `False` is enabled without subscription/PCF is **likely** (EcoDrive/NavigatorManager use `False`) but unproven for a third-party tile.

## Build dependencies (exact)

| Need | Detail | Where from |
|---|---|---|
| C# compiler | .NET Framework 2.0 `csc.exe` (`v2.0.50727`), as `build.ps1` uses (`/noconfig /nostdlib+ /target:library`). Mono `mcs` is a possible alternative on Linux — **untested; not installed here**. | Windows PC with the .NET 2.0/3.5 framework |
| CF 3.5 reference assemblies | `GAC_MSCORLIB`, `GAC_SYSTEM`, `GAC_SYSTEM.CORE`, `GAC_SYSTEM.DRAWING`, `GAC_SYSTEM.WINDOWS.FORMS`, `GAC_MICROSOFT.WINDOWSCE.FORMS` (all `_V3_5_0_0`) | extracted from the firmware (12.x tree available locally) |
| Continental references | `Continental.GUI`, `Continental.Configuration`, `Continental.ConfigurationLibrary`, `Continental.VehicleBus` (1.0.0.0) — the last two/three may be unnecessary for Hello World | same |
| Uconnect reference | `UConnect.Utility.dll` — the version from the **target** firmware (5.18.2.21993 on 12.x; the Giulietta's is unknown) | `UConnectApp.CAB` |
| Descriptor + icons | generated | local |
| Deployment | USB AutoLaunch with the target firmware's `CMD.EXE` and **its** digest | target firmware helper (for the Giulietta: unknown) |

Nothing proprietary may be committed or published; references stay local.

## Off-device checks that are possible

1. Compile `HelloApp.dll` against the 12.x assemblies; the compiler checks every member and signature used (stronger than my name/arity check).
2. Read the resulting assembly with `tools/clr_meta.py`: its `AssemblyRef`s must resolve to assemblies that exist in the target GAC at those versions.
3. Compare the generated descriptor byte-for-byte in structure with the 12.x descriptors (`tools/decode_desc.py`).
4. A desktop stub harness could exercise paint/click logic with mock `Widget`/`GraphicsContext` (needs a Windows desktop or Mono + stubs). It cannot validate the Continental host.

## Verdict

Enough evidence exists to **design** it (members, descriptor, directory, exit path all confirmed on 12.x). It is **not** enough to promise it loads on the Giulietta.
