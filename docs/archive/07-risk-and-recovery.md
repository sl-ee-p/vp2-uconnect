# Risk and recovery assessment

Question: does anything in the firmware (12.00.24.01), the reference repository or the forum show a safe way to undo or survive a
bad third-party plugin? Short answer: **no documented removal or recovery route was found.** Presence of an update mechanism is not
treated as a guarantee of recovery.

## What would be written (reference installer)

Reference `install-phone-mirror.cmd` (13.00.78.01 project): creates `\Applications\UConnectApp\PROG\PLUG_PhoneMirrorApp\` (+ `ICONS`) and copies
five files into it (DLL, `.bin`, 3 PNGs). It only overwrites its own previous files, touches no factory file, takes no backup, and has no
uninstaller. It writes its logs and deletes the previous runtime log on the **USB stick**, not on the unit.

## Evidence by question

| Question | Evidence | Status |
|---|---|---|
| Supported way to remove third-party plugins | None. `UConnectApp.amf` has `deinstallByUser = false`; the CAB carries its own uninstall data for the factory install only. The supported app-install path is a **signed** CAB + `.amf` (SHA-1 of the CAB + a 128-byte signature) handled by Update Manager/AppManagement. | not found |
| Factory recovery mechanism | A full update re-installs UConnectApp via fragment 40101a1 (`LOAD_ECU_BLOCK DAL1: 2 /SWL/PreloadedApps.zip`) and re-lays the file system fragment 4010107 after running the unit-resident `DeleteFolder.exe`. Whether either removes an **added** `PLUG_*` folder is **UNKNOWN**. One forum user reports a blank-screen unit recovering when the update stick was inserted (REPORTED). | UNKNOWN |
| Rollback route | `EcuOrder.txt` has `ALLOW_SELFGRADES` and `CHECK_MEDIUM_VERSION`; the media detector reports "wrong version/signature/checksum". The forum says downgrading is not possible (REPORTED, 2017) and that some units need stepwise upgrades. | no verified rollback |
| Plugin failure isolation | In `LoadAppAssemblyInstance` the load, `GetTypes`, `Init` and "loading phase" are each wrapped; on exception the log says "The app will not be active". `Exception on plugin callback` handling exists in `UConnect.Utility`. **Not covered by that evidence:** exceptions in later UI/event callbacks, thread exceptions, out-of-memory, infinite loops or deadlocks in `Init` (load runs under a `Monitor` lock), native faults, watchdog behaviour. | PARTIAL (CONFIRMED for load/Init exceptions only) |
| Safe way to disable a plugin that blocks startup | None documented. Related switches exist but control **enablement**, not loading: subscription filtering (`FilterDiscoveredPlugins`, `EnablePlugins`, `Subscriptions.bin`), `LastActiveApps.bin`, the descriptor network flag. Whether `Init` still runs for a disabled plugin is UNKNOWN. | not found |
| Developer mode | `\Applications\EnableDevelMode.bin` is checked by `Helper.get_DevelMode`; no static caller in the 12.x `UConnectApp` assemblies scanned. Unknown effect. Not a recovery tool. | UNKNOWN |
| Logs | `\hard disk\uconnectlogs` path string in `UConnect.Utility`; reference plugin's own USB trace file. | usable for diagnosis only |

## Observations that matter for planning (all INFERRED unless stated)

- **The AutoLauncher is a CE stream driver started below UConnectApp** (`ALA_*` exports; separate from the .NET host). A plugin that breaks
  Uconnect LIVE would therefore not necessarily stop the launcher from processing a USB stick, which would be the natural place for a
  cleanup script. This is plausible but **unverified**, and it requires a `CMD.EXE` digest valid for that unit's firmware.
- The AutoLauncher trusts only the digest of the *executable*. A bad `Autolaunch.txt` is not authenticated. The risk is operational (an incorrect script on a stick),
  not a security feature to rely on.
- A real unknown is whether the reference plugin was ever tested on a 5.9.6-era Uconnect LIVE; the Giulietta runs a much older UConnectApp than either firmware examined.
- The unit-resident `DeleteFolder.exe` in the file-system fragment install suggests an update cleans at least one folder — **which one is the question that
  decides whether a full update would remove a stray plugin folder.** It cannot be answered from the package.
- Reflashing is explicitly excluded by project rules and, per the forum, carries brick risk and hardware/market checks. It is not a recovery plan.

## Risk register (before any device test)

| # | Risk | Likelihood | Impact | Mitigation available today |
|---|---|---|---|---|
| R1 | Plugin DLL fails to load on 5.9.6 (API mismatch) | **unknown** (cannot be bounded) | tile missing; `LoadFrom`/`Init` exceptions are caught | none beyond testing |
| R2 | Plugin hang/deadlock in `Init` or later | medium for new code | possibly blocks Uconnect LIVE startup | keep `Init` trivial; no threads; no network |
| R3 | Plugin ID collision (400100) | certain if reused | undefined | choose an unused ID |
| R4 | Wrong `CMD.EXE` digest | certain if 13.x line reused | silent no-op ("Not allowed to launch") | recompute per firmware |
| R5 | Stray folder cannot be removed | **unknown** | persistent change on a spare unit | decide acceptance up front |
| R6 | Write to internal storage not permitted (CE file system) | unknown | install fails (no harm) | log to USB first |
| R7 | CAN/vehicle writes by mistake | avoidable | high | never reference `NativeSendSignal` or `VehicleSignal` at all in a Hello World |

## Conclusion

On the spare unit the realistic downside is a persistent but non-fatal change (R5) or a Uconnect LIVE start-up problem (R2) with **no documented way
to undo it other than a firmware update, which is excluded.** That is acceptable only if the owner explicitly accepts it for this disposable unit.

## Addendum (Phase E)

- **Plugin ID risk.** The 12.x host never applies its compiled ID catalogue, but a 5.9.6 host might; an uncatalogued ID (990100) could then be dropped silently. Fallback IDs 300400/300600 are catalogued but uninstalled in 12.x ([11](11-hello-world-design.md) §2.1). Avoid 900100 (host constant) and 400100 (NavigatorManager).
- **Developer facilities exist in the 12.x host** (`UConnectDevSettingsView` with a USB "Copy files" action, subscription selector, a crash button, `DebugSettings.ini`/`DevSettings.ini`/`RamSettings.ini`, `EnableDevelMode.bin`). How they are reached is unknown; they are not a documented recovery tool and must not be probed on the unit.
- **Failure isolation is unchanged:** only load/Init/loading-phase exceptions are caught. A hang in `Init` runs under a `Monitor` lock; the Hello source keeps `Init()` trivial for that reason.
