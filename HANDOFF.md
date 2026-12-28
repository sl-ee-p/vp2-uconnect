# Working notes

Where the work stands and what comes next, for whoever continues it. If you only want to use the apps, read the [README](README.md).
Older notes: [docs/archive/handoff-2026-12-27.md](docs/archive/handoff-2026-12-27.md).

## State (2026-12-28)

- **On the owner's radio:** VP2Media 0.21.0 and VP2Drive 0.9.1, both working (docs/03, "What is on the unit now"). Nothing is half done there.
- **Public download:** `tools/make_release.py` builds two USB sticks, install and remove, with only our own files on them: no `CMD.EXE`, no badge. Rehearsed off the car (`tools/tests/test_release.py`).
  **Not yet run on the radio, so not published.**
- **Recorded drive** done and evaluated (docs/65 §2.13, docs/66 §2).

## Next

1. **Try the public sticks in the car** (the owner's go; about 15 minutes, engine off, the Redmi as the stick). New on the radio, never run there: our own EXE started directly by AutoLauncher, closing MEDIA with WM_CLOSE,
   the removal after AppManager has saved our section, and the restart with the key on.
   **First DRIVE 0.9.3 as in 3, and look at "Ultimi viaggi":** the remove stick deletes the app's folder, and the owner's saved trips with it. Nothing copies `Trips.txt` and `TripNow.txt` off the unit or back yet; do that before, or ask the owner whether they may go.
   1. `ANDROID_SERIAL=… python3 tools/vp2stick.py cycle ~/research/vp2/release/vp2-remove`; wait for the restart; both apps gone, LIVE there, Radio and Media as before; `pull`, read `RESULT.txt` and `AutoLaunch/LOG`.
   2. The same with `vp2-install`: restart, both tiles, both apps open, MEDIA plays Bluetooth, DRIVE shows values.
   3. The same stick again: "already installed", **no** restart.
   4. Then the owner's own build back on (it has the badge): `vp2app.py update`, `vp2app.py --drive update`.
   5. If all passed: publish the draft release on GitHub, and take the "not out yet" notes out of `README.md` and `docs/installazione.md`.
2. **DRIVE's health page (docs/65 D8):** built and tested, but switched off, with the draft car as a stand-in ([page](docs/assets/health-page.png)). It waits for the owner's own 3D car in `~/research/vp2/design/car/`:
   `car_closed`, `car_door_fl`, `_fr`, `_rl`, `_rr`, `car_boot`, `car_bonnet` `.png`, same size and camera, transparent ground. Then:
   1. `node media/drive/health/make.js ~/research/vp2/design/car media/drive/images`, remove `media/drive/pending` and its line in `media/drive/build.sh`; the test of the patches then reads `images`.
   2. `DriveModel.Pages` to 7, version 0.10.0; the tests that say "six pages" and list the app's pictures and signals follow. Mock-ups, look at them with the owner.
   3. Stick test, then install (the owner's go). On the car: a door, the boot, the glow plugs at key on.
3. **DRIVE 0.9.3 is ready, not installed:** speed, distance and times agree with the car's trip computer (docs/65 §2.13; they were 1.65 % low). `vp2app.py --drive update`, **before** the remove stick of 1; the draft release has it too. Then without driving:
   "Ultimi viaggi" must show the drive of 27 December with 16.9 km and about 6.0 l/100 km (the panel said 16.9 km, 16.6 km/l). The owner chose the trip computer's speed (2026-12-28), whatever the speedometer says: leave it.
4. Still open from the drive: 0-100, cruise control, the song change in MEDIA, 113 CV against P.2 of the registration document.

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
