# 65 — Live driving data screen: analysis and plan; radio at switch-on; start-up picture (2026-12-26)

*Three questions of the owner (2026-12-26): a screen with live driving data (acceleration, turbo pressure and so on) as its own entry in the APPS menu; how to keep the
radio from playing at switch-on; whether a start-up animation of our own is possible (only checked, no work started). All of it was done off-car, in the
firmware of 12.00.24.01. **Signals read on 2026-12-26: §2.7.** Owner's answers the same evening: rule 1 lifted, turbo pressure is shown in the instrument cluster, radio: an empty FM frequency and nothing else.*

**Labels:** DEVICE = seen on this unit. STATIC = read in the firmware. INFERRED = follows from it, not shown. UNKNOWN = to be measured.

## 1. In short

- **The screen is feasible.** The factory has a library that hands apps the last value of each car signal, and its own My Car app uses the same library. Speed, revs, fuel use, outside
  temperature and DNA mode are listed for the Giulietta. Turbo pressure, torque and sideways acceleration have a number in the list, but whether this car sends them is **UNKNOWN**.
- **Rule 1 is lifted** (docs/01, §2.5) and **the reading test is built** (D1) and the library answers on the unit (D2a). Next: the first value (D2b).
- **First a short reading test, not a screen.** What the car really sends decides the design.
- **Radio:** settled by the owner: FM stands on an empty frequency (§3.3).
- **Start-up animation:** not possible without changing firmware (§4).

## 2. The driving data screen

### 2.1 Signals (STATIC)

Numbers from `VecAccRxNetClassBSignalId` in `Continental.VehicleBus` (358 receive names; Class B is the network type of the Giulietta). "Listed" = marked `Present` in the
table for car type `A940` in the factory's `ecoDriveDataMap.xml`, which also gives the scaling.

| What | Signal (number) | For this car | Scaling |
|---|---|---|---|
| Speed | `VehicleSpeed` (341) | listed | 0.0625 km/h; in truth 0.06353 (§2.13) |
| Engine revs | `EngineSpeed` (271) | listed | steps of 32 rpm |
| Fuel use | `FuelConsumption` (345) | listed | 0.0022, unit to be checked |
| Outside temperature | `ExternalTemperature` (99) | listed | 0.5 °C, offset −40 |
| DNA mode | `DriveStyleSts` (130) | listed | values to be read |
| Fuel level, range | `FuelLevel` (202), `AutonomyDistance` (312) | listed | 1 |
| **Turbo pressure** | `BoostPressureIndication` (214) | **sent** (DEVICE) | 0.01 bar (INFERRED, §2.9) |
| Acceleration along, sideways | `LongAcceleration` (338), `LatAcceleration` (339) | **sent** (DEVICE) | 0.02 m/s² around 2048; left turn positive (DEVICE, §2.9) |
| Turning rate, steering angle | `YawRate` (340), `LwsAngle` (337) | UNKNOWN | UNKNOWN |
| Torque, throttle, pedal | `EngineTorque` (280), `ThrottlePosition` (143), `GasPedalPosition` (207) | UNKNOWN | UNKNOWN |
| Coolant temperature | `EngineWaterTemp` (270) | UNKNOWN | UNKNOWN |
| Gear, battery, air pressure, wheel speeds | 233; 100; 105; 346–349 | UNKNOWN | UNKNOWN |

- **Turbo pressure, for and against:** this car shows it in the instrument cluster, between revs and speed (OWNER, 2026-12-26), so the value exists in the car; the cluster may get it over
  another network than the unit. In the signal list it stands
  next to `AlternativeFuelFillingTank`, which the A940 table places in the engine message `STATUS_B_ECM2`; that both come in the same message is INFERRED. "Indication" may mean a bar
  in steps instead of a pressure in bar. The cluster's own display is the reference for the scaling (D3).
- **Acceleration does not depend on the car sending it:** it can be calculated from the speed. At 10 readings a second one step of speed is 0.018 g, enough with light smoothing.
  Sideways acceleration cannot be had that way.
- **Not in the list:** oil temperature (only oil pressure warnings).

### 2.2 Is reading safe?

- `GetDirectCanSigValueBySigId` asks the driver `VAC1:` for a value (command `0x14`, `ReadDirectCanSignal`); the driver reads it from the CAN driver. Sending is a separate command
  (`SendSignal`). So a read sends nothing to the car (STATIC).
- **The same library can send** (`SetSignalValue`, `ConfirmSignalGroup`, `NativeSendSignal`). These must not appear in our programs: `tools/tests/test_car_probe.py` checks the compiled probe (a tampered copy that sends was caught).
- Reading on demand is preferred to `RegisterSignal`: no thread in the factory driver works for us, and nothing stays registered if our app dies.
- Open: how fast the values change, what a missing signal answers (error, 0 or a full-scale value), and what is read with the key out, when the car's network sleeps.

