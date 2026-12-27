# 59 — VP2Media: our own full-screen Media app (plan, 2026-12-25)

*Owner's decision (2026-12-25): the Media screen is **our own standalone full-screen app** with a 1-tap shortcut in the
factory **APPS** menu, **not** a Uconnect LIVE plugin. The factory Media screen stays where it is (MEDIA key); changing
or replacing the factory screen itself is out (docs/37, docs/39 option D: no API; patching breaks hard rules 2 and 5).
Taking over the MEDIA key was weighed and parked (needs a resident watcher, unproven). Data side: [docs/57](57-radio-media-screens-plan.md);
registration contract: [docs/25](25-standalone-app-implementation-spec.md), [docs/30](30-appmanager-complete-reference.md).*

## 1. What exists (VP2Media 0.11.10, 2026-12-25)

| Part | Where | State |
|---|---|---|
| Logic: trackers, models, layouts, motion, covers, controls, budget, engine | `media/core/` (C# 2.0, no factory types; builds on `navlink/core` DrawOp/Fit) | 108 Mono tests (`media/run_tests.sh`), anchored on the unit's own readings of 25 Dec |
| Images and mock-ups | `media/mockup/design.py`, `media/build_mockups.sh` → `media/mockup/out/` (`sheet_{it,en}_{day,night}.png`) | 226 opaque images in two themes, 168 screens, reviewed by `media/mockup/review.py` |
| Factory reader | `src/MediaApp/FactoryReader.cs` | **only calls proven on the unit** (audio source; USB and Bluetooth player with browsing; deck, media event, track, time, random/repeat) |
| App | `src/MediaApp/`: `MediaApp.cs` (AppManager handshake, screen, widget), `Worker.cs` (thread), `Session.cs` (failures), `Wiring.cs` (switches), `ArtImages.cs` | compiles against the unit's assemblies (`tools/build_media_app.py`); `probe` mode for the stick; **ran on the unit on 2026-12-25 (A2): the full design shows** |
| Not in the shipped EXE | `src/MediaApp/pending/`: messages, titles, covers, tuner, commands | behind build switches (§7) |
| Rehearsal | `src/MediaApp/rehearsal/` on the fake SDK `src/SvcProbe/fake/` | events, soak, worker, radio, covers, commands (`tools/tests/test_media_rehearsal.py`) |
| Build and safety tests | `tools/tests/test_media_app.py`, `test_media_rehearsal.py`, `test_album_art.py`, `test_design_review.py`, `test_demo.py`, `test_car_checklist.py`, `test_car_dryrun.py` | icons shipped and placed, IL allowlist on a complete disassembly, pending calls absent, cover files, docs/61 commands |

**What the shipped app shows today:** USB: dial with the track number, counter, times, progress, play state (no titles: R1b).
Bluetooth: "Musica dal telefono", times when the phone sends them. Radio: "È attiva la radio". Plus the status screens (no files,
loading, removed, Bluetooth idle or lost, service not available, waiting). Since 0.12.0 titles (Bluetooth also artist and album); since
0.14.0 the buttons work and opening the app goes to Bluetooth by itself (§10). Covers and the Radio screen are built and rehearsed, not in the app.

## 2. Device steps (each needs its own owner go; docs/01 rules 4, 5, 9; crash lock must be clear)

Commands, pass and abort criteria, and the draft rule 5 lift for A3: [docs/61](61-car-session-checklist.md).

| Step | What | New on the unit | Pass | Rollback |
|---|---|---|---|---|
| **A1** read-only | Stick script dumps `\Applications\AppsRegSave_1.reg`, `_2.reg`, `AppsLUM.reg`, `AppMgrSettings.reg` and lists `\Applications\` | nothing written | files read back; free `AppSCPosition` (2..5), used `AppID`s and the exact value names under `HKLM\Applications\<App>` known | none needed |
| **A2** stick run | `vp2shot.py media 45 --music`: `VP2Media.exe` from the stick, **unregistered** (`probe` mode), starts `Drive.exe` for two screenshots | an unsigned EXE with a `Continental.GUI` screen outside AppManager; the reader inside a GUI app | `MEDIA_LOG.TXT` ends with `end rc=0`; screenshots show our screen with live data; factory MEDIA/RADIO keys fine afterwards | process exits by itself (timer + watchdog); remote restart if not |
| **A3** registration | **Needs hard rule 5 lifted in writing** (text: docs/61 §4.1) for our folder and our two registry keys; the factory's `.reg` files are not touched. `tools/vp2app.py read / install / update / remove`, rehearsed off-car | AppManager registration of our own app | after a restart the APPS menu shows the VP2Media shortcut; LIVE still starts | `vp2app.py remove`, restart |
| **A4** first open | Open from APPS; screenshots, BACK/MEDIA/RADIO keys, the trace | `RegisterToAppManager`, watchdog, `WM_APPMGR_STOP_APP` | our screen live; factory keys leave it; reopens | A3 removal |
| A5+ | Features as they are proven (docs/57): metadata (R1b), events (R1c), then play/pause/next (R2, owner go per command kind) | one new call per run | — | app update = file replace |

**A3 and A4 passed on 2026-12-25** (docs/03): yes to all but the hard keys (RADIO and MEDIA leave the app). Only one of LIVE and our app
runs at a time.

**Open questions A2/A4 had to answer:** does a standalone `Continental.GUI` screen draw over the HMI (the plugins'
screens do, inside UConnectApp); which hard keys reach it (`HardKeyDown` is logged); does the unit start an unsigned EXE
through AppManager (docs/25 §6: UNKNOWN; stick EXEs through the AutoLauncher do run).

## 4. From song to song (owner, 2026-12-25)

First the owner asked never to see the old song after a change, as on the factory screen. Up to 0.16.1 the old text therefore went at once and
every doubtful title was held back for up to 4 s. **After trying it with their own phone, the owner asked for the opposite balance (0.17.0):** no loading
look for a volume change, a skip or a visit to the Phone screen; "it should just show the next song". Now:
- **`Media.Core.Steady`** (after the display model): once a song is on the screen, the old **text** stays until the new title is there and changes in
  one go; clock and ring are the new song's at once. Readings that say nothing (no length yet, a deck that stops, loads or disconnects for a
  moment, a source being switched) leave the whole picture as it was. Limits: 6 s without a title (USB 2 s), 2.5 s for idle or
  disconnected. Radio, no files, a removed stick and a dead service show at once.
- **"Musica dal telefono"** is only for a phone that sends no titles: after 3 s without one (until then "Lettura in corso…", which now appears only
  when the app starts).
- **The last song while opening (0.18.0; `Media.Core.LastSong`).** Wherever "Lettura in corso…" would stand, the last song over Bluetooth stands instead
  (title, artist, album), until the real one is there: no times and grey buttons, as nobody knows them yet. For at most 12 s (`Steady.RecallMs`), then it
  says that it is reading; the radio, a missing phone or a dead service show at once. If the same song goes on, only clock, ring and buttons come; another
  one fades in. Without a phone the last song shows until the first read (about 0.3–0.5 s), then "È attiva la radio".
  Kept in `\Applications\VP2Media\PROG\LastSong.txt` (five lines; a file that was cut off is ignored). Written once per song, 10 s after its title came,
  and when the app is left or ends. An update leaves the file, `vp2app.py remove` deletes it, `read` does not copy it, and the trace names no songs.
- **`Media.Core.TrackTracker`** decides which title is the current one: each reading gets a track identity (source | track number | count |
  duration); an identity change, or the position jumping back to the start on the same identity, starts a new generation; a duration that only
  becomes known (BT reports 0 first) is not a change. Metadata counts only for the generation it was requested in. A title equal to
  the song before is suspected old for 4 s (the SDK may lag); **any other title counts at once**.
- Why the old hold went: a phone that reports one skip in two steps (position, then length) looked like two quick skips, and the title was held for
  4 s. DEVICE: the owner's phone sends the length first and the position 0.7–1.3 s later (docs/03); the test songs all had the same length, so this never
  showed before. Since 0.17.1 the two steps count as one change, and the old position is shown as 0 until then. Replayed in `ASkipAsTheOwnersPhoneReportsIt`.
- Bluetooth titles are read again every second until 4 s after the change (every 0.5 s while there is none), then every 5 s; USB titles once per track,
  by track number;
- **Another screen in front** (volume popup, Phone, a factory screen): the session is kept and its thread only waits; nothing is read or sent. On
  return the picture is there at once and the first read follows. Before, more than 1 s away closed the session and began again from nothing. Bluetooth
  is asked for again only if the unit was changed to another source meanwhile, or after 30 s away.
- `Stabilizer`: a source that reads Unknown for a moment (source switch, SDK busy) keeps the last good screen for up to
  2 s instead of flashing "Lettura in corso…"; another source, no files or a dead service still show at once;
- `PlaybackClock`: while playing, the elapsed time runs on between position updates (BT/AVRCP updates can be sparse),
  never more than 3 s ahead of the last reported position, capped at the duration, frozen while paused (no jump on
  resume), and any reported change, also backwards, is taken at once;
- the factory is polled every 500 ms and the screen model rebuilt every 200 ms (clock, indicator); a repaint happens
  only when the model key changes. With messages (§7), once proven, a change is read at once.
- Bluetooth states: connected but idle, disconnected (`UNLOAD_DISCONNECT`), playing without metadata ("Musica dal
  telefono", no meaningless 0:00 when the phone sends no position).
Tests: `media/tests/TrackTrackerTests.cs`; hours of simulated skipping in §8.

**Two skips between two reads (settled 2026-12-25): cannot be prevented, only cut short.** The app polls every 500 ms. If the
driver skips A → B → C within one interval, the readings show a single change, and the SDK, lagging behind, may still say
"B" for a moment.
- *Why polling cannot tell:* a phone that goes A → C, where C is called what B is called here, gives **the same readings**
  (duration, position, title) until the SDK catches up. Whatever shows the first phone's title promptly shows the second one's wrong
  one (test `TwoSkipsBetweenTwoPollsCannotBeToldFromOne`). The only sure way is to hold every title for as long as the SDK may
  lag (4 s), on every ordinary skip: rejected, that is worse than the fault.
- *Faster polling* only makes it rarer: two skips g ms apart fall into one interval with probability (500 − g)/500, and each
  read costs up to 0.12 s on the unit (docs/57 R1).
- *USB is not affected:* its titles are looked up by track number.
- *What was done (0.11.1; since 0.17.0 without any hold, so the title in between shows in all 40 tries, still for at most 1.4 s):* a Bluetooth title is read again 1 s after it first came. In the worst case of the rehearsal (both skips
  in one interval, no message at all) the title in between shows in 18 of 40 tries and for at most **1.4 s**, before that until
  the read 4 s after the skip. With messages (`VP2_EVENTS`) each skip normally causes its own read, and the case disappears unless
  they come less than 50 ms apart.

## 5. Design (v6; owner: "much better", "even nicer", "even better")

**Since 0.13.0 the Media screen has the owner's design, "Cofano"** (2026-12-25): images and positions in `media/cofano`, drawn by
`media/core/CofanoLayout.cs`, checked against the design's own numbers in `media/tests/CofanoTests.cs` and `tools/tests/test_cofano.py`.
- The badge is a trademark and stays out of the public repo: `tools/build_media_app.py` takes it from `~/research/vp2/design/logo_{night,day}.png`;
  without those files the logo area is plain. The design page itself is kept there too.
- Added to the design where it says nothing: a new song slides in (§5 below); other
  messages (service not available, stick removed) follow its message rules.
- No covers (Bluetooth has none), no shuffle or repeat, no level meter. `Art.cs` and `pending/ArtReader.cs` are still there but nothing draws them.
- The rest of this section describes the older look, which the Radio screen (not in the app yet) still has.


Gradient background with a soft accent glow; a 140 px panel at the left (album cover, else the grille placeholder, else the dial
for an untagged track); source chip with a small "playing" meter (2 steps a second, only while playing) and the track counter; a big title
(two smaller lines when long, then the artist), album; a 6 px progress bar with a knob, and the times; the clock at the top; a
control bar with skip buttons, a round play/pause button and shuffle/repeat marks, grey while commands are off (§10).

The unit ignores PNG alpha the way our apps send images (another way should keep it, docs/70 §3), so every image is opaque: images on the gradient are cut from the exact background patch they cover at
build time, and must be drawn there (test). **Open for A2:** whether `DrawString` over a background image draws cleanly on the unit;
if not, `MediaLayout.Flat = true` draws solid colours instead (same layout). The images must then be cut from the plain colours too:
change the default in `MediaLayout.cs`, run `media/build_mockups.sh` (design.py reads the switch), build the app.

**Design review (0.11.4):** `media/mockup/review.py` runs with every mock-up build and measures each text against the pixels really
behind it (contrast 4.5:1, 3:1 from 24 px), overlaps, and glyphs outside their box. 168 screens in Italian and English, day and
night, with and without controls, each in the normal, Flat and Ambient-off look (`build_mockups.sh flat|plain`): no findings. Fixed on
the way: in Flat every icon and button stood in a visible square of the old gradient; the Radio bar had no top line there; the
programme type was too weak in Rosso Alfa (now a quarter lighter or darker, checked in all nine colours). Known and left: the meter
after BLUETOOTH stands a little further off than after USB, because the text width is estimated until the unit's font is known (A2).

**Ambient colour:** one of 8 tints, chosen by FNV-1a of the album (or artist; FNV, not `GetHashCode`, so it is the same on the
unit and off-car), each with its own accent: purple, blue, teal, amber, coral, indigo, green, magenta; Rosso Alfa when no album is
known. Glow, progress bar, meter, play button and marks follow it. Each colour costs its own images, and CAFE keeps every
drawn image until another app of ours or LIVE draws (docs/33 §2): the image budget (§8) stops at about five colours; `MediaLayout.Ambient = false` uses the
neutral set only.

**Status screens (0.3.0):** every non-track screen (no files, USB loading/removed, Bluetooth connected/lost, radio
playing, service unavailable, waiting) shows a 104 px icon in a tinted plate with two faint halo rings, on a background
whose glow is centred behind it, in the screen's tone: Bluetooth blue, radio teal, errors amber, USB/media red
(`MediaColors.ToneOf`, equal to `design.py` STATUS; each icon is cut from its own tone's background, tested). New icons:
USB stick (loading), USB and Bluetooth struck through (removed / lost), radio (another source is the radio). No source
chip on these screens: the icon says it. Waiting and loading screens show three dots lit in turn (like the
playing meter). Hints are never cut (test); the no-service hint is now "Premi MEDIA per la schermata di serie". Shared
with the Radio screen (`Parts.Status`).

**Day theme (0.4.0, design v5):** light background, dark text, and accents darkened until they reach 4.5:1 as text on it
(tested); covers, station tiles and the play button stay saturated with white artwork, so an album keeps its colour family.
Every image exists as `_n` and `_d`, runtime colours come from `Palette.Night` / `Palette.Day` (`Palette.cs`), and a
screen never mixes the two (test). The night images and draw lists are unchanged by this. The unit gives apps no
day/night, brightness or light-sensor API (docs/34, docs/36; the driver could be asked for the headlight state, docs/49 §3, never tried), so
`SunClock` **calculates sunrise and sunset** for central Italy from the unit's clock, summer time included; if the clock
was never set (year before 2024) day is 7:00–19:00. Limits: a tunnel or garage by day stays light, and a wrong unit date
gives the wrong season. After a theme change CAFE holds the drawn images of both themes until another app of ours or LIVE draws (docs/33 §2), so
A2/A4 memory readings should include one change.

**Track-change transition (0.5.0, `media/core/Motion.cs`):** a skip used to flash album colour → neutral red with "Brano N"
→ album colour. Now, after the finished model and before the layout:
- (since 0.17.0 on the Media screen the old text stays until the new one is there, §4; the next two points are what is left for the Radio screen)
- the **colour** is held while the new title is awaited (up to 4 s, same source only);
- three dots stand in for the title for up to 2 s, only if this source has shown real titles before;
- **The car in the lower corners (0.21.0, on the unit since 2026-12-27; owner's choice):** the coolant under the elapsed time, blue until the engine is warm (80 °C), and the DNA mode under the remaining time, Dynamic in red, All Weather in blue. Nothing stands there while the car says nothing.
  Read by `src/MediaApp/CarWatch.cs` on a thread of its own: the switch ten times a second, the coolant once, only while the app is on the screen and not before the unit has run for 90 s. The same reading plays the DNA pop-ups over MEDIA ([70](70-dna-popups.md) §3).
- **from song to song (0.20.0, on the unit since 2026-12-27, the change itself not seen there yet; [night](assets/song-change-night.gif), [day](assets/song-change-day.gif) at real speed):** the old text leaves to the left and fades (0.2 s), the new one comes from
  the right and slows down (0.35 s), a picture every 100 ms. After our own "previous" button the other way round; the wheel's keys do not come through the app and look like "next". A line that says
  the same at the same place stands still. Nothing leaves first when the source changes, when the remembered song was a wrong guess, or for a track number without a title. The new title is
  there about 0.1 s later than before (rehearsal: 430 instead of 300–330 ms after the skip). While it moves only news from the unit is read, no routine polls (`Media.Core.SongSlide`, `TrackMotion.Gliding`);
- the ring runs back in 0.5 s at the same time, in whole eighths (one image a picture); a seek still jumps.
Steps follow the clock, so a slow paint skips steps. Paint cost on the unit is not measured: `Motion.Enabled = false`
removes fades and sweep and keeps the colour hold. The background changes colour in one step: without alpha a cross-fade
would need images for every colour pair. Mock-ups: `change_*`. The Radio screen has the same behaviour (`RadioMotion`).

**Alfa touches (0.7.0, design v6; owner: "slightly Alfa Romeo themed", without an overhaul):** same layout and colour system.
- **Dial** for a track without metadata (every USB track until R1b is proven): an instrument face with the track number and a
  ring of 31 dots lit up to the song's position (`MediaLayout.Dial`). Only filled rectangles and text at run time, one per lit
  dot (§12). Dark in both themes, like the car's instruments.
- **Placeholder cover:** barred shield grille between two low intakes, a note in place of the badge. Own geometry, no logo.
- **Rosso Alfa** (`#e32636`) is the neutral accent and the neutral tile; night tints are richer (text contrast tested);
  chrome bezel on the play button; 6 px progress bar; brighter album, clock and counter text at night.
- Tried and dropped ([round 1](assets/media-experiments-2026-12-25/round1.png), [round 2](assets/media-experiments-2026-12-25/round2.png)):
  a five-hole wheel (reads as a film reel or a tyre shop), a dial with a fixed needle (looks like a broken gauge), a
  four-leaf clover (reads as luck), a grille outline behind the text (noise).

**APPS menu icons (0.3.0):** `VP2Media.png` (32×32) and `_SC`/`_SCD` (100×30) are drawn in `design.py` like the
factory's `UConnectApp_SC.png`: white artwork on transparency (8-bit RGBA, tested; the menu button draws its own
plate), a ring with a note and a red arc, and the word MEDIA; disabled in grey. Whether the menu keeps the alpha is
seen at A3.

