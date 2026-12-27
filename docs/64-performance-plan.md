# 64 — Performance: what limits the unit, and what to do about it (2026-12-26)

*Owner's goal (2026-12-26): better real responsiveness of the VP2 on 12.00.24.01, measured first, with every factory function kept. This is the
result of the offline study: firmware binaries, registry hives, the GUI framework's IL, and all measurements taken on the unit so far. **E1–E5 were run
on the unit on 2026-12-26: results in §4.1.** Each step on the unit still needs its own go (docs/01 rules 4, 5, 9).*

**Labels:** DEVICE = measured on this unit. STATIC = read in the firmware. INFERRED = follows from both, not shown. UNKNOWN = to be measured.

## 1. In short

- **The unit is not short of processor time or memory in normal use.** It is 71–89 % idle, with 34–45 MB of 149 MB free. Trimming services would gain nothing you can feel.
- **What you feel is waiting, not a busy processor:** the phone link after switch-on (45 s for the test phone, F12), opening our app while Uconnect LIVE runs (15.5 s, behind the factory's
  "Caricamento" popup), sending images to the screen (about 14 ms each, however small), and about 60 ms at the end of every repaint. The 3 s before a paused phone plays are the exception, not the rule (seen twice; 0.8–0.9 s in every run of 26 Dec).
- **Done: the progress ring as one image.** VP2Media 0.19.0 is on the unit: the first ring of a song takes 93 ms instead of 353 (median of 5).
- **Dropped after measuring:** asking the phone to play (O1: the unit already does that itself, at once), low priority for our app while it starts (O3: the factory screens answer in time
  anyway) and the 20 s of the app manager (O4: they do not happen here).
- **What is worth doing now: §8.**
- **No factory service, setting or security mechanism should be changed.** Nothing found so far would justify it.

## 2. Baseline (DEVICE)

| What | Value | Source |
|---|---|---|
| Processor, sum of all threads | Radio 15.7 %, factory Media 11.4 % (song paused), LIVE menu 14.9–17.0 %, our app 15.4 %, with a song playing 28.9 % | `drive load:`, docs/03 |
| Largest users at rest | kernel and drivers 7–11 % (18.5 % with music over Bluetooth), HMI 1.0–2.8 %, sound 0.3–1.5 %, profiler 0.3–0.7 % | same |
| Starting Uconnect LIVE | 10.6 s of processor time, 78.7 % busy for 16 s | same |
| Starting VP2Media | 6.7 s of processor time, 6.2 of them in one thread | same |
| Memory free | 42.4, 41.8, 39.9, 41.1, 45.0, 44.4, 40.7 MB over 50 min and one restart; 34.0 for a moment while LIVE starts | same |
| Boot, by the unit's clock | 10.3–10.9 s: USB and AutoLauncher work (one boot 12.6). **31.4, 31.6, 32.3 s: the app manager starts our app.** 40.0 s: the app is ready to open | boot logs, app trace |
| First picture after opening | 698 ms (0.17.2), **602 ms (0.18.0)**: 472 of them for 6 images | app trace |
| First progress ring of a song | 330–518 ms (0.17), **702 ms for 45 images, 656 of them sending** (0.18.0) | app trace |
| One image sent to the HMI | 13–21 ms (50 × 50), 129–148 ms (400 × 240), the same for PNG, BMP, 16, 24 and 32 bit; later draws 1–2.5 ms | bench, 2026-12-25 |
| A small repaint | our part 14–23 ms; until the framework is finished **another 52–86 ms** | app trace (`own`, `whole`) |
| Bluetooth after our request | playing phone: 0.13–0.67 s; paused phone: **3.2–3.5 s**; title after 1.4–2.5 s (median 1.9) | app trace, `act` runs |
| One line written to the flash | about 35 ms (open, append, close) | docs/59 §12 |

Measured since: the factory's screens, the NAND, the boot (§4.1). Not measured yet: memory over a whole drive.

## 3. Findings

### 3.1 Confirmed

