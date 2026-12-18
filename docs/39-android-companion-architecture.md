# 39 — Android companion application architecture

Extends doc 23 (NavLink endpoint: OsmAnd AIDL first, Navigation SDK, notification listener experimental, CompanionDeviceManager presence,
`connectedDevice` FGS). Legend: doc 34 §0. Android facts are REP from developer.android.com unless stated. Nothing was built for Android in
Phase AA.

## 1. Module layout

```
companion-app (Kotlin, minSdk 29 suggested, target current)
├─ link/        PCF endpoint: RFCOMM server on UUID 2AA1B750-4346-420E-80CF-8F38CE1AD163, framing (SLIP or PPP, to be settled on a device),
│               minimal IPv4/TCP, HTTP/1.1 server at 192.168.1.1:80 (+ optional :5900 TCP)        ← biggest unknown, shared by all options
├─ api/         routes: /app/properties (host poll; must answer like the original phone app), /navlink/v1/* (doc 20), /frame/v1/* (doc 42)
├─ nav/         sources: OsmAnd AIDL, Navigation SDK (own route UI), notification listener (experimental)
├─ render/      B1: 400×240 Canvas renderer → JPEG; dirty-region tracking; rate governor
├─ input/       touch events from the unit → own UI actions (B1) / AA touch (A, via HUR fork Binder) 
├─ service/     foreground service, lifecycle, CompanionDeviceManager presence, BT state receivers
└─ ui/          settings, diagnostics (link KB/s, RTT, fps), consent screens
```

## 2. Android platform requirements

| Topic | Requirement | Source |
|---|---|---|
| Android version | API 29+ practical; Android 14+ adds mandatory FGS types; HUR off-screen path needs API 26+ (REP) | REP |
| Foreground service | type `connectedDevice` for the BT link (+ `FOREGROUND_SERVICE_CONNECTED_DEVICE`); type `mediaProjection` only for option B2 | [FGS types](https://developer.android.com/guide/components/fg-service-types) |
| Starting in background | Android 12+ restricts FGS starts from background; use CompanionDeviceManager device-presence callbacks or a BT ACL broadcast plus an exemption | REP (doc 23) |
| Bluetooth | `BLUETOOTH_CONNECT` (+ `BLUETOOTH_SCAN` only if scanning) on Android 12+; `listenUsingRfcommWithServiceRecord(uuid)`; the unit is the RFCOMM client (doc 19) | REP |
| Network | no INTERNET permission needed for the link itself; needed only if the app proxies the host's web requests | INF |
| Battery | exempt from battery optimisation for reliability (user setting), keep the link idle when the screen on the unit is not showing our app | REP/INF |
| MediaProjection (B2) | consent every session, single-use token, `onStop` callback, single-app/entire-screen choice (Android 14+) | [Media projection](https://developer.android.com/media/grow/media-projection) |
| Touch into other apps (B2/A) | AccessibilityService `dispatchGesture` (B2) or AA touch via the HUR fork (A) | REP |
| Phone display state | B1 and A render off-screen, so the phone can stay locked in a mount; B2 needs the screen on | REP/INF |
| Audio | not in the link: music/voice prompts continue over the existing A2DP/HFP connection (DEVICE: BT music works). Nav prompts over A2DP while the radio is the active source: behaviour UNK (doc 19) | DEVICE/UNK |

## 3. Navigation data access (supported routes only)

| Source | Gives | Status |
|---|---|---|
| **OsmAnd AIDL** (`IOsmAndAidlInterface`, `ADirectionInfo`) | next turn, distance, street, ETA; open source | REP, best first source (doc 23) |
| **Google Navigation SDK** | full guidance events inside **our own** app (own route UI, billing/terms apply) | REP |
| Notification listener | parses Maps/Waze ongoing notifications; brittle, text/icon only | experimental |
| Google Maps public feed | **none exists** | REP (doc 23 R3) |
| Android Auto | only through option A (projecting the AA UI, not data) | REP |

## 4. Connection lifecycle

```
car on → unit BT connects (HFP/A2DP) → CDM presence / ACL_CONNECTED → start FGS
   → RFCOMM server waiting → unit's CVTOPCF opens PCF channel → framing up → answer /app/properties
   → plugin requests (NavLink poll, frame pull, touch POST) → …
ACL lost → grace 10 s (the reference uses the same) → stop servers, release capture/renderer → FGS stops
```

Coexistence with the official "Uconnect LIVE" phone app: both would want the same RFCOMM UUID. Only one can own it. The companion **replaces**
the official app's role, so factory LIVE services (Deezer, TuneIn…) will stop working unless the companion proxies them (INF). Whether those
back-end services still operate at all is UNK (not researched).

## 5. Testing without the car

- PC simulators exist for NavLink (Python, doc 21). Extend them with a frame endpoint and a "VP2 client" that enforces the doc 40 bandwidth
  (token bucket at 28/36/72 KB/s) to see the real UX at those rates.
- The phone app can be tested against the PC over Wi-Fi/adb (HTTP layer), then over a PC Bluetooth adapter acting as the RFCOMM **client**
  with the same UUID (framing layer). No car is needed until the plugin side is ready.
- Install on the owner's phone only as a debug build (CLAUDE.md DoD, when this becomes a milestone).
