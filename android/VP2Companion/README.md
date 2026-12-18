# VP2 Companion (Android) — Phase S0, simulation only

Phone-side NavLink v1 software for the Uconnect VP2 project. **Nothing here connects to a car or a head unit**: the PCF transport is a
placeholder. Architecture and results: [docs/44](../../docs/44-phase-S0-android-companion.md), [docs/45](../../docs/45-phase-S0-test-results.md),
open questions: [docs/46](../../docs/46-phase-S0-open-questions.md).

```sh
export JAVA_HOME=$HOME/dev/jdk17
./gradlew --offline :navlink:testDebugUnitTest   # 39 JVM tests (cross-checks need python3, mono, mcs)
./gradlew --offline :app:assembleDebug           # debug APK, version 0.1.0
```

- `navlink/` pure-Kotlin core (protocol, endpoint, reference client, layout, transports, mock provider, OsmAnd turn mapping)
- `app/` diagnostic UI: Simulator / Loopback HTTP modes, 400×240 VP2 preview, route controls, fault injection, status, JPEG measurement

Loopback from the PC: `adb forward tcp:18765 tcp:8765`, then e.g. `mono navlink/out/NavLink.Harness.exe live http://127.0.0.1:18765 6`.