| # | Area | Finding | Evidence |
|---|---|---|---|
| F1 | Graphics | **Sending an image costs a fixed 13–14 ms, whatever its size.** Our ring is 40 small images, so its first picture blocks for about 0.65 s | DEVICE (bench, trace) |
| F2 | Graphics | Without the focus every drawing call is refused, uploads included; so an app cannot send its images in advance. *(2026-12-27: the refusal sits in the library in our process; the HMI itself does not check the focus when it takes an image, `0x1012f1c0`. Not of use: our other app would empty the cache again)* | STATIC (docs/40, `ImageResourceCache`) |
| F3 | Processor | Only starting an app keeps the processor busy. An app's main thread then runs at priority 249, above the HMI's busiest thread (253) and most services (251–253) | DEVICE (thread list) |
| F4 | Polling | **No wasteful polling found.** 2,269 waits, sleeps and timers in the NAND binaries were listed: the short ones in Bluetooth, media and phone code are retries, error handling, shutdown or waiting for a service at start. The HMI has one steady 100 ms tick | STATIC (census), fits DEVICE |
| F5 | Services | The factory already leaves out drivers that the car does not have (navigation, DAB, SDARS, ecoDrive), by product coding (`VP2_BusEnum.dll`). UpdateManager is not installed. LIVE no longer starts by itself | STATIC, DEVICE |
| F6 | Diagnostics | `systemInformation.exe` is a factory profiler: every 10 s it measures load and memory and prints them to a trace. Costs 0.3–0.7 %, all the time | STATIC, DEVICE |
| F7 | Diagnostics | It also stores its results in the registry (`HKLM\System\proc\meminfo`: `MemTotal`, `MemFree`; `…\load`): a measurement we can read at no cost | STATIC |
| F8 | Boot | Before it starts any app the app manager waits up to **20,000 ms** for the event `TT/LoadMapDone` (TomTom) if the unit is coded with `PROD_COMPONENT_EMMC` | STATIC (`dam_initThread` `0x1002831c`, timeout at `0x10028394`) |
| F9 | Storage | NAND is TFAT (every change of the file table is written twice, for safety), 4 KB clusters, automatic cache size, extra checks on (`EnableTexfatChecks`) | STATIC (hive) |
| F10 | Memory | No sign of a leak: free memory goes up and down by 5 MB without a trend, our app's managed memory stays between 0.1 and 1.1 MB | DEVICE, but only 50 min |
| F11 | Graphics | **The HMI keeps at most 50 images and 5 MB, for all apps that are not the factory's together; when that is full, the image not drawn for the longest time makes room, and when another of these apps draws, all of them go (docs/33 §2)** (`GetCacheSize` always answers 50, `0x1012fcb0`; insertion `0x101002a4`, limit `0x500000`; oldest slot `0x100fabec`). **It counts four bytes a pixel (DEVICE 2026-12-27, docs/70 §3): 1.3 million pixels, 13.6 whole screens.** A full ring in 0.18.0 needs 46 of the 50 | STATIC |
| F12 | Bluetooth | **After switch-on the unit looks for the phones one after the other: the favourite first, then the list** (`CVTOBTPHONE.DLL`: "Restart reconn from fav dev: Trial 1", "Reconnecting next phone from list: Trial 1", `m_hfpReconnectionAttempts`). Before each connection it asks the phone for its name to see whether it is there (`isDevInRange`, `0x1006bf38`, called at `0x1007e8e8`; "phone not in range"). Every absent phone in front costs waiting time. The factory menus have a favourite for phone and for media (`MakeFavoriteButton`) | Order STATIC (strings), 45 s DEVICE, the link between them INFERRED |

Threads named by their registry settings (INFERRED from equal priorities): 150 = ring buffer of the sound driver, 105 = link to the sound chip, 70 = memory copy (EDMA), 132 =
Bluetooth, 253 in the kernel = the two readers of the factory trace (0.6–2.3 %, although its serial output is off).

### 3.2 Hypotheses, each with its test

