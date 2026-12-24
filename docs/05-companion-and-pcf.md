# 05 — Phone link: NavLink, VP2 Companion and the PCF Bluetooth channel

This track is separate from the plugin work. The goal is to show phone navigation (or later images) on the VP2. The phone part
and the protocol are built and tested off-car. **Nothing has been sent to the car yet.**

## 1. Pieces

| Piece | Where | State |
|---|---|---|
| **NavLink v1** protocol (turn/distance/street JSON over HTTP) | `navlink/` (spec, C# core + harness, simulator, mock-ups; `./run_tests.sh`) | off-device, tested (archive/20–23). **Core ran on the unit 2026-12-24** (`src/NavProbe`, stick EXE, over the car's PCF link): 1 Hz polling, 0 invalid, requests 86–243 ms |
| **VP2 Companion** Android app | `android/VP2Companion/` (Kotlin: `navlink`, `pcf`, `app`) | **0.6.0** (versionCode 13, **on the Redmi**, 2026-12-24): guarded answering can serve NavLink (`--es answerNav on`: the engine's endpoint and current source, still only TCP .1:80 → .2); adb extras `route=start|stop|next`, `speed=1|5|20`; answer log cap 4 MB. **0.5.1** (versionCode 12): 0.5.0 plus `GET /bench?n=N` (1..256 KB of `a..z` pattern bytes, guarded config only; 404 elsewhere) for the M4 throughput test. **0.5.0** (versionCode 11): 0.4.5 plus guarded answering (M4), Pi-rehearsed and car-tested. **0.4.5** (versionCode 10): 0.4.4 plus `SystemClock.elapsedRealtime` for the PCF answering stack, NavLink and the RFCOMM throughput test (`nanoTime` stops in deep sleep); 142 JVM tests pass; **not built, installed or rehearsed**. **0.4.4** (versionCode 9, on the Redmi): Observe holds one link for 3 minutes; rehearsed against the Pi ([42](42-m1-m3-test-plan.md) §10) |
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
| Throughput: RFCOMM phone → Pi ≈ 225 kB/s. **Car link (2026-12-24): phone → unit over PCF/SLIP/TCP 154 KB/s for 256 KB (≈164 KB/s while flowing), 134–139 KB/s for 64 KB; TCP connect 35–70 ms, first byte ≈ 50–110 ms after connect, MSS 966.** Projection estimate ≈ 1–5 fps | **VERIFIED** (Net.exe on the unit, [03](03-device-log.md)) / estimate |

## 3. Next steps on this track (each needs an owner go)

1. ~~Repeat Observe now that LIVE is installed: does the host also dial **192.168.1.1:80**?~~ **Yes (2026-12-24, [03](03-device-log.md)):** SLIP TCP SYN 192.168.1.2 → 192.168.1.1:80, every 30 s with retries at +3/+9 s, from right after the RFCOMM connect; no .100:50001 seen. Next: guarded answering (only .1:80), Pi rehearsal first (M4).
2. ~~A guarded answering mode (0.5.0)~~ **Built and rehearsed on the Pi (2026-12-24, PASS):** `PcfGuardedAnswerer` (`pcf/…/Guarded.kt`): only TCP 192.168.1.2 → 192.168.1.1:80; no DCC, ping or RST; `.100` never answered; output filter (only TCP from :80 to the unit); **mandatory Bluetooth peer allowlist** (`--es answerPeers MAC`), others closed with nothing sent; file log `files/m4-guarded.log`; limits 3 links / 180 s hold / 10 min. **Car test PASS (2026-12-24, [03](03-device-log.md)):** the unit polls `GET /app/properties?network_type=…&environment=PROD` once a minute, takes our `network_type=6` (NoInternetConnection) and asks nothing else; LIVE stays usable. **Throughput measured the same day** from our own EXE on the unit (`src/NetProbe/Net.exe`, HTTP to 192.168.1.1:80 over PCF): ≈154 KB/s. **Any process on the unit can reach the phone at 192.168.1.1 while the PCF link is up.** Next: NavLink over the car's PCF link.
3. ~~NavLink in the car~~ **Protocol proven on the car link (2026-12-24, [03](03-device-log.md)):** `vp2shot.py nav 120 --it` runs the portable `navlink/core` client as a stick EXE against companion 0.6.0 (guarded, `answerNav=on`, mock route at 5×): whole route Via Roma → SS 36 → Via Manzoni → "Sei arrivato", 120 requests all 200, 117 states accepted, 0 invalid/timeouts, 86–243 ms per request. **Plugin on the unit (same day): HelloNav 0.1.1** (`src/HelloNav`, folder `PLUG_HelloNav_v0_1_1`, ID 990300, tile "NavLink") draws the whole guidance screen from the phone's mock route over the car link, recovers from a link drop by itself, and stops polling on BACK/focus loss ([03](03-device-log.md), [screenshots](../assets/navlink-car-2026-12-24/)). **Next:** OsmAnd as the source (a real route), answering outside the 10-minute guarded window for real drives, and a day theme.

4. **Google Maps as the route source: decided 2026-12-24, NOT STARTED (owner: "notification it is", parked for UI work).**
   Google Maps has no public turn-by-turn API, so a new `NavigationProvider` in the companion reads its navigation
   notification (`NotificationListenerService`, one-time "notification access" grant, no root). The car side (PCF,
   NavLink, HelloNav) does not change.
   - **Data:** next-turn distance and road from the text, ETA / time / distance left; the turn type primarily by matching
     the notification's arrow bitmap against a library of known arrows (stabler than wording), the Italian/English text
     as fallback. Not available: speed limit, lanes. Updates only when Maps refreshes the notification (every few s):
     interpolate the distance on the phone or accept steps.
   - **Failure rule:** a notification it does not recognise becomes "no route" on the car, never a guessed manoeuvre.
   - **First step when resumed:** record real Google Maps navigation notifications on the Redmi (started over adb) to
     build the parser and the arrow library from data, with tests from those samples. Check then that the current
     notification still carries the arrow bitmap and the distance (UNVERIFIED).
   - **Risks:** unofficial (format changes break it until updated); Maps must run on the phone that holds the PCF link.
   - **Rejected for now:** Android Auto's navigation-status channel (best structured data, but needs a fake head unit and
     a certificate extracted from Google software: grey, and a large protocol), Google Routes API + own guidance (own
     guidance engine, cost, Maps Platform terms may forbid real-time navigation: unchecked), accessibility scraping of
     the Maps UI (more fragile, no gain). Android Auto stays possible later as a provider swap.

Roadmap: S1 plugin loads (**done**) → S2 local image loop → S3 PCF link and throughput (**done**) → S4 NavLink in the car (**done**: protocol and plugin, mock route) → S5+ images and
projection experiments (archive/42; options A/B/C in archive/38).
