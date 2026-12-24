# 05 — Phone link: NavLink, VP2 Companion and the PCF Bluetooth channel

This track is separate from the plugin work. The goal is to show phone navigation (or later images) on the VP2. The phone part
and the protocol are built and tested off-car. **Nothing has been sent to the car yet.**

## 1. Pieces

| Piece | Where | State |
|---|---|---|
| **NavLink v1** protocol (turn/distance/street JSON over HTTP) | `navlink/` (spec, C# core + harness, simulator, mock-ups; `./run_tests.sh`) | off-device, tested (archive/20–23) |
| **VP2 Companion** Android app | `android/VP2Companion/` (Kotlin: `navlink`, `pcf`, `app`) | **0.5.0** (versionCode 11, **on the Redmi**, 2026-12-24): 0.4.5 plus guarded answering (M4), Pi-rehearsed. **0.4.5** (versionCode 10): 0.4.4 plus `SystemClock.elapsedRealtime` for the PCF answering stack, NavLink and the RFCOMM throughput test (`nanoTime` stops in deep sleep); 142 JVM tests pass; **not built, installed or rehearsed**. **0.4.4** (versionCode 9, on the Redmi): Observe holds one link for 3 minutes; rehearsed against the Pi ([42](42-m1-m3-test-plan.md) §10) |
| PCF simulator | `tools/pcf_sim.py` (SLIP/IPv4/TCP/HTTP, `--rfcomm`, `--connect`) | tested (`tools/tests/`) |

VP2 Companion status (archive/44–61):
- Takes real OsmAnd navigation via AIDL V2. Runs as a specialUse FGS and survives 33 min of screen-off Doze.
- Own PCF stack: SLIP, minimal IPv4/ICMP/TCP, HTTP/1.1, router, DCC answer.
- Debug modes: PCF virtual, TCP bridge, Bluetooth RFCOMM server (UUID 2AA1B750), and **Observe** (listens and logs, never
  writes).
- Verified on emulator API 36, the spare Redmi (LineageOS) and the Pi as the "unit". Deadlock D1 was fixed in 0.3.1.

## 2. PCF facts

| Fact | Evidence |
|---|---|
| The unit is the RFCOMM **client** (COM8, UUID 2AA1B750), triggered by HFP; framing is **SLIP** over RAS "direct" null-modem | STATIC (archive/49) |
| ~9 s after HFP connects, the VP2 SDP-searches 2AA1B750 (twice), once per session | **VERIFIED** (archive/62) |
| A fresh ignition cycle is needed to re-trigger the search | **VERIFIED** (archive/63, 64) |
| After connecting it sends a SLIP/TCP SYN **192.168.1.2:49155 → 192.168.1.100:50001**, no DCC; redials 0.8 s after close | **VERIFIED** (archive/64) |
| 192.168.1.100:50001 = SWL MediaDetector / LT trace server (SMB software-load share) | STATIC. **Hard rule: never answer it** |
| The LIVE plugin API reaches the phone through `BasicPcfConnection` (HTTP to 192.168.1.1:80, `x-pcf-*` headers) | STATIC; never seen on the link yet |
| Throughput: RFCOMM phone → Pi ≈ 225 kB/s; the car's link is unmeasured. Projection estimate ≈ 1–5 fps | test / estimate (archive/40, 58) |

## 3. Next steps on this track (each needs an owner go)

1. ~~Repeat Observe now that LIVE is installed: does the host also dial **192.168.1.1:80**?~~ **Yes (2026-12-24, [03](03-device-log.md)):** SLIP TCP SYN 192.168.1.2 → 192.168.1.1:80, every 30 s with retries at +3/+9 s, from right after the RFCOMM connect; no .100:50001 seen. Next: guarded answering (only .1:80), Pi rehearsal first (M4).
2. ~~A guarded answering mode (0.5.0)~~ **Built and rehearsed on the Pi (2026-12-24, PASS):** `PcfGuardedAnswerer` (`pcf/…/Guarded.kt`): only TCP 192.168.1.2 → 192.168.1.1:80; no DCC, ping or RST; `.100` never answered; output filter (only TCP from :80 to the unit); **mandatory Bluetooth peer allowlist** (`--es answerPeers MAC`), others closed with nothing sent; file log `files/m4-guarded.log`; limits 3 links / 180 s hold / 10 min. **Car test PASS (2026-12-24, [03](03-device-log.md)):** the unit polls `GET /app/properties?network_type=…&environment=PROD` once a minute, takes our `network_type=6` (NoInternetConnection) and asks nothing else; LIVE stays usable. Next: the RFCOMM throughput test, then NavLink.
3. Then a NavLink plugin on the unit. The plugin route is now proven ([02](02-plugin-guide.md)).

Roadmap: S1 plugin loads (**done**) → S2 local image loop → S3 PCF link and throughput → S4 NavLink in the car → S5+ images and
projection experiments (archive/42; options A/B/C in archive/38).
