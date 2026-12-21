# NavLink v1: Android phone-side endpoint design (Phase S / R3, 2026-12-17)

**Design only; nothing implemented.** No root, no Android Auto mirroring, voice guidance stays in the navigation app on the phone. Labels: **READ** = read on the public documentation pages or source listed in section 10 during this phase; **REP-13** = from the 13.x reference project (doc 19); **INFERRED**; **UNKNOWN**.

## 1. Responsibilities

1. Obtain navigation state from a navigation app through a supported, public interface.
2. Normalise it into one NavLink sample (doc 20 §8.2), keep `sid`, `seq` and `age` (§6).
3. Serve NavLink over the phone side of the PCF link (Bluetooth RFCOMM, virtual IP `192.168.1.1:80`, doc 19).
4. Survive connection loss, phone sleep and process death without draining the battery.
5. Never touch audio, calls or the vehicle.

## 2. Where navigation data can come from

There is **no public Android API that exposes another app's turn-by-turn guidance in general**. Each option below is app-specific.

| # | Source | Data available | Feasibility | Main limitations |
|---|---|---|---|---|
| A | **OsmAnd AIDL API** (`net.osmand.aidlapi`) | `ADirectionInfo` "Next turn info sent with navigation updates": `getDistanceTo()`, `getTurnType()`, `isLeftSide()`, `getExitNumber()`, `getTurnAngle()`, `getLanes()`, `getStreetName()` ("street name / ref / destination after the turn"), `getLeftTime()` (s), `getLeftDistance()` (m) (READ, source file) | **Best structured option without building a navigation app** | Only when the user navigates with OsmAnd (offline OSM maps, its own voice). Registration call reported as `registerForNavigationUpdates(ANavigationUpdateParams, IOsmAndAidlCallback)` (from a truncated page summary, **not verified**); fields after `isLeftSide` are optional on older OsmAnd versions (READ); licence of the API module **not confirmed**; no current-road field (use the last "after the turn" name, INFERRED) |
| B | **NotificationListenerService** reading the ongoing guidance notification of Google Maps, Waze, etc. | Whatever the app puts in its notification: typically distance and instruction text and a turn-arrow bitmap (INFERRED; contents per app and version UNKNOWN) | Feasible, public API, no root; the user grants notification access in Settings (grant flow not on the page read; general knowledge) | **Unstructured and fragile:** localised strings to parse, manoeuvre only as a bitmap (needs per-app icon matching), no guarantee of remaining time, ETA or road; may break with any app update; "cannot … be bound by the system on low-RAM devices running Android Q (and below)" (READ). Bound by the system (READ); must wait for `onListenerConnected()` (READ) |
| C | **Google Navigation SDK turn-by-turn data feed** | `NavInfo` (`getNavState()` ENROUTE/REROUTING/STOPPED, remaining time and distance), `StepInfo` (`getManeuver()`, full road name, distance to step, lanes, optional maneuver bitmap), about once a second, delivered to a bound service via `registerServiceForNavUpdates(...)` / `TurnByTurnManager.readNavInfoFromBundle` (READ) | Structured and designed "for devices not designed for map-based navigation guidance" (READ), **but only inside an app that embeds the SDK**: it does not read the Google Maps app | Means building our own navigation app on Google Maps Platform; API key, billing and terms are **not stated on the page read (UNKNOWN; check before choosing)**; much larger scope |
| D | Own routing engine (Mapbox, HERE, GraphHopper…) | full control | Large project | Same scope problem as C, plus map data and licences |
| E | Android Auto / Car App Library `NavigationManager` | Navigation apps *send* trip data to a car host | Not usable: third parties cannot read Google Maps' data through it, and Android Auto mirroring is excluded by the brief | |
| F | AccessibilityService screen scraping | screen text | Rejected | Store-policy and privacy risk, very fragile, battery cost |
| G | A public Google Maps turn-by-turn API | | **None found** (absence noted, INFERRED) | |

