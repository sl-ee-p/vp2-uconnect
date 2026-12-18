# 41 — Firmware compatibility for projection (12.x baseline vs 13.x)

Development baseline: **12.00.24.01** (DEVICE: owner's engineering menu). Doc 05 holds the full 11.02/12.x/13.x matrix (now historical for the
11.02 column). This doc covers only the projection-relevant subsystems. Legend: doc 34 §0.

**Limit:** only 12.x binaries exist locally. 13.x is known **only** from the reference repo (`13.00.78.01`, MiTo, its build script, source and
notes; no binaries, doc 14 Phase N). Every 13.x cell below is REP.

| Subsystem | 12.00.24.01 | 13.x (13.00.78.01, REP) | Effect on projection |
|---|---|---|---|
| Plugin loader | `PLUG_*`, `LoadFrom`, no signature check (STATIC) | same (author's summary) | none; plugins built for 12.x must reference 12.x assemblies |
| `UConnect.Utility` | 5.18.2.21993 (pinned by every factory plugin) | 5.21.0.24663 | **a plugin built for one does not bind to the other unchanged** (exact version reference; CF binding policy INF). Build per target |
| Plugin ID 400100 | taken (NavigatorManager) | used by the reference's Phone Mirror | reference descriptor unusable on 12.x as is |
| AutoLauncher / `CMD.EXE` digest | `d00e2ff5…` | `8e075651…` | reference `Autolaunch.txt` fails on 12.x (doc 05 B) |
| Runtime libraries | CF 3.5 GAC set (doc 34 §2) | CF 3.5 same names in `build.ps1` | match at name level |
| Graphics (`Continental.GUI`) | `GraphicsContext`, `Widget`, `ImageLoader` (STATIC) | same API used by `PhoneMirrorApp.cs` | match at API level (12.x signatures checked against the reference's calls in doc 06) |
| Image decode | CE Imaging JPEG/PNG; `ImageGetter` shipped | JPEG tiles decoded into `Bitmap` | match at API level; speed UNK on both |
| Bluetooth stack | CE 6 BTH*, CSR over H4 UART (460,800/921,600) | not published | nothing indicates 13.x is faster; same hardware (INF) |
| PCF | GUID, gateway, `/app/properties`, `x-pcf-*` (STATIC) | same (REP) | phone endpoint plausibly common (INF) |
| Raw TCP from plugin | no shipped user (STATIC) | used (`TcpClient` to :5900) | works on 13.x per author; on 12.x UNK |
| Lifecycle | `StartOperations`/`Stop`/`ReInit` callers as doc 17 | not published | UNK difference |
| Media services | `Continental.Media(.Streaming)`, `UConnect.AudioService` | not used by the reference's mirror | not needed |
| Vehicle signals | `VehicleBus` (read + write API) | reference P/Invokes `SDKVehicleAccess` | not needed for projection; reads only if ever |

## Upgrade question

There is **no evidence that 13.x gives projection anything 12.x lacks**: the same graphics API, the same PCF conventions, and (INF) the same
Bluetooth hardware. The reference's success on 13.x is one unreplicated report, and copying it would still require rebuilding for the unit's
`UConnect.Utility`. The 11.02 → 13.x path needs an intermediate 13.00.57.05 per forum reports (doc 15), and recovery is unproven (doc 29).
**Recommendation: stay on 12.00.24.01. No upgrade.** Revisit only if a 12.x device test fails in a way that a specific 13.x component is shown
to fix.
