# 58 — Incident 2026-12-25: media probe crash, unit reset, unit off

*Written 2026-12-25, the same night. Owner's instruction: document what crashed the unit and make sure it cannot happen
again. Raw records: `~/research/vp2/readback/20261225-004923-svc/`, `…-005215-drive/`, `…-005436-drive/` and the phone's
logcat. Device log row: [docs/03](03-device-log.md) (2026-12-25, R1b).*

## 1. What happened, in one paragraph

During R1b (track metadata, [docs/57](57-radio-media-screens-plan.md)) our read-only probe `Svc.exe` asked the factory
media SDK for the current playlist **before the SDK had filled it**. The call killed our process on the spot. About two
minutes later, six seconds after the next stick was plugged in, **the whole unit reset**, then **switched itself off**
(key out, so after a cold boot nothing keeps it on). With the unit off, no remote path can wake it; it stays off until
someone switches the radio on in the car.

## 2. Timeline (phone clock, CET; the unit's clock runs about 3 min ahead, the dev box is UTC)

| Time | Event | Source |
|---|---|---|
| 01:49:15 | svc stick (probe + 4 test MP3s) attached; the unit starts playing the MP3s | phone `USB_STATE`, SVC_LOG |
| ≈01:49:37 | `Svc.exe` starts, `wait:25000` | SVC_LOG (unit 02:52:40) |
| ≈01:50:02 | `createInstance(USB, browsing=true)` 239 ms, `GetBrowsingCapabilities` NO_ERROR, `BrowseCurrentPlaylist` NO_ERROR handle 64201, `GetCurrentPlaylistInfo` NO_ERROR **TotalNumberOfResults=0** | SVC_LOG |
| ≈01:50:02 | **`GetCurrentPlaylist` called → process gone.** No further log line, no watchdog line, no `end`; the stick's cmd script went on (`S8_DIR`, `S9_DONE`) | SVC_LOG, S8_DIR |
| 01:51:45 | svc stick detached (`pull`, fixed 150 s wait) | phone `USB_STATE` |
| 01:52:02 | **drive stick attached** (my next step: health check with screenshots) | phone `USB_STATE` |
| **01:52:08–01:52:13** | **USB power lost: whole-unit reset** | phone healthd `st=3`/`st=4` |
| 01:52:14 | unit back; `Drive.exe` runs at uptime 12 s and aborts by its own 3-minute guard | DRIVE_LOG (clock 2014-01-01) |
| **01:54:00** | **USB power lost for good: unit off** (cold boot, key out) | phone healthd, `USB powered: false` |

## 3. Root cause

> **Corrected later the same day, see §8:** the read was fatal because it started at row 0 (rows count from 1), not because the
> list was empty. `NumberOfResults` is the number of stored rows, not an echo; `TotalNumberOfResults` stays 0.

**Primary: a bug in our probe.** `BrowseCurrentPlaylist` only *starts* an asynchronous request. `GetCurrentPlaylistInfo`
returns `NumberOfResults`, which merely echoes the count we asked for (20), and `TotalNumberOfResults`, the real fill
level (0). The probe's readiness test was `NumberOfResults > 0 || TotalNumberOfResults > 0`, so it judged the empty
list ready on the first poll and called `GetCurrentPlaylist`. The managed wrapper then walks a native result pointer
`NumberOfResults` times (`ElementAt<SMetadataItem>` + `Marshal.PtrToStringUni`, seen in the IL). On a list that does
not exist, that reads invalid memory: a native fault, which .NET CF cannot catch, so the process died without a trace.

**Secondary (most likely, not proven): the factory media service was left in a bad state.** Our process was a client
of the native media SDK with an open browse handle (64201) and a browsing player instance. It died without
`NativeCloseHandle` or `NativeDestroyInstance`. The unit's reset came six seconds after the next USB mass-storage
insertion, which the same media service handles. The 24 Dec reset (docs/03) also came during a stick run. The other
reading, a watchdog that fired about two minutes after the crash whatever we did, cannot be ruled out. **Either way, the
chain started with our crash.**

**Why the unit then stayed off:** a reset is a cold boot; with the key out the radio does not stay on after a cold boot
(same as 24 Dec: reset at 16:17, off at 16:19). The 180-minute Radio Off Delay only counts after a user switch-on.

## 4. Contributing factors (what let it get that far)

1. **An untested native call went to the car first.** `GetCurrentPlaylist` had never run anywhere, not even against a
   fake SDK; the readiness logic was written blind.
2. **Several untried native calls in one run.** Browsing capabilities, playlist request, playlist read and album art
   were all new in the same process; the risky read sat in the middle, not last on its own.
3. **The readiness test trusted a field without knowing its meaning.** The IL showed `NumberOfResults` being copied
   back, but nothing said what it meant; the probe treated it as a result count.
4. **No pre-call log line.** The log only said "playlist info after 16 ms"; that the process died *inside*
   `GetCurrentPlaylist` is an inference from the code, not a log line.
5. **The tooling carried on after a silent death.** `vp2shot.py svc` printed the log and returned normally; nothing
   noticed the missing `end fails=` line, and I attached the next stick 17 s after the pull.
6. **Run 1's warning sign was not weighed.** In run 1, `GetAlbumArt` started 20 new requests in 10 s (handle 1…20)
   that were never collected. Those requests were left behind in the media service too.

## 5. What changed so it does not happen again

**Code (2026-12-25, this commit):**
- `src/SvcProbe/Svc.cs`: `GetCurrentPlaylist` only after `TotalNumberOfResults > 0`, and for at most that many items;
  otherwise it is skipped and counted as a fail. **Every call writes a `> name` line before it runs**, so a death
  names its call. Album art: one `GetAlbumArt` request, then `GetAlbumArtData` polling.
