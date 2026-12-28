# Working notes

Where the work stands and what comes next, for whoever continues it. If you only want to use the apps, read the [README](README.md).
Older notes: [docs/archive/handoff-2026-12-27.md](docs/archive/handoff-2026-12-27.md).

## State (2026-12-28)

- **On the owner's radio:** VP2Media 0.21.0 and VP2Drive 0.9.1, both working (docs/03, "What is on the unit now"). Nothing is half done there.
- **Public download:** `tools/make_release.py` builds two USB sticks, install and remove, with only our own files on them: no `CMD.EXE`, no badge. Rehearsed off the car (`tools/tests/test_release.py`).
  **Not yet run on the radio, so not published.**
- **Recorded drive** done and evaluated (docs/65 §2.13, docs/66 §2).

## Next

1. **Try the public sticks in the car:** `tools/car_session.py`, one `next` per step, about 20 minutes, ignition on, engine off, the Redmi as the stick. It judges each step and says what the owner has to look at; the next `next` only after they have answered.
   Steps: phone (200 s of USB power; nothing goes to the unit; meanwhile the owner reads the drive of 27 December in "Ultimi viaggi": 16.6 km in 0.9.1), look, remove, install, own (MEDIA with the badge). DRIVE is 0.10.0 afterwards, and the last step also looks at its health page; the owner's saved trips go with the remove stick (their word: not needed).
   New on the radio, never run there: our own EXE started directly by AutoLauncher, several lines on one stick, closing MEDIA with WM_CLOSE, the removal after AppManager has saved our section, the restart with the key on, an installer that waits at start-up.
   Rehearsed from end to end off the car (`tools/tests/test_car_session.py`), but not `vp2stick.py peek` on the phone itself: the first step tries it.
   The sticks are the ZIP files of `~/research/vp2/release`: after every `make_release.py` also `car_session.py prepare`. **They carry MEDIA 0.21.0 and DRIVE 0.10.0 on purpose; don't rebuild them before this session:** main is further (3), and new functions don't belong into the first test of the sticks.
   **If all passed:** publish the draft release on GitHub, and take the "not out yet" notes out of `README.md` and `docs/installazione.md`.
2. **DRIVE 0.10.0 is built, not installed:** the health page (docs/65 D8) with the owner's own car ([page](docs/assets/health-page.png)); the owner said go on 2026-12-28.
   1. The prepared sticks and the draft release carry it (built in a clean worktree).
   2. It comes onto the radio with 1. On the car: page 7, a door, the boot, a rear door and the boot together, the glow plugs at key on.
   3. **Battery volts are not proven** (0.16 V a step comes from another project). At the first opening of page 7, key on and engine off, compare them with a voltmeter on the battery. If they differ: correct the scale in `CarHealth.cs`, or take the volts off the page. Not in the public release before that.
3. **MEDIA 0.22.0 and DRIVE 0.11.0: built, not installed** (Gemini's work, checked and corrected: [docs/71](docs/71-gemini-dev-plan.md), last section): parking radar, dark theme with the low beam, "M" in manual mode, pause when the driver gets out, a tap on the title saves the song.
   After 1: `vp2app.py update` and `vp2app.py --drive update`, a go each; what to look at is listed there. The radar still shows the draft car: its pictures could be made from the owner's (`~/research/vp2/design/car/car_unit.glb`, `media/parking/make.js`).
   Without a screen yet, the owner chooses: end-of-trip card, record card, tyre and filter warnings, one large number, power curve.
4. **What 0.9.4 brought is in it too:** speed, distance and times agree with the car's trip computer (docs/65 §2.13; the owner chose it on 2026-12-28, whatever the speedometer says), and the wear log (§2.14). After some weeks: `vp2app.py --drive read`, look at `Wear.txt`.
5. Still open from the drive: 0-100, cruise control, the song change in MEDIA, 113 CV against P.2 of the registration document.

## How to work on the car

- The rules are in [docs/01](docs/01-status.md): every contact needs the owner's go, one new kind of call per run, stop when a run doesn't end cleanly.
- The spare Redmi plays the USB stick (`tools/vp2stick.py`, docs/56). With two phones on adb set `ANDROID_SERIAL`. Its port changes; if it can't be reached, Wireless debugging has to be switched on again.
- **The owner does not let the engine run while parked.** Key on with the engine off is fine. For a drive have everything ready first: `tools/record_drive.sh` (docs/66 §2).
- The radio must have been on for 3 minutes. Never key 03 (on/off) with the key out: it switches off. RADIO while the radio plays changes the band. Leave the radio station alone.
- Updates of the installed apps: `vp2app.py update` (open LIVE first, that closes MEDIA) and `vp2app.py --drive update`.
- Before each commit: `tools/checkpoint.sh MESSAGE_FILE` (all tests, a scan for vehicle and Bluetooth numbers, commit, push; about 8 minutes). If `/tmp` was cleared:
  `npm install --prefix /tmp/pw playwright-core@1.57.0`.
- The vehicle number is in the radio's Bluetooth name and in research logs: never commit it. Firmware and the badge stay in `~/research/vp2`.

## Decided, not started, or parked

- Parked by the owner: MEDIA beside an open LIVE (docs/63 §3), the phone link and notifications, a camera. Dropped: Android Auto, OBD. All ideas and their state: [docs/68](docs/68-ideas.md); don't offer rejected ones again.
- Ready but switched off: album covers from USB, the radio screen (`src/MediaApp/pending`, docs/59 §7, docs/60).
- Performance: choices open in docs/64 §8.
