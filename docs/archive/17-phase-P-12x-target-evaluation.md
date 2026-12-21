# Phase P: is 12.00.24.01 a suitable target for custom applications on the owner's unit? (2026-12-17)

Static, off-device, no web access, no downloads. Evidence is the already-extracted 12.00.24.01 package (host `UConnectApp 5.18.2`), my earlier analysis (docs 04, 06, 07, 09–16) and, for this phase only, new read-only string/IL-call dumps of `UConnectApp.exe` (scratch, not in the project). Classes: **PACKAGE** (read from the 12.x files), **REPORTED** (community), **INFERRED**, **UNKNOWN**. 13.x is not a goal and is not evaluated beyond noting where a claim rests on it.

> **Bottom line:** 12.00.24.01 is **technically capable** of hosting custom plugins (PACKAGE, high confidence for the code paths read) and is the **best-verified development target** the project has. It is **not** shown to be compatible with the owner's unit, no supported path from 11.02.00.00 exists, and there is **no credible recovery route**. Nothing here recommends an update.

## Part 1: custom-software capability (12.00.24.01 host, all PACKAGE unless stated)

| # | Question | Finding |
|---|---|---|
| 1 | Discovery and loading | `PluginEnumerator::DiscoverInstalledPlugins` lists directories `PLUG_*` under `\Applications\UConnectApp\PROG`, reads `*.bin`, picks `*app.dll` / `*manager.dll`. `PresenterController::LoadAppAssemblyInstance`: `Assembly.LoadFrom` → `GetType(<class from descriptor key 7>)` → `Activator.CreateInstance` → set `AppCode`/`AppColor`/`ApplicationAssemblyPath` → `PlugIn.Init` → subscribe to `ApplicationCommunication`. Separate catch blocks (and "The app will not be active" log lines) exist for `LoadFrom`, `GetTypes`, `Init` and the load phase. No signature, strong-name, version or ID allow-list is applied in these paths (heuristic call scan; absence is INFERRED). The catalogue filter exists but nothing calls it. |
| 2 | Descriptor | Protobuf list; keys 0 name, 1 ID, 2 network flag, 3/4 icons, 6 type (`APP`/`NAV_MANAGER`), 7 managed class, 8 menu order letter, 9–11 RGB, 12 disabled main image, 101/102 pronunciation. Eight factory descriptors re-encoded byte-for-byte. Minimum in factory files: keys 0,1,2,6 (NavigatorManager). Which keys the host strictly *requires* is **not proven** (Hello World uses the full set). Details: doc 06, doc 11 §2. |
| 3 | Lifecycle and UI API | Abstract `PlugIn` members (12): `OnMsgReceived`, `get_ApplicationWidget`, `UpdateLanguage`, `ApplicationGoTo`, `GetInfo`, `ApplicationExit`, `UpdateStarted`, `UpdateFinished`, `ManageHardBack`, `PopupResponse`, `StartOperations`, `InitOnHMIThread`; virtual `Init`, `Start`, `Stop`, `ReInit`, `IsAppInFocus`, `OnApplicationCommunication`, `Dispose`. **New in Phase P (caller scan):** `StartOperations`/`ReInit`/`Stop` are driven by `EnableApplications`/`StopApplications`/`ManageStartedAppsStopAndResume` (apps are started and stopped when the subscription/ACL state changes, and stopped/re-initialised around other foreground events); `InitOnHMIThread` is called from the host's home-screen update; `UpdateLanguage` on language change; `UpdateStarted`/`UpdateFinished` from the OTA notification handler; `ManageHardBack` from the host's event handler; `PopupResponse` when a host popup closes; `get_ApplicationWidget` when the host puts the app view on screen. Exceptions in `StartOperations`/`ReInit`/`UpdateLanguage`/`Stop` are caught and logged ("StartOperations exception:", "Reinit exception:"). UI is `Continental.GUI` `Widget` (a `System.Windows.Forms.Control`) with `OnWidgetPaint(GraphicsContext)`, `Button`, `DrawString/FillRectangle/DrawImage/DrawLine`, events `KnobTurn`, `HardKeyDown/Up`, `MouseLong*`. |
| 4 | What an app can display/do | A custom-painted widget (HelloApp assumes 400×240; that size is from the reference README for its own unit, so for yours INFERRED), standard buttons, touch, knob and hard-key events, host popups (`ShowPopup`/`UpdatePopup` via `CommunicationCode`), a tile in the Uconnect LIVE menu, an icon set. Beyond that the evidence is thinner: audio (`UConnect.AudioService`, `Continental.Audio`), vehicle signals (`Continental.VehicleBus`) and the phone link (`Continental.Communication.SDKPCFApp`) exist in the 12.x tree, but this project has not analysed their APIs. The reference project reports using signals and the PCF link on a **13.x** host (REPORTED, unreplicated). No native-code or OS-level hook is part of the plugin model. |
| 5 | Multiple third-party plugins | Discovery enumerates **every** `PLUG_*` directory with no count limit found, each needing a unique plugin ID; eight factory plugins already coexist. Menu layout capacity (how many tiles per screen, paging) was **not determined**. Gates: plugins with network flag `False` are activated without a subscription (`HandleSubscriptionForAlwaysAvailableApps`; EcoDrive and NavigatorManager rely on it); others depend on the subscription/ACL list. Duplicate IDs are unverified in behaviour. |
| 6 | Resource, memory, threading limits | **Same process:** plugins are loaded into `UConnectApp.exe` (default AppDomain, no sandbox found), so a plugin fault can affect the whole Uconnect LIVE app; the host registers an OS **watchdog** (`RegisterWatchdog`; "Watchdog disabled because app launched from visual studio", `DebugSettings.WatchdogEnabled`), so a plugin that blocks the host could plausibly trigger a watchdog action (reaction UNKNOWN). **Threads:** the UI must be created and touched on the HMI thread (`InitOnHMIThread`; `Widget.Invoke/BeginInvoke`). **Memory/CPU:** `UConnectApp.amf` asks for `requiredRAM 19000`, `requiredFlash 10000`, `requiredMIPS 19` (units not stated; whole host app), `startTimeout 120`, `extendedInit 255`; no per-plugin cap found; a developer "memory consumer simulation" exists in the host; device RAM size is **not identified** (doc 04 §4). **Motion:** the host reacts to `WM_CAR_IN_MOTION_CHANGED` / `GetCarInMotionState`; what that does to third-party plugins is UNKNOWN. **Runtime:** CF 3.5, v2.0.50727. |
| 7 | Is HelloApp a viable starting point? | **Yes as a minimal off-device test fixture.** Source matches every decoded 12.x signature (doc 11 §5); compiles unchanged with Mono `mcs`; its five inlined enum constants equal the 12.x values; descriptor encoder reproduces all factory descriptors. It is **not** a validated plugin: no lifecycle behaviour has been exercised, `Start()`'s Forward hand-off arguments are copied (meaning unverified), `csc` build and the `constrained.` ToString IL form are untested on CF, and ID 990100 is unproven against a host that might apply the catalogue. |
| 8 | Validation tiers | See table below. |