**Text widths (0.11.10):** the unit's fonts are bitmaps in `resource.file`; `tools/make_font_widths.py` reads their advance widths into
`media/core/UnitFontWidths.cs` (widths only, no glyphs), and `UnitFont` measures with them. They match the unit's screen within 3 px, which is
the side bearing (`media/tests/UnitFontTests.cs`). The estimate used before was wrong by up to 26 px on centred lines. The mock-ups and the demo
draw their stand-in font at the unit's width.

## 6. Rules kept in the code

- **.NET CF 3.5 / C# 2.0:** no array initializers for enum arrays (`InitializeArray` throws on the unit), no `ToUpperInvariant`, no
  `Environment.GetEnvironmentVariable`, no `StringFormat` overload of `DrawString` (draws nothing). Everything is compiled against
  the unit's own assemblies in the tests, which catches missing members but not behaviour.

- No factory call that is not proven on the unit **and** rehearsed against the fakes (IL allowlist test).
- One player per media type per process (the native SDK caches the first one; docs/57 R1b).
- Exceptions never reach the GUI framework (guards on timers, events, paint, worker); 3 failed polls → "service not
  available", the MEDIA key always leads to the factory screen.
- Theme by the calculated sun (§5); strings in English and Italian from the start; the screen language is Italian.