### 2.3 What the unit can draw (DEVICE, docs/64)

A repaint takes 77–101 ms, so **at most about 10 pictures a second**, and each new image costs about 14 ms. Therefore: large numbers and bars drawn as rectangles, few images, only changed areas
repainted. A needle moving as smoothly as in the cluster is not possible.

### 2.4 Form: an app of its own

| | Own app (recommended) | Page inside VP2Media |
|---|---|---|
| APPS menu | own tile, as asked; slots 3–5 looked free on 25 Dec (docs/61) | no own tile |
| If it crashes | Media is not affected | takes Media along |
| Opening | from the menu; with `CategoryID` 2 nothing else is closed (STATIC, docs/63 §3) | at once |
| Cost | second program in memory (34–45 MB free, DEVICE) | none |

It reuses the drawing code, themes, build and install tools of VP2Media. Music goes on in the background; the app touches no audio. Working name **VP2Drive**.

**First version:** one screen with speed, revs, turbo pressure (if sent) and acceleration with its peak; a tap resets the peak. Everything else is chosen after the reading test.

**Drafts (2026-12-26):** three, with made-up values ([night](assets/drive-drafts-night.png), [day](assets/drive-drafts-day.png)). **The owner chose A, "Cofano"**: one value large with bar and peak, the others below.

**Built: VP2Drive** (0.1.0 shown on the unit from the stick, §2.7; 0.2.0 has the turbo scale). Screens from the app's own code on a simulated drive:

![Night](assets/vp2drive-night.png)
![Day](assets/vp2drive-day.png)

- `media/drive/core`: values, acceleration (slope of the speed over 0.6 s, right to 0.02 g in the tests), peaks, layout. `src/DriveApp`: window, reading thread, reader (three reading calls, checked in the compiled app).
  `tools/build_drive_app.py` builds it, `media/drive/build.sh --mockups` draws the screens, tests in `media/drive/tests` and `tools/tests/test_drive_app.py`.
- The car is asked 10 times a second, only while the screen is seen; the bar moves 5 times a second, the numbers change 2.5 times. A repaint keeps the unit busy for up to 100 ms (docs/64 E5), so this leaves it about half of its time; to be measured
  (`vp2shot.py demo`).
- Until 0.5.0 a tap anywhere started the peak again; since 0.6.0 taps turn the pages and holding starts again (§2.10). Missing values are "--", never 0; no answer for 1.5 s clears the values; another car network says "Nessun dato dall'auto" and reads nothing.
- **Turbo pressure** is the large value; acceleration takes its place if the signal is missing. Scale 0.01 bar a step (§2.9). The bars end at 1.5 bar and 0.5 g.

### 2.5 Rules

Rule 1: lifted by the owner on 2026-12-26 (docs/01). Our programs use three reading calls: `InitCanNetwork`, `GetActualCANNetworkID`, `GetDirectCanSigValueBySigId`. Before D6 also rule 5 has to be lifted, for the folder and registry keys of the new app, in the same words as for VP2Media.

### 2.6 Steps

| # | Step | Where | Passed when |
|---|---|---|---|
| ~~D0~~ | Rule 1 lifted (§2.5) | owner | done 2026-12-26 |
| ~~D1~~ | Read-only probe `src/CarProbe/Car.cs` (`vp2shot.py car`), stand-in for the library, test that no sending call is in it | off-car | done 2026-12-26, 13 tests |
| ~~D2a~~ | First contact: network type | unit | **done 2026-12-26**: `NetIdFgaClassB`, 32 ms, no reset (docs/03) |
| ~~D2b~~ | One value (speed), a new call (rule 9) | unit, key on | **done 2026-12-26** |
| ~~D3~~ | All signals of §2.1 once, key on, engine off, then engine running | unit, owner in the car | **done 2026-12-26** (§2.7) |
| ~~D4~~ | Ten readings a second to a file during a normal drive | unit, owner drove | **done 2026-12-26**, 10 minutes (§2.9) |
| ~~D5~~ | Mock-ups, day and night; owner chooses | off-car | **done 2026-12-26: A** (§2.4); still to be checked with the recorded drive |
| ~~D6a~~ | App built and rehearsed on a simulated drive | off-car | **done 2026-12-26**, 0.1.0 |
| ~~D6b~~ | `vp2shot.py demo 50`: the app from the stick, simulated values, nothing installed | unit | **done 2026-12-26** (§2.7) |
| ~~D6c~~ | `vp2app.py --drive install`, restart, first opening (rule 5 lifted 2026-12-26) | unit, **done 2026-12-26** | tile in the menu, Media and LIVE unharmed |
| ~~D7~~ | Second drive with the screen open | unit, owner drove | **done 2026-12-27** (§2.13); music not tried |
| ~~D9a~~ | Pages trip, last trips, 0-100 (0.6.0) | off-car | **done 2026-12-27** (§2.10) |
| ~~D9b~~ | **done 2026-12-27** (docs/03), the unit switched itself off as before. Install 0.6.0 (`vp2app.py --drive update`), turn the pages, hold, `--drive read` | unit | pages right, Media unharmed, **the unit still switches off as usual with the key out** |
| D9c | ~~km and l/100 km against the trip computer~~ **done 2026-12-27** (§2.13): fuel right, distance 1.6 % low. Open: a drive with Media in front, one 0-100 where it is allowed | unit, owner drives | km and l/100 km as the car's trip computer says; time plausible |
| ~~D10a~~ | Engine page (0.7.0) | off-car | **done 2026-12-27** (§2.11) |
| D10b | ~~Install, look at the page~~ **done 2026-12-27 with 0.8.0**; then one full pull in third gear (gearbox in manual mode, or it changes gear) where it is allowed | owner drives | page right with the key on; maximum near the registration document's power |
| **D8** | **Second page: the car's health** (owner, 2026-12-27: yes, after the next recording) | first the full scan of [66](66-car-signals.md) §2 (S1, S2; together with D7), then drafts, owner chooses, build | only signals that proved real in the scan are shown |