| Tier | Status |
|---|---|
| 1. API signatures checked against 12.x metadata | **Done** (hand-made, typed; docs 06/11) |
| 2. Compiles with Mono `mcs` | **Done** (clean; DLL hash `17aeba95…47af`) |
| 3. Inlined constants equal 12.x values | **Done** (5/5) |
| 4. Compiles with Microsoft `csc` (C# 2.0 conformance) | **Not done** |
| 5. Descriptor/asset format equals factory files | **Done** (byte-for-byte for the encoder) |
| 6. Loads/runs in a Compact Framework runtime | **Not possible off-device** (no CF runtime here) |
| 7. Runs on any head unit (12.x or 11.02) | **Never done.** Nothing in this project claims the plugin works. |

## Part 2: compatibility with the owner's exact unit

- **Family level (PACKAGE):** the package declares carline 940 (Giulietta type code, REFERENCE), ships 940 front-panel/audio configuration, handles non-navigation units with dummy fragments, and its Update Manager (5.4.1) equals the unit's. That last point suggests (INFERRED, moderate) the platform generations of 11.02 and 12.00.24.01 are close.
- **Variant level (UNKNOWN):** the package selects images by `HwIdMap` (hardware IDs …0102/…0103 for two hardware families), `PrjctMap`, front key (`front_cst_<n>`), DAB/GPS modules and region. The owner's readings (hardware release 0.0.3.1, TPI 5214, EURO) have **not** been mapped to any of these. No ClubAlfa or Fiat Forum report states a hardware release or TPI for a unit that took 12.00.24.01.
- **Community reports on Giulietta 5" units (REPORTED/ORIGINAL):** Pissa (Giulietta, 5", "non live"; started at 06.02.00.00) installed 12.00.24.01 on 2017-08-07 successfully; ghostmarco (2016 Giulietta) installed it with unstated start version; both needed a "Ripristino APPS" step for LIVE apps in some cases (doc 15). iFixit (community) says the package is for UK/European 5" units only. None of these is a 11.02.00.00 unit, a TPI/hardware match, or a verified non-nav DAB/non-DAB match.
- **Date caution:** `Version.txt` dates the package **2016-11-25**, yet a Giulietta with factory 11.02.00.00 is reported in January 2017 and Sbiellato's late-2016 car shipped with it. So "11.02 is older than 12.00.24.01" rests on **version numbers**, not build dates, and 12.x may be a different release line; chronology must not be used to infer acceptance.
- **Verdict:** family-level relevance only; **not confirmed for the exact unit**.

