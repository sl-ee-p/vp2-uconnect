# 68 — All ideas and what became of them

*2026-12-27, put together from every session since 16 December at the owner's request. Look here before proposing something again.*

## Done, on the unit

- **MEDIA** (VP2Media 0.21.0): own media screen in the owner's design "Cofano", day and night; title, artist, album over Bluetooth; play, pause, next, previous; Bluetooth by itself on opening; last song shown at once; song-change animation (not seen yet)
- **Custom pop-ups for the DNA switch** in DRIVE: play with the real switch (owner, 2026-12-27) ([70](70-dna-popups.md))
- **DRIVE** (VP2Drive 0.9.0): turbo, speed, revs, G circle; pages for the engine (power, torque, coolant), the trip, the last five trips and 0-100 with records; pop-ups for the DNA switch
- MEDIA and DRIVE open side by side; Uconnect LIVE no longer starts by itself; Hello test app removed; switch-off after 180 instead of 20 minutes
- Remote control through the Redmi as a USB stick: install, touch, keys, screenshots, restart
- Phone link tested with the Redmi (154 KB/s) and turn-by-turn directions drawn in LIVE from a simulated route
- One drive recorded, 30 of 358 car signals read; speed of the unit measured and improved (docs/64)

## Approved, not finished

- **Chosen by the owner on 2026-12-27 from Gemini's list and ours; installed the same day, to be seen on the road:** DNA pop-ups in MEDIA; coolant and DNA mode in MEDIA's lower corners (both 0.21.0); pop-ups "engine warm" and "let the turbo cool down"; times 60-100 and 80-120 (both DRIVE 0.9.0)
- The car-health page (service, battery, doors, glow plugs, coolant, oil pressure; docs/65 D8): with the owner's own car, on the radio since 2026-12-29, seen with the key on; battery volts to be compared with a voltmeter
- Check of consumption, distance, turbo and G on the next drive

- **Chosen from Gemini's plan ([71](71-gemini-dev-plan.md)), installed on 2026-12-29, seen with the key on the same day but for the "M" (the radar was corrected after it: MEDIA 0.22.2, DRIVE 0.11.3):** rear parking radar in both apps, with the owner's own car; dark theme while the low beam is on; "M" for the gearbox's manual mode; MEDIA pauses Bluetooth when the driver's door opens or the engine is
  switched off in P; a tap on the title saves the song. Calculations without a screen yet: tyre pressure from wheel speeds, turbo and particulate filter watch, corners and roundabouts, power curve, cards for the end of a trip and for records. `tools/officina`: a recorded drive in the browser

## Maybe later (owner, 2026-12-27)

- Position without GPS: speed limit, trip map, comparison with the usual commute
- A car that notices its own wear: tyres, battery, warm-up. **Begun 2026-12-28 (owner: "Sounds good"):** DRIVE 0.9.4 only writes the numbers down ([65](65-drive-screen-plan.md) §2.14); showing them comes when there are some weeks of them

## Parked by the owner

- Companion app on the owner's phone: album covers, next songs and playlists, lyrics, next Google Maps turn, message banner, drive logbook, speed limit, diesel prices and weather
- LIVE and MEDIA open at the same time

## Built or offered, never decided

- Offered on 2026-12-27, not chosen then: share of the trip spent coasting without fuel; slope of the road in %; list of the songs of a trip
- Own radio screen: built, never run on the unit ("keep radio as is")
- Own home screen or launcher (first on the owner's list of 17 December): possible only as an app of its own, not in place of the factory's
- Own phone as the favourite in the unit's Bluetooth list, old phones deleted: may connect sooner, no software
- MEDIA opens by itself after switch-on; one app with several screens; steering wheel buttons in our apps (only logged so far)
- NavLink removed from LIVE
- Drive report on the PC; eco page with a hint for shifting up; classic Alfa dials; DRIVE in the browser; write-up for the public repo
- A used second unit for the bench; changing the firmware (owner's wish of 25 December; advised against: no proven way back)

## Rejected by the owner

- Android Auto, OBD adapter
- Spoken messages; the Redmi as a permanent car computer; the diesel as a Busso V6
- DNA switch opens DRIVE (became the pop-ups); the car's own trip values in DRIVE; phone battery and call-back in MEDIA
- Rear camera: not for now (and this unit has no video input, read 2026-12-27, docs/67 §3)
- Changing to Bluetooth by itself or muting FM at switch-on; drafts B and C of the DRIVE screen; the Redmi's camera for screenshots

## Not possible, or not worth it

- Own start-up animation, drawing over factory screens, MEDIA button opening our app (docs/63, docs/65 §4)
- Equaliser: only with a native library of our own, never tried (docs/38 §2.2)
- Album covers over Bluetooth alone; text on the instrument cluster; Start&Stop, windows, unlocking doors (docs/67)
- Faster processor or more memory; Android on the unit
- Dropped after measuring: telling the phone to play sooner, delaying our app's start, skipping a wait at boot (docs/64)