## 7. Engine, switches and events (0.8.0, off-car only)

**One engine, two drivers.** `media/core/Engine.cs` holds one worker turn (poll → stabilizer → tracker → clock → model →
motion) with the time and the feeds passed in. `MediaApp.cs` runs it on its thread; `src/MediaApp/rehearsal/` runs the same
engine, `Wiring.cs` and `FactoryReader.cs` against a scripted fake unit (`Vp2Fake.World`) on a virtual clock
(`tools/tests/test_media_rehearsal.py`).

**Switches.** Factory calls that are not proven live in `src/MediaApp/pending/` and are compiled in only with a switch.
`build_media_app.build()`, the only way to an installable app or a stick, knows no switches: the calls are not disabled in the
shipped EXE, they are **absent** from it (IL test). Each switch is compiled against the unit's assemblies and may add exactly
its listed calls.

| Switch | Adds | Unproven until |
|---|---|---|
| (none since 0.12.0) | titles and messages are in the app: `EventClient.cs`, `MetadataReader.cs` | proven 2026-12-25 |
| `VP2_ART` | `GetAlbumArt`, `GetAlbumArtData` (§9) | docs/57 runs 3b, 4b |
| (none since 0.14.0) | `SetDeckStatus`, `SetTrackPosition`, `SetEntertainmentSource`: `MediaCommands.cs` (§10) | proven 2026-12-25 |
| `VP2_RADIO_COMMANDS` | `Seek`, `SetPreset` (§10) | docs/57 R2, a go per kind |
| `VP2_RADIO` | the tuner reads of `RadioReader.cs`; the app then shows the Radio screen by itself (docs/60 §5) | docs/60 §4 |