**D8, drafts (2026-12-28):** three, with made-up values ([night](assets/health-drafts-night.png)): A "Cofano" (days to the service large), B "Elenco" (one line per part), C "Dall'alto" (the car from above, what needs care lights up on it). Only proved signals are in them. **The owner chose C on 2026-12-28, "but with a better looking car": like their own, in Bianco Lunare.**
The car is now a model built from code (`media/drive/studio/car.py`, Blender 4.5): the published size, shape and details after photographs on Wikimedia Commons, the paint a metallic white as code 764/A, no badge. Nose up and seen from behind, so left on the screen is left in the car.
States: closed, each door and the boot open, bonnet lit ([the page, day and night](assets/health-page-car.png), [the car larger](assets/health-car.png)). The owner was not sure about it and is making a 3D model of their own (2026-12-28); the page waits for its pictures.

**D8, built (2026-12-28, off-car; DRIVE 0.10.0):** the seventh page, with the owner's own car: [as the app draws it](assets/health-page.png). The model is made by the owner with Claude Design; its pictures and 3D files are in `~/research/vp2/design/car/` (the detailed one may be public too, owner 2026-12-28).
The draft car above is no longer used.

- **What it says** (`CarHealth.cs`, asked once a second while it is seen): service in days, or in km if only those are near (yellow from 30 days or 2000 km: INFERRED, as in handbooks of other Fiat cars); battery voltage, or "non carica" while its lamp is lit;
  doors and boot; glow plugs; coolant; oil pressure. The two lamps count once the engine has run for 5 s. With the key out it says nothing, except that a door is open.
- **Glow plugs:** the car reports the fault only for some seconds after key on, so DRIVE looks for it once a second, and behind another app with every reading (every 10 s at the most), and remembers it (`Health.txt`) until the page is held. **Never "OK", only "nessuna spia":** after a cold start of the
  unit DRIVE looks too late (90 s) and cannot have seen it.
- **On the recordings of 27 Dec** (tests): every door and the boot when they were opened, the fault of round 2, the service near, "OK" for the oil 5 s into the drive.
- **The pictures:** `media/drive/health/make.js CAR_DIR OUT_DIR` turns seven pictures of the car (closed, each door, boot, bonnet) into the page for day and night and small patches for what is open, and writes their places (`HealthPictures.cs`). A patch is a rectangle, and on this car the rectangles of a rear door and of the boot overlap by 10 x 28 pixels:
  with both open, a small picture of that corner is drawn last. `make.js` stops if another car's patches would hide more than 12 pixels of each other.
- **Not known:** what the car sends when the service is overdue. In a car with the steering wheel on the right the driver's door would be shown on the wrong side.

**D8 after S1 (2026-12-27, docs/66 §2): proved real** are distance and days to the service (333, 334), the glow plug fault (260, only for some seconds after key on: remember it), doors and boot (191-195), and the panel's messages as numbers (366, 369).
Proved by the drive: oil pressure and battery lamp (264, 128: 1 engine off, 0 running), coolant, battery voltage, range. Always 0 so far, so unproven: 272, 276, 361, 259, 190, 265.

**D8, candidates (names from the catalogue, written before S1):** `DPFSts` (276, particulate filter; perhaps only a status, neither soot load nor a running regeneration), `OilLifeSts` (272), `OilPressureSts` (264),
`DistanceToService` / `DaysToService` (333, 334), `BrakePadWearSts` (361), `FuelWaterPresentFailSts` (259), `GlowPlugFailSts` (260); already read: coolant, battery, range. A signal that is not sent also reads 0,
so 0 must never be shown as "all well" unless the scan or the instrument cluster proves it.

