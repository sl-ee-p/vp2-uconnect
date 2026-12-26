# 64 — Performance: what limits the unit, and what to do about it (2026-12-26)

*Owner's goal (2026-12-26): better real responsiveness of the VP2 on 12.00.24.01, measured first, with every factory function kept. This is the
result of the offline study: firmware binaries, registry hives, the GUI framework's IL, and all measurements taken on the unit so far. Nothing was
changed or run on the unit for it. Each step on the unit still needs its own go (docs/01 rules 4, 5, 9).*

**Labels:** DEVICE = measured on this unit. STATIC = read in the firmware. INFERRED = follows from both, not shown. UNKNOWN = to be measured.

## 1. In short

- **The unit is not short of processor time or memory in normal use.** It is 71–89 % idle, with 34–45 MB of 149 MB free. Trimming services would gain nothing you can feel.
- **What you feel are four kinds of waiting:** starting an app (7–11 s of processor time), sending images to the screen (about 14 ms each, however small), a wait of
  about 3 s before a paused phone starts to play, and about 60 ms at the end of every repaint.
- **The best next steps are in our own app:** ask the phone to play at once (up to 2.7 s sooner, to be tested), and draw the progress ring as one image (about 0.55 s sooner).
- **One factory delay is worth checking:** the app manager can wait 20 s for a map that this car does not have. Whether it does so here takes one read-only run.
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

Not measured yet: how long the factory's own screens take to change, NAND reading speed, memory over a whole drive, what happens between 11 and 31 s of a boot.

## 3. Findings

### 3.1 Confirmed

| # | Area | Finding | Evidence |
|---|---|---|---|
| F1 | Graphics | **Sending an image costs a fixed 13–14 ms, whatever its size.** Our ring is 40 small images, so its first picture blocks for about 0.65 s | DEVICE (bench, trace) |
| F2 | Graphics | Without the focus every drawing call is refused, uploads included; so an app cannot send its images in advance | STATIC (docs/40, `ImageResourceCache`) |
| F3 | Processor | Only starting an app keeps the processor busy. An app's main thread then runs at priority 249, above the HMI's busiest thread (253) and most services (251–253) | DEVICE (thread list) |
| F4 | Polling | **No wasteful polling found.** 2,269 waits, sleeps and timers in the NAND binaries were listed: the short ones in Bluetooth, media and phone code are retries, error handling, shutdown or waiting for a service at start. The HMI has one steady 100 ms tick | STATIC (census), fits DEVICE |
| F5 | Services | The factory already leaves out drivers that the car does not have (navigation, DAB, SDARS, ecoDrive), by product coding (`VP2_BusEnum.dll`). UpdateManager is not installed. LIVE no longer starts by itself | STATIC, DEVICE |
| F6 | Diagnostics | `systemInformation.exe` is a factory profiler: every 10 s it measures load and memory and prints them to a trace. Costs 0.3–0.7 %, all the time | STATIC, DEVICE |
| F7 | Diagnostics | It also stores its results in the registry (`HKLM\System\proc\meminfo`: `MemTotal`, `MemFree`; `…\load`): a measurement we can read at no cost | STATIC |
| F8 | Boot | Before it starts any app the app manager waits up to **20,000 ms** for the event `TT/LoadMapDone` (TomTom) if the unit is coded with `PROD_COMPONENT_EMMC` | STATIC (`dam_initThread` `0x1002831c`, timeout at `0x10028394`) |
| F9 | Storage | NAND is TFAT (every change of the file table is written twice, for safety), 4 KB clusters, automatic cache size, extra checks on (`EnableTexfatChecks`) | STATIC (hive) |
| F10 | Memory | No sign of a leak: free memory goes up and down by 5 MB without a trend, our app's managed memory stays between 0.1 and 1.1 MB | DEVICE, but only 50 min |

