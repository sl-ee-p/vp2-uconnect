# 47 — Phase S0.1: OsmAnd → NavLink integration (real phones)

Phase S0.1 (2026-12-19) connects the S0 companion (doc 44) to a real navigation app, **OsmAnd**, on real Android phones and feeds the
OsmAnd-derived data through the unchanged NavLink v1 endpoint to the virtual VP2, the Python validator and the C# reference client.
**Nothing touched the car or the VP2**: no Bluetooth to the car, no USB stick, no head-unit install, no PCF. The NavLink protocol, the C# core
and the Python simulator are unchanged. Test results: doc 48. Evidence legend: doc 34 §0 (CONFIRMED = read or measured by me here).

## 1. Phones and installed OsmAnd (CONFIRMED, read with `adb shell dumpsys package` / `getprop`)

| | Owner's main phone | Test phone (owner's spare, used for all device tests) |
|---|---|---|
| Model | Xiaomi Redmi Note 13 Pro (23117RA68G, "emerald") | Xiaomi Redmi Note 10 Pro (M2101K6G, "sweet") |
| System | HyperOS 3.0 (OS3.0.303.0.WNFEUXM), Android 16, API 36 | LineageOS 23.2 nightly 2026-11-26, Android 16, API 36, user build |
| OsmAnd | `net.osmand` **5.5.4** (versionCode 5504), Play Store, free | `net.osmand` **5.4.7** (versionCode 5407), sideloaded, free |
| OsmAnd's own location permission | not granted | not granted (simulation does not need it) |
| Connection | Wireless debugging, paired once (code used only for `adb pair`, stored nowhere) | Wireless debugging, already paired |

On the main phone the app was installed (owner confirmed the HyperOS install prompt) and Tests A–B ran (doc 48 §2). HyperOS refuses injected
input (`INJECT_EVENTS`) unless "USB debugging (Security settings)" is turned on, which is a phone setting, so it was **not** changed. The owner then
handed over the spare test phone for the remaining tests ("run all the tests you want").

## 2. The interface actually exposed (CONFIRMED on both phones + OsmAnd sources)

Exported by the installed packages (dumpsys): services `net.osmand.aidl.OsmandAidlService` (V1, `net.osmand.aidl.*`) and
**`net.osmand.aidl.OsmandAidlServiceV2`** (V2, `net.osmand.aidlapi.*`), no permission attribute; 5.5.4 also exports the activity
`net.osmand.aidl.REQUEST_PERMISSIONS`. OsmAnd declares only signature permissions (`SERVICE_PERMISSION`, `DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION`),
so a third-party app needs **no Android permission** to bind. The API definitions were read from OsmAnd's public repository, branches `r5.5`
(commit `b6a489f`) and `r5.4` (no decompilation of the installed APKs):

- **Interface compatibility 5.4 ↔ 5.5:** the 99 methods of 5.4's `IOsmAndAidlInterface.aidl` are an unchanged prefix of 5.5's 110 (AIDL
  transaction codes follow declaration order), `IOsmAndAidlCallback` is identical, and `ADirectionInfo`/`AppInfoParams` and the server-side
  code that fills them are identical. One client built from r5.5 therefore works with both installed versions (verified: doc 48).
- **Access control differs:**
  - **5.4.x:** a calling package is allowed only when it is *enabled* in OsmAnd → Plugins (it appears there as "VP2 Companion · Third-party app"
    after its first call; default off). No dialog exists.
  - **5.5.x:** per-group permissions (`AidlPermissionGroup`). `registerForNavUpdates` is in group **navigation**, `getAppInfo` in group
    **location** ("My Position"); neither is granted by default. The app asks with
    `startActivityForResult(Intent("net.osmand.aidl.REQUEST_PERMISSIONS").setPackage(pkg).putExtra("groups", arrayOf("navigation","location")))`;
    OsmAnd shows its own dialog (seen on the main phone, doc 48 screenshot) and returns `granted_groups`.
  - Refusal is silent at the API level: `registerForNavigationUpdates` returns `-1`, `getAppInfo()` returns `null`; OsmAnd logs
    `Request AIDL API V2 for registerForNavUpdates from com.slp.vp2companion enabled: false`.
- **The URL/intent API (`osmand.api://navigate…`) is not usable from adb** in 5.5: it needs the navigation group and a caller known through
  `startActivityForResult`. Not used.