**Commands** (numbers: `tools/car_signals.py list`; each run prints the values with their names, `car_signals.py show DIR` again later):

```
D2a  tools/vp2shot.py car wait:3000 net                 network type only; can run with the key out
D2b  tools/vp2shot.py car net read:341                  speed; afterwards put "read" into CAR_PROVEN (tools/vp2shot.py)
D3   tools/vp2shot.py car net read:$(tools/car_signals.py list) rec:60:100:$(tools/car_signals.py list)
     key on; then again with the engine running: DNA to DYNAMIC, press the pedal lightly, compare with the turbo display
D4   tools/vp2shot.py car net rec:600:100:$(tools/car_signals.py list)       start before leaving, 10 min (owner); ends by itself
     away from home the phone cannot be reached: after the drive `tools/vp2stick.py pull DIR`. Key off only after the 10 min,
     or the missing end line sets the crash lock although nothing happened.
```

The probe reads nothing unless the network is the Giulietta's, takes only receive signals (0–369), refuses a unit that has just started, and registers nothing.

D2b to D7 need a go each. The stick (phone) must stay attached for D4. If D3 shows no turbo pressure, the screen is built without it; another source for it (an OBD adapter) was dropped by the owner on 25 Dec.

### 2.7 Results (2026-12-26, DEVICE)

- **All 30 signals answer**, 28 ms at most for all of them, so three signals ten times a second are no load. A signal the car does not send cannot be told from one that is 0: every read says "ok".
- **Turbo pressure:** 0 at idle, up to 13 with light presses of the pedal in neutral (2048 rpm), a new value every 0.1 s. The cluster shows it as filling columns without a number (OWNER), so it
  cannot give the scale. **0.015 bar a step** comes from another project for this unit in a MiTo (`raw * 15 mbar`, message `STATUS_B_ECM2`); 13 would be 0.2 bar. Plausible, not proven on this car; D4 will show whether full load gives
  a possible pressure.
- **Acceleration sensors:** along and sideways, 12 bits around 2048, changing about 5 times a second. Their step is to be had from D4 by comparing with the speed. Sideways acceleration could then be shown too (proposal, not asked for).
- Outside temperature reads 32 °C in December; the car's sensor has been wrong for a year (OWNER), so this says nothing about the scaling.
- `DriveStyleSts` stayed 0 in both runs. `KeySts` 4 with the key on; `EngineSts` 0 off, 2 running.
- **Recording gap:** one of 1158 rows came 1.2 s late; cause unknown. The app then shows "--" for the acceleration for about half a second.
- **Installed (0.2.0):** opens 6.3 s after the first touch, at once after that; stays open beside Media and LIVE (`CategoryID` 2 works, DEVICE); all values 0 with the key out.
- **The app from the stick:** right picture; first paint 0.6 s, a repaint 77 ms (mean), 8.6 % of the processor.

### 2.8 The G circle, and points instead of commas (owner, 2026-12-26; 0.3.0 and 0.4.0)

- **Asked for:** decimals with a point; no "bar" beside the large number, which is now exactly in the middle; a circle with a dot whose path fades.
- **Where:** in the middle under the bonnet, where Media has its round button; speed left, revs right. The acceleration number of 0.2.0 is gone from the lower row, the circle says it.
- **Four numbers at the ends of the cross (0.4.0):** up braking, down accelerating, left and right the bends. White (dark by day): the force of now, while it points there. Yellow (brown): the maximum on that side, from the moment it swings away. A tap
  clears the maxima. Below 0.02 g the force points nowhere. For their room the circle is 68 pixels wide instead of 84.
- **How it moves:** like a marble in a bowl: up when braking, down when accelerating, right in a left turn. Car displays differ in this; turning it round is one sign each. **Rim = 0.8 g**, inner ring about 0.4 g. The trail lasts 3 s: ten lines two pixels thick, the
  colour fading into the circle's ground.
- **Scale:** 0.01 m/s² a step was taken from opendbc (`fca_giorgio.dbc`, "scale TBD" there) and was wrong; measured since: 0.02 (§2.9).
- **Cost (DEVICE, simulated drive):** about 6 pictures a second instead of 2, 69 ms a repaint, 19.7 % of the processor (0.1.0: 8.6 %). `DrawLine` with a pen of 2 works.
- **Updating:** DRIVE is not closed when LIVE opens (category 2), so `vp2app.py --drive update` first asks it to close (`Proc.exe stop-drive`).

### 2.9 The recorded drive (D4, 2026-12-26, 6 km in 10 minutes, up to 82 km/h; DEVICE unless marked)

