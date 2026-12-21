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

- Radio, BT and media after the install; behaviour after a full ignition cycle; the Close and hardware-back paths.
- `remove.cmd` has never run, and it covers `PLUG_HelloApp` only.

## Next

1. One car trip: regression checks (radio/BT/media, ignition cycle, Close/back) with the `logs` stick in, to collect `DATA\HelloTrace.txt`.
2. Cleanup stick for the 0.1 leftovers in `PLUG_HelloApp`; a removal variant for `PLUG_Hello2`.
3. Then S2 (local image loop plugin) or the PCF track ([docs/05](docs/05-companion-and-pcf.md) §3). Owner decides.