### What the two documented readings carry

| Reading | How | Fields that OsmAnd actually fills |
|---|---|---|
| `IOsmAndAidlCallback.updateNavigationInfo(ADirectionInfo)` after `registerForNavigationUpdates(ANavigationUpdateParams{subscribeToUpdates=true}, cb)` | event-driven, fired on OsmAnd route-data updates (measured ≈ 0.5–1 per second while moving) | `distanceTo` (m to the next turn) and `turnType` (int); **off route:** `turnType = OFFR (12)` and `distanceTo = deviation in m`; **no next turn:** both `-1`. `isLeftSide` exists but is never set (always false). |
| `AppInfoParams getAppInfo()` | polled once per second by the companion | `leftTime` (s), `leftDistance` (m), `arrivalTime` (epoch s), `destinationLocation` (non-null only while a route is calculated), `lastKnownLocation`, and the bundle `turnInfo` with `current_turn_name`, `next_turn_type` (e.g. `"TR"`, `"RNDB3"`), `next_turn_distance`, `next_turn_name`, `next_turn_lanes` (`"[3, 10]"`), angles and "possibly left/right" flags |

**Correction to doc 44 §5:** S0 recorded `ADirectionInfo` as carrying `streetName, exitNumber, turnAngle, lanes[], leftTime, leftDistance`. That is
wrong for both installed versions: `ADirectionInfo` has only `distanceTo, turnType, isLeftSide`. Street names, the roundabout exit and the
remaining time/distance exist **only** in `getAppInfo()`, i.e. they need the "location" group on 5.5.

## 3. Connection architecture

```
 OsmAnd (net.osmand)                                VP2 Companion process
 ┌─────────────────────┐  bindService(V2, AUTO_CREATE) ┌──────────────────────────────────────────────────────────┐
 │ OsmandAidlServiceV2  │◄──────────────────────────────│ OsmAndConnector (app, Android)                            │
 │  registerForNavUpd. │──updateNavigationInfo(dir)───►│  worker thread: register, poll getAppInfo 1 Hz,          │
 │  getAppInfo()       │◄──────────poll 1 Hz───────────│  rebind 1/2/5/10 s on binding death, unregister on stop  │
 └─────────────────────┘                               │        │ OsmAndDirection / OsmAndRouteInfo (no coordinates)│
                                                       │        ▼                                                 │
                                                       │ OsmAndProvider (navlink, pure Kotlin) ─► NavSample       │
                                                       │        ▼  via SwitchableProvider (mock ⇄ OsmAnd)          │
                                                       │ NavLinkEndpoint (unchanged) ─► transports (unchanged)    │
                                                       │ CompanionService: foreground state while source = OsmAnd │
                                                       └──────────────────────────────────────────────────────────┘
```

