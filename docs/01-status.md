# 01 — Where the project stands, and its rules

*Updated 2026-12-29. What is seen on the radio, what is only read in code, and what is unknown: [24 §0](24-evidence-and-unknowns.md).*

The goal is to run our own software on the factory radio of one 2016 Alfa Romeo Giulietta, without opening it and without changing its firmware. **That works:** two apps, MEDIA and DRIVE,
are in its APPS menu and in daily use.

| | State | More |
|---|---|---|
| Radio | Continental VP2 5", no navigation, software 12.00.24.01, Uconnect LIVE 5.18.2 | [04](04-firmware-and-platform.md) |
| **MEDIA** (VP2Media 0.22.2) | in use: Bluetooth and USB, titles, buttons, coolant and DNA mode, dark with the headlights on, pause when the driver gets out, a tap on the title saves the song; parking radar, **corrected on 2026-12-29 (it fell silent at the very nearest), the correction not yet seen with the car's own sensors** | [59](59-media-app-plan.md) |
| **DRIVE** (VP2Drive 0.11.3) | in use: seven pages, speed and distance as the trip computer's, a wear log, the page for the car's health (its battery volts unproven), dark with the headlights on; parking radar as in MEDIA; sign for manual mode, not yet seen on the road | [65](65-drive-screen-plan.md) |
| Public USB sticks | installing, updating and removing passed on the radio on 2026-12-29 with the key out, with MEDIA 0.22.1 and DRIVE 0.11.2; rebuilt since with 0.22.2 and 0.11.3; still open before publishing: these once on the radio, and the restart with the key on | [building](building.md) |
| Plugins for Uconnect LIVE | work; one with navigation from the phone is still installed | [02](02-plugin-guide.md) |
| Phone link over Bluetooth | proved in the car, on hold | [05](05-companion-and-pcf.md) |

What comes next is in the [working notes](../HANDOFF.md).

## Hard rules (binding unless the owner lifts one in writing)

1. **No CAN** manipulation, no vehicle-data access, no UDS/PROXI coding, no Diagnostic Server use. *Lifted by the owner for one change only (2026-12-24): Radio Off Delay coding bytes `0x010081AE`, `0x010084AD`, `0x0100859A` set from `00` to `02` (180 min); see [03](03-device-log.md).*
   ***Lifted by the owner on 2026-12-26 for vehicle data** ("Remove that rule, I give you full access"), for the driving data screen ([65](65-drive-screen-plan.md)). Our own practice stays: the
   programs only **read**; the compiled probe is tested to hold no sending call. Nothing planned needs sending, coding or diagnostics; if something ever does, it is
   explained to the owner first. Rules 4 and 9 (a go per step on the unit, one new call per run) are unchanged.*
   *Used by **VP2Media** too since 0.21.0 (owner, 2026-12-27: chose "DNA pop-ups in MEDIA" and the status strip, offered as "the first time MEDIA reads the car"): two signals, coolant and DNA mode, read only. 0.22.1 reads five more, reverse gear, lever, low beam, driver's door and engine, and in R the six of the parking sensors ([71](71-gemini-dev-plan.md)).*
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

## Where things are

| What | Path |
|---|---|
| Source and tools | [building.md](building.md), "Where things are" |
| Every contact with the radio | [03](03-device-log.md) |
| Firmware, reference files, stick images, recordings | outside the repository, in `~/research/vp2/`; never published |