| # | Hypothesis | Why | Test |
|---|---|---|---|
| H1 **wrong** | The 20 s of F8 happen on this unit | Drivers are ready at about 11 s, apps start at 31.4–32.3 s in every boot. Against it: the coding means map storage, which a car without navigation should not have | E1 |
| H2 **wrong** | A paused phone starts after 3.2 s because the unit first waits for it to start by itself, and only then sends "play" | Without a phone the unit gives up after the same 3.2 s; no fixed sleep of that length exists in the player's code | E3 |
| H3 **in part** | The 52–86 ms after each repaint are waiting (showing the finished picture), not computing | Our app uses 3 % while repainting once a second | E5 |
| H4 **wrong** (corrected, §4.1) | While an app starts, the factory screens react late | F3 | E2 |

### 3.3 Suspected, and found wrong

- *`systemInformation.exe` polls every 100 ms:* that loop runs only when it is shut down; the real cycle is 10 s.
- *The HMI's 100 ms sleeps cost processor time:* they are retries while it starts.
- *Two timers of the Bluetooth player cause the 3 s:* they are 60 s (connection) and 2.5 s (set when shuffle or repeat changes).
- *Another image format would be faster:* all seven tried cost the same.
- *"A redraw takes 10–20 ms, so there is room for animation"* (our own statement of 25 Dec): that was only our part. The whole takes 75–110 ms, so **about 10 pictures a second is the ceiling**.
- *Preparing the first picture saves 0.3–0.7 s:* measured, it saves 0.1 s at night. Its real use is the right clock and theme. By day it should save more, because the day images no longer load while you wait (UNKNOWN).

## 4. Measure first

All read-only, except for the keys pressed and the "play" of E3. The tool steps for E1, E2, E4 and E5 are **built and tested off-car since 2026-12-26** (docs/56 §2); together about
25 minutes with the unit on, nobody in the car.

| # | Question | How | New on the unit |
|---|---|---|---|
| **E1** | Where do 11–31 s of a boot go? (H1) | `drive threads`: when every thread was made and the processor time it has used since. A gap of 20.0 s between the threads of `cvtoDAM.exe` and `VP2Media.exe` proves H1. No restart needed: the times stay as long as the threads live | nothing: `GetThreadTimes` already runs in `load:`; we only print one more of its values |
| **E2** | How fast are the factory's screens, alone and while an app starts? (H4) | `drive` with `react:KC`: presses the key and looks at the screen surfaces until they are quiet. Radio, Phone, Settings, APPS, Media, 5 times each | nothing: same key message and same reads as `key:` and `shot` |
| **E3** | Does an immediate "play" help? (H2) | `vp2shot.py act wait:45000 bluetooth wait:300 play watch:10`, phone paused, 5 runs; the same without `play` | nothing: both commands have run |
| **E4** | How fast is the NAND? | `drive files`: reads our own EXE and images, first and second time. Best at night: the day images have then not been read since the start | reading our own files |
| **E5** | What are the 52–86 ms? (H3) | `vp2shot.py bench`: after the image tests it repaints without a pause, 8 s for each of three sizes, with `load:` running. If all threads together stay far below 100 %, a repaint is mostly waiting | nothing |
| **E6** | Does memory leak over a drive? | Read F7's values, or `load:1000`, every 30 min over 3 h | one registry read |

**Commands** (from the repo; each needs its own go; the unit on, no app open):

```
python3 tools/vp2shot.py drive threads files
python3 tools/vp2shot.py drive wait:6000 $(for i in 1 2 3 4 5; do echo react:05 wait:1500 react:09 wait:1500 react:08 wait:1500 react:0A wait:1500 react:06 wait:1500; done)
python3 tools/vp2shot.py drive wait:6000 key:0A wait:2500 touch:130,185 wait:1500 react:05 wait:20000 shot
python3 tools/vp2shot.py bench
```

The third presses RADIO while LIVE starts; LIVE must be closed before. The order in E2 matters: after the attach the unit is in Media, and RADIO always follows MEDIA; pressed while the radio plays it would change the band (docs/56 §3). Put the
radio back to where it was at the end. `react` refuses ON/OFF. Its resolution is the time of one look at the screen, which it reports (`every … ms`).

