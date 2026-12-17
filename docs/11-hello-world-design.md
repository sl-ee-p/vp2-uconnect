# Hello World plugin: design (Phase E, Task 3)

Supersedes the Phase D sketch (`archive/08-hello-world-design-phaseD.md`). **Design and source. Phase F (2026-12-17): compiled off-device with Mono `mcs` 6.12 (clean, 0 warnings, `HelloApp.dll` SHA-256 `17aeba95…47af`; see [12](12-build-environment.md) §8). Not compiled with Microsoft `csc`, and not run, installed or
deployed anywhere.** Development target: the 12.00.24.01 host (`UConnect.Utility 5.18.2.21993`, `Continental.GUI 1.0.0.0`, CF 3.5). Whether the Giulietta's 5.9.6 host
loads it is **UNKNOWN** ([10](10-host-version-compatibility.md)).

The source was written from decoded API signatures, not from the PhoneMirror source (which drags in sockets, telemetry and P/Invoke).

## 1. Scope (and explicit exclusions)

Does only: register as a plugin → show a 400×240 screen with a text label and a tap counter → react to a touch on a "Tap" button → exit through the
documented lifecycle ("Close" button and hard Back).
Does **not** use: CAN, `Continental.VehicleBus`, `SDKVehicleAccess`, sockets, threads, Bluetooth, PCF, Android communication, P/Invoke, file I/O, firmware modification.
`Init()` creates no UI (UI is created on the HMI thread in `InitOnHMIThread`/`Start`).

Files: `src/HelloApp/HelloApp.cs` (152 lines, SHA-256 `1d30e767bebeac3b833195be5147d74d4fc7ee4eb2d0fd2d957d0ab443895038`),
`tools/make_hello_assets.py` (descriptor + icons generator, SHA-256 `8b52f389…756a`).

## 2. Identity and descriptor

| Field (key) | Value | Why |
|---|---|---|
| Name (0) | `Hello` | label |
| **Plugin ID (1)** | **`990100`** | See §2.1 |
| Network required (2) | `False` | `HandleSubscriptionForAlwaysAvailableApps` activates plugins with this flag false without a subscription; EcoDrive and NavigatorManager use it |
| Icons (3, 4) | `\\ICONS\\Hello_Disabled.png`, `\\ICONS\\Hello.png` | factory escaping (double backslashes, as stored) |
| Type (6) | `APP` | |
| Managed class (7) | `HelloApp.HelloPlugin` | `Activator` target; must match the C# namespace/class |
| Menu order (8) | `F` | factory plugins use A, B, C, D, E, V, Z |
| Tile RGB (9–11) | 255, 140, 0 | |
| Disabled main image (12) | `\\ICONS\\Hello_MainImageDisabled.png` | |
| Pronunciation (101, 102) | `Hello`, `Hello` | mirrors the fullest factory descriptor (Deezer) |

Format check: the generator re-encodes the **decoded fields of all 8 factory descriptors** (`PLUG_DeezerApp`, `EcoDriveApp`, `FacebookApp`, `MyCarApp`,
`NavigatorManager`, `ReutersApp`, `TuneInApp`, `TwitterApp`) and reproduces each one **byte-for-byte** (225, 252, 197, 227, 60, 236, 234, 249 bytes). Key 0 is omitted
(protobuf default) exactly as the factory files do — the reference project writes `08 00`, which differs but decodes the same.

Generated assets (`build/PLUG_HelloApp/`, own data only, nothing proprietary):

| File | Bytes | SHA-256 |
|---|---:|---|
| `PLUG_HelloApp.bin` | 220 | `e7940cd52049252e7bb2eb3f49576f66c7ea29d358343e5826a6170b314eb835` |
| `ICONS/Hello.png` (50×50 RGBA) | 185 | `c49159ea841b0183dfb1a625a17a75c7a3851d2460328c908a62e6e6cec75f09` |
| `ICONS/Hello_Disabled.png` (50×50 RGBA) | 188 | `40601a2e5a6e468307f82bc8f4c6ceb06b6748791eefe4bd70eed2135a2cf757` |
| `ICONS/Hello_MainImageDisabled.png` (101×101 RGBA) | 318 | `09a402d366af423f39e5c6908e9871f36d8049e5812d0ab0045fb356c8bdc207` |

PNG type/size match the factory icons (8-bit RGBA, non-interlaced, 50/50/101). Required layout on the unit would be
`\Applications\UConnectApp\PROG\PLUG_HelloApp\{HelloApp.dll, PLUG_HelloApp.bin, ICONS\…}` — **not created; for later decisions only.**
The DLL name must end in `app.dll` (discovery pattern `*app.dll`).

