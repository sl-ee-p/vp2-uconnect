# Phase R: phone-to-VP2 transport for a lightweight navigation display (2026-12-17)

Research and design only. Sources: the extracted 12.00.24.01 tree (static: managed assemblies, native-binary strings, registry-import files), the local clone of `moppeeer/enhance-uconnect-5` (read only; **AGPL-3.0**, so nothing from it is copied here), and my earlier docs. No web access, no device contact, no installation, no CAN interaction, nothing downloaded, `HelloApp.cs` untouched. The unit's own LIVE 5.9.6 host is **unanalysed**; every statement is about 12.x unless marked.

**Evidence labels:** **PKG** = confirmed in the 12.x package (file contents); **SHIPPED** = exercised by shipped 12.x code (a caller exists); **REP-13** = reported only for the 13.x reference; **INF** = inferred; **UNK** = unknown.

> **Bottom line.** The 12.x host already uses a phone-provided IP link for its own web services, and the plugin API exposes it: shipped plugins call public `UConnect.Utility` classes that make **HTTP requests through the phone at 192.168.1.1** (`BasicPcfConnection`: Deezer, TuneIn, Reuters, Twitter, Facebook; `JsonRequest`: Facebook; `FileUploader`: EcoDrive, MyCar; `ConnectionManager`: most). A plugin that polls the phone over that same mechanism is therefore the best-supported way to receive navigation data. The heavy part is on the phone (an RFCOMM + SLIP + minimal TCP/HTTP endpoint), and nothing here has been run on a unit. **GO for off-device prototype work (protocol, phone simulator, portable core, mock-ups); NOT YET for anything that touches the unit.**

## 1. What PCF is in 12.x (Part 1)

| # | Question | Finding | Label |
|---|---|---|---|
| 1 | What is PCF? | A native **connection manager / policy engine** that brings up an IP link to a paired phone, plus a managed wrapper. The package's protocol name for the EU iAP route is `com.nuance.pcf.fiat.eu.v1`. The expansion of "PCF" is not stated in the files I read. | PKG |
| 2 | Implementing assemblies/classes | Native: `CVTOPCF.EXE`, `CVTOPCFCONNMGR.DLL` (`CPCFConnectionManager`, `CPCFPolicyEngine`), front-end `cvtoPCFConnMgrFE.dll`, RAS dialler `CSPAUTORAS.DLL`. Managed: `Continental.Communication.SDKPCFApp` (`IPCFClient`: `RegisterApplication`, `Connect`, `Disconnect`, `PCFLinkState`; P/Invokes `registerToPCF`, `connectToPCF`, `getConnectedDevice`, `getLinkState`), `UConnect.Utility.ConnectionManager`, `BasicPcfConnection`, `JsonRequest`, `FileUploader`. | PKG |
| 3 | Who initialises/owns it | `ConnectionManager.Init` (host): `IPCFClient.RegisterApplication` → `CSDKBTApp.RegisterApplication` → `CSDKPhoneApp.RegisterApplication` → `IPCFClient.Connect`, then reads `TrustedPhoneDeviceList` and `PCFLinkState`. The native policy engine auto-connects and retries (`startAutoConnect`, `autoConnectRetry`). | SHIPPED (managed order); PKG (native strings) |
| 4 | Transport | Bluetooth-based for Android as reported; the 12.x package shows three driver variants. **Type 1** (`RegPCFDriverType1.REG`): protocol `com.nuance.pcf.fiat.eu.v1`, link GUID `{2AA1B750-4346-420E-80CF-8F38CE1AD163}`; **Type 2**: protocol `com.airbiquity.mip`, a different GUID, `AppName com.fca.uconnect`, gateway 192.168.0.3. The native policy engine names three device kinds: `WIAP`, `IAP`, `BT_HFP`. A RAS (dial-up) component exists and logs "cannot dial data when no phone connected / while in voice call". Which variant a given EU unit uses is not stated in the files. | PKG; the choice for your unit INF (type 1 = EU) |
| 5 | Addressing/ports/protocols | Type 1: destination network `192.168.1.0`, gateway **`192.168.1.1`**, RAS address bytes decode to **`192.168.1.2`** (INF: `RasIpA..D` = 2,1,0xA8,0xC0, i.e. 192.168.1.2 read in reverse). HTTP to `http://192.168.1.1/app/properties?...` and HTTP through `192.168.1.1` as proxy (default port, INF 80). Reference adds RFCOMM server, SLIP framing, TCP 80 and 5900. | PKG (addresses, GUID); SHIPPED (HTTP); REP-13 (SLIP/RFCOMM details, port 5900) |
| 6 | Server / client | Unit = client. The host fetches the phone's "service handler" (`/app/properties?network_type=…&access_token=…&expiration_date=…&current_date=…&user_name=…&fiat_id=…&environment=PROD`, also `gps=1` and `lock_superapp=…`) and sets `WebProxy("192.168.1.1")` with headers `x-pcf-ssl: true` and reads `x-pcf-code`. The phone side is therefore the HTTP server/proxy. I found **no listener or accept call** on the unit side in shipped code, so phone-initiated connections to the unit are UNK. | SHIPPED |
| 7 | Public API to plugins? | **Yes, by use:** `UConnect.Utility.BasicPcfConnection`, `JsonRequest`, `FileUploader`, `ConnectionManager` and `ConnectionStatus` are public classes referenced by the shipped plugins (Deezer, TuneIn, Facebook, Reuters, Twitter, MyCar, EcoDrive, NavigatorManager). No documentation exists; usage is by inspection. | SHIPPED |
| 8 | Can a plugin open its own connection through it? | Shipped plugins open **their own HTTP requests** via `BasicPcfConnection`/`JsonRequest` (fixed 192.168.1.1 proxy, `x-pcf-ssl`, timeouts). Using the same classes for a different URL on 192.168.1.1 is **INF** (same code path). Raw `TcpClient` to 192.168.1.1 is not used by any shipped plugin; the reference does it (REP-13). | SHIPPED (HTTP) / REP-13 (raw TCP) |
| 9 | Exclusive host ownership? | **Not exclusive.** `ConnectionManager` polls the service handler continuously while plugins issue their own requests concurrently. Host-side extras: it can ask the phone to lock its super-app (`lock_superapp`), sends LOGOUT on PCF loss, and shows popups (`PCFNotConnectedStandard`, `BTDeviceNotPairedStandard`, "No PCF", "No BT"). | SHIPPED |
| 10 | Disconnect / reconnect | Native `WM_PCF_LINK_DEVICE_CONNECT/DISCONNECT` → managed `ConnectionManager.MsgReceived`: "PCF: CONNECTED" starts monitoring, "PCF: DISCONNECTED" → `HandlePcfOff` (LOGOUT, reset to long wait). Public events `PcfChanged`, `BluetoothChanged`; `ConnectionStatus.IsPcfConnected`. The native policy engine retries automatically. The RAS layer refuses data while a **voice call** is active, so the link can drop during calls (INF). | SHIPPED / PKG; effect on a plugin's open request UNK |

