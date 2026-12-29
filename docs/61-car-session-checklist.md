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
| **3a** | `python3 tools/vp2shot.py svc wait:25000 meta:USB_MTP_IPOD:list --music --wait 150` | `GetCurrentPlaylist` (the call that crashed on 25 Dec, now guarded) | `NumberOfResults=4`, then four titles `Prova Uno` … `Prova Quattro` (no artist or album: docs/58 §9) | `playlist not ready: … skipped` and `fails=1` is a **clean** end: the list never fills by polling → go to 4a |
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

## 2b. Bluetooth (priority: the owner listens over Bluetooth, not USB; 2026-12-25)

What we expect and why: docs/58 §9. No read so far was made while a phone was streaming.

Phone: the Redmi (paired with the car, audio allowed) connects and plays the quiet test tracks; Companion off, so nothing answers on PCF. The unit's
source is set to Bluetooth on the factory Media screen. The phone can skip by itself: `adb shell input keyevent 87`.

| Run | Command | New call | Pass | If not |
|---|---|---|---|---|
| **B1** | `python3 tools/vp2shot.py svc audio media:BT_MEDIA wait:5000 media:BT_MEDIA`, then `drive wait:6000 key:06 wait:3000 shot` | none | source `ENTERTAINMENT_BT`, deck `PLAY`, time running; the factory screen shows our test title | source not Bluetooth: attaching the stick changed it; set it again and repeat |
| **B2** | `python3 tools/vp2shot.py svc wait:3000 listen:BT_MEDIA:45`, and skip on the phone about 20 s after `attached` | `createInstance(BT_MEDIA, true)`, `RegisterMediaPlayerClient` on Bluetooth | messages arrive; note which ones the skip sends, and in what order | no messages: titles by the timed re-read only; B3 needs the ready message, so stop |
| **B3** | `python3 tools/vp2shot.py svc wait:3000 evmeta:BT_MEDIA:20:list` | `BrowseCurrentPlaylist` and `GetCurrentPlaylist` on Bluetooth | one row with the right title, artist and album | empty texts: the AVRCP version (docs/58 §9). No end line: crash lock, stop |

**All three passed on 2026-12-25** (docs/03), run as `svc STEPS --music --wait 95 --first wait:33000 key:06 wait:4000 touch:124,207 wait:2500 touch:264,140 wait:6000 shot`:
attaching the stick makes the unit leave Bluetooth, so the keys have to come in the same session. Connect the phone's audio about 22 s after `attached`;
the unit closes it again ~65 s later. Titles are in the app from 0.12.0; it is replaced by `vp2app.py update` (open LIVE first: that closes our app).
The owner's own phone is a separate check: its AVRCP version decides.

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

**A2b (touch: passed 2026-12-25 with 0.12.0; keys still open).** Touched two of **our grey buttons**, which did nothing then; since 0.14.0
the same places are play/pause and next, and work:

```
python3 tools/vp2shot.py media 60 --music --steps wait:8000 shot touch:200,213 wait:1500 touch:300,213 wait:1500 shot
```
- Pass: `tap 200,213 Pause`, `command Pause sent`, `tap 300,213 Next`, `command Next sent` in `MEDIA_LOG.TXT` (0.12.0 said
  `None (not sent)`): touch reaches our window, with the right coordinates.
- No `tap` line: the touch went elsewhere. If our screen was not on top it reached the factory screen at that place, which is why
  A2 comes first.
- Wheel and bezel keys need a person in the car: press seek up, seek down and the wheel's keys once each while our screen is up,
  then look for `hard key <number> <name> on Track: … (keys are only logged)`. **Did the track change as well?** Then the factory
  acts on the same key, and our key mapping (docs/59 §10) must stay off for good.

## 4. A3 — VP2Media in the APPS menu (rule 5 lifted by the owner on 2026-12-25; **A3 and A4 passed the same day**, second install)

Tool: `tools/vp2app.py` with `src/AppReg/AppReg.cs`; rehearsed in `tools/tests/test_app_reg.py` on a registry filled with the A1 values.
`install`, `update` and `remove` refuse to run without the owner's lift in docs/01 rule 5 (there since 2026-12-25).

### 4.1 The text approved by the owner on 2026-12-25 (in force: docs/01 rule 5)

