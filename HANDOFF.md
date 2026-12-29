# Working notes

Where the work stands and what comes next, for whoever continues it. If you only want to use the apps, read the [README](README.md).
Older notes: [docs/archive/handoff-2026-12-27.md](docs/archive/handoff-2026-12-27.md).

## State (2026-12-29)

- **On the owner's radio** since 2026-12-29: VP2Media 0.22.1 and VP2Drive 0.11.1, both working (docs/03, "What is on the unit now"). Nothing is half done there.
- **Public download:** `tools/make_release.py` builds two USB sticks, install and remove, with only our own files on them: no `CMD.EXE`, no badge.
  **Tried on the radio on 2026-12-29 with the key out: all five steps of `tools/car_session.py` passed** (docs/03). Not published: Next 1 is still open.
- **Recorded drive** done and evaluated (docs/65 §2.13, docs/66 §2).

## Next

1. **Five minutes in the car with the key on, engine off** (all that the session of 2026-12-29 could not show, the key being out), then publish:
   1. **The restart with the key on**, as a stranger's stick does it: `vp2shot.py drive shot restart wait:60000 shot --wait 240`, without `poweron`. The radio has to come back on by itself.
   2. **DRIVE's page 7** (one tap on the left): the values are there; the driver's door, then a rear door together with the boot show on the car; the glow plugs at key on.
   3. **Battery volts are not proven** (0.16 V a step comes from another project): page 7 and a voltmeter on the battery at the same moment, both numbers. If they differ: correct the scale in `CarHealth.cs`, or take the volts off the page. Not in the public release before that.
   4. MEDIA plays the owner's phone.
   **Then:** publish the draft release on GitHub, and take the "not out yet" notes out of `README.md` and `docs/installazione.md`. The draft carries MEDIA 0.21.0 and DRIVE 0.10.0, the versions the sticks were tried with (the radio is further, 3); don't rebuild it before (a corrected voltage scale would be the exception, and then the install stick runs once more).
2. **The fuel figure:** for the drive of 27 December DRIVE 0.9.1 shows 6.3 l/100 km, the car's panel said 6.0 (16.6 km/l). 0.1 of it is the distance, corrected since 0.9.3; idling before and after the panel was read is probably part of the rest.
   The owner wants no difference from the car's own values: after the next longer drive compare DRIVE 0.10.0 with trip A, reset at the start.
3. **MEDIA 0.22.1 and DRIVE 0.11.1 are installed, not yet seen with the key on** (2026-12-29; [docs/71](docs/71-gemini-dev-plan.md), "To be seen on the car"). The owner likes the radar ([picture](docs/assets/parking-radar.png)); on the unit's display it is right with made-up values.
   In the same five minutes as 1, engine off: headlights on (both apps dark), a tap on MEDIA's title while a song plays, then open the driver's door in P (it pauses). On the next drive: R with something behind one corner, manual mode ("M").
   Afterwards both `read`. Without a screen yet, the owner chooses: end-of-trip card, record card, tyre and filter warnings, one large number, power curve.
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
