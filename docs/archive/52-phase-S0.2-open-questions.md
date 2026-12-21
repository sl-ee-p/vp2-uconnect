# 52 — Phase S0.2: open questions

Ranked by how much the answer changes the next step. Project-wide list: doc 43 (Q0 "does a custom plugin load" is still first overall).
Nothing here authorises car, head-unit, Bluetooth-to-car or PCF tests.

## Communication (Track B, doc 49)

| # | Question | Why it matters | Evidence now | Next step |
|---|---|---|---|---|
| B1 | Does the unit's unimodem run the DCC `CLIENT` → `CLIENTSERVER` exchange on the PCF port, or is it skipped? | If it runs and the phone stays silent, the dial fails after the retries | Code and default strings present in `UNIMODEM.DLL`; no override found; the 13.x reference works without answering (REP-13) | Phone endpoint answers an exact `CLIENT` before the first SLIP END (harmless both ways). Settled only by a live link (closed) |
| B2 | What MSS, window and retransmission timers does CE's TCP use on this link, and does it send ICMP or anything besides TCP to 192.168.1.1? | Sizing the phone's TCP engine | UNK on 12.x; the reference handles MSS options and ICMP echo (REP-13) | Keep the phone TCP tolerant (any MSS ≥ 256, retransmission, ICMP echo) |
| B3 | What is the Bluetooth H4 UART rate (registry value `baud` in the BT transport key)? | Sets the throughput ceiling; old 46/92 KB/s figure withdrawn | Cold-boot default 115200 CONFIRMED; warm rate only in a registry value not present uncompressed in the package | Static: look for the compressed default registry (hive) in the OS image; otherwise S3 measurement |
| B4 | Does an active phone call block or drop PCF? | Navigation during a call | The "no data in voice call" rule is in the Connection Manager RAS provider; PCF dials RAS directly | Static trace of `CVTOPCFLINKSRV` `handleBTNotif` paths; else live (closed) |
| B5 | What does the host show or do when `/app/properties` answers but upstream (subscription, Nuance, notification) requests fail? | User-visible popups or retries while NavLink runs | Poll loop decoded (15 s retry, 60 s long wait); UI reaction partly traced (doc 19) | IL trace of `SubscriptionManager` / `SendAclError` handlers (static) |
| B6 | ~~`NetworkTechnology` enum values on 12.x~~ **answered (S0.2):** 5 = WiFi, 6 = NoInternetConnection, full list in doc 49 §5 | Neutral `/app/properties` values | CONFIRMED (Constant table) | Open part: how the host behaves with 6 (fewer upstream calls?), static IL trace of `NetworkTechnologyChanged` listeners |
| B7 | Does CF 3.5 `HttpWebRequest` with `WebProxy("192.168.1.1")` really send absolute-form targets to 192.168.1.1 itself (not bypass the proxy)? | The phone HTTP layer must accept both forms | HTTP proxy rule + reference parses absolute form (REP-13) | Already handled in the simulator; the future Kotlin PCF transport must normalise targets (doc 49 §6) |
| B8 | Android: can an app hold an RFCOMM **server** with that UUID while the phone is HFP-connected to the car, and does Android require the secure (encrypted) socket? | Feasibility of the phone end | API exists (`listenUsingRfcommWithServiceRecord`); the unit sets the encrypt flag | Phone-only test against a PC RFCOMM client (no car); needs a separate approval |

## Phone side (Track A, docs 50–51)

| # | Question | Why it matters | Evidence now | Next step |
|---|---|---|---|---|
| A1 | Does the companion keep running for hours with the screen off on HyperOS, without the adb probe keeping Wi-Fi busy? | Real drives are long; the probe is extra network activity | See doc 51 §6 (≈ 35 min screen-off run with the probe) | A longer run, logging only (no probe), once the owner agrees |
| A2 | OFFR / recalculating with real driving | Simulation never leaves the route | Unit tests only | Owner's real drive with OsmAnd + companion (phone only, no car link) |
| A3 | `current_turn_name` sometimes differs from OsmAnd's own street bar | Which street the unit shows as "current" | Seen on 5.5.4 (doc 51 §3) | Compare more samples; consider showing `cur` only when stable |
| A4 | Lane guidance in NavLink v1 (doc 46 Q3) | OsmAnd 5.5.4 provides lanes too | Unchanged | Owner decision |
| A5 | Speed and speed limit are not in OsmAnd's AIDL (OsmAnd shows both) | `spd`/`lim` stay empty | Confirmed again on 5.5.4 | Optional: 5.5's `getMapWidgetValues` (formatted strings) or the phone's own location |