**Rule for every comparison:** at least 5 runs before and after, same phone, same song, same screen; report median and worst; a change counts only if the medians differ by more
than the spread. Save the logs in `~/research/vp2/readback/`.

### 4.1 Results (DEVICE, 2026-12-26)

Readbacks `20261226-02*` (night) and `20261226-12*`, `-13*` (day) in `~/research/vp2/readback/`.

**E1 — H1 is wrong here.** `cvtoDAM.exe` starts at 23.8 s, `VP2Media.exe` at 27.3 s after the start of the unit's clock: no wait of 20 s. (The 31–32 s of §2 are the first line of our own
trace, some 4 s after the process was made: probably .NET starting, INFERRED.)

**E2 — the factory's screens**, ms from the key until the new screen stands, 5 times each:

| Screen | Median | Worst |
|---|---|---|
| Settings | 342 | 469 |
| APPS | 351 | 410 |
| Phone | 384 | 986 |
| Media | 465 | 514 |
| Radio | 658 | 1,156 |

**While an app starts — H4 is wrong; corrected on 2026-12-26, afternoon.** The first reading ("Settings 3.8 s, Phone 7.2 s while LIVE starts") took the `screen` value of `react`, which is the
*last* large change: there that is the popup or the app itself coming up. The first large change is what counts. Pressed while our app was starting: Settings 0.38–0.47 s (3 of 3), APPS
0.38–0.44 (3 of 3), Phone 0.42–0.59 (3 of 3), against 0.34–0.38 at rest. Only the one Phone press during LIVE's start was really late (nothing large for 7.2 s; not repeated).
**What makes you wait is the factory's popup "Caricamento VP2 Media / Attendere"**: it stands in front of every screen until the app is open; Phone was ready behind it (screenshots).

**Opening our app while LIVE runs:** touch → first picture 14.4–16.0 s (median 15.5, 10 openings); about 12 s pass before our first line (LIVE closing, .NET starting), 3.5 s are ours.

**A restart, processor load of all threads** (one run, key out, screen off until 60 s):

| Unit's clock | Busy | Largest |
|---|---|---|
| 15–20 s | 86 % | kernel 45, **speech service 30** (`hs_vp2SPCServices.exe`), phone 5 |
| 25–30 s | 98 % | **our app 45**, kernel 33, app manager 7 |
| 34–39 s | 47 % | our app 27, kernel 11 |
| 39–44 s | 18 % | rest, as in normal use from here on |

HMI never above 1.1 %. From 40 s after the start the unit is at rest. In the first minute with the screen on, Phone 0.45, Settings 0.30, APPS 0.60 s; only the first MEDIA took 2.9 s,
with no phone connected yet.

**Bluetooth after switch-on (F12):** radio on → phone link 45 s → music link 52 s (one run; 78 s on 25 Dec). The unit opens the phone link; Android then waits about 7 s before it opens the
music link. When the phone's Bluetooth is switched on while the unit is ready, all of it takes 6 s.

**E3 — H2 is wrong, stopped after 6 of 10 runs.** ms from sending "Bluetooth" until the deck reads `PLAY`:

| Phone before the command | without "play" | with "play" after 300 ms |
|---|---|---|
| paused; MEDIA, then RADIO pressed before | 929 | ≤ 837 |
| paused on the phone itself | 796 | ≤ 791 |
| just connected again, paused | 799 | 838 |

The unit sends the phone "play" by itself: in the last run the phone's log shows a single `KEYCODE_MEDIA_PLAY`, although we had sent one too. The slow start (3.2–3.5 s) was seen twice
before, both times with a paused phone that the unit had not used since it connected (`LOAD_CONNECT`), once after a restart; connecting again was not enough to bring it back.
**Cause UNKNOWN**; our app's trace shows every case (`command Bluetooth sent` → `reads as Track`).

**E4 — the NAND is no limit.** Our EXE (210 KB) 43 ms, images (29–41 KB) 17–28 ms, the second time 6–14 ms; opening a file is a large part of it.

