# Working notes

Where the work stands and what comes next, for whoever continues it. If you only want to use the apps, read the [README](README.md).
Older notes: [docs/archive/handoff-2026-12-27.md](docs/archive/handoff-2026-12-27.md).

## State (2026-12-29, afternoon)

- **On the owner's radio** since 2026-12-29, 13:48 CET: VP2Media 0.22.2 and VP2Drive 0.11.3, both working (docs/03, "What is on the unit now"). Nothing is half done there.
- **The first half of the session with the key on is done** (docs/03): health page, MEDIA with the owner's phone, pause at the door, dark with the low beam: passed. It found **a fault in the radar**: with an obstacle at the very nearest it fell silent instead of
  saying "STOP" (docs/71, "The radar with the car's own sensors"). Corrected and installed, seen on the display with made-up values only.
- **Public download:** the sticks in `~/research/vp2/release` and `session` are rebuilt with the corrected versions and have **not** run on the radio. **The draft release v1.0.0 on GitHub still holds the versions with the fault (0.22.1, 0.11.2): never publish it as it is.**
- **Recorded drive** done and evaluated (docs/65 §2.13, docs/66 §2).

## Next

1. **Before publishing**, each with the owner's go:
   a. **The rebuilt public sticks once on the radio:** `tools/car_session.py next --key-out`, five times, about 20 minutes, nobody in the car. "remove" also deletes the wear log and the trips (the saved songs come out with the stick): `vp2app.py --drive read` first.
   b. **Five minutes in the car with the key on, engine off: `tools/car_key_on.py`** (`plan` prints what the owner does; tell them before): `media`, now with the reverse check, then `restart`. To see: the radar beside the instrument panel, **left, middle, right, and "STOP" as long as the tone is one long one**
      (that both tones together mean the middle is INFERRED); the radio coming back by itself after a restart.
   c. **Battery volts are not proven** (0.16 V a step comes from another project; the page said 11.5 to 11.7 V with the key on, no voltmeter at hand). Asked, not answered yet: take the volts off the page until they have been measured? Otherwise correct the scale in `CarHealth.cs` after measuring.
   d. **To publish:** new files into the draft, merge the branch `publish-1.0.0` (README and `docs/installazione.md` without "not out yet", the new functions in the README), push, point the draft at that commit, publish it.
2. **On the next longer drive:** set trip A to zero right after starting the engine; then km, l/100 km, **time and mean speed** of DRIVE's trip page against it (time and mean speed were wrong up to 0.11.1 when the engine had been off in between, docs/65 §2.13). Manual mode ("M"). Start&Stop, if it happens:
   does the car's trip clock go on?
3. **Six more screens: planned, NOT approved** ([docs/72](docs/72-six-screens-plan.md), 2026-12-29). Don't build any before the owner says which: end-of-trip card, record card, one large number, power curve; the tyre warning only after a test drive with 0.5 bar less in one tyre
   (needs no new software, `Wear.txt` already holds the numbers); the particulate filter only as silent notes. All of it after 1.0.0 is published.
4. **What 0.9.4 brought is in it too:** speed, distance and times agree with the car's trip computer (docs/65 §2.13; the owner chose it on 2026-12-28, whatever the speedometer says), and the wear log (§2.14). After some weeks: `vp2app.py --drive read`, look at `Wear.txt`.
5. Still open from the drive: 0-100, cruise control, the song change in MEDIA, 113 CV against P.2 of the registration document.

## How to work on the car

- The rules are in [docs/01](docs/01-status.md): every contact needs the owner's go, one new kind of call per run, stop when a run doesn't end cleanly.
- The spare Redmi plays the USB stick (`tools/vp2stick.py`, docs/56). With two phones on adb set `ANDROID_SERIAL`. Its port changes; if it can't be reached, Wireless debugging has to be switched on again.
- **The owner does not let the engine run while parked.** Key on with the engine off is fine. For a drive have everything ready first: `tools/record_drive.sh` (docs/66 §2).
- **Nobody in the car, key out:** a restart leaves the radio in standby, off after 107 s. `drive … restart wait:40000 poweron` or, for a stick that restarts the unit itself, a first line with `boot wait:40000 poweron` (`car_session.py next --key-out`, docs/56 §2).
- The radio must have been on for 3 minutes. Never key 03 (on/off) with the key out: it switches off. RADIO while the radio plays changes the band. Leave the radio station alone.
- Updates of the installed apps: `vp2app.py update` (open LIVE first, that closes MEDIA) and `vp2app.py --drive update`.
- Before each commit: `tools/checkpoint.sh MESSAGE_FILE` (all tests, a scan for vehicle and Bluetooth numbers, commit, push; about 8 minutes). If `/tmp` was cleared:
  `npm install --prefix /tmp/pw playwright-core@1.57.0`.
- The vehicle number is in the radio's Bluetooth name and in research logs: never commit it. Firmware and the badge stay in `~/research/vp2`.

## Decided, not started, or parked

- Parked by the owner: MEDIA beside an open LIVE (docs/63 §3), the phone link and notifications, a camera. Dropped: Android Auto, OBD. All ideas and their state: [docs/68](docs/68-ideas.md); don't offer rejected ones again.
- Ready but switched off: album covers from USB, the radio screen (`src/MediaApp/pending`, docs/59 §7, docs/60).
- Performance: choices open in docs/64 §8.