**New fact that corrects doc 18:** the shipped position path is `GpsManager.GetLocation`: it first reads the **device GPS** (`Position.GetInstance().CurrentPosition`) and, when that is not valid, asks the **phone** (`ConnectionManager.GetGpsPosition` → HTTP `...?gps=1`, responses `NO_GPS`/`GPS_ERROR` or "lat,lon"). So the Facebook plugin's location is **not** evidence that the unit has a GPS receiver; the design explicitly handles its absence by using the phone. (SHIPPED)

## 2. Architecture

```
 Android phone (owns GPS, maps, routing, search, voice)          VP2 head unit (12.x host, Uconnect LIVE)
 ┌───────────────────────────────────────────┐                  ┌──────────────────────────────────────────────┐
 │ Navigation app (any)                        │                  │ native: CVTOPCF / PCFConnMgr / RAS            │
 │   │ route/manoeuvre/ETA                      │                  │   (policy engine, auto-connect, link events)  │
 │   ▼                                          │                  │            ▲ link state / HTTP via 192.168.1.1 │
 │ NavLink service (new, ours)                  │                  │ Uconnect LIVE host (managed, CF 3.5)          │
 │   JSON state ← seq, age, ...                 │                  │   ConnectionManager (owns link, polls         │
 │ PCF endpoint (new, ours)                     │◄─ Bluetooth ─────┤     /app/properties; PcfChanged events)       │
 │   RFCOMM server (UUID 2AA1B750-…)            │   RFCOMM + SLIP  │   NavLink plugin (new, ours)                  │
 │   SLIP ⇄ minimal IPv4/TCP ⇄ HTTP on          │   (virtual IP    │     BasicPcfConnection GET /navlink/v1/...   │
 │   virtual 192.168.1.1:80                     │    192.168.1.x)  │     portable core: parser, staleness, state   │
 │ Voice guidance → phone audio (A2DP/HFP)      │                  │     UI: Continental.GUI widget (400×240)      │
 └───────────────────────────────────────────┘                  └──────────────────────────────────────────────┘
 Audio path for voice is NOT through the plugin (phone's own Bluetooth audio to the unit); the plugin never touches audio, radio, phone or vehicle APIs.
```