- **Acceleration sensors: 0.02 m/s² a step**, both. Along: against the slope of the speed (r = 0.99 above 1.5 m/s²). Sideways: against speed × yaw rate, the yaw rate itself from the difference of the rear wheels (r = 0.99; 0.00145 rad/s a step, track 1.55 m assumed).
  opendbc's 0.01 was half of it: 0.3.0 and 0.4.0 showed half the G force. **Left turn = positive**, as assumed: the right wheels are then the faster ones.
- **Turbo pressure: raw 0–144.** The MiTo project's 0.015 bar would be 2.2 bar, too much for this car, and 144 does not fit into its seven bits; 0.4.0 showed "--" above 126 (8 readings). **0.01 bar gives 1.44 bar**, and an air/fuel ratio
  at full throttle that a diesel can have. INFERRED: no reading in bar has been compared. Values above 100 only at full pedal between 2000 and 2600 rpm.
- Speed, revs and gear (`ActualGearForDisplay`, 1–6) agree with each other. Reading gaps: one of 1.2 s again, 50 s after the start (also at 55 s in D3), three of 0.3 s.
- Replaying the drive through 0.5.0: see docs/03.
- **Plugging the phone in again re-runs an attached stick:** when the owner came home the unit started the recording a second time. Harmless (it is appended), but the stick may only be pulled after its end; the data was copied from the image meanwhile.

### 2.10 Pages: trip, last trips, 0-100 (owner, 2026-12-27: "build those screens"; 0.6.0, on the unit since 2026-12-27)

![Night](assets/vp2drive-pages-night.png)
![Day](assets/vp2drive-pages-day.png)

- **Pages:** live, trip, last trips, 0-100; the four squares at the top left say which. **A tap on the right half goes on, on the left half back** (0-100 is one tap to the left of live). **Holding for 0.8 s starts again** what the page
  shows: the maxima, the trip, the best times. Yellow (brown by day) is always a maximum or record.
- **Trip** (`TripMeter`): distance from the speed, time, mean speed, l/100 km, highest turbo, G force (all directions together) and speed. Replaying the drive of 26 Dec gives 6.0 km, 7.1 l/100 km, 1.4, 84 km/h at both reading speeds (test; 5.9, 7.2 and 82 before 0.9.3).
  Distance and **fuel scale** (`FuelConsumption` 345, 0.0022 l/h a step) were compared with the car's trip computer: §2.13. No average below 0.3 km.
- **One trip:** from the first sign of life (revs or speed) until the engine has been off for 10 minutes. Shorter stops and Start&Stop belong to it, but not to its time (since 0.11.2, §2.13). After a restart of the unit it goes on if it was less than 10 minutes ago by the unit's clock.
- **Last trips:** the running one and those before, five in all; shorter than 0.3 km does not count. Kept beside the EXE: `TripNow.txt` (written once a minute and when the engine stops), `Trips.txt` (one line a trip, only its end is
  read), `Sprint.txt`. An update leaves them, removing the app deletes them, our stick tools do not copy them. A power loss costs a minute at most.
- **0-100** (`SprintTimer`): starts by itself from a standstill, on every page of DRIVE, not while another app is in front. The speed signal says 0 up to about 2.75 km/h (DEVICE), so the start is where the line through the first 0.7 s meets 0:
  within 0.1 s in the tests with a steady push; a real launch is not steady, so **expect about ±0.2 s (INFERRED)**. Slower by more than 4 km/h, a gap of 0.5 s or 40 s without 100 km/h end the run. The time to 50 km/h has a record of its own.
- **Reading behind other apps (new):** the trip needs it. `CarWorker.KeepWatching`: every 0.3 s; with the engine off for a minute every 2 s, after 10 minutes every 10 s, then only speed and revs. After switch-on the unit is left alone
  for 90 s, unless DRIVE is opened, so **up to the first minute and a half of a trip can be missing**. DRIVE must be running: the unit starts it again only if it ran at the last switch-off.
- **On the unit (DEVICE, parked):** all pages, taps both ways, holding; behind MEDIA 0.1 % of the processor, in front 8.2 %. While driving behind another app about 2 % is expected (INFERRED: 3 ms a reading, every 0.3 s).
- **The unit still switches itself off** with DRIVE reading in the background: 182 min, as before (docs/03).
- **Not verified:** the files over a restart, a whole trip, a real 0-100.

### 2.11 The engine page (owner, 2026-12-27; 0.7.0, on the unit since 2026-12-27 as part of 0.8.0, which adds the pop-ups for the DNA switch: [70](70-dna-popups.md))

![Night](assets/vp2drive-engine-night.png)
![Day](assets/vp2drive-engine-day.png)

