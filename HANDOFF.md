# HANDOFF — VP2 Uconnect (2026-12-21)

**Read first:** [docs/01-status.md](docs/01-status.md) (state, hard rules, next steps) and
[docs/02-plugin-guide.md](docs/02-plugin-guide.md) (recipe). The previous long HANDOFF is in git history (before this commit).

## Done this session (2026-12-21)

- **HelloApp runs on the unit.** Version 0.2 is in `PROG\PLUG_Hello2`. The owner reports the tile appears, the screen opens and
  Tap counts. No ignition cycle was needed.
- **Path to 0.2:**
  1. Stage 3 and 3c failed: CE `IF EXIST` is false for folders.
  2. The corrected 3c installed 0.1, but 0.1 was not shown.
  3. The log stick showed that the host does not save its log at ignition off.
  4. Static analysis found the host's silent drop-on-exception and that `InitOnHMIThread` is called at boot with no catch.
  5. 0.2 was modelled on EcoDrive (Init + Start, no UI at boot, lazy widget, all overrides catch, own trace).
- Stage-5 stick read: `K9_INSTALLED`, old `.bin` gone, plugin trace ctor → Init → InitOnHMIThread → Start (tap) → widget, no
  exception (`docs/assets/helloapp-s5/`).
- Full record: [docs/03-device-log.md](docs/03-device-log.md) and [archive/68](docs/archive/68-helloapp-stage3-install-stick.md).
- **Docs reorganised:** five current docs plus an index; the 68 phase docs moved to `docs/archive/` with a topic index.

## Not verified on the unit

- `remove.cmd` (`PLUG_HelloApp` only) and the newly prepared `remove-hello2` (`PLUG_Hello2` + `PLUG_HelloApp`) have never run on the unit.
- `vp2plug.py` and HelloApp 0.3.0 (PluginKit) have not been installed on the unit yet.

## M1 — development pipeline (offline work COMPLETE, not yet run on the car)

- `src/PluginKit/SafePlugin.cs` + HelloApp **0.3.0** (`src/HelloApp/HelloApp.cs` + `plugin.json`) build cleanly (`Hello_v0_3_0App.dll` `a57d301a…`, descriptor byte-identical to working 0.2). **Not installed.**
- `tools/vp2plug.py` + generic helpers in `tools/s2/autolaunch.py` + `data/unit-plugins.json`.
- `tools/tests/test_vp2plug.py` written and passing (descriptor identity, naming/validation, script invariants, `remove-hello2`, `apply_pending`, and `mcs` build test).
- `autolaunch.py remove-hello2` (`REMOVE_HELLO2_ALL_CMD`) prepared and unit-tested: deletes both `PLUG_Hello2.bin` and `PLUG_HelloApp.bin` first, then listed DLLs/icons, plain `rd`, collects traces. **Not written to USB, not executed.**
- Docs updated: [docs/02-plugin-guide.md](docs/02-plugin-guide.md) §3/§6/§8 and [tools/README.md](tools/README.md).
- Remaining (needs owner/hardware):
  1. USB: the TC1 port is flaky ("Cannot enable"). Owner to choose another port or a second stick.
  2. First car use (needs a go): `vp2plug.py install src/HelloApp --write` → car → `readback`.

## AppManager / top-level APPS menu reverse engineering (2026-12-21, read-only)

- Full report: [docs/06-appmanager-reverse-engineering.md](docs/06-appmanager-reverse-engineering.md).
- **Confirmed:** Uconnect LIVE plugins (`PLUG_*`) cannot appear in the factory APPS menu. `MorePlusAppMgrMain` (`AppSCButton1..5`) reads up to 5 shortcuts (`1..5`, first-come per slot, state bit `0x08` at `+0x2bc`, `MAX_APPLICATIONS = 64`) from `CVTOAPPMANAGERDRV.DLL` `getAppSCList()`.
- **Confirmed:** `startApplication()` runs `CreateProcessW` on `\Applications\<AppName>\PROG\<AppName>.exe` with arg `AUTO`/`MANUAL`.
- **Confirmed:** RSA/SHA-1 checks run **only** in `USBScan`/`OTAScan`/`PLAScan` — not in boot-time `dam_initThread` / `APP:MON:LIST:init` or launch-time `performStartApp`.
- **Confirmed (new this pass):**
  - `0x1002f324` is a 28-entry property serializer jump table passed to `RegSetValueEx` with `dwType = 1/3/4` (`REG_SZ`/`REG_BINARY`/`REG_DWORD`).
  - `ExtendedInit` is **seconds × 1000** (`0x10044b6c`); `== 0` skips the extended-init timer.
  - `dam_initThread` (`0x100283cc`) checks `registryKeyExists(HKLM, L"Applications")`: imports the 5 `.reg` files **only** if absent; otherwise logs `"Registry already imported"` and skips.
  - `AppLabel` / `AppSCLabel` binary format decoded byte-for-byte (`entryCount`, then per entry: `langId`, `utf16z labelText`, `phoneticCount`, `phoneticCount × utf16z`).
  - `HKLM\SOFTWARE\Apps` is **only** referenced by `exportToPersistency` (`WceloadRegSave.reg`) — not used by `APP:MON:LIST:init`, `getAppSCList()`, or `performStartApp()`.
- **Off-device prototype:** `StandaloneProbe.cs` → `StandaloneProbe.exe` (5,120 B, `eb3170f4…`, CLR `v2.0.50727`) compiles cleanly with `mcs` against 12.00.24.01 assemblies (`~/research/vp2/prototypes/StandaloneProbe/`, outside repo). **Never run on CE/CF.**
- **Feasible in design, UNTESTED, higher risk than `PLUG_*`:** registry edits are outside rule #5 (`PLUG_Hello*` only). Because `dam_initThread` skips `.reg` import when `HKLM\Applications` exists, any future rollback must handle live HKLM keys too.
- **Safest next step (needs owner go, read-only):** copy `\Applications\*.reg` + `dir /s \Applications` to an AutoLauncher stick to inspect the live post-LIVE AppManager schema and occupied shortcut slots.

## Plan after M1 (owner chose M1 first; order proposed M1 → M3 → M2 → M4)

- **M2 performance/input plugin** (1 parked trip): JPEG/PNG decode and draw fps at 400×240, touch events, car-in-motion
  message (read only), memory; results in the trace.
- **M3 PCF observe with LIVE installed** (1 ignition cycle, listen only): does the host now dial 192.168.1.1:80? Never answer
  192.168.1.100:50001.
- **M4 navigation on the dash** (2–3 trips): phone guarded answer mode (only 192.168.1.1:80, Pi rehearsal first) + NavLink
  plugin on PluginKit; parked replay, then a short drive with a passenger.
- Owner questions still open: the target (navigation vs images/mirroring), which phone for car tests, the USB port/stick.
- Cleanup of the 0.1 leftovers: **ON HOLD** (owner).
