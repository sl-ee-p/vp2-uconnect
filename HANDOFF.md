# Working notes

Where the work stands and what comes next, for whoever continues it. If you only want to use the apps, read the [README](README.md).
Older notes: [docs/archive/handoff-2026-12-27.md](docs/archive/handoff-2026-12-27.md).

## State (2026-12-29)

- **On the owner's radio** since 2026-12-29: VP2Media 0.22.1 and VP2Drive 0.11.2, both working (docs/03, "What is on the unit now"). Nothing is half done there.
- **Public download:** two USB sticks with the same versions, install and remove, with only our own files on them. **Installed, updated and removed on the radio on 2026-12-29 with the key out** (docs/03). The files are in `~/research/vp2/release` and in the
  draft release v1.0.0 on GitHub. Not published: Next 1 is still open.
- **Recorded drive** done and evaluated (docs/65 §2.13, docs/66 §2).

## Next

1. **Eight minutes in the car with the key on, engine off: `tools/car_key_on.py`**, then publish. `plan` prints what the owner does; tell them before the first round. Then `health`, `media`, `restart`, a go for all three at once; afterwards `read`.
   What it has to show: page 7 with values (service, doors and boot, glow plugs at key on), the battery's volts beside a voltmeter, dark with the low beam, **the radar with the car's own sensors** (they work in R with the engine off, S1), left and right apart (in every recording so far they
   read the same), MEDIA with the owner's phone, the pause when the driver's door opens, and the radio coming back by itself after a restart.
   - **Battery volts are not proven** (0.16 V a step comes from another project). If they differ from the voltmeter: correct the scale in `CarHealth.cs`, or take the volts off the page.
   - Whatever has to be corrected: `make_release.py`, `car_session.py prepare`, the install stick once more on the radio, new files into the draft.
   - **To publish:** merge the branch `publish-1.0.0` (README and `docs/installazione.md` without "not out yet", the new functions in the README), push, point the draft at that commit, publish it.
2. **On the next longer drive:** set trip A to zero right after starting the engine; then km, l/100 km, **time and mean speed** of DRIVE's trip page against it (time and mean speed were wrong up to 0.11.1 when the engine had been off in between, docs/65 §2.13). Manual mode ("M"). Start&Stop, if it happens:
   does the car's trip clock go on?
3. **Without a screen yet, the owner chooses:** end-of-trip card, record card, tyre and filter warnings, one large number, power curve ([docs/71](docs/71-gemini-dev-plan.md)). Examined on 2026-12-29 (last section there): the first two and the large number can be built as they are, the power curve from the car's torque signal, the tyre warning only after a test drive with 0.5 bar less in one tyre, the filter not before a regeneration has been recorded.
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