**Events are hints.** A `WM_AUDIO_*` / `WM_MEDIA_*` message only means "read now"; its parameters are ignored, because what
the unit sends is unknown. State messages cause a read at once and again after 120 and 300 ms (the message may come before
the data), at most one read per 50 ms; `WM_MEDIA_CTRL_TIME_POSITION` causes none. Polling every 500 ms goes on unchanged.
On the fakes, with titles as fast as on the unit (0.13 s), the new title is there within 0.4 s with a message, 0.9 s without (0.17.0).

**Playlist reads** (`MetadataReader`) need both the 0x812 message since the request and `NumberOfResults` > 0 for the
item: a ready message for an older request cannot trigger a read of the new, empty list (docs/58). One request at a time,
given up after 10 s (Bluetooth since 0.17.0: 4 s, then once more after 1 s); without messages nothing is ever read.

## 8. Robustness (0.8.1, off-car only)

**Soak** (`src/MediaApp/rehearsal/SoakTests.cs`): simulated driving on the fakes with random skips, source flips, lost
phones, slow USB sticks, a failing service, exceptions of our own, disordered messages, closing and reopening, and the tick
counter wrapping. After every turn: no stale title, right track number, nothing drawn outside the screen. Every test run does
35 h with all switches and 35 h as shipped; `MEDIA_SOAK_SEEDS=n` adds 4 h per n. Wide run of 2026-12-25: 1,035 h, 222,119 skips,
no stale title, no crash; memory +28 KB at most, at most 47 images drawn between two focus losses. With the radio
screen in the drives (0.9.0): 835 h more, no stale station name either. Repeated on 0.11.7: 1,035 h, 215,849 skips, clean.

