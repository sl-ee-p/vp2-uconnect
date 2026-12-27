# 01 — Status, rules and next steps

*Updated 2026-12-22 (documentation review; no new device contact).*

> What is seen on the unit, what is only read in code, and what is unknown: **[24 §0](24-evidence-and-unknowns.md)**.

## The project in one paragraph

The goal is to run custom software on the original Continental Uconnect VP2 5" head unit of the owner's 2016 Alfa Romeo
Giulietta. **This now works.** A custom Uconnect LIVE plugin (HelloApp 0.2) is installed on the unit, appears in the LIVE menu,
opens its own screen and reacts to touch. In parallel, an Android companion and a phone-to-car Bluetooth (PCF) link are built
and tested off-car, aiming at phone navigation on the VP2 display.

## Current state

| Area | State | Where |
|---|---|---|
| Unit firmware | 12.00.24.01 (owner-updated from 11.02.00.00) | [04](04-firmware-and-platform.md) |
| Uconnect LIVE host | 5.18.2, installed via the official signed USB app path | [04](04-firmware-and-platform.md) §3 |
| **Custom plugin** | **HelloApp 0.3.0 runs on the unit; M1 passed 2026-12-24** (install, reload after power cycle, full-screen 400x240, taps, Close, Back, RADIO and return, removal of 0.2), all driven remotely | [03](03-device-log.md), [56](56-remote-control.md) |
| Install method | AutoLauncher stick → unit's own `CMD.EXE /C script`, builders in `tools/s2/autolaunch.py` | [02](02-plugin-guide.md) §6 |
| Phone side | VP2 Companion 0.4.4 (on the test Redmi; OsmAnd → NavLink, own PCF stack, RFCOMM, Observe); no data sent to the car | [05](05-companion-and-pcf.md) |
| PCF link | VP2 dials RFCOMM after an ignition cycle and sends SYN to 192.168.1.100:50001 (never answered) | [05](05-companion-and-pcf.md) §2 |

> **2026-12-25: our media probe crashed and the unit reset, then switched off.** Cause, timeline and the guards added:
> [docs/58](58-incident-2026-12-25-media-probe-reset.md). Hard rule 9 below came out of it.

## Hard rules (binding unless the owner lifts one in writing)

1. **No CAN** manipulation, no vehicle-data access, no UDS/PROXI coding, no Diagnostic Server use. *Lifted by the owner for one change only (2026-12-24): Radio Off Delay coding bytes `0x010081AE`, `0x010084AD`, `0x0100859A` set from `00` to `02` (180 min); see [03](03-device-log.md).*
   ***Lifted by the owner on 2026-12-26 for vehicle data** ("Remove that rule, I give you full access"), for the driving data screen ([65](65-drive-screen-plan.md)). Our own practice stays: the
   programs only **read**; the compiled probe is tested to hold no sending call. Nothing planned needs sending, coding or diagnostics; if something ever does, it is
   explained to the owner first. Rules 4 and 9 (a go per step on the unit, one new call per run) are unchanged.*
   *Used by **VP2Media** too since 0.21.0 (owner, 2026-12-27: chose "DNA pop-ups in MEDIA" and the status strip, offered as "the first time MEDIA reads the car"): two signals, coolant and DNA mode, read only.*
2. **No firmware flashing** by me. The owner's own 12.00.24.01 update was their decision. **No 13.x.**
3. Do not open the unit; no soldering or debug hardware.
4. **Every device contact** (stick in the car, pairing, install) needs a **fresh explicit owner go**. Read each stick's result
   on TC1 **before** the next ignition cycle.