## 3. Component and API inventory

| Component | Role | Label |
|---|---|---|
| `CVTOPCF.EXE`, `CVTOPCFCONNMGR.DLL`, `cvtoPCFConnMgrFE.dll`, `CSPAUTORAS.DLL` | native link manager / policy / RAS | PKG |
| `RegPCFDriverType{0,1,2}.REG` | link GUID, addresses, protocol names | PKG |
| `Continental.Communication.SDKPCFApp.IPCFClient` | managed wrapper (register/connect/state) | SHIPPED (host) |
| `UConnect.Utility.ConnectionManager` / `ConnectionStatus` | link owner, service-handler polling, `PcfChanged`/`BluetoothChanged` events | SHIPPED |
| `UConnect.Utility.BasicPcfConnection`, `JsonRequest`, `FileUploader` | HTTP through 192.168.1.1 with `x-pcf-ssl`/`x-pcf-code` | SHIPPED (plugins) |
| `UConnect.Utility.GpsManager` / `GpsPosition` | device GPS, else phone GPS via `gps=1` | SHIPPED |
| `Continental.GUI.Widget/GraphicsContext/Button`; fonts `FONT_14R…FONT_118R` | UI | SHIPPED |
| `Newtonsoft.Json.Compact.dll`, `protobuf-net.dll` in `PROG` | optional parsers, in the plugin folder's parent | PKG (present); plugin binding INF |
| `IVehicleFunctions.GetCarInMotionState` | read-only car-in-motion | SHIPPED |

## 4. Comparison: 13.x reference vs what 12.x demonstrably provides

| Aspect | Reference (13.00.78.01, REP-13) | 12.x evidence | Generic or version-specific |
|---|---|---|---|
| Bluetooth link | Classic RFCOMM server on the phone, UUID `2AA1B750-4346-420E-80CF-8F38CE1AD163` | **Same GUID in 12.x `RegPCFDriverType1.REG`** (PKG) | Generic across 12.x/13.x |
| Virtual addressing | phone `192.168.1.1` | gateway `192.168.1.1`, unit RAS `192.168.1.2` (INF) (PKG) | Generic |
| Framing | SLIP over RFCOMM, minimal TCP/ICMP engine | not in the managed code; native RAS/PPP-style stack in firmware (PKG strings); SLIP itself not confirmed from 12.x files | REP-13 for SLIP; INF generic |
| HTTP semantics | `/app/properties`, `x-pcf-ssl`, `x-pcf-code`, `lock_superapp`, proxy for other hosts | **identical strings/headers in the 12.x host** (SHIPPED) | Generic |
| Emulated services | subscription catalogue (`retrieve/subscription`, ACL), Deezer/Nuance retired endpoints, head-unit replacement, notifications | 12.x host performs ACL/subscription (`GetACL`, `ManageSubscriptions`) and a head-unit-replacement call (SHIPPED), URLs in its config; **compatibility of the reference's responses with 12.x is UNK** | Version/service specific |
| Client transport in plugin | raw `TcpClient` to `192.168.1.1:5900` (RFB) | shipped plugins use `BasicPcfConnection` (HTTP) only | Raw TCP: REP-13 only |
| Plugin pins | `UConnect.Utility 5.21.0.24663`; ID 400100 (**taken by NavigatorManager on 12.x**) | 5.18.2.21993; IDs 100100…400100 used | 13.x-specific |
| Install | `CMD.EXE` digest `8e0756…` (13.x) | 12.x digest differs (`d00e2ff5…`) | 13.x-specific |
| Video/touch | RFB Tight/JPEG 400×240, pointer events | no 12.x equivalent shown | Not needed |
| Vehicle telemetry POST | `/uconnect/vehicle-signals` | n/a | Not needed (vehicle data out of scope) |

**Could its PCF implementation be adapted to 12.x?** The *phone-side* link is plausibly generic (same GUID, addresses and HTTP conventions) so the same endpoint design should serve 12.x (INF); only a device could prove it. **Is the protocol documented enough to implement independently?** Partly: the reference docs give the UUID, SLIP escapes and virtual addresses; the HTTP conventions are visible in 12.x code; but the TCP/IP subset details (MTU, options, retransmission, ICMP) are only in its AGPL source, and verifying a new implementation needs a real unit (closed). **Unnecessary for a simple display:** RFB/JPEG/touch, Android Auto, vehicle telemetry, subscription catalogue content beyond what the host needs to stay quiet, Deezer proxying, ESP32.