- **Second page, between live and trip:** power in CV with bar and maximum, torque in Nm now and at most, coolant temperature. "Motore freddo" and a blue temperature until the coolant has 80 °C (again below 75). Holding clears both maxima. They count on
  behind other apps too, which makes eight signals a reading instead of six. The bar ends at 120 CV. The app reads the torque signal, not a power signal: there is none.
- **Torque signal (280), from the drive of 26 Dec (DEVICE data, INFERRED scale):** with no load (standing, or no gear engaged) it does not read 0 but 47 with cold coolant (29 °C), 42 at 40–50 °C, 30 above 60 °C; with the fuel cut it reads 0. So it holds the
  engine's own friction, and what comes out is what lies above that. Between them a straight line from 30 to 60 °C.
- **1.6 Nm a step:** torque × revs against the force at the wheels, which the acceleration sensor gives with slopes included (mass 1475 kg, drag and rolling assumed). The slope is 1.57–1.62 over all gears; with the no-load line fixed 1.56–1.65 at the wheels,
  1.66–1.75 at the clutch if 6 % are lost between. **Expect about 10 % either way, rather too low than too high.** Fuel use follows torque × revs with r = 0.996.
- **That drive on this page:** at most 79 CV (74 at the slow reading) and 225 Nm; the best steady value was about 52 kW (71 CV), and 50 kW reached the wheels. The coolant ended at 71 °C, so the mark would have stood there all the time.
- **To check in the car:** one full pull in third gear, chosen by hand in the gearbox's manual mode, DNA on Dynamic, engine warm, to about 4000 rpm, where it is allowed. The maximum should come near the power in the registration document (field P.2, kW × 1.36). A single factor corrects it.
- **Coolant scale** (raw - 40 °C) is INFERRED: another project; it started at 28 °C, 90 minutes after the engine had run, and rose steadily.
- **Idle fuel looks high:** 1.6–1.7 l/h standing with cold coolant. Another reason to compare the fuel scale with the trip computer (D9c).

### 2.12 60-100 and 80-120 (owner, 2026-12-27; 0.9.0, on the unit since that day, no real run yet)

- **Sixth page, after 0-100.** Starts by itself when the car gets faster than 60 or 80 km/h and stops at 100 or 120; both can run at once, then the first one is shown. Between two readings the moment is computed, so the time is right to about 0.05 s.
- It ends without a time when the speed drops by more than 4 km/h (a gear change costs less) or after 30 s. A run from a standstill through 60 counts too. Holding clears the records (`Pulls.txt`); they count only while DRIVE is on the screen.
- The slope of the road is not taken into account: a record downhill is a record.
- 0.9.0 also has the two pop-ups of the engine ([70](70-dna-popups.md) §6).

**What else the recording shows (checked for ideas on 2026-12-27, nothing built):**

- **Gearbox: the car is a TCT, the automatic with two clutches (OWNER, 2026-12-27);** until then this document took it for a manual one. The recording fits: 27 changes up, 18 of them without lifting the pedal (13 with it quite still), each straight from one gear to the next; the revs fall 0.2 to 0.7 s
  after the number. Revs per km/h in gears 1 to 6: 131, 69, 44, 30, 23, 19; that is the factory's table for the `C635 DCT` behind the 2.0 diesel to 1-2 % in every gear, while its entry for the 1.6 is 6-10 % off in gears 1 to 3 (`ecoTripConfig.xml`, `940MCA`).
  `ActualGearForDisplay` reads 14 before moving off and while manoeuvring (reverse or neutral, not told apart), 15 parked.
- **Direction without GPS:** the yaw sensor and the rear wheels' difference, two independent sources, agree on the angle turned at 20–35 km/h to 2° in 378°, and drift apart by at most 12° in 8 minutes above 12 km/h. Below that the wheel signals drop out
  and only the sensor counts; neither knows reverse gear.
- **Tyres:** on straight stretches the four wheel speeds agree to 0.05 %, and each wheel's share repeats between the two halves of the drive to 0.03 %. **It moves with the engine's pull:** from rolling with the fuel cut to pulling hard, the front right goes from -0.12 to +0.03 %, the rear right from +0.08 to -0.11 %,
  so only stretches of equal torque can be compared. A tyre that loses air turns faster; how much for this size is UNKNOWN.
- **Slope:** acceleration sensor minus the change of speed. One step of the sensor is 0.2 % of slope, and its value at a standstill holds the slope of that place (the four standstills differ by up to 9 steps), so it must not be set to zero at each stop; the yaw rate may.

### 2.13 The second recorded drive against the trip computer (2026-12-27, 0.9.1 on the screen)

The owner had set trip A to zero; its values are signals too (docs/66), so ours can be compared second by second over the 10 minutes. The whole drive by the panel: 16.9 km, 16.6 km/l (6.0 l/100 km), 44 km/h.