**E5 — repaints without a pause:** 372 × 40 77 ms each, 400 × 240 101 ms; all threads together 71 and 63 % busy. So about a third is waiting, the rest is computing: our app 32 %, the kernel
23–24 %. (The 64 × 20 phase, 73 ms, does not count: Drive.exe was starting.) About 10–13 repaints a second is the ceiling.

**O2 — before and after**, first ring after opening, 5 openings each, by day:

| | 0.18.0 | 0.19.0 |
|---|---|---|
| ms (images) | 353 (20), 129 (9), 356 (28), 170 (11), 451 (35) | 114 (6), 110 (8), 80 (5), 93 (6), 89 (6) |
| Median, worst | 353, 451 | **93, 114** |
| First paint after opening | 662, 547, 538, 577, 617 | 627, 571, 550, 545, 566 (not touched by O2) |

The songs stood at different places, so the 0.18.0 values differ with the length of the ring; those of 0.19.0 do not.

## 5. Optimisations, in order

### O1 — Ask the phone to play at once — **dropped (E3: the unit already does it)**
| | |
|---|---|
| Expected benefit | Music and live screen **up to 2.7 s sooner** when the phone is paused (3.2–3.5 s → about 0.7 s). None if it is already playing. HYPOTHESIS until E3 |
| Affects | VP2Media only: after "Bluetooth", one "play" as soon as the unit has switched |
| Possible regressions | A phone app that treats "play" as "play/pause" could pause; a different app on the phone could start. Send it only once, and only while nothing plays |
| Benchmark | Trace: `command Bluetooth sent` → `reads as Track`, 5 openings with the phone paused, 5 with it playing; on the test phone and on the owner's |
| Undo | `vp2app.py update` with the version before (0.18.0 = commit `70f7dc3`) |

### O2 — The progress ring as one image — **done: 0.19.0, on the unit since 2026-12-26 (353 → 93 ms)**
| | |
|---|---|
| Expected benefit | The hitch when a song appears: **about 700 → 150 ms** (INFERRED from F1: at most 5 images instead of up to 40). Buttons react sooner, titles and Bluetooth get the processor sooner |
| How | `tools/build_media_app.py` puts the first 5, 10 … 40 steps together as eight ready-made images; the app draws the largest that fits and at most four single steps on it. A song still needs one new image per step while it plays |
| Affects | VP2Media only (`CofanoLayout.cs`; the image sheet has 16 more parts in all) |
| Possible regressions | A visible seam or a wrong pixel in the ring. **Checked off-car: at all 40 steps, day and night, every pixel of the screen is the same as before.** The fullest picture now needs 11 of the HMI's 50 places instead of 46 (F11). Screenshots on the unit, day and night: right |
| Benchmark | Trace: the `paint` line of the first song (`… ms (45 images …)`), 5 openings before and after |
| Undo | As O1 |

### O3 — Let our app step back while it starts unseen — **dropped (the factory screens answer in time, §4.1)**
| | |
|---|---|
| Expected benefit | About 6 s of processor time between 31 and 40 s after switch-on no longer compete with the factory screens. Measured: at most 0.1–0.2 s for one key press in an 8 s window, with the screen usually still on the disclaimer |
| Affects | VP2Media only: low thread priority while started by the unit and unseen, normal as soon as it is opened |
| Possible regressions | Slower if opened in the first 10 s; the app manager's limit of 120 s must be kept with a wide margin (today about 3 s) |
| Benchmark | E2 during the first minute after a restart, with and without; trace time of `ready to open` |
| Undo | As O1 |

### O4 — The 20 s at boot — **dropped (E1: they do not happen)**
| | |
|---|---|
| Expected benefit | Apps available at about 12 s instead of 32 s after switch-on. Matters only if you open an app in the first half minute |
| Affects | The factory's app manager waits for a named event; any program that sets this event ends the wait. No file would be changed. But nothing of ours runs that early without a USB stick in the car |
| Possible regressions | Apps would start while other services still do: possible conflicts for processor time or Bluetooth. A stick makes the unit switch to Media |
| Benchmark | E1 before and after, 5 restarts; E2 during the first minute |
| Undo | Take the stick out. **Not proposed yet:** decide after E1; needs its own go |