Threads named by their registry settings (INFERRED from equal priorities): 150 = ring buffer of the sound driver, 105 = link to the sound chip, 70 = memory copy (EDMA), 132 =
Bluetooth, 253 in the kernel = the two readers of the factory trace (0.6–2.3 %, although its serial output is off).

### 3.2 Hypotheses, each with its test

| # | Hypothesis | Why | Test |
|---|---|---|---|
| H1 | The 20 s of F8 happen on this unit | Drivers are ready at about 11 s, apps start at 31.4–32.3 s in every boot. Against it: the coding means map storage, which a car without navigation should not have | E1 |
| H2 | A paused phone starts after 3.2 s because the unit first waits for it to start by itself, and only then sends "play" | Without a phone the unit gives up after the same 3.2 s; no fixed sleep of that length exists in the player's code | E3 |
| H3 | The 52–86 ms after each repaint are waiting (showing the finished picture), not computing | Our app uses 3 % while repainting once a second | E5 |
| H4 | While an app starts, the factory screens react late | F3 | E2 |

### 3.3 Suspected, and found wrong

- *`systemInformation.exe` polls every 100 ms:* that loop runs only when it is shut down; the real cycle is 10 s.
- *The HMI's 100 ms sleeps cost processor time:* they are retries while it starts.
- *Two timers of the Bluetooth player cause the 3 s:* they are 60 s (connection) and 2.5 s (set when shuffle or repeat changes).
- *Another image format would be faster:* all seven tried cost the same.
- *"A redraw takes 10–20 ms, so there is room for animation"* (our own statement of 25 Dec): that was only our part. The whole takes 75–110 ms, so **about 10 pictures a second is the ceiling**.
- *Preparing the first picture saves 0.3–0.7 s:* measured, it saves 0.1 s at night. Its real use is the right clock and theme. By day it should save more, because the day images no longer load while you wait (UNKNOWN).

## 4. Measure first

All read-only. E1, E2, E4 and E5 need small additions to our tools, tested off-car first; together about 20 minutes with the unit on, nobody in the car.

| # | Question | How | New on the unit |
|---|---|---|---|
| **E1** | Where do 11–31 s of a boot go? (H1) | New `drive` step: list every thread's creation time and processor time since the start. A gap of 20.0 s between `cvtoDAM.exe` and `VP2Media.exe` proves H1 | nothing: `GetThreadTimes` already runs in `load:`; we only print two more of its values |
| **E2** | How fast are the factory's screens, alone and while an app starts? (H4) | New `drive` step: press a key, then read the screen surfaces until they change. Radio, Media, Phone, Settings, APPS, 5 times each | nothing: same reads as `shot` |
| **E3** | Does an immediate "play" help? (H2) | `vp2shot.py act wait:45000 bluetooth wait:300 play watch:10`, phone paused, 5 runs; the same without `play` | nothing: both commands have run |
| **E4** | How fast is the NAND? | Read our own 210 KB EXE and the images, first and second time | reading our own files |
| **E5** | What are the 52–86 ms? (H3) | `load:` during 20 repaints of the bench build; compare processor time with elapsed time | nothing |
| **E6** | Does memory leak over a drive? | Read F7's values, or `load:1000`, every 30 min over 3 h | one registry read |

**Rule for every comparison:** at least 5 runs before and after, same phone, same song, same screen; report median and worst; a change counts only if the medians differ by more
than the spread. Save the logs in `~/research/vp2/readback/`.

## 5. Optimisations, in order

### O1 — Ask the phone to play at once (first, if E3 confirms H2)
| | |
|---|---|
| Expected benefit | Music and live screen **up to 2.7 s sooner** when the phone is paused (3.2–3.5 s → about 0.7 s). None if it is already playing. HYPOTHESIS until E3 |
| Affects | VP2Media only: after "Bluetooth", one "play" as soon as the unit has switched |
| Possible regressions | A phone app that treats "play" as "play/pause" could pause; a different app on the phone could start. Send it only once, and only while nothing plays |
| Benchmark | Trace: `command Bluetooth sent` → `reads as Track`, 5 openings with the phone paused, 5 with it playing; on the test phone and on the owner's |
| Undo | `vp2app.py update` with the version before (0.18.0 = commit `70f7dc3`) |