**0.17.0:** the rule checked after every turn is now: the title is a song that plays or ended a moment ago, with its own artist and album, and the
screen never goes back to an older song. Drives include being away while songs change. 870 h: a song that is over stayed 7.8 s at most, 11.7 s while
messages were being lost.

**Titles (§4), changed by what the soak found (replaced in 0.17.0 by §4, except the last point):**
- A title may be shown at once after a skip only if the track before it had **shown** its own title. After a quicker skip
  nothing is trusted until it is read 4 s after the last skip (a title of a skipped track may still be on its way).
- A held title is released by a **reading** 4 s after the change, not by time passing.
- The first title after opening the app or changing source is trusted when the song is 5 s in or more; one that has just begun
  is held like after a skip.
- A title that arrives just before the position resets belongs to the next track and is not held.
- On Bluetooth the title is read again 1 s after it first came and once more 4 s after each change.

**Limits, by the nature of the readings:** (a) an SDK that lags more than 4 s; (b) two skips between two reads look like one:
the title in between can show for up to 1.4 s (§4; the soak allows 8 s and saw it in 42 of 22.6 million turns);
(c) a phone that gives neither duration nor numbers, skipped within a song's first 3 s: corrected at the next track message or
the 5 s refresh.

**Fixed in the app:** the worker gave up after 4 h and left the last song on the screen; an exception killed it for good; a
player whose creation failed once was never tried again and showed an empty track; a hung factory call left an old song
(now "Servizio media non disponibile" after 8 s without a turn, and back by itself); a quick close and reopen could put two
threads into the SDK; reopening showed the song from before; the process could end inside a factory call (it now waits up to
3 s, docs/58); a failing paint retried and wrote to flash five times a second (`LogGate`); a dead service is asked every 2 s;
a failed unregistration was forgotten and later doubled.

