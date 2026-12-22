# 20 — Android Companion and Navigation Architecture

> **Evidence note (review 2026-12-22):** this is offline research. Unless a line says *Device*, *DEVICE* or *VERIFIED*, read
> "CONFIRMED" and "STRONG" here as **STATIC** (found in the code), not as behaviour seen on the unit. "SAFE" and "PROVEN" are not
> hardware test results either. Current truth: [24 §0](24-evidence-and-unknowns.md).

This chapter documents the project's existing **Android companion application** (`android/VP2Companion/`, v0.4.2) and **NavLink v1** protocol (`navlink/`), their verified off-car test coverage, background/power management, and future navigation-provider possibilities.

---

## 1. End-to-End Phone-to-VP2 Navigation Data Flow

```mermaid
flowchart LR
    subgraph AndroidPhone["Android Phone (VP2 Companion 0.4.2)"]
        OSM["OsmAnd (r5.5+)<br/>AIDL V2 Service<br/>(ADirectionInfo)"]
        CONN["OsmAndConnector<br/>(app/ + osmand-api/)"]
        ENG["NavLink Engine & Endpoint<br/>(navlink/ Kotlin Core)<br/>Maneuver Map + State Machine"]
        FGS["CompanionService<br/>FGS: specialUse | connectedDevice"]
        PCF["Kotlin PCF Stack (pcf/)<br/>Http -> Tcp -> Ip -> Slip -> DCC<br/>(192.168.1.1:80 only; drop .100)"]
        BT["BluetoothLink<br/>Secure RFCOMM Server<br/>UUID 2AA1B750 (or Observe)"]
        OSM -- "AIDL V2 IPC" --> CONN --> ENG --> PCF --> BT
        FGS -. "Hosts & Keeps Alive (Doze-tested 33 min)" .-> CONN & BT
    end

    subgraph HeadUnit["Continental Uconnect VP2 5\" (12.00.24.01 / LIVE 5.18.2)"]
        BTD["CSR BT + BTD.DLL (COM8:) + RAS/SLIP<br/>192.168.1.2 <-> 192.168.1.1"]
        HOST["UConnectApp.exe<br/>polls /app/properties (60 s)"]
        NAVPLUG["Future NavLink Plugin (on PluginKit)<br/>polls /navlink/v1/hello & /state (1 Hz)<br/>renders 400x240 Turn/Dist/Street/ETA"]
        BTD --> HOST & NAVPLUG
    end

    BT <== "Encrypted Classic RFCOMM<br/>SLIP / IPv4 / TCP / HTTP/1.1" ==> BTD
    OSM -. "Voice guidance via standard<br/>Phone Bluetooth A2DP" .-> HeadUnit
```

---

## 2. Repository Module Architecture (`android/VP2Companion/` & `navlink/`)

### 2.1 Android Companion (`android/VP2Companion/`, Kotlin, v0.4.2, versionCode 7)
| Gradle Module | Key Files | Responsibility & Verification |
|---|---|---|
| **`app/`** | `CompanionApp.kt`, `MainActivity.kt`, `CompanionService.kt`, `BluetoothLink.kt`, `OsmAndConnector.kt`, `DashboardPreviewView.kt`, `ObserveControlReceiver.kt` | Diagnostic UI with 400×240 VP2 screen preview, transport switcher (`Simulator`, `Loopback HTTP 127.0.0.1:8765`, `PCF virtual VP2`, `PCF TCP bridge 127.0.0.1:8766`, `PCF Bluetooth RFCOMM`, and read-only **`Observe`** mode controlled via UI or adb `ObserveControlReceiver`), OsmAnd AIDL binding, and FGS lifecycle. |
| **`pcf/`** | `Slip.kt`, `Ip.kt`, `Tcp.kt`, `Http.kt`, `Pcf.kt`, `Link.kt`, `Observer.kt`, `VirtualVp2.kt` | Pure-Kotlin RFC 1055 SLIP codec, optional DCC responder (`CLIENT`→`CLIENTSERVER`), minimal IPv4/ICMP/TCP stack with checksum validation, HTTP/1.1 server supporting both origin-form and absolute-form proxy targets (`http://192.168.1.1/...`), `/app/properties` 12.x XML handler, `/navlink/*` routing, and passive `Observer` logger (never writes in Observe mode). **50 JVM unit tests (`:pcf:testDebugUnitTest`).** |
| **`navlink/`** | `Protocol.kt`, `Endpoint.kt`, `Engine.kt`, `Client.kt`, `Display.kt`, `Maneuvers.kt`, `OsmAnd.kt`, `Json.kt`, `MiniHttpServer.kt` | Pure-Kotlin NavLink v1 protocol, OsmAnd turn-type mapper, session manager (`sid`, `seq`, `410 Gone` recovery), and 400×240 layout engine. **69 JVM unit tests (`:navlink:testDebugUnitTest`), including cross-implementation parity tests against Python & C#.** |
| **`osmand-api/`** | Unmodified OsmAnd `r5.5` public AIDL client API (GPLv3) | Provides `IOsmAndAidlInterface` and `ADirectionInfo` IPC definitions. |