- **Distance: ours is 1.6 % low** (speed times time against the 10 m steps of 213, which agree with trip A). DRIVE 0.9.1 would show 16.6 km for this drive.
  **Corrected in 0.9.3, in the speed itself** (owner, 2026-12-28: "I want them to be aligned with the car's, I can't have misalignments"): one step of signal 341 is 0.06353 km/h (`CarScale.SpeedFactor`), not the 0.0625 of the factory's table.
  So speed, maximum, distance, mean speed, 0-100 and the rolling pulls all agree with the car's trip computer. Speed times time and signal 213 then stay within 14 m of each other over the whole 8.3 km, and one step of 213 is 10 m.
  The replayed recording gives 8.3 km, as trip A (test). (0.9.2, never installed, corrected only the distance.)
- **What was saved before:** trips are put right when they are read (km and km/h times 1.0165). The best times are dropped: they ran to a real 102 km/h (60-100: 61 to 102) and cannot be converted.
- **Mean speed: right.** Within 0.4 km/h of trip A on average, which began 50 s before the recording.
- **Not known: how the speedometer compares.** No signal carries what it shows; the four wheel speeds say the same as 341. Speedometers may show more than the real speed and never less (ECE R39), so DRIVE may well show less than the needle while it agrees with the trip computer.
  **Decided (owner, 2026-12-28): the trip computer's speed counts, it stays as it is.**
- **Fuel: right.** 0.0022 l/h a step gives 1.4 % less to 1.4 % more than trip A, which itself only counts in 0.1 km/l and renews its mean value every 10 s, some seconds late. No longer INFERRED for l/100 km. (From the start of the recording alone it looks 5 % low: 0.02 l were used in the 50 s of idling before it.)
- **The rest of the fuel, explained (2026-12-29):** the page said 6.3 l/100 km for the whole drive, the panel 6.0. Fitted to trip A's own litres over the 10 minutes the scale is right within 1 % (it lags 6 to 8 s). The distance, too short up to 0.9.1, makes 6.1 of it; DRIVE counts from
  the start of the engine, and trip A was set to zero up to 40 s later: idling cold, 1.8 l/h, that is 0.1 more. **Compared from the same moment they agree.**
- **Time: ours was wrong, corrected in 0.11.2.** The page said 30 min for that drive, the panel's 16.9 km at 44 km/h are 23. DRIVE counted a stop of less than 10 minutes as driving time once the engine ran again; the car does not: with the key on and the engine off its clock of both trips
  stands still (S1, three times two minutes). Time and mean speed count only while the engine runs or the car moves. Not known: whether the car counts the stops of Start&Stop; none is in a recording.
