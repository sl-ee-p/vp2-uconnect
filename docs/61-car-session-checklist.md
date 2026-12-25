# 61 — Car sessions for VP2Media: checklist, and the rule 5 draft for A3

*Written 2026-12-25 with the unit off. **Nothing here has been run, and nothing here is a go.** Each step needs its own
explicit owner go on the day (docs/01 rules 4 and 9). Plans: [57](57-radio-media-screens-plan.md) (data side, R1c),
[59](59-media-app-plan.md) (app, A1–A5). Incident behind the precautions: [58](58-incident-2026-12-25-media-probe-reset.md).*

**Dry run:** `python3 tools/car_dryrun.py [TEXT]` runs these very commands off-car (real tools and stick trees, the probe against the
fake SDK, a temporary lock) and prints what the operator will see. `tools/tests/test_car_dryrun.py` compares that with the pass and
fail columns below, so doc and tools cannot drift apart. A2, A2b and `drive` cannot run off-car: their trees and steps are checked, not
their results.

## 0. Before, during and after every step

**Order:** §0.1 once → A1 → R1c run 1 → 2 → 3a → 3b → 4a → 4b → A2 → owner decision on §4 → A3. A1 and A2 do not depend on
the R1c runs; if a run fails, stop there and go on another day.

### 0.1 Once, after the owner has switched the radio on in the car

| # | Command | Pass |
|---|---|---|
| 1 | `export ANDROID_SERIAL=<phone ip:port>`; `adb shell dumpsys battery \| grep "USB powered"` | `true` |
| 2 | `python3 tools/vp2stick.py status` | `adb-only` (no stick attached) |
| 3 | `python3 tools/vp2lock.py status` | shows the lock of 2026-12-25 |
| 4 | `python3 tools/vp2stick.py unlock` (5 min, no stick) | `USB power steady for 5 min: lock cleared` |
| 5 | `python3 tools/vp2shot.py drive wait:6000 shot`, look at the picture | a normal screen. Cold-boot disclaimer: `drive wait:6000 touch:200,150 wait:3000 shot` |
| 6 | `python3 tools/vp2shot.py drive wait:6000 key:06 wait:3000 shot key:05 wait:3000 shot` | factory Media, then factory Radio |

If 4 fails (`USB power lost during the watch`), stop: the lock stays, the unit is resetting or going off. Never delete the
lock file by hand.

### 0.2 Before each step

- The owner's go for **this** step; `USB powered: true`; no lock; the unit up for more than 3 minutes (`Drive.exe`, `Svc.exe`
  and the `VP2Media.exe` probe refuse earlier by themselves: a reset re-runs an attached stick at boot).
- Off-car, same day, same commit: `python3 -m unittest discover -s tools/tests` green.
- The car parked, nobody using the radio. Never key `03` (ON/OFF) with the key out.

### 0.3 How to abort

- **Once the stick is attached: do not unplug, detach or `pull` while the EXE may be running.** It runs from the stick, and
  a process that dies inside a factory call is what reset the unit (docs/58). Every EXE ends by itself; its watchdog is the
  last resort. The `--wait` values below are longer than the longest possible run, so let the command finish.
- Between attach and the EXE's start (~20 s) nothing can be stopped safely either: wait it out.
- Ctrl-C on the dev box stops only the waiting. Then wait the rest of the time by the clock and run
  `python3 tools/vp2stick.py pull ~/research/vp2/readback/<name>` by hand: a stick left attached re-runs at the next boot.
- Factory screens wrong or no sound afterwards: wait 3 minutes; then, with a go, restart the unit (proven, docs/56):

```
python3 tools/vp2shot.py drive shot restart wait:40000 poweron wait:6000 shot --wait 240
```

### 0.4 After each step

1. The command has printed the log. **No end line, `WATCHDOG`, or `STICK LOCK SET` (a banner above the log) → stop for the day**, tell the owner,
   no further stick (rule 9).
2. Watch `USB powered` for 3 minutes with no stick attached (the 25 Dec reset came 2 minutes later).
3. `python3 tools/vp2shot.py drive wait:6000 key:06 wait:3000 shot key:05 wait:3000 shot`: factory Media and Radio normal.
   If the owner is there: is the sound normal?
4. Note the result in docs/03 with the readback folder. Readbacks stay in `~/research/vp2/` (they may hold the VIN).

## 1. A1 — read the AppManager files (read-only, no factory call)