### 2.1 Why 990100

Observed identifiers in the 12.x host (CONFIRMED by scanning installed descriptors and every round 6-digit integer constant (multiples of 100) in the 12.x managed host, library and plugin code):

- installed plugins: 100100, 100200, 200100, 200200, 200300, 300100, 300200, **400100 (NavigatorManager)**;
- compiled catalogue (`CataloguePlugins..ctor`): the same plus **300400, 300600**;
- other host constants: **900100** (`UConnectAppConfiguration.LoadConfigSerializedInfo`; purpose not determined — avoided), plus unrelated numbers (102400, 120000, 180000, 200000, 300000).

`990100` appears in none of these, and not as ASCII, UTF-16 or int32 anywhere in the 12.x tree. **Unverified risk:** the 12.x host never calls the catalogue filter, but a 5.9.6 host might.
Fallback if a later test shows a catalogue filter: use a catalogued-but-uninstalled ID (300400 or 300600) — decide only with evidence.

## 3. Behaviour

- `Start()` → creates the widget, then `OnApplicationCommunication(this, new CommunicationEventArgs(AppCode, 1, null, null, 0, CommunicationCode.Forward, null))` with `HardBackIsManagedByApp = true` (argument meanings copied from the factory call pattern; **semantics of `1` and `0` unverified**).
- Screen: dark background; "Hello from a custom plugin" (`ContiFontTypes.Fonts.FONT_26R`); "Taps: n" (`FONT_24R`, orange); two `Button`s (`FixedHeight44WithShadow`).
- Input: touch on **Tap** increments the counter and calls `InvalidateWidget()`; touch on **Close** or the hard **Back** key → `OnApplicationCommunication(..., CommunicationCode.Back, (PopupData)null)`.
- Not used: knob/hard-key events (available: `KnobTurn`, `HardKeyDown/Up`), long-press.

## 4. Minimum references and assets

| Assembly (12.x file) | Needed because | SHA-256 | Class |
|---|---|---|---|
| `GAC_MSCORLIB_V3_5_0_0…` (938,160 B) | core types; compile with `/nostdlib` | `f7a34c45…6340d` | required |
| `GAC_SYSTEM_V3_5_0_0…` (526,504 B) | `Component` base of `Control` | `08d89956…95c33` | required (base-class chain) |
| `GAC_SYSTEM.DRAWING_V3_5_0_0…` (60,960 B) | `Color`, `Size`, `Point`, `Rectangle`, `RectangleF` in signatures | `530273fb…82d4a` | required |
| `GAC_SYSTEM.WINDOWS.FORMS_V3_5_0_0…` (280,112 B) | `Control`, `Control.Click`, `Controls.Add` | `c8cb3baf…54ae2` | required |
| `GAC_MICROSOFT.WINDOWSCE.FORMS_V3_5_0_0…` (34,360 B) | `MsgEventArgs` (override of `OnMsgReceived`) exposes `Microsoft.WindowsCE.Forms.Message` | `7ac3a624…37f23` | required |
| `GAC_CONTINENTAL.GUI_V1_0_0_0…` (2,273,280 B) | `Widget`, `Button`, `ButtonStyles`, `GraphicsContext`, `ContiFontTypes`, `ImageResource` | `495515ed…7db26` | required |
| `UConnect.Utility.dll 5.18.2.21993` (247,296 B, from `UConnectApp.CAB`) | `PlugIn`, `CommunicationEventArgs`, `AppVisualInfo`, `WidgetData`, `PopupData`, `MsgEventArgs`, `CommunicationCode` | `895acf51…b64d` | required |
| `GAC_CONTINENTAL.CONFIGURATIONLIBRARY_V1_0_0_0…` (15,360 B) | `PlugIn` has a protected field of type `Continental.Configuration.IUserSettings` (defined here) | `170e2d41…ef4639` | defensive; may be unnecessary |

Derivation: the assembly scopes of every non-private signature of `PlugIn`, `CommunicationEventArgs`, `AppVisualInfo`, `WidgetData`, `MsgEventArgs`, `Widget`, `Button` and `GraphicsContext`
resolve only to `mscorlib`, `System.Drawing`, `System.Windows.Forms`, `Microsoft.WindowsCE.Forms`, `Continental.GUI`, `UConnect.Utility` (+ `System` through the `Control` base chain).
**Not needed** by this plugin: `System.Core` (no `Action<>`/LINQ), `Continental.Configuration`, `Continental.VehicleBus`, `SDKVehicleAccess`, `Continental.Audio`, `Continental.General.Logger`, any `Communication.*`.
This minimal set is **derived by inspection, not compiler-verified**: the C# compiler may demand a further assembly (typically CS0012); then add exactly the one it names.
All reference files stay local; none is copied into this project.

