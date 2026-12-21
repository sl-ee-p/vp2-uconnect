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

## Not verified

- `remove.cmd` has never run, and it covers `PLUG_HelloApp` only.

## M1 — development pipeline (IN PROGRESS, uncommitted parts committed with this handoff)

Done, but **not tested by unit tests, not run on the car**:
- `src/PluginKit/SafePlugin.cs`: base class with the 0.2 rules (Init+Start, no UI at boot, lazy widget, every override
  catches, `PluginTrace` → `DATA\<Name>Trace.txt` + stick). Plugins override `TraceName`, `CreateWidget`, optional `On*`.
- HelloApp ported to it as **0.3.0** (`src/HelloApp/HelloApp.cs` + `plugin.json`). It builds: `Hello_v0_3_0App.dll`
  `a57d301a…`, refs = 0.2's, descriptor byte-identical to the working one. **Not installed.**
- `tools/vp2plug.py`: `build`, `install [--write]`, `remove FOLDER`, `logs`, `write TREE`, `readback [--minutes]`, `status`.
  Per-version names: `PLUG_<Name>_v<M>_<m>_<p>` + `<Name>_v…App.dll`. Install retires the plugin's active folders (deletes
  only their `.bin`). Every stick also copies `DATA\*Trace.txt` + a PROG listing to `AutoLaunch\T\`. Trees go to
  `~/research/vp2/sticks/`, builds to `~/research/vp2/plugins/`, readbacks to `~/research/vp2/readback/`.
- `tools/s2/autolaunch.py`: generic `plugin_install_cmd` / `plugin_remove_cmd` / `plugin_logs_cmd` / `script_tree`
  (folder guard refuses factory names).
- `data/unit-plugins.json`: record of the unit (PLUG_HelloApp retired, PLUG_Hello2 active 0.2.0); `readback` updates it.
- A dry run generated correct install (retires PLUG_Hello2) and remove trees; those trees were deleted afterwards.
- Fixed: `make_hello_assets.py` ran `main()` on import (now guarded).

Remaining M1 tasks:
1. `tools/tests/test_vp2plug.py`: Hello descriptor == `build/PLUG_HelloApp/PLUG_HelloApp.bin`; naming/validation;
   install/remove script rules (guards before writes, `.bin` last, deletes only retire `.bin`/listed files, outputs to the
   stick, file-only IF EXIST, unique labels); `apply_pending` with a temp STATE; build test (skip without mcs/refs).
2. Docs: `docs/02-plugin-guide.md` §3/§6 → describe vp2plug + PluginKit as the standard route; `tools/README.md`.
3. USB: the TC1 port is flaky ("Cannot enable"). Owner to choose another port or a second stick.
4. First car use (needs a go): `vp2plug.py install src/HelloApp --write` → car → `readback`. This proves PluginKit and the
   pipeline. It can share a trip with M2/M3.

## Plan after M1 (owner chose M1 first; order proposed M1 → M3 → M2 → M4)

- **M2 performance/input plugin** (1 parked trip): JPEG/PNG decode and draw fps at 400×240, touch events, car-in-motion
  message (read only), memory; results in the trace.
- **M3 PCF observe with LIVE installed** (1 ignition cycle, listen only): does the host now dial 192.168.1.1:80? Never answer
  192.168.1.100:50001.
- **M4 navigation on the dash** (2–3 trips): phone guarded answer mode (only 192.168.1.1:80, Pi rehearsal first) + NavLink
  plugin on PluginKit; parked replay, then a short drive with a passenger.
- Owner questions still open: the target (navigation vs images/mirroring), which phone for car tests, the USB port/stick.
- Cleanup of the 0.1 leftovers: **ON HOLD** (owner).