| | |
|---|---|
| Command | `python3 tools/vp2shot.py regs` (waits 60 s) |
| New on the unit | nothing: `CMD.EXE` copies files to the stick, as the earlier listings did |
| Pass | `R9_DONE.TXT: R_DONE`; `AppsRegSave_1.reg`, `AppsRegSave_2.reg`, `AppsLUM.reg`, `AppMgrSettings.reg` copied and **not** 0 bytes (`AppMgrSettings.reg` is 0 bytes on the unit too, seen 2026-12-25) |
| Fail | `R9_DONE` missing → look at `R_COPY_REG.TXT`. 0-byte files → the live registry is the only copy: A3 needs another way to back up |
| Read off | see §4.3: every value marked **A1** |
| Afterwards | §0.4. Keep the files outside the repo |

## 2. R1c — factory messages and playlist reads (`Svc.exe`, one new call each)

Common pass criteria: `end fails=0`; the last factory call in the log is an `Unregister…` (runs 1, 2, 4); every `> name` line has
its result line. Common failure: a `> name` line with nothing after it names the call that killed the process.

| Run | Command | New call | Pass | If not |
|---|---|---|---|---|
| **1** | `python3 tools/vp2shot.py svc listen:audio:20` | `RegisterAudioClient`, and its `UnregisterAudioClient` at the end (they cannot be tried apart) | `RegisterAudioClient (…) = True`; `listened 20… ms, N SDK messages`. N = 0 is a result too: nothing changed meanwhile | `False` or an exception: no audio events; the app stays with polling. Go on with run 2 on another day |
| **2** | `python3 tools/vp2shot.py svc wait:20000 listen:USB_MTP_IPOD:20 --music` | `RegisterMediaPlayerClient`, `UnregisterMediaPlayerClient` | `WM_MEDIA_CTRL_TIME_POSITION` about once a second while the test track plays | no messages at all: run 4 is pointless, and so is `VP2_EVENTS`; keep polling |
| **3a** | `python3 tools/vp2shot.py svc wait:25000 meta:USB_MTP_IPOD:list --music --wait 150` | `GetCurrentPlaylist` (the call that crashed on 25 Dec, now guarded) | `NumberOfResults=4`, then four titles `Prova Uno` … `Prova Quattro`, artist `VP2 Probe` | `playlist not ready: … skipped` and `fails=1` is a **clean** end: the list never fills by polling → go to 4a |
| **3b** | `python3 tools/vp2shot.py svc wait:25000 meta:USB_MTP_IPOD:art --music --wait 150` | `GetAlbumArtData` | `SUCCESS`; `bytes written` about 3,092 for track 1 (our four covers are 1.6–4.6 KB), first bytes `FF-D8`; `ART_USB_MTP_IPOD.BIN` opens as our test cover | stays `DATA_PENDING` after 8 tries: clean end → go to 4b |
| **4a** | `python3 tools/vp2shot.py svc wait:25000 evmeta:USB_MTP_IPOD:30:list --music --wait 150` | none if 2 and 3a passed (their combination) | `WM_MEDIA_BROWSE_CURRENT_PLAYLIST after … ms`, then the four titles | `did not arrive`: the message is not sent for this list; note which messages did come |
| **4b** | `python3 tools/vp2shot.py svc wait:25000 evmeta:USB_MTP_IPOD:30:art --music --wait 150` | none if 2 and 3b passed | `WM_MEDIA_CTRL_ALBUM_ART after … ms`, then the cover | as 4a |

- **Stop rule for 3a** (docs/58 §6): if the process dies there again, R1b is over; no further playlist reads, only events.
- **3a and 4a ran on 2026-12-25 with the old probe and ended cleanly without reading** (docs/03). Cause found and probe corrected
  (rows count from 1, docs/58 §8). **Repeat 4a**, not 3a: it has the ready message as a second signal. `GetCurrentPlaylist` is its new call.
- **Before 4a/4b, read run 2's log:** `evmeta` was written before anyone has seen a message from this unit. If wParam/lParam
  carry a handle or a status, or messages come *sent* and not *posted*, adapt and rehearse it first.