5. Writes to the unit go only to our own plugin folders under `\Applications\UConnectApp\PROG\PLUG_Hello*`. Do not
   overwrite or delete anything else. *Lifted by the owner on 2026-12-25 for the app **VP2Media** only, for exactly these places on the
   unit: (1) the folder `\Applications\VP2Media\` with everything in it; (2) the registry key `HKLM\Applications\VP2Media` with its two empty
   subkeys; (3) the registry key `HKLM\Application_Manifests\VP2Media` with its subkey `APP_MANIFEST` and 28 values. Installing, replacing the
   app's files and removing exactly these again is included, each with its own go. Everything else stays forbidden, in particular every other
   key under `HKLM\Applications` and `HKLM\Application_Manifests`, `HKLM\LUM`, `HKLM\SETTINGS`, all `.reg` files in `\Applications`, and every
   factory folder. The app does not start by itself. The lift ends when the app is removed.* (docs/61 §4)
   *Extended by the owner on 2026-12-25*: *the app's 28 settings may also be stored inside our own key `HKLM\Applications\VP2Media`; and
   when removing the app, our own section may be taken out of the file `\Applications\AppsRegSave_2.reg`, leaving everything else in it
   unchanged.* (Only on removal, only after the unit has saved our section there; original copied to the stick first, new text checked.)
   *Lifted by the owner on 2026-12-25 for the **start of Uconnect LIVE** only: the value `AutoStart` of `UConnectApp` may be set to 0, and back to 1, in
   `HKLM\Application_Manifests\UConnectApp\APP_MANIFEST` and in the file `\Applications\AppsRegSave_2.reg`. No other value and no other character
   of that file.* (docs/61 §5)
   *Lifted by the owner on 2026-12-26 for the app **VP2Drive** too ("I give the ok for everything", asked for the OK to add the app to the unit), for the same kinds of places as
   VP2Media's: (1) the folder `\Applications\VP2Drive\` with everything in it; (2) the registry key `HKLM\Applications\VP2Drive` with its two empty subkeys and the app's
   28 settings; (3) the registry key `HKLM\Application_Manifests\VP2Drive` with its subkey `APP_MANIFEST`; (4) on removal only, our own section in the file
   `\Applications\AppsRegSave_2.reg`. Installing, replacing the app's files and removing exactly these again is included. The app does not start by itself. The lift ends when the
   app is removed.* (docs/65 D6)
6. **PCF: never answer 192.168.1.100 / port 50001** (SWL software-load / trace server).
7. Firmware and extracted proprietary files stay **outside the repo** (`~/research/vp2/`) and are never redistributed. No
   further firmware downloads without approval.
8. Label evidence: VERIFIED/DEVICE (seen on the unit), OWNER (owner's report), STATIC (code reading), INFERRED, UNKNOWN.
9. **Factory-service calls (added 2026-12-25 after the unit reset, [58](58-incident-2026-12-25-media-probe-reset.md)):**
   a call that has never run on the unit goes to the car only after it has run against the fake SDK
   (`tools/tests/test_svc_probe.py` green, IL allowlist test included), **one new call per run, last in the step list**.
   Native results are read only after a ready signal whose meaning is known. A stick run that ends without its end line
   sets the **crash lock** (`tools/vp2lock.py`): **stop, tell the owner**, no further stick until `vp2stick.py unlock`
   has seen 5 minutes of steady USB power.

The original phase rules (A–E) are in [archive/00](archive/00-rules-and-scope.md).

## Open items

- ~~Regression after the 0.2 install~~: **owner reports everything works on the unit** (2026-12-21).
- ~~Clean up the 0.1 leftovers~~: done 2026-12-25, together with Hello 0.3.0.
- ~~Write a `PLUG_Hello2` variant of the removal script~~: done (`remove-hello2`), offline-tested only. Removals run by `vp2plug.py` (docs/03).
- Owner decisions pending: list in [24 §0](24-evidence-and-unknowns.md).

## Next steps

**M1: finish the plugin pipeline on the car, with M3 (PCF observe, listen only) on the same ignition cycle.** Then M2 (performance and
focus, then factory services one at a time) and M4 (navigation on the dash). Test plan (draft): [42](42-m1-m3-test-plan.md). Details and remaining tasks: [HANDOFF.md](../HANDOFF.md).

## Where things are

| What | Path |
|---|---|
| Docs (current) | `docs/01`–`05` operational; `06`–`41` offline research (mostly STATIC); history and evidence in `docs/archive/`; raw outputs and photos in `docs/assets/` |
| Plugin source | `src/HelloApp/HelloApp.cs` (0.2; class `HelloApp.HelloPlugin`) |
| Descriptor/icons | `build/PLUG_HelloApp/` (generated by `tools/make_hello_assets.py`) |
| Stick builders/writer | `tools/s2/autolaunch.py`, `tools/s2/write_probe_stick.sh` (run on TC1) |
| Android companion | `android/VP2Companion/` (`./gradlew`, `JAVA_HOME=$HOME/dev/jdk17`) |
| NavLink | `navlink/` |
| Firmware, refs, stick trees, readbacks | `~/research/vp2/` (`dl/`, `phaseZ/refs/`, `stick-*`, `s3*-readback`, `s4-readback`) |
| Stick | TC1 (`claude@192.168.0.246`) `/dev/sdb`, label `VP2PROBE`; flaky port, use the 50 ms watcher `/tmp/s3watch.sh` |
