# VP2 Companion (Android) — Phase S0.3: phone-side PCF link (offline)

Phone-side NavLink v1 software for the Uconnect VP2 project. **Nothing here connects to a car, a head unit or Bluetooth**: the PCF transport (S0.3, docs 53–55) runs over an in-process pipe or a
127.0.0.1 TCP bridge only. Architecture and results: [docs/44](../../docs/archive/44-phase-S0-android-companion.md), [docs/45](../../docs/archive/45-phase-S0-test-results.md),
open questions: [docs/46](../../docs/archive/46-phase-S0-open-questions.md); OsmAnd integration (S0.1): [docs/47](../../docs/archive/47-phase-S0.1-osmand-integration.md),
[docs/48](../../docs/archive/48-phase-S0.1-test-results.md).

```sh
export JAVA_HOME=$HOME/dev/jdk17
./gradlew --offline :navlink:testDebugUnitTest   # 69 JVM tests (cross-checks need python3, mono, mcs)
./gradlew --offline :pcf:testDebugUnitTest      # 50 JVM tests: SLIP, IPv4/TCP, HTTP, PCF contract
./gradlew --offline :app:assembleDebug           # debug APK, version 0.4.1
./gradlew --offline :app:lintDebug
```

- `pcf/` pure-Kotlin PCF link stack (SLIP, minimal IPv4/ICMP/TCP, HTTP/1.1, PCF router, DCC answer, link seam, virtual VP2)
- `navlink/` pure-Kotlin core (protocol, endpoint, reference client, layout, transports, mock provider, OsmAnd mapping + provider)
- `osmand-api/` OsmAnd's public AIDL client API, copied unmodified from OsmAnd `r5.5` (see `osmand-api/NOTICE.md`, GPLv3)
- `app/` diagnostic UI: Simulator / Loopback HTTP modes, navigation source Mock route / OsmAnd, 400×240 VP2 preview, route controls,
  fault injection, status incl. OsmAnd rows, JPEG measurement; OsmAnd binding (`OsmAndConnector`) and a foreground service while
  the OsmAnd source is selected

Using OsmAnd: select "OsmAnd" as source, then allow the app in OsmAnd (5.5+: "Allow access in OsmAnd…" → Navigation + My Position;
5.4: OsmAnd → Plugins → enable "VP2 Companion"). For a test drive without moving, enable OsmAnd's "OsmAnd development" plugin and turn on
"Simulate navigation" in the route settings.

Loopback from the PC: `adb forward tcp:18765 tcp:8765`, then `python3 tools/navlink_probe.py --seconds 60` or
`mono navlink/out/NavLink.Harness.exe live http://127.0.0.1:18765 20`. Debug launch extras and the `VP2S` status log: docs/47 §6.

PCF development modes (debug builds only): "PCF · virtual VP2 (dev)" runs the reference client through the whole SLIP/TCP/HTTP stack;
"PCF · TCP bridge (dev)" waits on 127.0.0.1:8766: `adb forward tcp:8766 tcp:8766`, then
`python3 tools/pcf_sim.py --connect 127.0.0.1:8766 --seconds 30` (or `am start ... --es transport pcfbridge`).

S0.4 Bluetooth mode (debug builds only, docs/58): "PCF · Bluetooth (dev)" (`--es transport pcfbt`) opens a secure RFCOMM
server on the PCF UUID 2AA1B750-4346-420E-80CF-8F38CE1AD163 and asks for BLUETOOTH_CONNECT. From a paired Linux/BlueZ host:
`python3 tools/pcf_sim.py --rfcomm PHONE_ADDR --seconds 30`; raw throughput: `--es bttest on` on the phone, then
`python3 tools/rfcomm_throughput.py PHONE_ADDR`. Never selected for a car without a separate decision.

S0.4.1 (docs/59): debug-only "Answer DCC handshake (dev)" chip / `--es dcc on|off`, applied to the next PCF link only
(the status row shows this link's and the next link's mode). Release builds always answer.
