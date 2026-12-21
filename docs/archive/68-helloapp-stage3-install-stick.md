# 68 — HelloApp stage 3: guarded install stick (prepared, NOT executed)

2026-12-21. Target: the owner's VP2 on 12.00.24.01 with Uconnect LIVE 5.18.2 (installed via the official USB path, doc 67).
Scope: HelloApp only. No CAN, no vehicle data, no firmware change, nothing outside `PLUG_HelloApp`.

## 1. Install path: what is known

| Claim | Evidence | Label |
|---|---|---|
| The 5.18.2 CAB installs to `\Applications\UConnectApp\PROG` | `_setup.xml` of the CAB: `parm name="InstallDir" value="\Applications\UConnectApp\PROG"` | CONFIRMED (package) |
| The CAB the owner installed is that CAB | stick files = package manifest hashes (doc 67) | CONFIRMED |
| Factory plugins are `PROG\PLUG_<Name>\PLUG_<Name>.bin` + `<Name>.dll` + `ICONS\` | CAB tree: 8 `PLUG_*` folders (Deezer, EcoDrive, Facebook, MyCar, NavigatorManager, Reuters, TuneIn, Twitter) | CONFIRMED (package) |
| `\Applications\UConnectApp\PROG` exists **on the unit** | not read since the LIVE install (stage 2 showed it absent *before* it) | **UNVERIFIED** |
| The app manager honoured the CAB's InstallDir | — | INFERRED |

ID 990100 clashes with no factory descriptor (300200, 100100, 200100, 100200, 400100, 300100, 200300, 200200).

Because the path is unverified on the unit, the install script **checks it first and aborts without writing** if it differs
(§3). The before-listing it writes to the stick answers step 1 whatever the outcome.

## 2. Build

- `tools/build_hello_mcs.sh ~/research/vp2/phaseZ/refs OUT`: `HelloApp.dll` 6,144 B, SHA-256 `17aeba95…47af`, identical to
  Phases F/G/Z (source `1d30e767…5038` unchanged).
- Reference `UConnect.Utility.dll` (`895acf51…b64d`) = the file in the installed 5.18.2 CAB tree, so the build is against the
  installed host's assembly (by hash identity, not read from the unit).
- Compiler: Mono `mcs`, not Microsoft `csc` (unchanged caveat).
- Source kept as tested: `InitOnHMIThread()` still builds the widget at host start (G6 not changed, see §6).

## 3. The stick (`VP2PROBE`, TC1 `/dev/sdb`, written and verified on a read-only mount)

Built by `tools/s2/autolaunch.py install` (tree also in `~/research/vp2/stick-install/`); static checks in
`tools/tests/test_autolaunch_s3.py`.

| File | SHA-256 |
|---|---|
| `AutoLaunch/Autolaunch.txt` | `bc699056…0a52` |
| `AutoLaunch/CMD.EXE` (unit's own 12.x, launcher digest `d00e2ff5…`) | `c1469764…3155` |
| `AutoLaunch/install.cmd` | `a55d9e66…990b` |
| `AutoLaunch/HelloApp/PLUG_HelloApp/HelloApp.dll` | `17aeba95…47af` |
| `…/PLUG_HelloApp.bin` | `e7940cd5…b835` |
| `…/ICONS/Hello.png`, `Hello_Disabled.png`, `Hello_MainImageDisabled.png` | `c49159ea…`, `40601a2e…`, `09a402d3…` |

Launcher line (stage 1 form): `d00e2ff5…|1|\Hard Disk\AutoLaunch\CMD.EXE|/C "\Hard Disk\AutoLaunch\install.cmd"`.
No `Auto/` and **no `Applications/` folder** on the stick (that would trigger the app manager's install scan).

`install.cmd` order:
1. Writes `I0_START`, `I1_ROOT` (`dir \`, free space), `I2_PROG_BEFORE`, `I3_PROG_S_BEFORE` (`dir /s PROG`) to the stick.
2. Guards, all before any write to the unit; each failure jumps to an `I9_ABORT_*.TXT` marker:
   - `PROG\UConnectApp.exe` and `PROG\UConnect.Utility.dll` exist, else `I9_ABORT_NO_HOST`;
   - `PROG\PLUG_TuneInApp\PLUG_TuneInApp.bin` and `TuneInApp.dll` exist, else `I9_ABORT_LAYOUT`;
   - all five payload files are on the stick, else `I9_ABORT_PAYLOAD`;
   - neither `PLUG_HelloApp` nor any of its five files exists, else `I9_ABORT_EXISTS` (**no overwrite**).
3. `md PLUG_HelloApp`, `md ICONS`; copy DLL and icons, **descriptor `.bin` last**, each followed by `if errorlevel` and
   `if not exist` checks (on failure: `I4_PLUG_AFTER` + `I9_FAILED`).
4. `I4_PLUG_AFTER` (`dir /s PLUG_HelloApp`), `I5_ROOT_AFTER`, `I9_INSTALLED`; always `I_DONE`.

Writes to the unit: only the folder `\Applications\UConnectApp\PROG\PLUG_HelloApp\` (2 folders, 5 files, ≈ 7 KB). Nothing
is deleted or overwritten. Inserting it a second time aborts with `I9_ABORT_EXISTS` (and overwrites the stick's own `I*` logs).

**Removal stick (G5), prepared, NOT written:** `tools/s2/autolaunch.py remove` → `~/research/vp2/stick-remove/`
(`remove.cmd` `b30b9ad8…d3bc`, `Autolaunch.txt` `6aae5a3d…3160`). Deletes `PLUG_HelloApp.bin` first, then the DLL and icons,
then the empty folders (`rd` without `/S`); outputs `R*.TXT`. A DLL held by the running host may refuse deletion →
`R9_DLL_LEFT`: restart and insert again. Rewriting the stick takes about 2 minutes on TC1. *Untested on the unit.*

## 4. Car procedure (owner; only after an explicit "proceed")

**A. Baseline (before inserting, G8).** Engine running or unit on a charger. Check and note: FM radio plays, a Bluetooth
phone connects (call or A2DP audio), USB/media player works, Uconnect LIVE appears in APPS. Photograph the APPS screen.

**B. Install.**
1. Unit on and idle at the home screen. Insert the stick. The media screen may show "nessun file multimediale trovato"; that
   is normal (stage 1).
2. Wait **2 minutes**, touch nothing, then remove the stick. Photograph any message.
3. If anything unexpected appears (popup, reboot, freeze), remove the stick at once and note the time.

**C. Read the result before going further.** Bring the stick back to TC1. I read `I9_*.TXT` and the listings:
- `I9_INSTALLED`: continue with D.
- `I9_ABORT_*`: nothing was written. I report what the listing shows; no guessing, no retry.
- `I9_FAILED` or no `I9_*`: removal stick next.

**D. Load (after the stick is read).**
1. Full ignition cycle: ignition off, open and close the driver's door, wait until the screen is fully off (≈ 2–3 min),
   ignition on. The host discovers plugins at start.
2. **First observe without tapping** (≈ 5 min): does the unit boot normally, does the home screen appear, does a "Hello"
   tile appear in the Uconnect LIVE / APPS menu? This tests discovery and `InitOnHMIThread` at start.
3. If stable: open **Hello**. Expected: dark blue screen, white "Hello from a custom plugin", orange "Taps: 0", buttons
   **Tap** (counter +1) and **Close** (back to the menu). Photograph each step, also after 3 taps.
4. Press Close, then the hardware back key once from the Hello screen.

**E. Regression check:** repeat A (radio, BT call/audio, media, LIVE menu). Then a second ignition cycle and a quick re-check.

**F. Logs.** The install leaves its logs on the stick. The host's own log location on the unit is UNKNOWN. After D/E,
I can prepare a read-only stage 4 stick (`dir` of `PLUG_HelloApp` and a search for `*.log`/`*.txt` under
`\Applications\UConnectApp` and `\Temp`). It needs a separate go.

**Stop conditions:** boot loop, no home screen, radio/BT/media not working, repeated popups. Then use the removal stick
(rewrite it on TC1, insert, wait 2 min, restart, insert again if `R9_DLL_LEFT`). If the unit does not boot far enough for the
AutoLauncher, **no documented recovery exists** (doc 33 §8; G7 accepted by the owner).

## 5. Gates (doc 33 §9)

| Gate | State |
|---|---|
| G1 host 5.18.2 | met (doc 67) |
| G2 launcher form | met (stage 1) |
| G3 PROG listing | **open**: done by the install script's before-listing, with automatic abort on mismatch |
| G4 plugin stick, hash-checked | met (this doc) |
| G5 removal stick | prepared and reviewed, not written (one stick only) |
| G6 `InitOnHMIThread` | **open**: tested source kept (widget built at host start) |
| G7 no verified recovery | accepted by the owner (stage 1) |
| G8 baseline | **open**: step A |

## 6. Owner decisions before "proceed"

1. **G6:** keep the tested build (widget created when the host starts), or switch to a no-op `InitOnHMIThread` (widget only
   on tap; new hash, re-checked)? The no-op variant runs less code at boot and is the more cautious choice.
2. **G3 in one or two trips:** the guarded install checks and lists before writing. The fully separate route is a read-only
   listing first (stage 2c), then the install, with two car visits and two stick rewrites.

## 7. Result (2026-12-21, owner in the car; stick read on TC1 by the 50 ms watcher after a USB -71 drop): **I9_FAILED, partial**

Owner: nothing visible on the screen. Stick files unchanged (all 8 hashes re-checked). Script outputs (unit clock 20:41,
all in the same minute): `I0_START`, `I1`, `I2`, `I3`, `I4_PLUG_AFTER`, `I9_FAILED`, `I_DONE`. Raw: [`assets/helloapp-s3/`](../assets/helloapp-s3/).

**VERIFIED on the unit:**
- `\Applications\UConnectApp\PROG` exists, created 12/20/26 16:30 by the LIVE install. **Step 1 / G3 answered: the path is as
  expected.** It holds the 8 factory `PLUG_*` folders (incl. `PLUG_NavigatorManager`), `UConnectApp.exe` 226,816 B,
  `UConnect.Utility.dll` 247,296 B, the shared DLLs, `uninstall`, `WavFiles`, `EnvUrls`.
- Free space on `\`: 82,587,648 B before.
- All guards passed (host, TuneIn layout, payload, nothing pre-existing).
- `md` works in `PROG`: the unit now has **`PROG\PLUG_HelloApp\ICONS\`, both folders empty**.
- The **first `copy` (`HelloApp.dll`) produced no file**, so the script went to `copy_failed`. No DLL, no icons and
  **no descriptor `.bin`** reached the unit.

**Cause: UNKNOWN.** `copy` output was not redirected, so CMD's message (`Cannot open %s`, `Cannot copy %s to %s`, …) is lost.
Hypothesis (INFERRED): the 12.x CE `copy` does not handle a quoted source path containing a space (`\Hard Disk\…`). The
reference installer does `cd` into the source folder first and copies by relative name, which may be why.

**Unit state now:** two empty folders added; nothing else changed. With no `.bin`, the loader should not see a plugin
(INFERRED; how it treats a `PLUG_*` folder without a descriptor is UNKNOWN). Owner to confirm that LIVE/APPS, radio, BT and
media are normal after the next ignition cycle.

**Next (each needs a go):**
1. Stage 3b diagnostic, stick-only writes: the same `copy` in three forms (full quoted path, `cd` + relative name, 8.3 name),
   each to a file on the stick, with output redirected to the stick. It answers the copy form without writing to the unit.
2. Then either clean up (removal stick: `rd` of the two empty folders) or a fixed install. A fixed install must accept the
   existing empty `PLUG_HelloApp`: the current script aborts with `I9_ABORT_EXISTS` if run again, by design.

## 8. Stage 3c: fixed install stick (owner: "make it work"; written 2026-12-21, NOT yet run)

`tools/s2/autolaunch.py install2` → `~/research/vp2/stick-install2/`, written to `VP2PROBE` and verified by hash on a read-only
mount. The stage 3 stick's outputs are kept in `~/research/vp2/s3-readback/` and `assets/helloapp-s3/`.

| File | SHA-256 |
|---|---|
| `AutoLaunch/Autolaunch.txt` (`…/C "\Hard Disk\AutoLaunch\install2.cmd"`) | `6abbc7cd…c544` |
| `AutoLaunch/install2.cmd` | `5bc8232f…67b6` |
| `CMD.EXE` and the 5 payload files | unchanged (§3) |

Differences from `install.cmd`:
- It accepts the existing empty `PLUG_HelloApp\ICONS` (`md` only if missing). It still aborts if any of the 5 target files
  already exists (no overwrite).
- Per file it tries up to four copy forms and stops at the first one that makes the file appear:
  - A: quoted full paths (the stage 3 form);
  - C: `cd` into the source folder, then a quoted relative name (the reference installer's form);
  - D: the same, unquoted;
  - E: `cd` into the destination folder, then a relative destination.
- Every attempt's stdout goes to `J<n><form>.TXT` on the stick; C and E also capture stderr (`J<n>CE`, `J<n>EE`).
- `J<n>_OK.TXT` marks each file done. The `.bin` (n = 5) is reached only after files 1–4 exist.
- `J7_PLUG_AFTER.TXT` holds the final `dir /s`. Exactly one `J9_*.TXT` names the outcome; `J_DONE` is always written.

Car procedure: §4 B–E unchanged (insert, wait 2 min, remove, bring the stick back **before** the ignition cycle).
Tests: `tools/tests/test_autolaunch_s3.py` (57 tool tests pass, 2 skipped).

## 9. Stage 3c result (2026-12-21, unit clock 20:49): `J9_FAILED`, root cause found, no unit change

Outputs: `J0_START`, `J1_PLUG_BEFORE`, `J7_PLUG_AFTER`, `J9_FAILED`, `J_DONE`; **no `J1A`/`J1C`… file at all**. So no `copy` ran.
Raw: [`assets/helloapp-s3c/`](../assets/helloapp-s3c/).

`J1_PLUG_BEFORE` lists `PLUG_HelloApp\ICONS` as `<DIR>`, yet `if not exist "…\PLUG_HelloApp\ICONS" goto copy_failed` jumped.
**VERIFIED: the 12.x CE `CMD.EXE` `IF EXIST` is false for an existing folder.** File tests work: the stage 3 host guards passed.
Stage 3 failed the same way. Its I4 listing showed `ICONS` created, then the identical folder check jumped to `failed`. The
"copy failed" reading of §7 is withdrawn: copy was never attempted. Unit unchanged since stage 3 (still the two empty folders).

Fix (stick rewritten, verified):
- `install2.cmd` `f7bb8e56…212b` uses plain `md` (on an existing folder it only prints "already exists") and has no folder test.
  The per-file checks still catch a missing folder.
- The removal script used folder tests too, so its `rd` would never have run. Now plain `rd` (`remove.cmd` `9af85782…7a5c`).
- New test: every `if exist` in the scripts must name a file.

`Autolaunch.txt` unchanged (`6abbc7cd…`). Car procedure §4 B–E as before.

## 10. Corrected stage 3c result (2026-12-21): **`J9_INSTALLED`**

Every file went in with form A (quoted full paths, the original stage 3 form). The `J<n>A.TXT` outputs are empty (CE `copy`
prints nothing on success); `J1_OK`…`J5_OK` are all present. `J7_PLUG_AFTER`:
- `PLUG_HelloApp\HelloApp.dll` 6,144 B and `PLUG_HelloApp.bin` 220 B;
- `ICONS\Hello.png` 185 B, `Hello_Disabled.png` 188 B, `Hello_MainImageDisabled.png` 318 B.

All sizes equal the payload. Free space went from 82,522,112 B to 82,493,440 B. Raw: [`assets/helloapp-s3d/`](../assets/helloapp-s3d/).

**VERIFIED:** the plugin files are in `\Applications\UConnectApp\PROG\PLUG_HelloApp\` on the unit.
**NOT YET VERIFIED:** discovery/load after an ignition cycle, the Hello tile, the test screen, and the normal functions.

The stick still holds `install2.cmd`. Re-inserting it is harmless (`J9_ABORT_EXISTS`, nothing written). The removal tree
(`remove.cmd` `9af85782…`) is ready to write on request.

## 11. Load test (2026-12-21, owner, 19:56 on the unit): **Hello not shown**

The Uconnect LIVE menu lists only "Uconnect LIVE" (the services popup "Scopri i servizi connessi di Uconnect LIVE") and
**"Efficient Drive"** (EcoDrive). Its settings page has Info aggiornamento / Informazioni generali / Notifiche. There is no
"Hello" entry, and none of the online plugins (TuneIn, Deezer, …) appear either. Photos: [`assets/helloapp-s4/`](../assets/helloapp-s4/).

**Static reading of the 5.18.2 host (`UConnectApp.exe`, `UConnect.Utility.dll`):**
- `PluginEnumerator.DiscoverInstalledPlugins`: `PROG\PLUG_*` → `<dir>.bin` → `*app.dll`/`*manager.dll`. HelloApp matches.
- `PresenterController.LoadAlwaysAvailablePluginAssemblies` loads every discovered `APP` whose `NetworkAccessRequired` is
  false, **without any ID check**. EcoDrive and Hello both qualify (key 2 = `False`).
- `LoadAppAssemblyInstance`: `Assembly.LoadFrom`, `GetType(key 7)`, `Activator.CreateInstance`, `set_AppColor`,
  `set_AppCode(PluginID)`, `Init()`. Every failure is caught and only logged:
  - "Exception on LoadFrom:" / "Exception on GetTypes:";
  - "ctor not found";
  - "Exception on <name> Init method. The app will not be active" / "… loading phase. The app will not be active".
- `HandleSubscriptionForAlwaysAvailableApps` then activates the loaded offline instances (`AppCode == PluginID`) and adds
  them to `LastActiveApps.bin`.
- **INFERRED:** Hello was discovered but failed in one of these load steps, or later while building the menu entry. Which
  one is UNKNOWN.

**Where the reason is written:**
- `ULogger.PrintLog` keeps an in-memory log.
- `ULogger.SaveLog` (called from `CloseUCApp`) writes `snapshot_*.log` to `\hard disk\uconnectlogs` **if that folder exists
  on the stick**.
- Crash logs go to `\Applications\UConnectApp\DATA\Logs` (`GetDataFolderPath` = PROG → DATA).
- `TransferToUsb` (moves `*.log` to the stick) is gated by `DebugSettings.ini` `enableusbtransferlogs` and is not used here.

### Stage 4 stick (written, read-only on the unit)

`tools/s2/autolaunch.py logs`. `logs.cmd` runs:
- `dir /s` of `\Applications\UConnectApp`, `DATA` and the stick;
- `copy` of `DATA\*.*`, `DATA\Logs\*.*` and `PROG\*.ini` **to the stick**;
- outputs `AutoLaunch\G\G*.TXT`.

The stick also has an empty `\uconnectlogs\` folder for the host's `SaveLog`. The unit is only read; the test checks that every
`copy` destination and redirect is on the stick.

Car steps:
1. Ignition on, wait for the home screen, insert the stick.
2. Wait 2 min (script), **leave it in**, open the Uconnect LIVE menu once.
3. Ignition off with the stick still in, wait until the screen is dark (≈ 3 min; `CloseUCApp` → `SaveLog`, INFERRED).
4. Remove the stick.

**Stage 4 result (2026-12-21):** the script ran (G0–G9).
- `DATA` holds only `UconnectApp.usersettings` (9 B): no `Logs`, no `LastActiveApps.bin`, no `Subscriptions.bin`.
- `uconnectlogs\` stayed empty. **VERIFIED:** ignition off does not close the host cleanly, so `SaveLog` does not run.
  `CloseUCApp` runs only on `WM_APPMGR_STOP_APP` from the app manager, or a dev-menu event.
- `PLUG_HelloApp` is intact (6,144 + 220 B + icons). The raw outputs are in `assets/helloapp-s4/`.

## 12. HelloApp 0.2, modelled on EcoDrive (owner: "use Efficient Drive as reference"); stage 5 stick written, NOT yet run

Static comparison with the host and EcoDrive:
- **Equivalent:** the assembly references (versions/tokens match EcoDrive/TuneIn), the CLR version (v2.0.50727), the
  descriptor keys and the icon format (50×50 / 101×101 RGBA).
- **Key 5 is the category** (`m_szCategory`), and no factory descriptor sets it.
- **Menu path:** `InitializeApplicationsInfo` lists offline apps on first access. `CheckAppVisibility` hides any app not
  added to `LastActiveApps` by `HandleSubscriptionForAlwaysAvailableApps`, and that needs a loaded instance.
- **Boot path:** `LoadAppAssemblyInstance` (load, create, `Init`; exceptions caught, app dropped), then
  `UpdateHomeForNotSubscriptionRelatedApps`. That loop calls `EnableLoadedApp` + **`InitOnHMIThread` with no catch**.
  `Start` is called only by `LaunchApplication` (tap).
- **Differences from EcoDrive:**
  - 0.1 `Init` = `base.Init()` only; EcoDrive calls `PlugIn.Init` then `PlugIn.Start`.
  - 0.1 `InitOnHMIThread` built the widget at boot, the G6 risk.
  - 0.1 `ApplicationWidget` was null until then.

**0.2 (`src/HelloApp/HelloApp.cs`, assembly `Hello2App`, version 0.2.0.0, `Hello2App.dll` `c2f8359c…9ddc`):**
- `Init` calls `base.Init(); base.Start();`.
- `InitOnHMIThread` is a no-op. The widget is created lazily in `ApplicationWidget`/`Start`.
- Every override catches its own exceptions.
- A `Trace` appends one line per step to `\Applications\UConnectApp\DATA\HelloTrace.txt` (capped at 16 KB) and, when a stick is
  mounted, to `\Hard Disk\HelloTrace.txt`. If no trace appears, the assembly never got as far as the constructor.

**Stage 5 stick** (`tools/s2/autolaunch.py install3`, `install3.cmd` `0f7d2713…`, `Autolaunch.txt` `da45b712…`):
- Installs a **new** folder `PROG\PLUG_Hello2\` (`Hello2App.dll`, `PLUG_Hello2.bin` = the same descriptor bytes, 3 icons;
  `.bin` last), so no file is overwritten.
- Its only deletion is our own `PLUG_HelloApp\PLUG_HelloApp.bin`, so 0.1 (same ID) is no longer discovered. The 0.1 DLL is
  left for later cleanup.
- Outputs `K*.TXT`. The stick also has `uconnectlogs\`.

The build script now takes `OUTNAME` (default `HelloApp.dll`, unchanged behaviour).