- **Power: 113 CV at most** (third gear, 3392 rpm, manual mode, coolant about 70 °C), and 274 Nm in fifth at 2500 rpm. To be compared with P.2 of the registration document; still INFERRED. **A second way agrees (2026-12-29):** weight times acceleration plus drag gives 1.02 times this power in the middle of 29 readings, 1.09 on the drive of 26 Dec (157) ([71](71-gemini-dev-plan.md), end).
- **60-100 in 6.24 s** (the page's first real run); the recording gives 6.4 from readings a second apart.
- **"Motore in temperatura" came 15.5 min after the start of the recording** (6 °C at the start, 73 °C after 10 min; owner: "after quite a bit in the drive"). 15 pictures, slowest 160 ms, nothing sent meanwhile. It plays on every page.
- **"Turbo hot" did not come:** the average reached 0.40 bar in the recorded part, the limit is 0.45.
- DRIVE beside the full scan while driving: 5 ms a reading, 354 at most, 64-76 ms a repaint, no error.

### 2.14 The wear log (owner, 2026-12-28; 0.9.4, off-car)

One line a drive in `Wear.txt` beside the EXE, nothing on the screen. It needs weeks before there is something to compare, so it begins now. `media/drive/core/WearLog.cs`; `vp2app.py --drive read` brings it out. The line:

`W1; begin; end; s; km; readings of the wheels; rear right; rear left; front right; front left; battery while charging; after 10 min; 60; 170; coolant at first; s from 40 to 70 °C; litres for that; coolant on the open road; end` ("-": not known)

- **Tyres:** each wheel's speed against the mean of the four, in thousandths. A tyre that wears or loses air turns faster. Read three times a second, only above 30 km/h with less than 0.03 g along and sideways: bends and pull make more difference than wear.
  The two recorded drives give the same for every wheel within 0.4 (DEVICE recordings, replayed; test). A worn tyre against a new one is about 20 (INFERRED from 6 mm of tread), so a trend shows long before; for a slow loss of air one has to see how much it is on this car.
- **Battery:** signal 100 in raw steps, because its scale (0.16 V) is only taken over from another project: 11.6 V with the key on and the engine off looks low. **To be compared once with a voltmeter** (still open on 2026-12-29: the page said 11.5 to 11.7 V with the key on, no voltmeter at hand). Means while charging: 87.6 and 86.4 steps on the two drives.
  At rest 10, 60 and 170 min after the engine, just before the unit switches itself off. UNKNOWN: whether the car still sends it then; if all three are always the same, it does not.
- **Warming up:** the litres from 40 to 70 °C hardly depend on the way of driving (0.343 and 0.374 l on the two drives, the time 440 and 308 s). More of them, or a coolant on the open road that sinks below what it was: the thermostat no longer closes.
- **When:** written when the engine stops and at the three rest times, moved to `Wear.txt` when the next drive begins. The same drive as in §2.10: a stop below 10 minutes belongs to it. A power loss while driving costs that line.
- **Not caught:** the battery's dip while the engine starts. After a night the unit itself only starts then.

## 3. The radio at switch-on

### 3.1 Why it plays

- The unit stores the last source and starts it again. **If that source is not available at that moment, it takes FM**: `entAVconnectionMaster.dll`, `NA->Fallback2FM` (`0x40d692f8`, source `0x0c` fixed in the code)
  (STATIC).
- The phone connects only about 45 s after switch-on (DEVICE, one run, test phone). So Bluetooth is missing at the start and the radio takes its place (INFERRED).
- No setting for "no source" or for another fallback was found.

### 3.2 Ways

| | Way | Effect | State |
|---|---|---|---|
| **A** | **Settings → Audio → "Auto-On Radio" → off** (Italian name to be seen on the unit) | Key on: the unit stays as if switched off with its knob, until the knob is pressed | Menu entry: handbook of the same unit in the MiTo, and in this firmware. DEVICE: Impostazioni → Audio → page 2 → "Auto-On Radio" (On / Off / Ricorda stato Radio). Effect: STATIC (lifecycle `0x403e248c`: value "off" goes to `bodyOn` instead of `fullOperational`). Effect not seen on the unit |
| B | "Restore last state" in the same menu | As A, but only if the radio was off at the last key-out | STATIC |
| C | Our app, which the unit starts anyway, changes to Bluetooth as soon as the phone is connected | Radio plays for the first 45 s or so, then music by itself | The command is DEVICE; that it works unasked at the start is DEVICE too (0.17.1 did it by mistake). Small change, new version |
| D | C, and our app mutes the radio until then | Radio audible until our app runs, about 31 s after the start | `SetMute` has never run on the unit; if our app fails, the unit stays silent until MUTE is pressed |

**"Off" means the whole unit, not only the sound:** screen and music come only after pressing the knob. UNKNOWN: whether the phone connects meanwhile (then Bluetooth would be there when the knob is pressed, and the
radio would not come at all), and whether the radio comes for a moment after pressing. The reversing camera has a path of its own in the lifecycle (`RVC_VirtFullOp`, STATIC); **try it before relying on it.**

The setting is stored under EmbReg `0x0500814E` (0 on, 1 off, 2 last state). **It already stood on "Off"** (DEVICE, 2026-12-26: screen and stored value) and is about the whole unit, which the car calls
"radio" (OWNER), so it is not the answer. It stays as it is.

### 3.3 Decision (owner, 2026-12-26)

**Only an empty FM frequency.** FM was set to **87.90** (DEVICE: no station name; docs/03; after the restart in the evening the unit was on AM 576, set by whom is not known), and the radio is left alone from here on. C and D are not wanted. Not tested: how quiet it is, whether the unit
comes back to it at switch-on (INFERRED from §3.1), and how it is elsewhere (another station may be received there). Tuning to a station undoes it.

## 4. A start-up animation of our own (checked only)

- **The logo is one still picture.** `hs_EarlySplashApp.dll` reads exactly 400 × 240 × 2 bytes plus a header from the boot flash, checks the size and copies it to the screen once
  (`0xc0a93a80`). There is no code for several frames (STATIC).
- The factory HMI makes that picture from its resource file according to the brand and writes it to the boot flash (`EarlyStageResHandler:updateSplashContainer`, STATIC).
- **Animation in place of the logo: no.** It would need a changed boot program, so firmware (rule 2). **Another still picture:** thinkable, but only by changing the factory's resource file or the boot flash (rules 2 and 5), and there is
  no proven way back if the unit then does not start (docs/35). Not recommended on the only unit.
- **What is possible:** a short animation in our own app when it comes up by itself after switch-on (docs/64 G3). The unit starts our app after about 31 s and it is ready at about 40 s (DEVICE), so it comes long after the logo
  and cannot hide the wait; about 10 pictures a second.

## 5. Not verified

The turbo scale on this car, speed and acceleration while driving; the effect of "Auto-On Radio" on this unit; the empty frequency at the next switch-on (§3.3); the cause in §3.1 for the owner's phone.