**Recommendation:** a pluggable `NavSource` interface with **A (OsmAnd) as the first source** for the prototype: structured, offline, no per-version heuristics. **B (notification listener)** is a best-effort second source for Google Maps users, explicitly labelled "experimental", with manoeuvre id 0 (`generic`) whenever the bitmap cannot be classified. C is the long-term "proper" route only if a self-built navigation app is ever wanted.

## 3. Architecture

```
 ┌───────────────────── Android app "NavLink" (no root) ───────────────────────────┐
 │ NavSource (interface)                                                           │
 │   OsmAndSource ── AIDL bind to OsmAnd, navigation-update callback               │
 │   NotificationSource ── NotificationListenerService (system-bound)              │
 │        │ onUpdate(raw)                                                          │
 │        ▼                                                                        │
 │ Normaliser ── maps to doc 20 fields, manoeuvre table (§4), truncates names to 64│
 │        ▼                                                                        │
 │ NavStateStore ── sid (random per service start), seq (per sample), sampleTime  │
 │                  (elapsedRealtime), 1 Hz re-confirmation while source alive     │
 │        ▼                                                                        │
 │ NavLinkHttp ── /navlink/hello, /navlink/state, errors (doc 20 §4)               │
 │        ▼                                                                        │
 │ PcfEndpoint ── RFCOMM server (UUID 2AA1B750-4346-420E-80CF-8F38CE1AD163)        │
 │                ⇄ SLIP ⇄ minimal IPv4/TCP ⇄ HTTP/1.1 server on 192.168.1.1:80    │
 │                + minimal answers for host traffic (/app/properties …, UNKNOWN)  │
 │ LinkService ── foreground service type connectedDevice, only while the car is   │
 │                connected; started via companion-device presence                  │
 └─────────────────────────────────────────────────────────────────────────────────┘
 Voice: produced and played by the navigation app itself (phone → car over its normal Bluetooth audio). Not touched.
```

The NavLink part (store and HTTP handler) is tiny and is already specified and conformance-tested off-device (docs 20, 21). The **PCF endpoint is the large, risky component** (doc 19 §9.8). It must be written **independently** from public specifications (Bluetooth RFCOMM API, RFC 1055 SLIP, RFC 791 IPv4, RFC 9293 TCP, RFC 9112 HTTP/1.1). The AGPL reference must not be copied.

## 4. Field and manoeuvre mapping

| NavLink | OsmAnd (A) | Notification (B) | Nav SDK (C) |
|---|---|---|---|
| `st` | 1 while updates arrive; 2 on reroute if signalled (UNKNOWN how); 0 when updates stop or the notification is removed | 1 while the guidance notification is posted; 0 when removed | `NavState` ENROUTE→1, REROUTING→2, STOPPED→0 |
| `man` | `getTurnType()` + `isLeftSide()` + `getExitNumber()` → table below | bitmap classifier per app, else 0 | `Maneuver` enum (DEPART, STRAIGHT, TURN_LEFT, TURN_SLIGHT_LEFT, TURN_U_TURN_CLOCKWISE, ROUNDABOUT_*_CLOCKWISE/COUNTERCLOCKWISE, MERGE_LEFT, FORK_RIGHT, DESTINATION, DESTINATION_LEFT, FERRY_BOAT…) READ examples |
| `dist` | `getDistanceTo()` | parsed from text ("350 m"), localised | step distance |
| `road` | `getStreetName()` | parsed title/text | step road name |
| `cur` | not available | rarely | previous step's road (INFERRED) |
| `rd` / `rt` | `getLeftDistance()` / `getLeftTime()` | parsed if shown, else omitted | NavInfo remaining |
| `eta` | phone clock + `rt` (phone time zone) | parsed or phone clock + `rt` | phone clock + remaining time |
| `lim`, `spd` | not in `ADirectionInfo` (UNKNOWN elsewhere); `spd` from location if the app has the permission (optional, not needed) | no | not listed on the page |
| `dn` | 0 (auto) or the phone's dark-mode state | same | same |

