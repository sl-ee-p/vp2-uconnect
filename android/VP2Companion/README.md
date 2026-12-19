# VP2 Companion (Android) — Phase S0.1: OsmAnd source on a real phone

Phone-side NavLink v1 software for the Uconnect VP2 project. **Nothing here connects to a car or a head unit**: the PCF transport is a
placeholder. Architecture and results: [docs/44](../../docs/44-phase-S0-android-companion.md), [docs/45](../../docs/45-phase-S0-test-results.md),
open questions: [docs/46](../../docs/46-phase-S0-open-questions.md); OsmAnd integration (S0.1): [docs/47](../../docs/47-phase-S0.1-osmand-integration.md),
[docs/48](../../docs/48-phase-S0.1-test-results.md).

```sh
export JAVA_HOME=$HOME/dev/jdk17
./gradlew --offline :navlink:testDebugUnitTest   # 48 JVM tests (cross-checks need python3, mono, mcs)
./gradlew --offline :app:assembleDebug           # debug APK, version 0.2.0
./gradlew --offline :app:lintDebug
```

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