### O2 — The progress ring as one image
| | |
|---|---|
| Expected benefit | The hitch when a song appears: **about 700 → 150 ms** (INFERRED from F1: one image instead of up to 40). Buttons react sooner, titles and Bluetooth get the processor sooner |
| Affects | VP2Media only (`Pictures.cs`, `CofanoLayout.cs`): put the lit part of the ring together in memory, send it once; the following steps as now, one small image every few seconds |
| Possible regressions | A visible seam or a wrong pixel in the ring; more pictures kept by the HMI. Compare pixel by pixel with today's ring off-car, look at screenshots on the unit |
| Benchmark | Trace: the `paint` line of the first song (`… ms (45 images …)`), 5 openings before and after |
| Undo | As O1 |

### O3 — Let our app step back while it starts unseen
| | |
|---|---|
| Expected benefit | About 6 s of processor time between 31 and 40 s after switch-on no longer compete with the factory screens. Size UNKNOWN: only worth doing if E2 shows H4 |
| Affects | VP2Media only: low thread priority while started by the unit and unseen, normal as soon as it is opened |
| Possible regressions | Slower if opened in the first 10 s; the app manager's limit of 120 s must be kept with a wide margin (today about 3 s) |
| Benchmark | E2 during the first minute after a restart, with and without; trace time of `ready to open` |
| Undo | As O1 |

### O4 — The 20 s at boot (only if E1 proves H1)
| | |
|---|---|
| Expected benefit | Apps available at about 12 s instead of 32 s after switch-on. Matters only if you open an app in the first half minute |
| Affects | The factory's app manager waits for a named event; any program that sets this event ends the wait. No file would be changed. But nothing of ours runs that early without a USB stick in the car |
| Possible regressions | Apps would start while other services still do: possible conflicts for processor time or Bluetooth. A stick makes the unit switch to Media |
| Benchmark | E1 before and after, 5 restarts; E2 during the first minute |
| Undo | Take the stick out. **Not proposed yet:** decide after E1; needs its own go |

### O5 — Later, if wanted
- **Several screens in one app** (media, radio, navigation): changing between them costs one repaint (about 0.1–0.25 s) instead of an app start (7–11 s). Large; already on the owner's list.
- **Animations:** plan for at most 5 pictures a second in small areas, because of the 52–86 ms (§3.3). A smooth moving ring is not realistic.

## 6. Not recommended

| Idea | Why not |
|---|---|
| Switching off services or the trace | Together at most 1–3 % of a processor that is mostly idle; risk for phone, sound and diagnosis; would mean changing factory settings |
| Removing the profiler (F6) | 0.3–0.7 %; and its numbers are useful to us |
| Turning off TFAT's safety, larger caches | The double writing protects the unit when power is cut; there is no proven recovery (docs/35). No sign that the NAND limits anything |
| Changing priorities of factory processes | Sound, Bluetooth and the reversing camera depend on them |
| Faster clock | No setting found; would mean firmware changes (rule 2) |

## 7. Order

1. **Off-car:** build and test the tool steps for E1, E2, E4, E5; O2 with its pixel comparison.
2. **One session on the unit (a go for each):** E3, E1, E2, E4, E5.
3. **VP2Media 0.19:** O2, and O1 if E3 is positive. Measure as above. O3 only if E2 asks for it.
4. **Decide O4** with the result of E1. E6 runs along whenever the unit is on for some hours.

*Tools used:* census of waits (`~/scratch/vp2perf/census.py`, reads the firmware, so not in this repo), IL of `Continental.GUI`, `tools/vp2_platform_audit.py` hives.