Assets: three PNGs (§2), one descriptor. No resources DLLs, no WAV file (the reference plugin ships without one).

## 5. Hand-made signature check (all against 12.x metadata)

| Source construct | Decoded 12.x signature | Verdict |
|---|---|---|
| `override Widget ApplicationWidget { get }` | `abstract public Continental.GUI.Widgets.Widget get_ApplicationWidget()` | OK |
| `override void UpdateLanguage()`, `ApplicationExit()`, `StartOperations()`, `InitOnHMIThread()`, `ManageHardBack()` | abstract public void, no parameters | OK |
| `override void ApplicationGoTo(int)` / `PopupResponse(int,int)` | abstract public void (int) / (int,int) | OK |
| `override AppVisualInfo GetInfo()` | abstract public `AppVisualInfo` GetInfo() | OK |
| `override bool UpdateStarted()` / `UpdateFinished()` | abstract public bool | OK |
| `protected override void OnMsgReceived(object, MsgEventArgs)` | abstract protected void (object, `UConnect.Utility.PlugIn.MsgEventArgs`) | OK |
| `override bool IsAppInFocus { get; set; }` | virtual public bool get/set | OK |
| `override Init/Start/Stop/ReInit` | virtual public void () | OK |
| `protected override void Dispose(bool)` | virtual protected void (bool) | OK |
| `new AppVisualInfo(new WidgetData(), AppCode)` | `.ctor(WidgetData, uint)`; `AppCode` is `uint` | OK |
| `new CommunicationEventArgs(AppCode, 1, (ImageResource)null, null, 0, Forward, null)` | `.ctor(uint, int, ImageResource, ImageResource, int, CommunicationCode, object)` | OK |
| `new CommunicationEventArgs(AppCode, Back, (PopupData)null)` | `.ctor(uint, CommunicationCode, PopupData)` (and an `object` overload; the cast selects `PopupData`) | OK |
| `args.HardBackIsManagedByApp = true` | public set (bool) | OK |
| `OnApplicationCommunication(this, args)` | virtual public void (object, `CommunicationEventArgs`) | OK |
| `class HelloWidget : Widget`; `base()` | public non-abstract `Widget()` | OK |
| `protected override void OnWidgetPaint(GraphicsContext)` | virtual protected void (`GraphicsContext`) | OK |
| `InvalidateWidget()` | public void () | OK |
| `new CButton()`, `.Text = "…"`, `.ButtonStyle = ButtonStyles.FixedHeight44WithShadow` | `Button()`; virtual set_Text(string); set_ButtonStyle(`ButtonStyles`); enum value present | OK |
| `Size`, `Location`, `BackColor`, `Width`, `Height`, `Controls.Add(Control)`, `Click +=` | `Control` in CE `System.Windows.Forms`: set_Size(Size), set_Location(Point), virtual set_BackColor(Color), get_Width/Height, `ControlCollection.Add(Control)`, `add_Click(EventHandler)` | OK |
| `gfx.FillRectangle(Color, Rectangle)` | public (Color, Rectangle) | OK |
| `gfx.DrawString(string, ContiFontTypes.Fonts, Color, RectangleF)` | public (string, `Fonts`, Color, RectangleF); `ContiFontTypes` is public, `Fonts` is a nested public enum with `FONT_24R`, `FONT_26R` | OK (an earlier draft used `global::Fonts`, which was wrong: the enum is nested) |
| `Color.FromArgb(int,int,int)`, `Color.White/Black`, `new Point/Size/Rectangle/RectangleF(…)` | present in CE `System.Drawing` | OK |
| `using` set | no name collisions between `System.Drawing` and the imported Continental/UConnect namespaces for `Color/Size/Point/Rectangle/RectangleF/EventHandler/EventArgs`; `PlugIn` resolves to the class via `using UConnect.Utility.PlugIn` | OK |
| `[assembly: AssemblyTitle/AssemblyVersion]` | `System.Reflection` attributes in `mscorlib` | not decoded (standard) |

This is stronger than the Phase D arity check but is still **not a compiler**: generics, overload resolution, accessibility corner cases and definite-assignment rules were checked by reading only.

## 5b. Phase F corrections and results