- **Crash lock** (`tools/vp2lock.py`, enforced in `vp2stick.py`, so every `vp2shot.py` run goes through it): a probe whose log has no end line
  writes `~/research/vp2/STICK_LOCK.TXT`; **every later attach refuses** while it exists. Only
  `vp2stick.py unlock` clears it, and only after the unit's USB power was seen on for 5 minutes without a break (so a
  pending reset or switch-off shows itself first, with no stick being plugged in).
- **Power check before every attach:** `vp2stick.py attach`/`cycle` refuse when the phone sees no USB power (the unit is
  off: attaching does nothing but leave a stick to run at the next boot).
- **Off-car rehearsal for native calls:** fake `Continental.Media`/`.Audio`/`.Broadcast` assemblies
  (`src/SvcProbe/fake/`) mimic the SDK's asynchronous playlist (empty first, filled after a delay) and *throw* when the
  playlist is read before it is ready. `Svc.exe` runs against them under Mono in `tools/tests/test_svc_probe.py`.

**Rules (docs/01 hard rule 9, docs/56 rule 8):**
- A factory-service call that has never run on the unit goes to the car only after it has run against the fakes
  (rehearsal test green), **one new call per run, last in the step list**.
- A probe that ends without its end line: **stop**. No further stick until `vp2stick.py unlock` has passed; tell the owner.
- Native results are read only after the SDK says they are ready by a field whose meaning is known (here
  `TotalNumberOfResults`), or after the matching event (R1c).
- Requests that create server-side state (`BrowseCurrentPlaylist`, `GetAlbumArt`) are made once per run, not in a loop.

## 6. State now and what is open

- The unit is **off** since 01:54:00 CET; it needs the owner to switch the radio on. Nothing was written to the unit
  (probe, logs and MP3s lived on the stick); the crash lock is set.
- After switch-on: check `USB powered`, screenshots, cold-boot disclaimer (touch 200,150), keys 06/05, then
  `vp2stick.py unlock`.
- Open: whether the reset came from the stale media client or from a time-based watchdog. If it happens again with
  the fixed probe, stop R1b and move to R1c (events) only.

## 8. Correction: what really killed the probe (2026-12-25, after runs 3a and 4a)

Runs 3a and 4a showed `TotalNumberOfResults = 0` for 16 s, and even after the unit's own ready message for our request. So that
field cannot be the ready signal. `ENTMEDIANATIVESDK.DLL` (12.00.24.01, disassembled off-car) says why. STATIC unless marked:

- **Row getter** (`0x100203d0`): pointer = buffer + `Start` × 32 − 32. **Rows count from 1.** `Start = 0` points 32 bytes before the
  buffer. The range check before it (`0x100202e8`) lets 0 through. The managed wrapper then reads string pointers from there: the crash.
- **Info** (`0x100201d0`) copies the buffer's fields. They are cleared when a buffer is freed, and written only when a reply is
  stored (`0x100206f0`). So `NumberOfResults` = **rows stored**, 0 before the reply. The reply came within about 30 ms on the unit
  (DEVICE: 20 already at the first read, in all three runs).
- `TotalNumberOfResults` is what the player sends; for our stick 0 (DEVICE). Its meaning is UNKNOWN; not used any more.
- The ready message's wParam is the request handle (DEVICE: `0xfac9` = 64201).

**Confirmed on the unit the same day (DEVICE):** the read from row 1 returned the four titles without a crash (docs/03). That the reset followed from our crash (§3, secondary) is unchanged.
**Now in the code:** request and read from 1, as many rows as there are tracks; read only when rows are stored and, in `evmeta`, after the
message with our own handle. `pending/MetadataReader.cs` had the same fault (`TrackNo - 1`) and is fixed. The fake SDK had copied our
wrong belief, so its rehearsals could not notice; it now follows the library, and the row 0 read is a test that must die.

## 9. What the playlist request really returns (2026-12-25, STATIC, 12.00.24.01)

`ENTMEDIAAPP.DLL` answers `BrowseCurrentPlaylist` in two ways:

- **USB, as in run 4a** (`BRONPLSCN::createAudioMediaStream`, `0x100aeffc`): **one text per row, the title.** The SDK
  still parses one text per field asked for, so with title, artist and album it reads the last two from the wrong place. That is why
  album repeated the title and artist was the title one byte off. **Ask for the title only.**
- **Bluetooth** (`CUSBThreadSCALI::handleSelectCurAudioListInf`, `0x10090f14`): the texts of the **track that plays now**, from
  `MediaGetCurrentStatus`: title, artist and album (up to 79 characters each), one for each field asked for, **as one row whatever number was asked
  for**. Asking for more rows makes the SDK read past the answer, so **always ask for one**. The old probe asked for as many rows as there are tracks.
  - Only if the phone speaks AVRCP 1.3, 1.4 or 1.5 (`isBtNPL`, `0x1008f680`); otherwise, 1.6 included, the texts are empty.
  - The unit's own "unknown" texts are cleared before sending (`clearUnknownBtMetadata`).
  - After a metadata change (`wmTrackMetadataUpdate`, `0x1008cf04`) the unit sends track and time information again, and no text: the
    title has to be asked for again.
- **No album covers over Bluetooth:** the Bluetooth player has only `CBaseImpl::getAlbumArt … not implemented`, and the media application says the same.

**Confirmed on the unit the same day (DEVICE):** docs/61 §2b runs B1–B3, docs/03. After a skip the unit does send messages (docs/03).