**Image budget.** *Corrected 2026-12-26 (docs/64 F11, STATIC): the HMI keeps 50 images and 5 MB and then drops the one not drawn for the longest time. So one picture must stay
far below 50 images (at most 11 since 0.19.0); the totals below are an upper limit that is never reached. Corrected 2026-12-27: not a loss of focus empties it, but another app of ours or LIVE drawing (docs/33 §2).* What was assumed before: CAFE keeps every drawn image until focus loss
and cannot drop one, so what counts is the number of **different** images drawn between two focus losses. Counted at 4 bytes a pixel, the worst CAFE format; with RGB565 everything is half.
Table: `mono media/out/Media.Harness.exe --budget`; limits in `ImageBudget`; `media/tests/BudgetTests.cs` fails when the design outgrows them.

| Screen | images at once | KB at once | different images, one theme | KB |
|---|---|---|---|---|
| Media track, all 9 colours, every button state | 8 | 486 | 79 | 4,497 |
| Radio station or tuning, all 9 colours | 5 | 474 | 31 | 4,194 |
| Each status screen (one icon, one background) | 2 | 427 | 2–4 | 427–854 |

| Worst case between two focus losses | Images | MB |
|---|---|---|
| Neutral images, both themes (always allowed): Media only / with Radio | 54 / 66 | 5.0 / 5.2 |
| Album and station colours (limit; about five of them) | — | 2.5 |
| Covers (limit: 25) | 25 | 2.0 |
| **Total the app can ever ask for** | — | **9.7** |
| *Without any limit: all 226 images, before covers* | *226* | *14.2* |

It takes a drive through every status screen, both themes and more than five albums, all without one focus loss, to get there. The
app holds its own decoded copy of each image as well, plus up to 2 MB of covers (`ArtStore`) and about 12 MB for a moment while a
1200 px cover is decoded; everything but the covers goes on focus loss. **If A2 shows less room than that:** `Ambient = false` saves the
2.5 MB of colours; `Flat = true` saves the backgrounds, 80 % of the rest (neutral set then 1.3 MB); `MaxArtBytes` limits covers.

