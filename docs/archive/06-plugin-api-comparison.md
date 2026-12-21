# Plugin API comparison: PhoneMirror source vs 12.00.24.01 assemblies

Method: a read-only ECMA-335 metadata reader (`tools/clr_meta.py`, `api_dump.py`, `sig_counts.py`) parses type, method, field and
signature-arity tables of the 12.x assemblies; the repository's `PhoneMirrorApp.cs` was read for the members it uses. **No assembly was
loaded or executed.** Limits: this checks names, visibility, abstractness and **parameter counts**, not full parameter types, return types,
generic details or runtime behaviour. A match here is **not proof the plugin runs on a head unit.**

Assemblies: `UConnect.Utility.dll 5.18.2.21993` (from `UConnectApp.CAB`), `GAC_CONTINENTAL.GUI_V1_0_0_0` (assembly `Continental.GUI 1.0.0.0`),
`GAC_CONTINENTAL.VEHICLEBUS_V1_0_0_0`, plus the CF 3.5 GAC files.

## PlugIn base class (`UConnect.Utility.PlugIn.PlugIn`, abstract)

Abstract members in 12.x (12): `OnMsgReceived` (protected), `get_ApplicationWidget`, `UpdateLanguage`, `ApplicationGoTo(1)`, `GetInfo`,
`ApplicationExit`, `UpdateStarted`, `UpdateFinished`, `ManageHardBack`, `PopupResponse(2)`, `StartOperations`, `InitOnHMIThread`.
Virtual (optional): `Init`, `Start`, `Stop`, `ReInit`, `StartReason`, `Dispose(bool)`, `IsAppInFocus`, `OnApplicationCommunication(2)`, others.

| PhoneMirror override | In 12.x | Note |
|---|---|---|
| `ApplicationWidget { get }` | yes, abstract | |
| `IsAppInFocus { get; set }` | yes, virtual | |
| `Init`, `Start`, `Stop`, `ReInit` | yes, virtual | |
| `ManageHardBack`, `ApplicationExit`, `ApplicationGoTo(int)` | yes, abstract | |
| `GetInfo`, `InitOnHMIThread`, `PopupResponse(int,int)` | yes, abstract | |
| `UpdateStarted`, `UpdateFinished`, `StartOperations`, `UpdateLanguage` | yes, abstract | |
| `OnMsgReceived(object, MsgEventArgs)` | yes, abstract, protected | |
| `Dispose(bool)` | yes, protected virtual | |
| static `OnLoadInfo()` | by convention (e.g. `DeezerApp.DeezerPlugin`) | not a base-class member |

Result: **every abstract member of the 12.x `PlugIn` is overridden by `PhoneMirrorPlugin`; every override exists in 12.x.** Missing: none. Changed: none seen at name/arity level.

## Supporting types

| Used by PhoneMirror | 12.x |
|---|---|
| `CommunicationEventArgs(…7 args…)` and `(AppCode, CommunicationCode, PopupData)` | 4 constructors with 7, 3, 3, 4 parameters — arity present (exact types unchecked) |
| `CommunicationCode.Forward`, `.Back` | present (enum has 16 members incl. `ShowPopup`, `UpdatePopup`, `JumpHomeAndForward`, `UpdateVisualData`, …) |
| `HardBackIsManagedByApp` | property present |
| `AppVisualInfo(WidgetData, int)`, `WidgetData()` | present (2 constructors on `AppVisualInfo`) |
| `PopupData`, `MsgEventArgs`, `ImageResource` | present |

## Widget / Button / graphics (`Continental.GUI`)

| Used by PhoneMirror | 12.x |
|---|---|
| `Widget` (derives from `System.Windows.Forms.Control`), `Size`, `Location`, `BackColor`, `Controls`, `Invoke`, `BeginInvoke`, mouse events | yes (inherited from `Control`) |
| `Widget.OnWidgetPaint(GraphicsContext)` (protected virtual) | yes, 1 parameter |
| `Widget.InvalidateWidget(bool)` | yes (overloads with 0, 1, 1 parameters) |
| `Button`, `Button.Text`, `Button.ButtonStyle`, `Click` | yes; `ButtonStyles.FixedHeight44WithShadow` present among 13 values |
| `GraphicsContext.DrawImage(image, Rectangle, Rectangle, GraphicsUnit)` | `DrawImage` overloads with 2–8 parameters, including 4 |
| `GraphicsContext.FillRectangle(Color, Rectangle)` | `FillRectangle` with 2 and 5 parameters |
| `GraphicsContext.DrawString` | **present** (4, 5 and 6 parameter overloads) — text drawing is available |
| Hardware input | `Widget.KnobTurn`, `HardKeyDown`, `HardKeyUp`, `MouseLongDown/Up/Hold` events present |

## Plugin descriptor

Protobuf list of messages, each `0x0A <len> { 0x08 <key varint> 0x12 <len> <utf-8 value> }`. 12.x descriptors decode with the same
key set as `build.ps1` writes (keys 0–4, 6–12, 101, 102). Differences: `FacebookApp` has no 101/102 pair; `NavigatorManager` has only keys 0,1,2,6.
Decoder: `tools/decode_desc.py`.

## Required framework assemblies and native dependencies

- Managed (12.x GAC, all present): `mscorlib`, `System`, `System.Core`, `System.Drawing`, `System.Windows.Forms`, `Microsoft.WindowsCE.Forms` (3.5.0.0);
  `Continental.GUI`, `Continental.Configuration`, `Continental.ConfigurationLibrary`, `Continental.VehicleBus` (1.0.0.0); `UConnect.Utility` (5.18.2.21993).
- Native: only for telemetry (`SDKVehicleAccess.dll`); the display plugin needs none. Sockets/PCF assemblies (`Continental.Communication.SDKPCFApp`) exist but are not needed for a minimal plugin.

## Uncertain

- Exact parameter and return types of every call above.
- Behavioural contracts (call order, threading: UI must be created on the HMI thread; the author's `Init` creates no controls).
- Whether `Continental.Configuration*`/`VehicleBus` are needed to compile a minimal plugin (PhoneMirror references them; a Hello World might not).
- Everything on the Giulietta's own Uconnect LIVE 5.9.6 build.