> **CORRECTION (final phase, 2026-12-17): see [29](29-final-upgrade-readiness-decision.md) §2.** Statements in this and earlier docs that *no* 11.x → 12.x report exists are superseded: Bacicciu89 (Giulietta 2016, thread 113860 #113/#116/#117, 2018-02-22/23) read "11.x" and installed 12.00.24.01 successfully. The "11.x" digits are unstated, so there is still **no documented 11.02.00.00 → 12.00.24.01 update**. The 12.00.24.01 package's fragments and `Version.txt` also verify against its bundled `SWL_PUBKEY.DER` (internal integrity, not origin).

## Part 3: upgrade path from 11.02.00.00

- **Manufacturer-documented path:** none found (Service News 007.19 unread; no Fiat/Stellantis procedure retrieved; docs 16).
- **Direct 11.02.00.00 → 12.00.24.01:** no report (limited searches; five planned forum searches unrun). Design only: the package's installer compares versions numerically, has no `ALLOW_DOWNGRADES`, permits `ALLOW_SELFGRADES`, checks medium version (PACKAGE). Whether the unit-resident installer accepts it is UNKNOWN.
- **Intermediate paths:** community sources say "older than 12 → 12.00.24.01" (iFixit) and that some cars need steps (LordMetro, SECONDARY). Evidence from other baselines (05.01.13.03, 06.02.00.00) is **not** transferred to 11.02. The only 11.02.00.00 report is Sbiellato's update to a 13.x medium (target typed "31.0.57.5", reading 13.00.57.05 inferred; doc 15 §9), which neither requires nor shows a 12.x step. A direct jump to 13.00.74.00 was refused in that account.
- **Answer:** no documented path; acceptance of 12.00.24.01 from 11.02.00.00 is plausible but unreported.

## Part 4: recovery and risk

- **Interrupted update:** the 12.x design is two-phase (bootloader fragment `401010d`, `RESTART_SYSTEM`, rest). Behaviour after an interruption between phases is **UNKNOWN**. Community: stuck "Software update" screen for hours with no recovery (astroph, 2018-04-27); non-booting unit that reads the stick but shows nothing (Kevdo, 2018-11); error-127 loops (2025-05); one report that a "bricked" unit recovered when an update stick was inserted (2026-08-31). No procedure documented.
- **Recovery/reprogramming:** official information not found. Whether recovery needs dealer equipment is UNKNOWN; replacement units reportedly need PROXI alignment (dealer/diagnostic tool).
- **Rollback:** none documented; community says impossible; package has no downgrade flag.
- **Original applications:** a full update reinstalls UConnectApp from preloaded content (fragment `40101a1`) after running `DeleteFolder.exe`; whether an *added* `PLUG_*` folder survives is UNKNOWN; "Ripristino APPS" was needed on some units afterwards.
- **Settings/config/paired phones:** loss is **UNKNOWN**; no source states it.
- **Plugin-specific:** no supported removal (`deinstallByUser=false`); the reference installer has no uninstaller; a crashing plugin has no documented safe-disable path (doc 07).
- **Conclusion:** no credible recovery route exists in the evidence.

## Part 5: decision

| # | Question | Answer | Confidence | Evidence class |
|---|---|---|---|---|
| 1 | Is 12.00.24.01 technically capable of hosting custom plugins? | **Yes at the code level**: open `PLUG_*` loader, no signature/ID allow-list applied, documented-by-inspection `PlugIn` contract and GUI API. **Not demonstrated by execution** by this project. | High for what the code paths show (heuristic scan limits absence claims); moderate overall | PACKAGE (static); REPORTED for third-party working plugin on 13.x |
| 2 | Is the plugin architecture useful enough for the intended project? | **Probably for UI-centred apps** (custom screens, touch/knob/keys, tile in the menu). Data/audio/phone-link features are unverified on 12.x; constraints: single process, one UI thread, no documented SDK, unknown limits. **Cannot be judged further without the intended feature list.** | Low–moderate | PACKAGE + INFERRED |
| 3 | Is 12.00.24.01 compatible with the exact Giulietta unit? | **Not established.** Family-level only. | High that it is unestablished | PACKAGE metadata; UNKNOWN variant mapping; REPORTED other units |
| 4 | Is there a supported upgrade path from 11.02.00.00? | **No documented path found**; acceptance plausible but unreported. | High that none is documented in what I could reach (Service News unread; five searches unrun) | UNKNOWN / REPORTED (other baselines) |
| 5 | Is there a credible recovery route? | **No.** | High | UNKNOWN (official); REPORTED (failures, one stick recovery) |

**Is 13.x needed?** No: 12.x meets the *capability* requirement, so 13.x is not considered. The only third-party working-plugin report is for 13.00.78.01, which is evidence for the architecture, not a reason to prefer 13.x.

**Recommendation: NOT YET** for any update. 12.00.24.01 remains the right *research and build* target; whether it is a viable *device* target depends on compatibility and recovery evidence that does not exist, and on the open fact that the unit's own 5.9.6 host is unanalysed.

## Remaining decisions (all closed unless the owner opens them)
Intended feature list for the app (needed to judge Q2); Service News 007.19 and the VIN option record from an authorised source (Q3/Q4); the five unrun forum searches (Q4); a `csc` cross-build (validation tier 4); menu-capacity and motion-lock behaviour (static follow-ups on 12.x only).