**Coverage** (`tools/cs_coverage.py`, written for this since Mono has no tool here; counts every statement and both sides of
one-line ifs in `media/core` and `src/MediaApp` except `MediaApp.cs` and `ArtImages.cs`, which need the unit's GUI): 70 gaps before the pass
of 2026-12-25, 5 after. The five are guards that cannot be reached from outside (a worker dying outside every guard, a second
registration of the same object, presets for an unknown band) or the as-shipped side of a switch, which the shipped soak runs.
**Found on the way:** the repaint keys missed six fields the layouts draw (icons, units, labels). Each happened to change together
with another field, so nothing was ever wrong on the screen; a test now changes every field and compares picture and key.

**Watchdogs, reviewed:** AppManager's watchdog is fed by the GUI timer, so it covers a hung GUI, not a hung worker; the
heartbeat covers that. The stick probe's own watchdog (`src/Common/Watchdog.cs`) **terminates the process, possibly inside
a factory call**: after it has fired, treat the unit as after a crash (the tools set the lock, docs/58).

## 9. Album covers (0.10.0, off-car only; the read is not in the shipped app)

Cover bytes → `ArtFile` (JPEG or PNG header, 16–1200 px, at most 1 MB, else refused before decoding) → `ArtImages.Decode`
(System.Drawing) → `ArtImage.Square` (middle square, averaged down to 140 px) → `ArtStore` → `ArtImage.Compose` (rounded
corners filled from the background the cover sits on, every pixel opaque) → drawn at the cover's place.

- **Whose cover?** Nothing in a picture says so, and the SDK may lag as with titles (§8). A cover is asked for only once the
  track has played 4 s, or was 5 s in when first seen. So a new album shows the placeholder for about 4 s, once; skipping through songs
  asks for nothing. Album **and** artist are the key ("Greatest Hits").
- **Memory:** `ArtStore` keeps 25 covers (2 MB), the least recently used goes first; an album without a usable cover is
  remembered and not asked for again. CAFE cannot drop single images (docs/33), so at most 25 covers are drawn between two
  focus losses; after that the placeholder.
- On a skip the cover goes together with the title, also within one album, and returns with the new title.
- **Reading** (`pending/ArtReader.cs`, switch `VP2_ART`, needs `VP2_EVENTS`): one request at a time, `GetAlbumArtData` only after
  message 0x80E, given up after 10 s. Open: the SDK never says how large the picture is, and cannot be told how large our
  1 MB buffer is (run 3b, docs/61).
- **Tests:** real JPEG and PNG files through the app's own code (`tools/tests/test_album_art.py`, Mono with libgdiplus), the
  chain against the fakes (`rehearsal/ArtRehearsal.cs`). **Not verified:** the unit's own decoder, and how long it takes there.

## 10. Controls (0.11.0; **media buttons on since 0.14.0**, hard keys only logged)

A tap (press and release on the same button) or a hard key becomes a `Command` (`media/core/Controls.cs`), goes into a queue, and
the worker sends it, so factory calls stay on one thread. After a command the unit is read at once.

- **Per kind:** play/pause, skip, source, seek and presets are allowed separately, as each needs its own go (docs/57 R2).
  `Wiring.CommandKinds` lists the ones that have run on the unit: play/pause, skip, source. A kind that is not allowed is drawn grey
  while the others work, and the radio's calls (`pending/RadioCommands.cs`) are not in the shipped EXE at all (IL test).
- **Bluetooth by itself (0.14.0, the owner's wish of 2026-12-25; `media/core/BluetoothFirst.cs`).** Opening the app asks for Bluetooth as
  the source, as the MEDIA key does on the factory screen: `IAudio.SetEntertainmentSource(ENTERTAINMENT_BT)`, the call that the factory's
  LIVE app uses for its own streaming source. Once per opening, once more if nothing has happened after 3 s, and not while a USB track is
  there. It waits up to two minutes for a phone: without one the unit would only interrupt the radio for 3 s, and the app may be opened before
  the phone has connected. The unit then starts the phone's music itself, so no play command is sent; until it does (up to 8 s) the screen shows the last song (§4), or "Lettura in
  corso…" if none is known. On the screens "È attiva la radio", "La musica non è in riproduzione" and "Nessuna musica da USB" a tap anywhere asks again.
- **Is a phone there?** `GetEntertainmentSourceAvailability(BT)` read `AVAILABLE` in every run and says nothing. But while another source
  plays, the Bluetooth player's deck reads `LOAD_CONNECT` with a phone connected and `UNLOAD_DISCONNECT` without (`MediaReading.NoPhone`).
  Without one the screen says "Collega il telefono per il Bluetooth" and a tap does nothing.
- **Hard keys** are logged, never sent (`Wiring.KeysEnabled`), until a try with a person in the car (docs/61 A2b).
- **Dropped, never sent late:** a repeat within 250 ms, more than 4 waiting, anything older than 2 s (the worker was stuck),
  anything meant for a source that no longer plays.

| Key (`Continental.GUI.HardKeys`) | Media | Radio |
|---|---|---|
| `SeekUp`/`ScanUp` 105, `SeekDown`/`ScanDown` 99 | next, previous | seek up, down |
| `PresetUp` 85, `PresetDown` 68 | next, previous | next, previous preset |
| `Enter` 50 | play/pause | — |
| `Back` 8, `Voice` 83, `Preset` 80 | left to the unit | left to the unit |

Every key press is logged with number, name and meaning, e.g. `hard key 105 SeekUp/ScanUp on Track: Next (not sent: controls
off)`; so are the first 20 taps. **Open for the car:** which keys reach a standalone app at all, and whether the factory acts on
the same press too (then a key would skip twice, and the keys must stay unmapped); whether presets count from 0. *Settled:* the native
SDK ignores the second argument of `SetTrackPosition` for NEXT and PREVIOUS and always sends a step of 1 (STATIC, `ENTMEDIANATIVESDK.DLL`).

**Started by the unit (0.17.2):** the unit starts the app at switch-on when it was running at switch-off (`args=AUTO`), and "activates" its screen though nothing is shown.
Until the first paint the worker therefore waits (`WaitUntilSeen`, `Seen` in `Worker.cs`): no reads, no command. 0.17.1 went to Bluetooth as soon as the phone connected, over
the radio (docs/03, 2026-12-26). Test: `WorkerStartedByTheUnitLeavesTheRadioAloneUntilItIsSeen`.

## 11. Demo (0.11.6)

`media/demo/vp2media-demo.html`: one file for any browser, phone included, that needs no connection. Two minutes of a scripted drive in
Italian or English: USB as the app is today, then with titles and covers, Bluetooth, Radio, what it says when something is missing,
and the night theme. It is not a film of mock-ups: `media/demo/Demo.cs` runs the app's own engine on a simulated unit and records every
repaint, `tools/make_demo.py` packs the recording with the images it uses. Songs, stations and covers are made up. The buttons on
the screen are drawn as in the app. Rebuilt by `media/run_tests.sh --mockups`; a test keeps the page equal to the code.

**Found by watching it:** a new station without a name still showed the old station's programme type (now held like the name). And a
consequence of the image budget (§8): colours used by day still count after sunset, so after about five albums in one
focus session the night starts in Rosso Alfa until the app is opened again.

## 12. What painting costs (0.11.7)

Measured with the app's own engine over a minute of each situation (`mono media/out/Media.Harness.exe --paint`):

| A minute of | repaints before → now | draw ops per repaint before → now |
|---|---|---|
| USB without titles (dial), as shipped | 180 → **120** | 50 → **38** (49 at the end of a song) |
| USB with title and colour | 180 → 120 | 20 |
| Bluetooth without data; reading the stick | 150 → 120 | 13; 8 |
| Radio with a long text rolling | 30 | 25 |
| Paused, or a message screen | 1 | 18; 5 |

- Meter, dots and clock now move together, with the regular 500 ms poll, so one repaint serves all. (If the worker hangs they stop too.)
- The dial's unlit dots are part of its image; only lit ones are drawn.
- Line pens are kept instead of made anew for every line.
- No repaint draws the same picture twice (test); `media/tests/PaintTests.cs` holds these limits.

**On the unit (A2, 2026-12-25):** 86 ms a repaint without images, **296 ms with them** (median). `GraphicsContext.DrawImage` uploads every
pixel again at each paint. Since 0.11.9 images go through `Continental.GUI.Resources.ImageResource.Draw`, as in the factory's controls
(uploaded once, drawn by number, uploaded again after a cache clear; the service itself drops old images when the cache is full). With the
cache: **101 ms** (median, 0.11.9). HelloNav still uses the slow call.

**Since 0.16.1 (2026-12-25, measured on the unit):**

| | 0.14.0 | 0.16.1 | How |
|---|---|---|---|
| App start → request for Bluetooth | 4.0 s | 1.7 s | worker starts before the window; the request goes out before the registrations; log lines written in batches (35 ms each before) |
| Coming back to the app → request | 2.3 s | 0.8 s | a focus that is lost for less than 1 s no longer stops the worker; decoded images are kept |
| A second that passes | 96,000 px, 24–29 ms | 11,000 px, 14 ms | only the changed area is repainted (`media/core/Dirty.cs`) through the framework's own dirty rectangle |
| Reads while playing | 2 a second | 1 a second | the read follows the unit's own message `WM_MEDIA_CTRL_TIME_POSITION`; without it, twice a second as before |

- **Images:** a small file costs about 38 ms (8 read, 17 decode, 13 upload), so all but the backgrounds lie in one sheet per theme
  (`tools/build_media_app.py`). PNG is as good as BMP. **The unit ignores the source position when it draws part of a cached image**, so the app cuts
  the sheet up in memory (`src/MediaApp/Pictures.cs`) and draws whole images only (test).
- **0.19.0: the ring as one image (on the unit since 2026-12-26: first ring 93 ms, 353 before; docs/64 §4.1).** The first ring of a song sent up to 40 small images, 14 ms each. Now the build puts the
  first 5, 10 … 40 steps together (`rings` in `tools/build_media_app.py`), and the screen draws one of these and at most four single steps. Every pixel is the same as before (test).
- **0.18.0: ready before it is opened (on the unit since 2026-12-26: first paint 602 ms, 698 before).** Started by the unit, the app waits unseen. Now it uses that time (`MediaWidget.Warm`,
  5 s after its start, once per theme): the first picture is laid out, its fonts are looked up, its images are decoded, and our drawing code is compiled.
  - *Corrected with it:* the waiting picture was made at switch-on, when the unit's clock says 1 January 2014, 0:00. The first picture therefore had a wrong time, and at day
    the images of the night theme had been decoded, so the day ones were loaded while the driver waited. Clock and theme are now followed every minute
    (`MediaWorker.Prepare`), and the images of a new theme are decoded two minutes before sunrise and sunset (`Pictures.Ahead`).
  - *What stays in the first paint:* sending the images to the HMI. The unit refuses every drawing call without the focus, uploads included (docs/40). With the code compiled
    already, a paint that uploads 6 images took 330 ms (0.17.0), so 0.3 s less was expected. **Measured: 0.1 s less**; sending the 6 images took 472 of the 602 ms. By day more is
    expected, not measured. What to do about it: [64](64-performance-plan.md) O2.
  - **Never touch the image cache while unseen (STATIC, `Continental.GUI` IL):** `ImageResourceCache` asks for its size once, in its static constructor, and turns caching off for
    the whole process (then crashes on a null array) if the answer is wrong; and `ImageResource.Draw` files a refused upload under number 0, so that image would later show as another.
    A test keeps `Warm` away from both.
  - The trace now says how long the images of each of the first 12 paints took: `paint #1 0,0 400x240 ops=7 312 ms (5 images 240)`.
  - *Seen in the old traces:* the first ring of a song costs 330–520 ms once, for up to 40 small images. Changed in 0.19.0.
- **0.17.0 (measured: coming back paints in 173 ms, 480 before):** the image objects are kept over a focus change; `ImageResource.Draw` uploads again only if the framework cleared its
  cache (`ImageResourceCache`, STATIC: when another *app* takes the focus). Nothing is painted while another screen has the focus.
- Once a minute, with the clock, the whole screen is repainted, whatever may have happened to it.
- Still slow, and not ours: the 11 s in which the unit closes Uconnect LIVE. Way out: [63](63-beyond-the-factory-screen.md) §3.
- **Processor (2026-12-25, docs/03):** a start costs 6.7 s of processor time, 6.2 s of it in the GUI thread; running costs 3 %. So the start is the only place where faster code helps, and since
  LIVE stays closed the start happens at switch-on, unseen. Opening then costs the first paint: 676–698 ms (images uploaded, code compiled), 14–16 ms for the next ones.