## 5. Proposed minimal protocol "NavLink v1" (design; nothing built)

**Transport.** HTTP/1.1 over the PCF virtual network, **unit-initiated** (client = plugin, server = phone at `192.168.1.1:80`), using the shipped `BasicPcfConnection`/`JsonRequest` pattern. Rationale: SHIPPED mechanism, no inbound sockets, works with the host's proxy conventions. Alternative (raw TCP push like the reference) has lower overhead but is REP-13 only.

| Message | Request | Response |
|---|---|---|
| Hello | `GET /navlink/v1/hello?proto=1&cli=<8-hex instance>` | `{"v":1,"min":1,"sid":"<8hex>","ts":<phone ms>}`; unknown `proto` → 426 + `{"min":…,"max":…}` |
| State | `GET /navlink/v1/state?sid=…&ack=<last seq>&wait=<s ≤ 5>` (long-poll; fall back to 1 s polling) | 200 + state body when `seq > ack`; 204 when nothing new after `wait`; 410 if `sid` expired (re-hello) |
| Map (optional, later) | `GET /navlink/v1/map?sid=…&seq=…&w=400&h=120` | `image/jpeg` or 204; `ETag: <seq>` |

State body (UTF-8 JSON, ≈ 120–250 bytes, THEORETICAL):

```
{"v":1,"sid":"a1b2c3d4","seq":1842,"age":120,        // age = ms since the phone computed it
 "st":1,                                              // 0 none, 1 guiding, 2 recalculating, 3 arrived, 4 no GPS/off route
 "man":7,"dist":350,"road":"Via Roma",                // manoeuvre id, metres to it, road name (≤ 40 bytes)
 "next":3,"nextdist":900,                             // optional: following manoeuvre
 "eta":"17:42","rem_s":1260,"rem_m":9800,             // arrival clock text, seconds and metres left
 "spd":47,"lim":50,"night":0}                         // optional phone-reported speed (km/h), limit, theme
```
Maneuver ids are a small enum (straight, slight/left/right, sharp, U-turn, roundabout exits 1–8, keep left/right, merge, arrive, none); icons are **shipped inside the plugin**, never transmitted. GPS position, if wanted, is a separate optional field and is not needed for turn-by-turn.

**Robustness.**
- *Sequence:* `seq` strictly increases per `sid`; the unit drops `seq ≤ last`.
- *Staleness:* the unit combines `age` with its own **receive time** (`Environment.TickCount`), no clock sync needed. Data older than ~3 s are shown dimmed ("no update"); older than ~10 s the manoeuvre is cleared and "connection lost" shown. (Thresholds are design values, not measured.)
- *Heartbeat:* the long-poll return (or `204`) is the heartbeat; short-poll interval 1 s.
- *Reconnect:* on any error or `PcfChanged`, back off 1, 2, 4, 5 s (cap), then redo `hello` and discard the old `sid`.
- *Version negotiation:* `proto`/`min`/`max` in `hello`; unknown fields ignored.
- *Errors:* HTTP status plus the shipped `x-pcf-code` header are logged; `st`=4 conveys "phone has no fix" without breaking the link.
- *Update rate:* state at ≤ 1 Hz, immediately on manoeuvre change; map ≤ 0.2 Hz.
- *Data size (THEORETICAL, unmeasured):* ≈ 0.3–0.6 KB per state exchange including HTTP headers, so < 1 KB/s; a 400×120 JPEG map tile might be a few to ~20 KB, i.e. ≈ 1–4 KB/s at 0.2 Hz. Real Bluetooth/PCF throughput is **UNK** (the reference lists PCF throughput and retransmissions as causes of slow images, with no figures).
- *Security/safety:* the phone endpoint listens only on the PCF session; no commands from the unit, no input required, no write path to the unit or vehicle.

## 6. Screen and interaction (Part 4)

