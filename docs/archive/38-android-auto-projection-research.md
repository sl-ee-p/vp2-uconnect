# 38 — Android Auto projection: options A, B, C

Legend: doc 34 §0. Public sources are cited inline. The reference repo (`moppeeer/enhance-uconnect-5`, AGPL-3.0) and its bundled Headunit
Revived fork were **read only**. Nothing was copied.

## 1. How Android Auto projection works (REP)

- Android Auto (AA) runs on the phone and streams **H.264 video** of its car UI to a *head unit* using the Android Auto Protocol (AAP:
  protobuf messages over TLS, over USB AOA or Wi-Fi). The head unit decodes video, plays/records audio channels, and returns touch and
  sensor data. AA negotiates resolution (800×480 / 1280×720 / 1920×1080) and frame rate (30/60 fps).
- The head unit authenticates with a **certificate**. Open-source receivers (Michael Reid's *headunit*, *Headunit Revived*, OpenAuto) embed
  one. Headunit Revived's source contains an SSL key manager (`ssl/SingleKeyKeyManager.kt`, REP, read only). Its provenance and Google's terms
  are a legal grey zone.
- AA's developer settings include a "**Headunit Server**" that lets a receiver on the *same phone* or the LAN connect. Headunit Revived's
  **Self Mode** uses this to run AA and the receiver on one phone (REP: HUR README). HUR's README notes Google broke Self Mode auto-start on
  Android ≤ 10 from AA 16.4, and that the Play-store build had to drop a "fake VPN" used for offline Self Mode. **The path depends on
  undocumented AA behaviour that Google changes.**
- The VP2 cannot be an AAP head unit: no H.264 decoder reachable from managed code, no AAP/TLS stack, no USB AOA host, and too little
  bandwidth (doc 37). So any "Android Auto on the VP2" means **the phone is its own head unit** and re-encodes the result for the VP2.

## 2. Option A — full AA projection (the reference's architecture)

```
Phone: Android Auto ─AAP (Self Mode, localhost)─► receiver (HUR fork) renders into a private VirtualDisplay (800×480 or 1280×720 crop)
       ─► ImageReader ─► scale to 400×240 ─► JPEG ─► bridge app (Binder IFrameBridge: getFrameSequence/getLatestJpeg/sendPointer)
       ─► RFB server (Tight/JPEG dirty rectangles) ─► RFCOMM/SLIP/TCP :5900
VP2:   plugin = RFB client ─► decode JPEG rects ─► draw ─► touches ─► RFB PointerEvent ─► bridge ─► HUR ─► AA touch report
Audio: AA media/nav audio stays on the phone's normal A2DP/HFP connection to the VP2 (not in the frame link)
```

Facts (REP from the reference, 13.00.78.01, MiTo, one author; README states end-to-end vehicle behaviour "Not retested"): AA renders
off-screen, so the phone screen stays usable. Frames are scaled to 400×240 "at up to ten frames per second". The first update is a full frame
and later ones send **cumulative dirty rectangles**. A 1280×720 sidebar-crop profile matches the 5:3 aspect. Touch is inverse-mapped. The
bridge stops after a 10 s BT disconnect grace. TROUBLESHOOTING lists "PCF throughput" as the cause of slow or stale images. **No fps or
bandwidth measurement is published.**

Assessment on 12.x:
- Unit side: an RFB client plugin needs a **raw TCP socket** (no 12.x shipped precedent, doc 37 §2) or an HTTP-pull redesign. The decode/draw
  API exists (doc 36).
- Throughput: an AA map at 400×240 changes constantly while driving (the map scrolls), so dirty rectangles are often near-full-frame. Expect
  **≈ 1–5 fps** without music and **≈ 1–2 fps** with A2DP music (doc 40). The reference's "up to 10 fps" is the phone-side cap, not a measured
  delivered rate.
- Legal: HUR and the reference are **AGPL-3.0**. Using either means the whole phone-side derivative must be AGPL (fine for a personal
  project, constraining otherwise). The plugin talks to it over a network protocol (RFB), so a clean-room plugin can stay separate (INF).
  The embedded AA certificate and use of AA developer features may violate Google's terms. Android Auto is a Google trademark.
- Fragility: depends on AA developer settings, Self Mode intents, OEM secondary-display policy (HUR `UCONNECT_BUILD.md`), and AA updates.

## 3. Option B — custom projection without AAP

The phone app renders its **own** 400×240 UI (or captures a chosen app via MediaProjection) and sends frames + receives touches.

- **B1: own UI rendered off-screen** (a `VirtualDisplay`/`Presentation` or plain `Canvas` into a 400×240 bitmap): no capture consent
  needed, full control over content, so it can be designed for low bandwidth (static layouts, small dirty regions, 1–2 fps map tiles).
  This is really "Option C with pictures".
- **B2: MediaProjection capture of another app** (e.g. Google Maps on the phone screen): Android 14+ requires **user consent for every
  session** (each `createVirtualDisplay`), a `mediaProjection` foreground-service type, and the consent token is single-use; the dialog
  offers single-app or entire-screen capture ([Media projection](https://developer.android.com/media/grow/media-projection),
  [FGS types](https://developer.android.com/guide/components/fg-service-types)). The phone screen must show that app (the capture is of
  a real display unless the app is launched on a secondary display, which OEMs restrict). Touch injection into another app needs an
  **AccessibilityService** (`dispatchGesture`), which Play policy restricts. Usable for a personal build, awkward in practice.
- Bandwidth is the same as A for full-motion content. The advantage of B1 is that **we control how much changes per frame**.

## 4. Option C — structured navigation (NavLink, existing)

Phone sends ≤ 1 KB JSON (manoeuvre, distance, road, ETA, lanes, status) at ≈ 1 Hz. The plugin draws a native 400×240 UI with pre-rendered
PNG arrows. Spec frozen (doc 20), portable C# core + simulator + 46 C# / 24 Python tests green (TEST), 48 mock-ups (doc 22). Data sources: OsmAnd
AIDL, Google Navigation SDK inside our own app, notification listener as an experiment (doc 23, doc 39). Google Maps exposes no public
guidance feed (doc 23 R3).

## 5. Comparison

| Criterion | A: AA projection | B1: own rendered UI | B2: capture another app | C: NavLink |
|---|---|---|---|---|
| User experience | real AA apps (Maps, Waze, Spotify UI) at low fps | custom screens | real app, low fps | glanceable turn-by-turn only |
| Link demand | 15–300 KB/s wanted; 25–70 available (doc 40) | 2–30 KB/s by design | like A | < 1.5 KB/s |
| Fits PCF budget with music playing | **no** (≈ 1–2 fps) | yes, with care | no | **yes**, large margin |
| Unit-side work | RFB/raw TCP client, JPEG pipeline, touch | HTTP/TCP + JPEG + touch | same as B1 | NavLink adapter (core exists) |
| Phone-side work | HUR fork + bridge + PCF endpoint (largest) | own renderer + PCF endpoint | capture + accessibility + endpoint | nav source + PCF endpoint |
| Dependency risk | AA developer mode, Self Mode, OEM, Google changes | low | Android consent per session, a11y policy | OsmAnd/Nav SDK APIs |
| Licence | AGPL (HUR/reference), AA cert/ToS grey | ours | ours | ours |
| Driver distraction | high (interactive, laggy touch) | controllable | high | lowest |
| Evidence it works on a VP2 | REP 13.x, one author, unmeasured | none | none | off-device TEST only |
| Shared need | **PCF endpoint on the phone + a plugin that loads on 12.x**: common to all four |

## 6. Recommendation

1. **C first.** It fits the measured budget with margin, the code exists, and it needs the same two unproven foundations (plugin loads; phone
   PCF endpoint answers) that every other option also needs.
2. **Then B1 as "glanceable pictures"**: a 400×240 JPEG pull every 1–5 s (e.g. a mini-map or now-playing card), reusing the shipped
   `ImageGetter`-style HTTP pull (doc 36 §3). This measures real throughput and decode time.
3. **A only as an experiment** after 1–2 have produced measured numbers, accepting AGPL for the phone side and a frame rate that is likely
   1–5 fps. Do not plan around "Android Auto on the Giulietta screen" as a daily driving UI.

Reuse rules: read the reference and HUR for design ideas and protocol facts. Do not copy their code into this repository. If AGPL code is ever
used, keep it in a separate, clearly licensed phone-side module.