- **Provider separate from NavLink and transport:** `OsmAndProvider` implements the existing `NavigationProvider` and only produces
  `NavSample`s; the endpoint, transports, client and layout are untouched. The vendored API lives in its own Gradle module `:osmand-api`
  (OsmAnd's `OsmAnd-api/src` copied **unmodified** from `r5.5` @ `b6a489f`, see its `NOTICE.md`).
- **Files:** `navlink/.../OsmAnd.kt` (mapping, provider, `SwitchableProvider`), `app/.../OsmAndConnector.kt` (binding), `app/.../CompanionService.kt`,
  `app/.../CompanionApp.kt` (source and transport choice persisted), `MainActivity.kt` (source chips, "Allow access in OsmAnd…", OsmAnd rows).
- **Detection:** `PackageManager.getPackageInfo` for `net.osmand.plus`, `net.osmand`, `net.osmand.dev` (first installed wins) and
  `queryIntentServices` for the V2 action. Needs a `<queries>` block (package visibility), which is not a permission.
- **Staleness model:** while connected, every sample is rebuilt from the latest readings; if neither reading is newer than 5 s, or OsmAnd is
  disconnected, `sample()` returns `null`, so the endpoint keeps the last sample and its `age` grows (the unit then goes Aging > 3 s, Expired > 10 s,
  doc 20 §7). A fresh "no route" is sent only when OsmAnd itself says there is no route. Readings from before a disconnect are never reused.
- **Privacy:** `getAppInfo()` also returns coordinates; the connector reduces them to "present / absent" immediately and never stores or logs them.

## 4. Field mapping (OsmAnd → NavLink `state`)

| NavLink field | Source | Rule |
|---|---|---|
| `st` | both | `RECALCULATING` for 3 s after a callback with `OFFR`; `NO_POSITION` when a route exists but `lastKnownLocation == null`; **`ARRIVED`** (held 30 s) when the route disappears within 2 s of a guiding reading with `leftDistance` ≤ 150 m (*measured: OsmAnd 5.4.7 clears the route at ≈ 57 m from the destination; `leftDistance` never reaches 0*), or when a route reports `leftDistance == 0`; `NONE` when `destinationLocation == null` otherwise; else `GUIDING` |
| `man` | `turnInfo.next_turn_type` (string, has the exit) | table below. **Destination leg:** OsmAnd's last instruction is `C` with `next_turn_distance` = `leftDistance` (measured) → `ARRIVE` (18) when they differ by ≤ 10 m. **Gaps:** for about one poll after each passed turn the bundle has no next turn (measured); such a gap keeps the previous sample, and only a gap lasting ≥ 3 s is treated as the last leg (`ARRIVE`, `dist = leftDistance`) |
| `dist` | callback `distanceTo` if it is newer than the last `getAppInfo` and refers to the same turn type, else `next_turn_distance` | m |
| `road` | `turnInfo.next_turn_name` | OsmAnd's formatted name (`ref` + name + destination); sanitised/truncated to 64 code points by the existing writer |
| `cur` | `turnInfo.current_turn_name` | street of the direction currently followed |
| `rd`, `rt` | `leftDistance`, `leftTime` | m, s |
| `eta` | phone local clock + `leftTime` | minutes after local midnight (as in doc 20); OsmAnd's `arrivalTime` is equivalent |
| `spd`, `lim` | — | **not provided** by either reading → omitted (optional fields) |
| `dn` | unchanged | companion setting |
| roundabout exit | `next_turn_type` `RNDBn`/`RNLBn` | folded into `man` (v1 has no separate field); kept in `NavSample.roundaboutExit` |
| lanes | `next_turn_lanes` | parsed into `NavSample.lanes`, **not transmitted** (v1 has no lane field, doc 46 Q3) |

**Turn types** (`net.osmand.router.TurnType`, r5.5; every string `toXmlString()` can produce is unit-tested):

| OsmAnd | NavLink | Note |
|---|---|---|
| `C` (1) | `STRAIGHT` (2) | |
| `TL` (2) / `TSLL` (3) / `TSHL` (4) | `LEFT` (4) / `SLIGHT_LEFT` (3) / `SHARP_LEFT` (5) | |
| `TR` (5) / `TSLR` (6) / `TSHR` (7) | `RIGHT` (7) / `SLIGHT_RIGHT` (6) / `SHARP_RIGHT` (8) | |
| `KL` (8) / `KR` (9) | `KEEP_LEFT` (11) / `KEEP_RIGHT` (12) | OsmAnd also uses these for ramps and forks; NavLink's RAMP/MERGE ids are never produced |
| `TU` (10) | `UTURN_LEFT` (9) | U-turn of right-hand traffic (OsmAnd turns it into `TRU` when driving on the left) |
| `TRU` (11) | `UTURN_RIGHT` (10) | |
| `OFFR` (12) | status `RECALCULATING` | `distanceTo` is the deviation, not a turn distance |
| `RNDBn` (13) | `RB_EXIT_n` (30 + n, n > 8 → 38); `RNDB0` → `RB_ENTER` (30) | counter-clockwise |
| `RNLBn` (14) | `RBCW_EXIT_n` (40 + n) | clockwise (left-hand traffic) |
| anything else / unparsable | `UNKNOWN` (0), counted as "unmapped turns" in the UI | never guessed |

Not provided by OsmAnd's AIDL at all: `DEPART`, `FERRY`, `WAYPOINT`, `ARRIVE_LEFT/RIGHT`, `MERGE_*`, `RAMP_*`, current speed, speed limit,
and an explicit "navigation active/paused" flag (inferred from `destinationLocation`).

## 5. Permissions and lifecycle

**Android permissions added: `FOREGROUND_SERVICE` and `FOREGROUND_SERVICE_SPECIAL_USE`** (install-time, no prompt). Nothing else: no
location (foreground or background), no notifications permission, no Bluetooth, no new runtime permission. Why the foreground service is
genuinely needed (CONFIRMED on the test phone): with OsmAnd in front, the companion became a cached app and Android froze it; OsmAnd's
`updateNavigationInfo` is a **synchronous** binder call, and the system killed the frozen companion for it
(`am_kill … Sync transaction while frozen`, twice: 11:22:27 and 11:25:48). With `CompanionService` (type `specialUse`, only while the OsmAnd source is
selected, stopped when switching back to the mock route, `START_NOT_STICKY`) the companion was never killed again in ≈ 40 min of navigation with OsmAnd
in front; the only later kills were my reinstalls (longest uninterrupted background run 21 min).
The PCF transport will later need `connectedDevice` instead (doc 39). Without `POST_NOTIFICATIONS` Android 13+ hides the notification from the shade;
the service still runs.

**OsmAnd-side user action:** 5.4: enable VP2 Companion in OsmAnd → Plugins; 5.5: allow "Navigation" and "My Position" in OsmAnd's dialog (button
"Allow access in OsmAnd…"). Route simulation additionally needs OsmAnd's free "OsmAnd development" plugin.