- **From run 2 (2026-12-25):** messages come posted. `WM_MEDIA_CTRL_ALBUM_ART` (w=2) also came **without a request of ours**, so its arrival does
  not prove that *our* cover is ready. Before 4b: `evmeta` and `pending/ArtReader.cs` must not treat any 0x80E as the answer (is wParam
  the request handle or a status? compare with the handle in 3b's log). A skip was not caught: listen longer next time.
- Write down from run 2, for the app (docs/59 §7): which messages a track change sends, in what order, how long before or
  after the reads change.
- **Not covered by any run yet:** browsing on Bluetooth, a playlist `Start` above 0, a request for one item (all used by
  the app's `MetadataReader`), and the radio reads. `svc radio` makes eight new calls in one run, so under rule 9 it has to be
  split into single steps before it goes to the car (docs/60 §4).

## 3. A2 — our app from the stick, unregistered

| | |
|---|---|
| Command | `python3 tools/vp2shot.py media 45 --music` (waits 150 s) |
| New on the unit | an unsigned GUI program outside AppManager. No new factory call: the shipped build contains only proven ones (IL test) |
| Pass | `MEDIA_LOG.TXT`: `activated`, `poll #1 source=Usb …`, `paint #1 … ms`, `worker end`, `end rc=0`. `DRIVE_LOG.TXT`: `end rc=0`. The two screenshots show our Media screen: the dial with the track number, the counter `n di 4`, the time running |
| Look at | paint times (`paint #n … ms`; what to do above 50 ms: docs/59 §12); text over the background images clean (else `MediaLayout.Flat = true` and rebuild the images, docs/59 §5); day or night theme right for the hour; no square edges around cover and buttons |
| Fail | no `activated`: the screen never came up. `FAIL …` lines name the place. `worker stalled`: a factory call hung. `ABORT: uptime`: too early, wait and repeat |
| Black or factory screen in the pictures, log fine | our window is not on the HMI's layer: that is the open question of docs/59 §2, bring the pictures back before any next step |
| Afterwards | §0.4, and the factory keys again: MEDIA and RADIO must take the screen back |

**A2b (own go, only after A2's pictures show our screen).** Touches two of **our grey buttons**, which do nothing:

```
python3 tools/vp2shot.py media 60 --music --steps wait:8000 shot touch:200,213 wait:1500 touch:300,213 wait:1500 shot
```
- Pass: `tap 200,213 None (not sent)` and `tap 300,213 None (not sent)` in `MEDIA_LOG.TXT`: touch reaches our window, with the
  right coordinates.
- No `tap` line: the touch went elsewhere. If our screen was not on top it reached the factory screen at that place, which is why
  A2 comes first.
- Wheel and bezel keys need a person in the car: press seek up, seek down and the wheel's keys once each while our screen is up,
  then look for `hard key <number> <name> on Track: … (not sent: controls off)`. **Did the track change as well?** Then the factory
  acts on the same key, and our key mapping (docs/59 §10) must stay off for good.

## 4. DRAFT — written lift of hard rule 5 for A3 (**not approved, not applied**)

> **To approve, the owner copies this text with the date into docs/01 rule 5, with the A1 values filled in.** Without that
> it has no effect. It must not be approved before A1 has been read, §4.3 is filled in and the scripts of §4.4 exist and have
> been rehearsed off-car.

### 4.1 Text

> *Rule 5 is lifted by the owner on [date] for the app **VP2Media** only, for exactly these places on the unit:*
>
> 1. *Folder `\Applications\VP2Media\` with everything in it (created by us): `PROG\VP2Media.exe`, `PROG\VP2Media.png`,
>    `PROG\VP2Media_SC.png`, `PROG\VP2Media_SCD.png`, `PROG\ICONS\*.png`, and the app's own `PROG\MediaTrace.txt` and
>    `PROG\MediaTrace.txt.prev`.*
> 2. *Registry key `HKLM\Applications\VP2Media` (created by us) and its values.*
> 3. *Registry key `HKLM\Application_Manifests\VP2Media` (created by us) and its values.*
> 4. *In `\Applications\AppsRegSave_1.reg`: the section of key 2. In `\Applications\AppsRegSave_2.reg`: the section of
>    key 3. All other lines of both files stay byte for byte as they are.*
>
> *Removing exactly these again is included. Everything else stays forbidden, in particular: any other key under
> `HKLM\Applications` and `HKLM\Application_Manifests` (`UConnectApp`, `UpdateManager`, …), `HKLM\LUM`, `HKLM\SETTINGS`,
> `HKLM\SOFTWARE\Apps`, the files `AppsLUM.reg`, `AppMgrSettings.reg`, `WceloadRegSave.reg`, and every factory folder. No
> autostart. The lift ends when the app is removed.*

Worth knowing before approving: AppManager itself may write a `VP2Media` record to `HKLM\LUM` and `AppsLUM.reg` once it knows
the app (docs/25 §4.1). That would be its write, not ours, but the removal leaves such a record behind.

### 4.2 Risk, plainly

The two registry subtrees are the ones the factory APPS screen and Uconnect LIVE live on. A damaged entry could break the APPS
screen or keep LIVE from starting (docs/25 §7), and the repair would have to come over the stick, which does not depend on
AppManager. Editing only the `.reg` files does nothing while `HKLM\Applications` exists (docs/25 §4.2), so both the live
keys and the files have to be right. Nothing of this has ever been done on the unit.

### 4.3 Values (docs/25 §4.3)

| Value | Type | Proposed | Settled by |
|---|---|---|---|
| `HKLM\Applications\VP2Media`: value names and contents | ? | copied in form from `UConnectApp` | **A1** (never seen) |
| `AppID` | DWORD | a number no other app uses | **A1** |
| `AppSCPosition` | DWORD | the first free of 2..5 | **A1** |
| `AppSWI` | BINARY | ASCII `v2m`, 3 bytes (docs/06 has 12) | **A1** (length) |
| `AppBIPID` | BINARY | ASCII `VP2Media`, zero-padded to 18 bytes (docs/06 has 72) | **A1** (length) |
| `ConflictingApps` | BINARY | zeros, 320 bytes (docs/06 has 640) | **A1** (length) |
| `Version` | DWORD | version as a number, e.g. `1100` | — |
| `RequiredFirmware`, `RequiredManufacturer`, `RequiredBrand`, `RequiredCarline`, `RequiredCoutryCode` (sic) | SZ | `8.0.0.0`, `FGA`, `*`, `*`, `*` | A1 for the form |
| `AutoStart`, `AutoStartPriority` | DWORD | **0**, 0: starts only by a tap | — |
| `StartableByUser`, `StoppableByUser`, `EntryVisibleByUser` | DWORD | 1, 1, 1 | — |
| `InstallByUser`, `DeinstallByUser`, `RunstateOnShutdown` | DWORD | 0, 0, 0 | — |
| `StartAllowedWhileCarInMotion` | DWORD | **owner's decision:** 1 = also while driving, 0 = only when parked | owner |
| `RequiredRAM`, `RequiredFlash`, `RequiredMIPS` | DWORD | 1, 1, 1 | — |
| `AppLabel` | BINARY | one entry, language 99, `VP2 Media`, no phonetics | A1 for the form |
| `AppSCLabel` | BINARY | one entry, language 99, empty (the icon carries the word) | A1 for the form |
| `CategoryID`, `StartTimeout`, `ExtendedInit` | DWORD | 1, 60, 0 | — |

**A1 result (2026-12-25, DEVICE; readback `20261225-102029-regs`, no VIN in the files).** Only `UConnectApp` is registered.
- **The keys have subkeys, so the text of §4.1 has to be rewritten before approval:** `HKLM\Applications\UConnectApp` holds no values, only the
  empty subkeys `APP_PROG_ENTRIES` and `APP_USER_ENTRIES`; all manifest values sit in
  `HKLM\Application_Manifests\UConnectApp\APP_MANIFEST`, not directly under the app's key.
- Taken: `AppID` 0, `AppSCPosition` 1, `AppSWI` `a35`. No app is registered in slots 2..5.
- Lengths: `AppSWI` 3, `AppBIPID` 18, `ConflictingApps` 320 bytes, as proposed.
- Labels carry **no phonetics byte**: `AppSCLabel` = `01 63 00 00`; `AppLabel` = `01 63`, `Uconnect LIVE` in UTF-16, `00 00` (docs/25 §4.3
  expects a count byte after the text: to be settled before A3).
- `RequiredFirmware` is `8.0.44.1`; the others are as proposed (`FGA`, `*`, `*`, `*`).
- `AppMgrSettings.reg` is 0 bytes **on the unit itself** (its own listing says so): the copy did not fail.
- Files are UTF-16 LE without BOM, LF line ends, values newest first. `AppsLUM.reg` has one 77-byte record for `UConnectApp`.
- Not read: the live registry. That it equals the files is INFERRED.

### 4.4 Has to exist before a go for A3

1. The A1 readback, and this table filled in from it.
2. **Backup** on the dev box and the stick of all five `.reg` files, and an export of the two live subtrees.
3. An **install** tool: refuses if either key or the folder exists, if a slot or `AppID` is taken, or if the files differ from
   the A1 copies; copies the files first, registry last; reads everything back.
4. A **removal** tool, written and rehearsed together with it: deletes the two live keys, takes our two sections out of the
   files (the result must equal the backup byte for byte), then deletes the folder.
5. Both rehearsed off-car on copies of the A1 files.
6. A2 passed.

**A3 pass:** after a power cycle the APPS menu shows the shortcut, Uconnect LIVE starts, factory keys normal. **Any doubt
about the APPS menu or LIVE: remove first, analyse later.**
