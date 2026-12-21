# NavLink v1: phone-assisted navigation prototype (off-device only)

The phone computes navigation; the VP2 shows the next manoeuvre. Specification: [docs/20](../docs/archive/20-navlink-v1-spec.md).
Prototype and test results: [docs/21](../docs/archive/21-navlink-prototype.md). UI: [docs/22](../docs/archive/22-navigation-ui-design.md).
Android side (design only): [docs/23](../docs/archive/23-android-endpoint-design.md).

**Nothing here has been run on, installed on or connected to a head unit.** The portable core has no Continental dependency.

```
./run_tests.sh              # build with Mono mcs, 46 C# tests + 24 Python tests
./run_tests.sh --mockups    # also regenerate icons and the 48 mock-up screens (needs node, playwright-core, Chromium)
```

| Dir | Contents |
|---|---|
| `spec/` | manoeuvre table, valid/invalid example corpus with expected error codes |
| `core/` | unit-side C# (ISO-2 subset): JSON reader, validation, client state machine, display model, 400×240 layout |
| `tests/` | C# unit tests and runner |
| `harness/` | off-device driver: `pipe` (co-simulation), `live URL SECS` (HTTP), `mockup OUTDIR` |
| `sim/` | Python phone simulator: route, endpoint, fault injection, second validator, co-simulation, HTTP server, tests |
| `mockup/` | icon generator, rasteriser, rendered screens in `mockup/out/` |
| `out/` | build output (regenerable) |