- **Resolution:** the GUI framework allocates 400×240 buffers (`Screen`, `ScreenBuffer`, `MainView.InitializeComponent`, `Constants`): logical **400×240 landscape** (PKG; physical mapping to the 5-inch panel INF). Icons in the package: tile 50×50, disabled image 101×101, title 169×36.
- **Drawing:** `GraphicsContext` offers `DrawString`, `MeasureString`, `FillRectangle`, `DrawLine(s)`, `DrawImage`, `FromImage`, `Clear`; **no polygon/ellipse** methods, so the turn arrow should be a **pre-rendered PNG per manoeuvre** (or line/rectangle composition). Fonts from `FONT_14R` to `FONT_118R` (e.g. `FONT_76R`/`FONT_118R` for the distance).
- **Layout that fits:** large arrow (left ~140 px), distance (big font), road name, ETA and remaining time (bottom bar), a connection indicator, optional small map strip. No controls; hard Back exits.
- **Map images vs vectors:** structured turn-by-turn is the realistic first target (a few hundred bytes, trivial to draw, readable). Periodic map tiles are an optional second step (cost: decode + redraw on a small CPU, data volume, phone-side rendering); **continuous video is not needed**. A route overview from phone-rendered tiles is plausible; **image decode support and speed in the plugin are INF/UNK** (shipped plugins load cover art; not traced).
- **Performance:** no measurements exist for this unit's redraw/decoding cost. The only data point is the reference's own warning about slow/stale images (REP-13).
- **Driving:** no interaction while moving; consult `GetCarInMotionState` (SHIPPED) only to suppress anything optional.

## 7. Audio and Bluetooth (Part 5)
- The plugin does **not** need audio control: voice stays on the phone. Nothing in this phase changes audio source, volume, tuner or call state.
- 12.x shows the unit has an `AudioSource` enum (`ENTERTAINMENT_BT`=11, `TEL`, `SPEECH_PROMPT`…) and that shipped code switches sources itself (and returns to FM after streaming). It does **not** show how the unit treats a phone's navigation prompts arriving over A2DP while another source is active. **Whether voice guidance is audible through the car speakers without the user selecting the Bluetooth source is UNK**, and may need the phone's guidance to be routed as media with that source selected. This is the largest functional risk to "voice stays on the phone".
- The same PCF link is a Bluetooth service; coexistence with HFP/A2DP is reported working by the reference (REP-13) and is unmeasured here.

## 8. Vehicle data boundary (Part 6)
Nothing in this protocol reads the vehicle. The only platform value suggested is read-only `GetCarInMotionState`. No signal subscriptions, no direct reads, no writes.

## 9. Known limitations and unresolved questions
1. The unit's host is LIVE **5.9.6**, not 5.18.2 (UNK): whether it has the same PCF classes, driver variant or HTTP conventions.
2. No plugin has ever been loaded on any unit by this project.
3. Whether the host's own service-handler polling and ACL flow tolerate a phone endpoint that answers only minimally (popups such as "PCF not connected" / subscription messages) is UNK; the reference had to emulate them.
4. Which PCF driver variant your EU unit uses (INF: type 1).
5. Long-poll behaviour through the virtual TCP stack, and request timeouts: UNK.
6. Voice-audio routing (above) and link behaviour during phone calls (INF: RAS refuses data during a voice call).
7. Licence: the reference is AGPL-3.0; an independent phone-side implementation must not copy its code.
8. A phone-side PCF endpoint is a substantial component (RFCOMM, SLIP, minimal TCP, HTTP); the reference's protocol package is ≈ 2,000 lines of Kotlin including its RFB server (SLIP, TCP engine and HTTP router ≈ 1,300), an indication of size, not a design.

## 10. Staged plan (all off-device until the owner decides otherwise)
- **R0** Freeze NavLink v1 (this document) and the manoeuvre/icon table.
- **R1** Phone-side simulator on a PC: serves the NavLink HTTP API with scripted routes, including drops, reordering, stale data and `sid` expiry; unit tests for the staleness/reconnect state machine on Mono (portable core with no Continental types).
- **R2** UI mock-ups: render the 400×240 layout to images (PC) with the available font sizes and PNG arrows for readability review.
- **R3** Phone-side PCF endpoint design review (SLIP/TCP subset) against the independent facts in §1, without copying the reference; no real link available off-device.
- **R4+** Anything that loads a plugin, opens the PCF link or touches audio: **closed** (needs a risk/recovery assessment and a fresh owner decision; recovery evidence is currently absent: docs 07, 16, 17).

## 11. Assessment
**GO** for off-device prototype development of R0–R2 (protocol, simulator, state machine, mock-ups): the mechanism (HTTP via PCF from a plugin) is shipped in 12.x, the addressing and GUID are in the package, and the design needs no firmware, audio, vehicle or device contact.
**NOT YET** for any step that depends on the unit (loading a plugin, PCF reachability, voice audibility, throughput, installation, update). The 12.x firmware recommendation is unchanged: **NOT YET**.