> *Lifted by the owner on [date] for the app **VP2Media** only, for exactly these places on the unit:*
>
> 1. *the folder `\Applications\VP2Media\` with everything in it (created by us);*
> 2. *the registry key `HKLM\Applications\VP2Media` (created by us) with its two empty subkeys;*
> 3. *the registry key `HKLM\Application_Manifests\VP2Media` (created by us) with its subkey `APP_MANIFEST` and 28 values.*
>
> *Installing, replacing the app's files and removing exactly these again is included, each with its own go. Everything else stays forbidden, in
> particular every other key under `HKLM\Applications` and `HKLM\Application_Manifests`, `HKLM\LUM`, `HKLM\SETTINGS`, all `.reg` files in
> `\Applications`, and every factory folder. The app does not start by itself. The lift ends when the app is removed.*

**Extension, approved by the owner on 2026-12-25 (in force: docs/01 rule 5), after what the first install showed (docs/03, 2026-12-25):**

> *Extended by the owner on [date]:*
>
> 4. *the 28 values may also stand in the subkey `APP_MANIFEST` of our own key `HKLM\Applications\VP2Media`;*
> 5. *on removal, our own section may be taken out of `\Applications\AppsRegSave_2.reg`; every other character of that file stays.*

**Why.** The live registry does not survive a restart. AppManager loads it at boot from `AppsRegSave_1.reg` (applications) and `_2.reg` (manifests). At
shutdown it saves only the first (`exportToPersistency(0x0D)`, `0x1002b058`); the second only after a change of its own. So the first install kept
its application key and lost its manifest: no shortcut, LIVE unharmed.
- *Installing (4):* a manifest under the application's own key is the older format. It is saved with the list, and at boot AppManager moves it to
  `Application_Manifests` and saves both files itself (`checkAndDeleteOldSchemeManifests`, `0x10030170`). We write no factory file.
- *Removing (5):* by then AppManager has saved our manifest in `_2.reg`. Deleting only the live keys would leave one manifest too many at the
  next boot, and LIVE could be the one left out (the rehearsal shows it). The original file goes to the stick first; the new text is
  written into our own folder, read back, and only then put in its place.

### 4.2 Risk, plainly

The registry keys are next to the ones Uconnect LIVE and the APPS screen live on.
- *Our entry unreadable for AppManager:* it logs "Skipping entry" and goes on (seen on the unit: LIVE worked with our manifest missing).
- *Interrupted half-way:* AppManager **counts** the entries of `Applications` and **reads** that many from `Application_Manifests`. The rehearsal
  kills the tool at every stage, then simulates an orderly restart and a power cut, with the keys enumerated either way: LIVE is always there.
- *Repair:* `vp2app.py remove` over the stick, which does not depend on AppManager.
- *Tried on 2026-12-25, all three work:* the move at boot, AppManager starting an unsigned EXE, our app's own registration.
- `update` works too (0.12.0, 2026-12-25), with no restart. `remove` after AppManager has saved our section (5): run on 2026-12-29, both apps, clean.

### 4.3 Values

As in `AppReg.cs` `Values()`: names and types are UConnectApp's. Slot 2, `AutoStart` 0, label "VP2 Media".
`StartAllowedWhileCarInMotion` is **1**: it can be opened while driving, like the factory Media screen (owner, 2026-12-25).

**A1 result (2026-12-25, DEVICE; readback `20261225-102029-regs`, no VIN in the files).** Only `UConnectApp` is registered.
- **The keys have subkeys:** `HKLM\Applications\UConnectApp` holds no values, only the
  empty subkeys `APP_PROG_ENTRIES` and `APP_USER_ENTRIES`; all manifest values sit in
  `HKLM\Application_Manifests\UConnectApp\APP_MANIFEST`, not directly under the app's key.
- Taken: `AppID` 0, `AppSCPosition` 1, `AppSWI` `a35`. No app is registered in slots 2..5.
- Lengths: `AppSWI` 3, `AppBIPID` 18, `ConflictingApps` 320 bytes, as proposed.
- Labels carry **no phonetics byte**: `AppSCLabel` = `01 63 00 00`; `AppLabel` = `01 63`, `Uconnect LIVE` in UTF-16, `00 00` (docs/25 §4.3
  expects a count byte after the text; our labels follow the live form, without it).
- `RequiredFirmware` is `8.0.44.1`; the others are as proposed (`FGA`, `*`, `*`, `*`).
- `AppMgrSettings.reg` is 0 bytes **on the unit itself** (its own listing says so): the copy did not fail.
- Files are UTF-16 LE without BOM, LF line ends, values newest first. `AppsLUM.reg` has one 77-byte record for `UConnectApp`.
- The live registry equals the files, value by value (A3a, 2026-12-25).

### 4.4 Steps, each with its own go

| Step | Command | Writes | Pass |
|---|---|---|---|
| **A3a** | `python3 tools/vp2app.py read` | nothing | `end rc=0`; live `UConnectApp` has the 28 values of A1; no `VP2Media` anywhere |
| **A3b** | `python3 tools/vp2app.py install`; first `remove` for what the first install left | ours only | `checks passed`, `files copied and compared`, `manifest written and read back: 28 values`, `end rc=0`. `REFUSED` = nothing was changed |
| **A3c** | the restart of §0.3, disclaimer, then `drive wait:6000 key:0A wait:3500 shot` | nothing | the APPS screen shows our shortcut **and** Uconnect LIVE; LIVE opens (touch 130,185; ours is at 265,185) |
| **A4** | touch our shortcut, screenshots, then keys 06 and 05 | the app's own `MediaTrace.txt` | our screen, live; the factory keys leave it; it opens again |
| Undo | `python3 tools/vp2app.py remove`, then the restart | ours only | `removed`, `end rc=0`; APPS as before |

**Any doubt about the APPS menu or LIVE: remove first, analyse later.** A new version of the app: `vp2app.py update` (files only; the app must
not be running).

## 5. Uconnect LIVE no longer starts with the unit (owner's wish; rule 5 lifted by the owner on 2026-12-25; **done and seen on the unit the same day**, docs/03)

**How the unit decides (STATIC, `CVTOAPPMANAGERDRV.DLL`):** at boot AppManager starts every app that has `AutoStart` 1 in its manifest (flag 0x80, `0x1003c098`)
**or** has a key under `HKLM\LUM`, that is, was still running at the last shutdown (`0x1003e2e4`); the list is built at `0x1003dc90`. LIVE has `AutoStart` 1; ours has 0
and still comes back by itself through the second way (seen 2026-12-25: `args=AUTO`), only to be closed 4 s later when LIVE starts.

**The change:** `AutoStart` of `UConnectApp` from 1 to 0, in `\Applications\AppsRegSave_2.reg` (one digit, in place, same length) and live in
`HKLM\Application_Manifests\UConnectApp\APP_MANIFEST`. LIVE stays installed and opens from the APPS menu. The original file goes to the stick first.
- *Expected:* LIVE does not load at start-up, unless it was open when the unit went off. If ours was running then, it is started and nobody closes it.
- *Lost while LIVE is closed:* what runs inside it: NavLink, Efficient Drive, its link to the phone. Before LIVE was installed the unit ran without it.
- *Risk:* it is a file of the factory's, next to our entry. Damaged, both apps would be missing from the APPS menu; radio, media and phone do not
  depend on it (INFERRED). The tool changes one byte, reads the file back, and refuses a file it does not know. Repair: the original from the stick.
- *Rehearsed* (`tools/tests/test_app_reg.py`): off, three restarts, power cut, death between the two writes, back on = the file byte for byte.

**Text approved by the owner (in force: docs/01 rule 5):**

> *Lifted by the owner on 2026-12-25 for the **start of Uconnect LIVE** only: the value `AutoStart` of `UConnectApp` may be set to 0, and back to 1, in
> `HKLM\Application_Manifests\UConnectApp\APP_MANIFEST` and in the file `\Applications\AppsRegSave_2.reg`. No other value and no other character of that file.*

| Step | Command | Pass |
|---|---|---|
| Off | `python3 tools/vp2app.py live-manual` | `AutoStart of UConnectApp 1 -> 0`, `end rc=0` |
| Restart | §0.3, disclaimer, then `drive wait:6000 key:0A wait:3500 shot load:10000` | both icons in APPS; no `UConnectApp.exe` running; LIVE opens by touch |
| Back | `python3 tools/vp2app.py live-auto`, restart | as before |