### O5 — Later, if wanted
- **Several screens in one app** (media, radio, navigation): changing between them costs one repaint (about 0.1–0.25 s) instead of an app start (7–11 s). Large; already on the owner's list.
- **Logo and buttons as part of the background:** the first picture after opening sends 6 images; one ready-made background would save about 4 of them (some 60 ms, INFERRED). Small, so only together with other work.
- **Animations:** plan for at most 5 pictures a second in small areas, because of the 52–86 ms (§3.3). A smooth moving ring is not realistic.
  *VP2Media 0.20.0 asks for 10 a second for half a second at each song change (docs/59 §5); it follows the clock, so a slow picture is skipped. Whether the unit keeps up is not measured yet: `whole` in the trace.*

## 6. Not recommended

| Idea | Why not |
|---|---|
| Switching off services or the trace | Together at most 1–3 % of a processor that is mostly idle; risk for phone, sound and diagnosis; would mean changing factory settings |
| Removing the profiler (F6) | 0.3–0.7 %; and its numbers are useful to us |
| Turning off TFAT's safety, larger caches | The double writing protects the unit when power is cut; there is no proven recovery (docs/35). No sign that the NAND limits anything |
| Changing priorities of factory processes | Sound, Bluetooth and the reversing camera depend on them |
| Faster clock | No setting found; would mean firmware changes (rule 2) |

## 7. Order

1. ~~**Off-car:** build and test the tool steps for E1, E2, E4, E5; O2 with its pixel comparison.~~ Done 2026-12-26.
2. ~~**On the unit:** E3, E1, E2, E4, E5.~~ Done 2026-12-26 (§4.1).
3. ~~**VP2Media 0.19:** O2.~~ Done 2026-12-26. O1 and O4 dropped.
4. ~~**O3**~~ dropped after its baseline. Next: §8. E6 runs along whenever the unit is on for some hours.

## 8. General improvements, best first (2026-12-26, for the owner to choose)

| # | What | You notice | Evidence | Cost and risk |
|---|---|---|---|---|
| **G1** | **Bluetooth list of the unit:** make your own phone the favourite, for phone and for media, and delete phones you no longer use (in the end also the Redmi) | Music and phone sooner after switch-on; by how much is UNKNOWN (test phone: 45 s, 6 s if nothing stands in front) | F12 | None: a factory menu, no software. Measure before and after with your phone |
| **G2** | **Our app and Uconnect LIVE open side by side** (`CategoryID` 2, docs/63 §3; parked by the owner) | Changing from LIVE to ours: 15.5 s → about 5–8 s (INFERRED; the 3 s of docs/63 look too good) | DEVICE for the 15.5 s, STATIC for the way | `remove` and `install` of our app and a restart; two apps in memory (34 MB were free while LIVE starts). Of use only if you use LIVE |
| **G3** | **Our app comes up by itself after switch-on** | Two touches fewer at every drive | `RequestFocus` STATIC; that we can come up over Radio is DEVICE (A2) | Must not take the sound away from the radio unasked (0.17.1 did). Wants a switch to turn it off |
| **G4** | **Take our NavLink test plugins out of LIVE** (`PLUG_HelloNav_v0_1_0`, `_v0_1_1`; the first is a leftover) | LIVE opens a little sooner; by how much is UNKNOWN | LIVE loads every plugin at its start (10.6 s of processor time in all) | Proven removal tool. NavLink then has to be installed again when wanted |
| **G5** | **First picture of our app:** logo, buttons and background as one image | 0.57 → about 0.5 s (INFERRED) | §4.1: 6 images cost 0.46 s, the background alone about 0.13 | Small; only together with other work |

Not worth it: everything in §6, and O1, O3, O4. The speech service costs 30 % of the processor for a few seconds of the boot, before the screen is in use: leave it.
The unit offers phones only the SBC codec, so there is nothing to gain for the sound on the unit's side (seen from the phone).

*Tools used:* census of waits (`~/scratch/vp2perf/census.py`, reads the firmware, so not in this repo), IL of `Continental.GUI`, `tools/vp2_platform_audit.py` hives.