### 2.2 Portable NavLink Core & Simulators (`navlink/` & `tools/`)
- **C# Core (`navlink/`):** CF 3.5-compatible `NavLink.Core.dll` (zero Continental dependency — portable parser, client, display state machine) + `NavLink.Tests.exe` (**46/46 passing under Mono**) + Python simulator `navlink_sim` (**24/24 passing**) + `tools/pcf_sim.py` (**23+ fault-injection & SLIP/TCP/HTTP tests passing**).

---

## 3. OsmAnd Integration & NavLink v1 Protocol

- **Data Extraction:** `OsmAndConnector` binds to `net.osmand.plus` / `net.osmand` / `net.osmand.dev` via OsmAnd's documented AIDL V2 interface (Android 11+ `<queries>` declared in `AndroidManifest.xml`), receiving `ADirectionInfo` (turn type, distance to next turn, street/destination name, ETA, total remaining distance, simulation support via OsmAnd Development plugin).
- **NavLink v1 Wire Protocol (`docs/archive/20-navlink-v1-spec.md`):**
  - Lightweight JSON over HTTP/1.1 keep-alive (`GET /navlink/v1/hello` → `GET /navlink/v1/state?sid=...&seq=...`).
  - Bandwidth footprint: **~300 B up / ~350 B down per 1 Hz poll** (~0.6 KB/s total including SLIP/IPv4/TCP/HTTP headers) — negligible even during active A2DP music playback.
  - Voice prompts stay on the phone's standard Bluetooth **A2DP** audio channel; the VP2 plugin renders clean high-contrast 400×240 turn-by-turn graphics (day/night palettes) without touching the audio source. Known gap: prompts sent over phone A2DP are expected to be heard only when Bluetooth is the active source (INFERRED), so FM/CD/USB listeners would miss them. Factory TTS is the candidate fix (STATIC, untested).

---

## 4. Bluetooth, Background Execution, and Power Management

- **Permissions (`AndroidManifest.xml`):**
  - `BLUETOOTH_CONNECT` (runtime, API 31+) for `listenUsingRfcommWithServiceRecord` (no scanning, no location permission required).
  - `FOREGROUND_SERVICE`, `FOREGROUND_SERVICE_SPECIAL_USE`, `FOREGROUND_SERVICE_CONNECTED_DEVICE`.
  - `INTERNET` used *only* for local `127.0.0.1` diagnostic loopback socket; no external internet traffic.
- **Doze & Screen-Off Survival (CONFIRMED, Device Bench):** Verified running `CompanionService` (`foregroundServiceType="specialUse|connectedDevice"`) on LineageOS Redmi hardware for **33 minutes** of screen-off Doze without dropping OsmAnd updates (deadlock D1 fixed in v0.3.1).
- **Safety Guard Required for v0.4.3 (Before Answering Live Car):** Must enforce an explicit destination-IP allowlist answering **only `192.168.1.1:80`** and silently dropping **`192.168.1.100` / port `50001`** (Hard Rule #6), rehearsed against the Pi first.

---

## 5. Alternative Navigation Providers & Future Google Maps Possibilities

| Provider / Approach | Mechanism | Feasibility & Trade-Offs | Confidence |
|---|---|---|---|
| **OsmAnd (Current)** | Official AIDL V2 (`ADirectionInfo`) | **Best structured source.** Fully implemented, open-source, offline maps, zero scraping, works screen-off, proven in tests. | **CONFIRMED (Test)** |
| **Google Navigation SDK** | Official Android SDK inside our own app | Gives full structured turn-by-turn events cleanly inside a custom app; requires Google Cloud billing/API key & terms compliance. | **STRONGLY SUPPORTED** |
| **Google Maps (Direct API)** | Public turn-by-turn broadcast / AIDL | **None exists.** Google Maps exposes no public third-party navigation data feed. | **CONFIRMED (Platform fact)** |
| **Google Maps / Waze via `NotificationListenerService`** | Parse ongoing navigation notifications (`Notification.extras`, icon bitmaps) | **Feasible as experimental fallback** for structured NavLink text/arrow extraction; brittle across app UI updates, lower fidelity than AIDL, requires user Notification Access grant. | **HYPOTHESIS** |
| **Android Auto / Screen Projection (RFB / JPEG)** | Off-screen render (e.g. modified Headunit Revived or `MediaProjection`) → 400×240 JPEG stream over PCF | Heavyweight (frame rate unknown: the car's BT throughput is unmeasured); requires live M2 decode benchmark and a post-M3 BT throughput measurement before considering. | **HYPOTHESIS** |