When `st=1` but a required field is unknown, the phone uses `st=1` only if `man`, `dist`, `rd`, `rt` and `eta` are all known. Otherwise it sends **`st=0` with whatever optional fields it has, never invented values.** For source B this means guidance only when the notification exposes remaining time and distance (UNKNOWN per app). A v1.x optional field to allow partial guidance is a candidate for later.

Manoeuvre mapping sketch for OsmAnd. The `TurnType` value names are **INFERRED from general knowledge of OsmAnd, not read this phase**; verify against the API source before implementing.

| OsmAnd turn | NavLink |
|---|---|
| C (continue) | 2 STRAIGHT |
| TSLL / TL / TSHL | 3 / 4 / 5 |
| TSLR / TR / TSHR | 6 / 7 / 8 |
| TU / TRU | 9 / 10 |
| KL / KR | 11 / 12 |
| OFFR (off-route) | `st=2` or 0 |
| RNDB n (right-hand traffic) | 31..38 (n ≥ 8 → 38); unknown n → 30 |
| RNLB n (left-hand traffic) | 41..48; unknown → 40 |
| arrival (if reported) | 18 / 19 / 20 using `isLeftSide()` |

## 5. Lifecycle, sleep and battery

| Situation | Behaviour |
|---|---|
| Car not connected | **Nothing runs** except the system-bound notification listener (if enabled), which just stores the last guidance notification. No polling, no wakelocks. |
| Car connects (classic Bluetooth) | `CompanionDeviceManager` presence observation: "For Bluetooth classic devices this is triggered when the device connects/disconnects", and the deprecated variant notes "The app doesn't need to remain running in order to receive its callbacks" (READ). Needs `REQUEST_OBSERVE_COMPANION_DEVICE_PRESENCE` and a `CompanionDeviceService` (`onDevicePresenceEvent`, API 36 form; `onDeviceAppeared` on older) (READ). One-time association of the car (the head unit's Bluetooth address) by the user. |
| Start the service from the background | Allowed for "Companion Device Manager apps that declare `REQUEST_COMPANION_START_FOREGROUND_SERVICES_FROM_BACKGROUND`" (READ). There is **no** background-start exemption for Bluetooth events or notification listeners on that page (READ). |
| While connected | Foreground service, type `connectedDevice`: manifest permission `FOREGROUND_SERVICE_CONNECTED_DEVICE` (plus `FOREGROUND_SERVICE`), and at runtime e.g. a granted `BLUETOOTH_CONNECT` (READ). A persistent notification ("Connected to car"). OsmAnd is bound only while the service runs. |
| Phone screen off / Doze | The service keeps the RFCOMM server open. Incoming RFCOMM data from the unit's 1 Hz polls should wake the app (INFERRED; **measure**). The navigation app keeps the phone partly awake anyway while navigating (INFERRED). No partial wakelock planned; add one only if measurements show stalls. |
| No navigation active | The service stays up while the car is connected and answers `st=0` (the unit shows "No active route"). Cost is one small reply per second over Bluetooth (UNMEASURED). An optional "slow mode" (`poll`=5 000 in hello) is possible when idle; the next hello would restore 1 000. |
| Car disconnects | Presence event → stop the foreground service, unbind sources, close the RFCOMM server. |
| Process killed / phone restart | The next start has a new `sid`; the unit re-handshakes automatically (doc 20 §5; tested in doc 21). |
| Voice call | The unit's RAS layer refuses data during a voice call (doc 19 §1 row 10, INFERRED). The unit shows dimmed, then stale or disconnected, and recovers after the call. |

Battery principles: event-driven sources, no GPS use by NavLink itself, no network use (Bluetooth only), work only while the car is connected, and a single small JSON per poll. **Real consumption is UNKNOWN** until an implementation is measured on the owner's phone.

## 6. Permissions (none needs root)

`BLUETOOTH_CONNECT` (runtime, Android 12+); `FOREGROUND_SERVICE` and `FOREGROUND_SERVICE_CONNECTED_DEVICE`; `POST_NOTIFICATIONS` (Android 13+, for the service notification); `REQUEST_OBSERVE_COMPANION_DEVICE_PRESENCE`; `REQUEST_COMPANION_START_FOREGROUND_SERVICES_FROM_BACKGROUND`; notification access (special access, only if source B is enabled); a `<queries>` entry for OsmAnd's package to bind its AIDL service (INFERRED from Android 11+ package visibility).

## 7. Risks and unknowns

| # | Item | Status |
|---|---|---|
| 1 | The unit's PCF stack connects to *our* RFCOMM service and routes `192.168.1.1` traffic to it | REP-13 for 13.x, INFERRED for 12.x, **UNKNOWN for the unit's 11.02/5.9.6** |
| 2 | The host's own traffic (`/app/properties`, ACL/subscription, `lock_superapp`) needs answers the endpoint can give without the Fiat service | UNKNOWN; popups such as "PCF not connected" possible (doc 19 §9.3) |
| 3 | Conflict with an installed Fiat/Uconnect LIVE phone app that registers the same RFCOMM UUID | INFERRED risk; the prototype should require that app to be absent or disabled |
| 4 | Minimal TCP over SLIP: MTU, retransmission, window behaviour against the unit's stack | UNKNOWN; only testable on a unit (closed) |
| 5 | OsmAnd API: exact registration call, licence, update rate, reroute signalling | partly READ, rest UNKNOWN |
| 6 | Notification parsing per app, language and version | fragile by nature |
| 7 | Voice guidance audible through the car speakers without selecting the BT source | UNKNOWN, largest functional risk (doc 19 §7) |
| 8 | Companion presence on the owner's phone and Android version | UNKNOWN (the owner's phone model is not recorded in this project) |
| 9 | Google Navigation SDK terms and billing | UNKNOWN (not on the page read) |

