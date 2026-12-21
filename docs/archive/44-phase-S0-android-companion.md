# 44 — Phase S0: VP2 Companion (Android) — architecture and implementation

Phase S0 (2026-12-18) builds the phone-side software **in simulation only**. Nothing touched the car or the VP2: no Bluetooth to the car,
no USB stick, no AutoLauncher, no install on the head unit. HelloApp and NavLink (`src/`, `navlink/`) are unchanged; the NavLink C# and Python code
is *used* by the new cross-implementation tests, read-only. Test results: doc 45. Open questions: doc 46. Evidence legend: doc 34 §0.

Owner input recorded for this phase: the owner does not use Uconnect LIVE and never relied on the official LIVE phone app (closes doc 43 Q8 as
far as user-facing features go). Its background processes and the PCF link are **not** assumed inactive.

## 1. Toolchain found (nothing large installed)

| Item | Found | Used |
|---|---|---|
| JDK | OpenJDK 21.0.13 (system), JDK 17 (`~/dev/jdk17`) | JDK 17 for Gradle |
| Android SDK | `~/dev/android-sdk`: platforms 34/35/36, build-tools 35.0.1/36.0.0, emulator, system images 28/30/31/34/36 | compileSdk/targetSdk 36, minSdk 29 |
| Gradle | wrapper dists 9.3.1 and 9.9.0 cached | 9.9.0 (wrapper copied from the owner's CamCast project) |
| Android Gradle Plugin | 7.1.2 … 9.3.1 cached | **9.1.0** with built-in Kotlin (no separate Kotlin plugin) |
| Libraries (cached) | appcompat 1.8.0, activity-ktx 1.13.0, lifecycle-runtime-ktx 2.11.0, material 1.14.0, junit 4.13.2 | same |
| Emulator AVD | `a16` (Android 16, API 36) already existed | verification (doc 45 §4) |
| Mono / Python | `mcs`/`mono` (Phase F), Python 3.13; Pillow only in a throwaway scratch venv | cross-checks, image experiments |

Builds run fully **offline** (`--offline`). No new system packages. Disk free before/after ≈ 4.7 / 4.6 GB.

## 2. Project layout

```
android/VP2Companion/
├─ navlink/   Android library, pure Kotlin (no android.* imports) — JVM-testable
│   Json.kt          strict JSON reader (port of navlink/core/Json.cs)
│   Protocol.kt      messages, limits, validator with the doc 20 §9 error order (port of Messages.cs)
│   Maneuvers.kt     frozen manoeuvre table (checked against spec/maneuvers.tsv)
│   Writer.kt        compact JSON writer + hello/state/err builders (byte-compatible with the Python simulator)
│   Navigation.kt    NavSample, NavigationProvider, ScriptedRoute (port of route.py), MockRouteProvider, OsmAndTurns mapping
│   Endpoint.kt      phone-side NavLink v1 server logic (behaviour of navlink_sim/phone.py)
│   Client.kt        reference unit client (line-by-line port of NavLinkClient.cs) = the "virtual VP2"
│   Display.kt       display model + 400×240 layout (ports of Display.cs/Layout.cs) + draw-list JSON
│   Transport.kt     PhoneTransport/UnitChannel abstraction; Simulator, LoopbackHttp, HttpUnitChannel, PcfTransport (placeholder)
│   MiniHttpServer.kt minimal HTTP/1.1 server (GET, bounded reads, Connection: close)
│   Engine.kt        MonoClock, Diagnostics, ConnectionManager, VirtualUnit, CompanionEngine
└─ app/       Android application "VP2 Companion" 0.1.0 (versionCode 1)
    CompanionApp.kt          owns the engine for the process
    MainActivity.kt          diagnostic UI
    DashboardPreviewView.kt  replays the draw list into an exact 400×240 bitmap
    res/values{,-it}/strings.xml, res/xml/network_security_config.xml, assets/icons/ (own NavLink icons, 197 PNG)
```

## 3. Component separation (as required)

```
 NavigationProvider ──sample(now)──► NavLinkEndpoint ──handle(path, now)──► RequestHandler
 (Mock / OsmAnd* / NavSDK*)            sid, seq, age, dn,                       ▲
                                       self-validation                          │ (wrapped by)
                                                                     ConnectionManager: heartbeat = polls,
                                                                     unit presence (≤ 5 s), restart w/ backoff
                                                                                │
                                          PhoneTransport ◄──────────────────────┘
                     ┌────────────────────┬─────────────────────┬───────────────────────────┐
               SimulatorTransport   LoopbackHttpTransport     PcfTransport (S0: placeholder,
               (in-process, faults) (MiniHttpServer 127.0.0.1) reports "not implemented")
                     │                    │
                UnitChannel          HttpUnitChannel
                     └──── VirtualUnit (NavLinkClient) ──► ClientSnapshot ──► DisplayBuilder ──► Layout ──► preview
 Diagnostics: event log + counters from endpoint, connection manager and virtual unit.  (* = not implemented in S0)
```

- **Navigation provider** knows nothing about sessions or bytes; it returns `NavSample` (already in NavLink units) or `null` for "no new data".
- **NavLink service** = `NavLinkEndpoint`: the only place that knows the protocol on the phone side.
- **Transport**: the endpoint is reachable only through `RequestHandler`; replacing the transport touches nothing else (shown by running the
  same session over the simulator, real loopback HTTP, and from the PC's C# client through `adb forward`, doc 45).
- **Renderer**: `DisplayBuilder` + `Layout` produce the same draw list as the unit-side C# core (verified op-for-op, doc 45 §2), and
  `DashboardPreviewView` rasterises it to a 400×240 bitmap (also the input of the JPEG measurement).
- **Connection manager**: polls as heartbeat, presence, poll rate, handler latency, transport restart with backoff (1/2/5/10 s).
- **Diagnostics**: UI status table + event log.

## 4. NavLink implementation and conformance

Implemented exactly per doc 20 (no protocol change): handshake and version negotiation (`min`/`max`, 426 with `min`/`max` on no overlap,
400 on unparsable numbers), session id per service start (8 lowercase hex, never equal to the previous one), `seq` per **sample** not per poll,
1 Hz sampling, `age` measured at serialisation and clamped to 3 600 000, frozen source keeps the old sample with a growing age, new session
instead of wrapping at 2³¹−1, 410 on unknown `sid`, 503 BUSY with `retry`, 404 empty body for unknown paths, unknown query parameters ignored
(Python `parse_qs` semantics), road names sanitised (control characters and lone surrogates dropped) and truncated to 64 code points, every body
self-validated before sending (a failure would become 500 INTERNAL and be counted; never observed). HTTP binding: `Content-Type:
application/json; charset=utf-8`, `Content-Length`, `Cache-Control: no-store`, `Connection: close`.

Unit-side behaviour (for simulation) is the C# client ported line by line: one outstanding request, 2.5 s timeout, backoff 1/2/3/3 s, link lost
> 5 s, ageing > 3 s, expired > 10 s, 30 s retry when incompatible/no service, 3 invalid → re-handshake, 5 out-of-order → re-handshake,
duplicates never refresh freshness, RTT-based conservative age bound.

**Optional fields** sent: `cur`, `spd`, `lim`, `dn`. **Not sent** (v1 has no field): lanes and the roundabout exit beyond the manoeuvre id.
Lanes are kept in `NavSample` for a later additive field (doc 46 Q3); no protocol change was made.

## 5. Navigation data sources

| Source | S0 status | Notes |
|---|---|---|
| **MockRouteProvider** | **implemented**: same 7-step demo route as the Python simulator (sample-for-sample equal, doc 45 §2), speed ×1/×5/×20, next step, approach, recalculating, no GPS, freeze, stop | the source for every S0 test |
| **OsmAnd AIDL** (first real source, doc 23 A) | **mapping implemented and unit-tested, binding not implemented** (*S0.1: bound and verified on a real phone; the field list below is partly wrong — corrected in doc 47 §2*) | Read in Phase S0 from OsmAnd's public sources (REP, summarised by a fetch agent, re-check before binding): `long registerForNavigationUpdates(in ANavigationUpdateParams params, IOsmAndAidlCallback callback)`, unsubscribe via `subscribeToUpdates=false` or `unregisterFromUpdates(long)`; `ADirectionInfo` fields `distanceTo, turnType, isLeftSide, exitNumber, turnAngle, lanes[], streetName, leftTime, leftDistance`; `TurnType` C=1, TL=2, TSLL=3, TSHL=4, TR=5, TSLR=6, TSHR=7, KL=8, KR=9, TU=10, TRU=11, OFFR=12, RNDB=13, RNLB=14 (exit separate); lane int: bit 0 recommended, bits 1–4 primary turn. `OsmAndTurns` maps these to NavLink ids (OFFR → recalculating). Current road (`cur`), speed limit and route status beyond OFFR are not in `ADirectionInfo` |
| **Google Navigation SDK** | not implemented | Only inside our own app with its own route UI and Google's terms/billing (doc 23 C). Gives `NavInfo`/`StepInfo` incl. lanes. Second candidate |
| Notification listener | not implemented | experimental only (doc 23 B) |
| Google Maps feed | does not exist publicly | (doc 23 R3) |

## 6. Transport abstraction and the future PCF transport

`PhoneTransport { kind, status, start(handler), stop() }` and `UnitChannel { send, poll }`. Implemented: **Simulator** (no sockets, injected
latency 2×40 ms, faults: link down, blackhole, corrupt, replay; BUSY and service restart via the endpoint), **Loopback HTTP** (real sockets on
127.0.0.1:8765, also reachable from the PC with `adb forward tcp:18765 tcp:8765`), **PCF placeholder** (reports a failure, touches no Bluetooth).

What a real `PcfTransport` needs (documented in its KDoc; evidence in docs 19, 37):
1. RFCOMM **server** socket on UUID `2AA1B750-4346-420E-80CF-8F38CE1AD163` (the unit's CVTOPCF is the client, doc 19) — needs
   `BLUETOOTH_CONNECT`, a `connectedDevice` foreground service and pairing with the car (owner already paired for audio).
2. Link framing: **SLIP or PPP** — unresolved (REP SLIP for 13.x; `PPP.DLL`/RAS on 12.x). **Not implemented on purpose** (brief: no speculative
   framing). Static study of `CVTOPCF*` comes first (doc 46 Q1).
3. A minimal IPv4/TCP endpoint answering as 192.168.1.1 (unit 192.168.1.2), then HTTP on port 80 into the same `RequestHandler`.
4. Answers for the host's own requests (`/app/properties?...`, doc 19) so the unit keeps the link — content to be determined.
Nothing else in the app changes when it arrives; the UI already has the mode.

## 7. Diagnostic UI (doc 45 §4 screenshots)

Mode chips (Simulator / Loopback HTTP / PCF not available); **400×240 preview** of what the virtual VP2 draws, EN/IT and Auto/Day/Night;
route controls; fault chips; status table: companion, provider, transport, virtual VP2 (link/freshness/sessions), current road, next
manoeuvre, distance, remaining, **session ID**, **sequence number** (phone and unit), **last message age** (sample age and unit data age),
**messages sent** (states, hellos, bytes, polls/min), **errors** (410/426/503/404 on the phone; invalid/timeouts/transport/duplicates on the
unit + last error), round trip and handler time; event log; "Measure JPEG of preview". All UI strings in EN and IT resources; protocol
identifiers (link states, manoeuvre names, transport names) and the core's diagnostic log lines are shown as technical identifiers in English.

The engine runs in the app process (no foreground service in S0); the service comes with the PCF transport (doc 39).

## 8. Image transmission groundwork (measured on this machine)

Tools: `tools/frame_budget.py` extended with `rasterize`, `quality`, `scale`, `delta`, `mapseq` (Pillow 13.0 in a scratch venv) and the app's
on-phone encoder. Test images (all own): NavLink screens rasterised from the Kotlin draw lists (48 mock-up cases + a 120-frame, 1 Hz route
sequence from the simulator), a synthetic scrolling map (60 frames), synthetic photo-like and flat-UI frames. **No Android Auto or third-party map
imagery was used, so real map content may compress differently.**

**JPEG size (bytes) / PSNR (dB), 400×240, Pillow, optimize=True:**

| Image | q20 | q30 | q50 | q70 | q90 | PNG |
|---|---|---|---|---|---|---|
| NavLink guidance, day (`01_normal_en_day`) | 5 191 / 29.3 | 6 254 / 30.9 | 7 893 / 33.1 | 9 740 / 35.4 | 14 593 / 40.9 | 16 431 |
| NavLink guidance, night | 5 398 / 29.6 | 6 561 / 31.2 | 8 180 / 33.5 | 10 065 / 35.8 | 14 821 / 41.7 | 15 390 |
| NavLink approaching, IT (bar + 2-line road) | 6 017 / 27.6 | 7 360 / 29.0 | 9 340 / 30.9 | 11 708 / 32.7 | 18 018 / 36.3 | 20 349 |
| Route sequence frame 30 | 5 985 / 28.6 | 7 268 / 30.3 | 9 237 / 32.3 | 11 533 / 34.6 | 17 429 / 40.3 | 19 942 |
| Synthetic map frame | 4 613 / 29.0 | 6 242 / 30.3 | 8 802 / 31.5 | 12 134 / 32.8 | 23 259 / 36.0 | 11 956 |
| Photo-like (worst case) | 6 990 / 22.1 | 10 964 / 22.7 | 19 039 / 24.2 | 28 690 / 27.1 | 49 096 / 35.1 | 234 820 |
| Flat UI tiles | 2 629 / 31.6 | 3 120 / 33.2 | 3 780 / 35.0 | 4 459 / 36.2 | 6 380 / 39.0 | 2 350 |

Android's encoder on the emulator (`Bitmap.compress`, same 400×240 preview frame, IT night roundabout): **q30 7 669 B, q50 9 510 B, q70 11 654 B,
PNG 21 208 B** — within ≈ 2 % of Pillow for comparable frames. (The real phone's encoder is not measured, doc 45 §5.)

**Scaling** (synthetic map, Pillow): an 800×480 source is 32 KB at q50, scaled to 400×240 9.7 KB (bilinear) / 10.4 KB (Lanczos); a 1280×720 source
is 60 KB → 9.1 / 9.7 KB. Always scale on the phone, and bilinear is ≈ 6–7 % smaller than Lanczos (softer).

**Delta strategies** (mean bytes per update after the first full frame, q50, 16×16 tiles, 8 B per region header assumed):

| Sequence | Changed tiles | Full JPEG | Dirty bounding box | Per-tile JPEGs | Row bands |
|---|---|---|---|---|---|
| NavLink dashboard, 1 Hz, 120 frames | 6 % (6 of 119 updates unchanged) | 8 877 | **2 457** | 7 634 | 2 570 |
| same at q30 | 6 % | 6 994 | **1 969** | 7 401 | 2 351 |
| Scrolling map, 60 frames | 86 % | **8 698** | 8 706 | 103 932 | 12 428 |

Findings: (1) per-tile JPEGs are useless: each carries ≈ 600 B of JPEG headers; (2) for dashboards a single dirty-box JPEG cuts the cost ≈ 3.6×;
(3) a moving map defeats deltas entirely, so every update costs a full frame; (4) q30 looks acceptable for large text (PSNR ≈ 30 dB; visual check
pending on the real panel).

**Bandwidth estimate** against doc 40's link scenarios (≈ 28 KB/s with music, ≈ 72 KB/s without, both INFERRED, unmeasured):
NavLink JSON ≈ 0.2 KB/s + HTTP headers; a dashboard as pictures at 1 Hz with dirty boxes ≈ 2.5 KB/s (fits easily, but ≈ 10× NavLink); an
occasional full screen (9 KB) takes ≈ 0.13–0.35 s; a scrolling map at 9 KB/frame sustains ≈ 3 fps with music, ≈ 8 fps without, before unit
decode limits (doc 40 §6). **Conclusion: occasional phone-generated screens (e.g. a mini-map or an overview every few seconds) are useful and
cheap; continuous moving maps remain out of reach.**

## 9. Audio architecture (documented, nothing changed)

- Music and voice prompts stay on the **existing phone ↔ car Bluetooth audio** (A2DP for media, HFP for calls). DEVICE: BT music works on 12.00.24.01.
- PCF (RFCOMM, later) carries only control/data. The companion never requests audio focus and never plays audio itself in S0; OsmAnd's own
  voice guidance goes out as ordinary phone media audio.
- Coexistence: Bluetooth allows several profiles over one ACL link (A2DP + HFP + RFCOMM serial channels at the same time); the official
  Uconnect LIVE app used exactly this (PCF next to audio, doc 19). Bandwidth is shared on the unit's H4 UART (doc 37 §3): NavLink at
  < 1 KB/s is negligible next to A2DP's ≈ 45 KB/s; image transfers would compete with music.
- Unknowns: whether a prompt is audible while the radio (FM) is the active source (doc 43 Q10); whether the unit's A2DP stream stutters when PCF is
  busy (needs the S3 measurement, doc 42).
- The VP2 stays a normal radio/audio system; nothing in the companion addresses vehicle or audio settings.

## 10. Definition-of-done status

| # | Criterion | Status |
|---|---|---|
| 1 | Android project builds | **Yes** (`assembleDebug`, offline; lint 0 errors / 3 warnings) |
| 2 | NavLink conforms to the spec | **Yes**: shared corpus 15 valid / 35 invalid with identical codes; C# client and Python validator interoperate (doc 45) |
| 3 | Existing protocol tests pass | **Yes**: C# 46/46, Python 24/24 (unchanged code) |
| 4 | Simulator mode works | **Yes** (JVM tests + emulator) |
| 5 | Sample navigation data displayed | **Yes** (preview + status table, EN/IT, day/night) |
| 6 | Session and reconnection handling | **Yes** (link down → disconnected → same-session resume; restart → 410 → new session; tests + emulator) |
| 7 | Dashboard preview at 400×240 | **Yes** (exact 400×240 bitmap; draw lists equal to the C# core's) |
| 8 | Image compression experiments documented | **Yes** (§8) |
| 9 | Transport abstracted and replaceable | **Yes** (§3, §6) |
| 10 | No head-unit interaction | **Yes**: none |

Not verified: the owner's real phone (not reachable over adb during S0; emulator API 36 used instead), real OsmAnd, any Bluetooth. See doc 45 §5.