- `MsgEventArgs` is a **top-level** type `UConnect.Utility.PlugIn.MsgEventArgs`; §5's "`UConnect.Utility.PlugIn.MsgEventArgs`" is right, the shorthand "`PlugIn.MsgEventArgs`" in docs 06/10 is not. No source change.
- The font enum is confirmed nested (`ContiFontTypes.Fonts`) by metadata *and* in the compiled DLL. The §5 table row stands.
- `Continental.ConfigurationLibrary` (§4 "defensive") was **not needed** by `mcs`; it remains in the reference list pending a `csc` check.
- Result: source compiles unchanged with `mcs`; the DLL has no P/Invoke and references only GUI, UConnect.Utility, System, mscorlib, System.Drawing, System.Windows.Forms; runtime string `v2.0.50727`. Enum values are compiled in as constants (host-version risk, [12](12-build-environment.md) §8.5).
- Open question 1 below is therefore **partly answered** (compiles with `mcs`; `csc` untested).

## 5c. Phase G: constants and host-version vulnerabilities (static, 2026-12-17)

Constants: the five host enum values compiled into `HelloApp.dll` all equal the 12.x values (`Forward`=0, `Back`=1, `FONT_24R`=7, `FONT_26R`=8, `FixedHeight44WithShadow`=2; table and IL sites in [12](12-build-environment.md) §9.1). The `ToString` idiom divergence and the factory comparison are in §9.3 there.

Assumptions most exposed to a 5.9.6 vs 5.18.2 gap (none checkable from the evidence in hand; ranked by how badly each would fail):

| # | Assumption baked into the plugin | Why exposed | Status |
|---|---|---|---|
| 1 | Reference `UConnect.Utility 5.18.2.21993` (exact version pin) | Every factory plugin is likewise pinned to its own host build; the reference project's plugin was built against `5.21.0.24663`, the 13.x host's value. No known working case has a plugin built against a *different* host version. CF assembly-binding behaviour for a version mismatch is UNKNOWN. A 5.9.6 host would carry a different `UConnect.Utility` version. | **UNKNOWN, potentially fatal** |
| 2 | The `PlugIn` contract (12 abstract members, plus `OnApplicationCommunication`, `AppCode`, `IsAppInFocus`, `Init/Start/Stop/ReInit`) | The 5.4.1 `UConnect.Utility` has no `PlugIn` type, so the point where the contract appeared and any changes up to 5.18.2 are unknown. A missing/extra abstract member, or a changed signature, fails type load or the call. | UNKNOWN |
| 3 | `CommunicationEventArgs` 7-arg ctor with `WhereinApp=1`, `AppLevel=0`, `Forward`; 3-arg ctor with `Back`; `HardBackIsManagedByApp` | Argument meanings copied from the factory pattern, not understood; the enum numbers are baked into the DLL. | UNKNOWN |
| 4 | `Widget`/`Button`/`GraphicsContext` API (`OnWidgetPaint`, `InvalidateWidget`, `DrawString(string, Fonts, Color, RectangleF)`, `FillRectangle`) and `ButtonStyles.FixedHeight44WithShadow`=2, `FONT_24R`=7, `FONT_26R`=8 | `Continental.GUI` is version `1.0.0.0` in both eras, which says nothing about its content; the enum ordering (e.g. `FONT_24B`=6 before `FONT_24R`=7) could change when fonts are added. Wrong numbers would not fail loudly: the wrong font/style would be used or an invalid value passed. | UNKNOWN |
| 5 | Descriptor layout, `PLUG_*` discovery, `*app.dll`, key 7 class, ID 990100, network flag `False` | 5.9.6 may use another discovery scheme or apply a catalogue filter ([10](10-host-version-compatibility.md)). | UNKNOWN |
| 6 | CF 3.5 and the `constrained.` prefix on `Int32` | Update Manager 5.4.1 (INFERRED CF 3.5); JIT acceptance for this IL form untested ([12](12-build-environment.md) §9.3). | UNKNOWN |
| 7 | Writable plugin directory, recovery | Unchanged from [07](07-risk-and-recovery.md). | UNKNOWN |

None of these is made more likely by the 12.x build working; the working 12.x build would not itself have been run.

## 6. Open questions that a compile or a device test would answer

1. Does the CE reference set compile cleanly with the 2.0 compiler (§4, [12](12-build-environment.md))?
2. Is `OnLoadInfo()` required (the 12.x host's load path does not call it)?
3. Is `Start()`'s Forward handoff the right way to show a screen at 5.9.6; what do `WhereinApp = 1` and `AppLevel = 0` mean?
4. Does a plugin with network flag `False` appear without a subscription on the unit (12.x logic says yes; 5.9.6 unknown)?
5. Is `990100` accepted (catalogue filter on or off at 5.9.6)?
