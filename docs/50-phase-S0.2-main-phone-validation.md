# 50 — Phase S0.2: main-phone validation (OsmAnd 5.5.4, HyperOS)

Phase S0.2 Track A (2026-12-19). The owner's **main phone** over Wireless debugging; no car, no VP2, no Bluetooth to the car, no PCF.
Results: doc 51. Previous phone work: docs 47–48 (spare phone, OsmAnd 5.4.7). Track B (offline PCF analysis): doc 49.

## 1. Phone and software (CONFIRMED with `getprop` / `dumpsys package`)

| | Value |
|---|---|
| Model | Xiaomi Redmi Note 13 Pro, 23117RA68G ("emerald", EEA) |
| System | HyperOS 3.0 (OS3.0.303.0.WNFEUXM), Android 16, API 36 |
| OsmAnd | `net.osmand` **5.5.4** (free, Play), maps `Italy_lombardia_europe.obf` + world basemap |
| VP2 Companion | 0.2.0 debug, rebuilt from the S0.1 tip before testing and installed over the old copy (owner confirmed HyperOS's install prompt) |
| Connection | Wireless debugging at the address the owner gave; no network scan |

The companion code is **unchanged from S0.1** (no Kotlin change was needed in S0.2).

## 2. OsmAnd 5.5 access (owner action)

The companion opened OsmAnd's own dialog ("Allow VP2 Companion to use OsmAnd?", screenshot `assets/s02/01_osmand55_permission_dialog.png`)
via the debug launch extra `--ez allow true` (doc 47 §6). Before asking, the owner was told what each group allows:

- **Navigation**: subscribe to OsmAnd's navigation callback (next-turn type and distance).
- **My Position**: `getAppInfo()`: current/next street names, roundabout exit, remaining time/distance, arrival time, and OsmAnd's last known
  location. The companion reduces the location to present/absent and never stores or logs coordinates (doc 47 §3).

Neither group touches Android's location permission or any phone setting; both can be revoked in OsmAnd → Plugins. **The owner tapped Allow
with both groups on.** Nothing was automated: HyperOS blocks injected input anyway (doc 47 §1).

Route simulation needed OsmAnd's free "OsmAnd development" plugin. The owner enabled it, planned Milano Piazza del Duomo → Monza Villa Reale
(same route as S0.1) and turned on "Simulate navigation" in the route preparation settings.

## 3. Method

- **Data path:** OsmAnd 5.5.4 → AIDL V2 → companion `OsmAndProvider` → unchanged NavLink endpoint → (a) the on-phone virtual VP2 preview,
  (b) loopback HTTP + `adb forward tcp:18766 tcp:8765` → `tools/navlink_probe.py` (every body through the Python validator) and the C#
  reference client `NavLink.Harness.exe live`.
- **Ground truth:** OsmAnd's own screen at the same moment (screenshots), the companion's 1 Hz `VP2S` status log (no coordinates).
- **Background / HyperOS:** only **read-only** queries: `dumpsys power` (wakefulness), `dumpsys deviceidle` (Doze state),
  `dumpsys activity processes` (procState, oom_adj, frozen), `am get-standby-bucket`, `dumpsys deviceidle whitelist`, `cmd appops get`,
  `dumpsys battery`, `dumpsys batterystats --charged <pkg>` (read, **not reset**), and the `events` log buffer filtered for the two
  packages (`am_kill`, `am_freeze`, `am_proc_died`). Capture scripts reconnect adb if Wi-Fi drops. **No phone setting was changed**:
  battery optimisation, autostart, background restrictions and developer options stay as the owner had them.
- **Screen-off run:** OsmAnd in front, simulation running, screen turned off by the owner, phone unplugged and untouched for the rest of the
  route (≈ 35 min), the probe polling at 1 Hz over adb the whole time.

## 4. Test list (from the S0.2 brief) and where each is answered

| # | Test | Where |
|---|---|---|
| 1 | OsmAnd service connection (5.5.4, both groups) | doc 51 §2 |
| 2 | Simulated navigation | doc 51 §2 |
| 3 | Current road and manoeuvre | doc 51 §2 |
| 4 | Distance, ETA, remaining route | doc 51 §2 |
| 5 | Roundabout exits | doc 51 §2 |
| 6 | Final approach and ARRIVED | doc 51 §2 |
| 7 | Route cancellation → NO_ROUTE | doc 51 §2 |
| 8 | OsmAnd restart and reconnection | doc 51 §2 |
| 9 | Companion service restart | doc 51 §2 |
| 10 | NavLink session and sequence recovery | doc 51 §2 |
| 11 | Virtual VP2 shows the correct information | doc 51 §2 (preview screenshots, C# client) |
| 12 | Comparison with OsmAnd 5.4.7 (spare phone) | doc 51 §4 |
| 13 | HyperOS foreground-service stability, screen-off, battery | doc 51 §5 |

## 5. What differs between OsmAnd 5.4.7 and 5.5.4 (summary, details doc 51 §4)

The interface is identical (doc 47 §2); the access step differs: 5.4 has a per-app switch in OsmAnd → Plugins, 5.5 has the two-group dialog.
With both groups allowed, 5.5.4 delivers the same fields with the same semantics, so no code change was needed.
