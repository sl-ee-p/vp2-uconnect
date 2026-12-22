# HANDOFF — VP2 Uconnect (2026-12-22)

**Read first:** [docs/01-status.md](docs/01-status.md) (state, hard rules), [docs/24 §0](docs/24-evidence-and-unknowns.md) (what is
seen on the unit and what is not) and [docs/02-plugin-guide.md](docs/02-plugin-guide.md) (recipe).

## Where we are

- **HelloApp 0.2 runs on the unit** (`PROG\PLUG_Hello2`): tile, screen, touch. Record: [docs/03](docs/03-device-log.md).
- **M1 off-car work is done:** `src/PluginKit/SafePlugin.cs`, HelloApp 0.3.0, `tools/vp2plug.py`, `remove-hello2`, tests. HelloApp 0.3.0 is
  **not installed**.
- **Docs 06–41 (Gemini, 2026-12-21)** are offline research. A review on 2026-12-22 corrected overstated claims and kept the findings.
- No device contact since HelloApp 0.2 and the owner's check.
- **Public repo:** https://github.com/sl-ee-p/vp2-uconnect. History was rewritten before publishing: VIN and Bluetooth addresses redacted,
  `archive/15` (third-party forum posts) left out. **Before every push, check new stick listings and logs for the VIN and MACs.**

## Conclusions to build on

| Topic | Conclusion | Evidence | Doc |
|---|---|---|---|
| Direction | Hybrid: our dashboard and navigation in a LIVE plugin; factory screens stay | Plugin route DEVICE, the rest STATIC | [39](docs/39-custom-ui-architecture-options.md) |
| Limits | No Home replacement, no overlay on Radio/Media, no reskin; no API for EQ, settings, brightness, climate or answering calls | STATIC | [37](docs/37-ui-revamp-feasibility.md), [38](docs/38-factory-service-integration.md) |
| Leaving our UI | Bezel keys RADIO, MEDIA, SETTINGS, PHONE, APPS. **No TRIP key** | Keys DEVICE (photo), focus switch STATIC | [40](docs/40-ui-input-focus-and-lifecycle.md) |
| Radio, media, audio, phone, TTS | Real-looking backends. Radio/media have no shipped callers, and reads may have side effects | STATIC | [34](docs/34-factory-api-and-hidden-capabilities.md), [38](docs/38-factory-service-integration.md) |
| Graphics | Draw in one persistent widget; never cache changing images (no single-image eviction); cache is flushed on focus loss | STATIC | [33](docs/33-graphics-and-multimedia-performance.md), [41](docs/41-ui-performance-and-rendering-constraints.md) |
| PCF | LIVE should poll `192.168.1.1:80` from boot; polling only, no push | STATIC; unseen on the car | [28](docs/28-phone-integration-findings.md), [32](docs/32-pcf-protocol-deep-analysis.md) |
| APPS shortcut (standalone EXE) | Credible later route. Needs a live `.reg` readback, unsigned-EXE proof, two-layer rollback (live HKLM + `.reg`) and a Rule #5 change | STATIC | [06](docs/06-appmanager-reverse-engineering.md), [25](docs/25-standalone-app-implementation-spec.md), [30](docs/30-appmanager-complete-reference.md) |
| Recovery | Bootloader fallback exists in code only. **Do not rely on it** | STATIC, behaviour UNKNOWN | [35](docs/35-failure-isolation-and-recovery.md) |
| Forbidden call | `HMI1:` `0x11012` (`hs_changeImgResource`): no bounds checks in the factory HMI | STATIC | [31](docs/31-hmi-extension-point-catalogue.md) |

## Next milestone: finish M1 on the car, with M3 on the same ignition cycle

**Plan: [docs/42](docs/42-m1-m3-test-plan.md) (draft, awaiting approval).** It has four separate goes (A–D), and per step the action, expected
result, failure condition and rollback. Three points that are easy to miss:

- Judge HelloApp 0.3.0 only **after** the ignition cycle: it looks like 0.2, and 0.2 may stay loaded until a restart.
- Companion **0.4.4** holds one Observe link for 3 minutes (0.4.2: 3 × 10 s, too short to prove silence). Rehearsed on the locked Redmi against
  the Pi: passed. The future answering build is called **0.5.0**.

**On hold: no access to the car for now (owner, 2026-12-22).** Settled: longer Observe hold, test Redmi, current stick and TC1 port. All
off-car preparation that needs no stick is done. **Open:** goes A–D. Whether HelloApp covers LIVE's top bar will come from the session 2 photo.

## After that

- **M2a — rendering:** draw and decode times, free memory, knob and hard keys, focus loss and return.
- **M2b — factory services:** parked, one API at a time, simplest first.
- **Before M2 (code, not started):**
  - `SafePlugin` guards lifecycle overrides only. Add guards for paint, clicks, timers and threads.
  - `PluginTrace` stops for good once its file reaches 16 KB, and 0.2 and 0.3 share `HelloTrace.txt`. M2 results need their own file.
- **Before M4 (code, not started):** the answering PCF stack and NavLink engine also use `System.nanoTime()`, which stops while the phone sleeps.
  Check their timeouts on a locked phone (same defect as Observe 0.4.3, docs/42 §10).
- **M4 — navigation on the dash:** guarded phone answer mode (only `192.168.1.1:80`, Pi rehearsal first), then a throughput test, then the
  NavLink plugin. Voice over phone A2DP is probably silent while listening to FM; factory TTS is the candidate fix.
- **Rule questions for the owner:** Rule #1 (motion state, `ECO1:`, `Proxi`/`Powernet*`, VIN) and Rule #5 (folder names other than
  `PLUG_Hello*`).
- **Later:** dashboard framework and standalone EXE, only after M1–M2 results.

## Not verified

- On the unit: `vp2plug.py`, HelloApp 0.3.0 and every removal script. The full list is in [docs/24 §0](docs/24-evidence-and-unknowns.md).
- In the review: the Python tests were re-run (75 run, 2 skipped, 0 failed). NavLink (70/70) and Android tests were **not** re-run. Gemini's
  disassembly was spot-checked, not repeated.