| Event | Behaviour (verified on the test phone unless noted) |
|---|---|
| OsmAnd not allowed | link `NO_PERMISSION` with the missing groups; register retried every 5 s; recheck right after the dialog |
| Service connected | register, poll `getAppInfo` 1 Hz |
| OsmAnd closed / force-stopped | `onBindingDied` → sample frozen (age grows) → rebind after 1 s (backoff 1/2/5/10 s) → OsmAnd's service is recreated by the binding → connected in ≈ 3 s; route gone → `NO_ROUTE`; same NavLink session |
| OsmAnd process death (crash) | `onServiceDisconnected`: same staleness; Android reconnects the binding itself (code path; not provoked) |
| Navigation ended in OsmAnd | `NO_ROUTE` within 1 s |
| OsmAnd restored a route without a position | `NO_POSITION` |
| Companion process restart (reinstall during navigation) | source and transport restored from preferences; rebinds; new NavLink session, the unit re-handshakes on 410 |
| Source switched to mock / app stopping | unsubscribe (`subscribeToUpdates=false` + callback id), unbind, stop the foreground service |
| Activity recreated | no effect: connector and engine live in the Application |

**Side effect to know:** because the binding uses `BIND_AUTO_CREATE` (the documented way to use the API), a bound companion recreates OsmAnd's
*service* after OsmAnd is closed. OsmAnd's UI is not opened.

## 6. Debug aids (debug builds only)

HyperOS blocks injected taps, so the debug build accepts launch extras: `am start -n com.slp.vp2companion/.MainActivity --es source osmand|mock
--es transport http|sim --ez allow true --es scroll top|status|events` (use `-f 0x20000000` when the activity is already open), and logs one status
line per second with tag `VP2S` (no coordinates). `tools/navlink_probe.py` polls a live endpoint through `adb forward`, validates every body with
the Python validator and checks session/sequence behaviour.

## 7. Known limitations

1. Speed and speed limit are not available from OsmAnd's AIDL (`spd`/`lim` omitted). OsmAnd's map widgets API (`getMapWidgetValues`, 5.5 only,
   formatted strings) was not used.
2. Street names, exit numbers and remaining time/distance require the "location" group on 5.5 (the group also exposes the position). Without it,
   the companion falls back to turn + distance only (unit-tested, not exercised on a device).
3. Data granularity follows OsmAnd: distances update roughly once per second while moving; the NavLink sample can trail the latest reading by up to
   1 s (1 Hz sampling).
4. Background operation relies on a `specialUse` foreground service; not tested under Doze/long screen-off or on HyperOS's own background killer.
5. Licence: the vendored API module comes from a GPLv3 repository; distributing the companion would need GPLv3-compatible terms.
6. Not verified on 5.5.4 beyond Tests A–B (the owner's main phone was released before the permission dialog was answered).

## 8. Remaining work (next phases)

- Answer OsmAnd 5.5's dialog once on a 5.5 phone and repeat Test C there (only the access-control path differs).
- Doze / screen-off endurance test (doc 46 Q4) with the foreground service.
- Decide lane guidance (doc 46 Q3) now that OsmAnd lanes are confirmed available.
- PCF framing study (doc 46 Q1) before any transport work; device stages stay closed.