## 8. Off-device verification plan (when implementation is approved)

1. Kotlin/JVM unit tests for `NavStateStore` and `NavLinkHttp` against the shared corpus `navlink/spec/examples/` (same expected codes as the C# and Python validators).
2. Run the phone's NavLink HTTP handler on a plain TCP socket (development build flag) and point the existing C# harness at it: `mono NavLink.Harness.exe live http://<phone>:<port> 60` over Wi-Fi or `adb forward`. This tests protocol conformance with the real unit-side client and no car.
3. Source adapters: OsmAnd on the phone with a simulated route (OsmAnd's own GPX simulation; availability INFERRED), checking the mapping table above.
4. SLIP/TCP layer: host-side loopback tests (SLIP over a socket pair against the Linux TCP stack) before any Bluetooth. **Nothing against the car** until a separate approval.

## 9. Explicitly not done

Android Auto or screen mirroring; root; reading data via accessibility; changing audio routing or volume; any Bluetooth pairing or connection to the car; any implementation code.

## 10. Sources read this phase (2026-12-17)

- Google Navigation SDK, turn-by-turn data feed: https://developers.google.com/maps/documentation/navigation/android-sdk/tbt-feed
- OsmAnd API demo: https://github.com/osmandapp/osmand-api-demo ; API sources: https://github.com/osmandapp/OsmAnd/tree/master/OsmAnd-api/src/net/osmand/aidlapi (incl. `navigation/ADirectionInfo.java`, `IOsmAndAidlInterface.aidl`, the latter only partly)
- Foreground service types: https://developer.android.com/develop/background-work/services/fgs/service-types
- Background-start restrictions: https://developer.android.com/develop/background-work/services/fgs/restrictions-bg-start
- NotificationListenerService: https://developer.android.com/reference/android/service/notification/NotificationListenerService (partly)
- CompanionDeviceManager: https://developer.android.com/reference/android/companion/CompanionDeviceManager
