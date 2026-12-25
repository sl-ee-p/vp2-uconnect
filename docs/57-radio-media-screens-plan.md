# 57 — Own Radio and Media screens (plan, 2026-12-24)

*Owner's choice on 2026-12-24: improve the unit's UI, starting with our own Radio and Media screens. This is the
"M2b factory services" track of [HANDOFF](../HANDOFF.md), now concrete. Static background: [34](34-factory-api-and-hidden-capabilities.md),
[37](37-ui-revamp-feasibility.md), [38](38-factory-service-integration.md), [39](39-custom-ui-architecture-options.md).*

## 0. Priority (owner, 2026-12-24)

**The Media screen is the absolute priority** (the owner's most used screen). Radio and every other screen wait until the
owner says otherwise. So every phase below runs for **Media (USB and Bluetooth) plus the Audio source/state reads only**;
the radio parts (`radio`, `lists` steps, `HelloRadio` radio view, tuner commands) are deferred. The first plugin is a
**Media-only** screen.

Media order: R1 `audio media:USB_MTP_IPOD media:BT_MEDIA` → R1b track metadata (title/artist/album via
`createInstance(type, true)` + `BrowseMetaData`/`GetMetaData`) and cover art (`GetAlbumArt*`) → R1c `WM_MEDIA` /
`WM_AUDIO` events → R2 `SetDeckStatus` PLAY/PAUSE and `SetTrackPosition` NEXT/PREVIOUS (owner go per kind) → R3 Media
plugin → R4 polish.

**Host decision (owner, 2026-12-25):** the Media screen is a **standalone full-screen app** in the factory APPS menu, not a
LIVE plugin: plan and device steps in [docs/59](59-media-app-plan.md). This doc stays the plan for the data side
(R1–R2); "R3 screens" below is now docs/59.

## 1. Goal and limits

Our own 400×240 Radio and Media screens in a LIVE plugin (option C of docs/39): station name, frequency, RDS text, signal,
presets and seek; track title/artist/album, time bar, cover art and play/pause/next. **The factory screens stay** and
remain one bezel key away (RADIO `05`, MEDIA `06`). Not possible (no API, docs/38): EQ/balance/fader/loudness, display
brightness. Volume and mute are not touched by our screens.

Hard rules: none is affected by **reads** (no CAN, no vehicle data, no diagnostics; tuner/media are entertainment
services). Writes to the unit's files stay in our own `PLUG_Hello*` folders. **Tuner and media commands** (seek, preset,
play/pause, next) change what the car plays: each kind needs its own owner go before its first use, and in our UI they
run only on an explicit tap.

## 2. What the firmware says (R0, done 2026-12-24, off-car)

- Reference assemblies taken from the 12.00.24.01 package (`NAND Flash\WINDOWS`, kept in `~/research/vp2/phaseZ/refs/`):
  `Continental.Broadcast`, `.Media`, `.Audio`, `.Communication.SDKcvtoApp`, `.Configuration`, `.Lifecycle`.
- The managed classes are thin: `AmFmTuner`'s constructor is empty; each read allocates a buffer, calls one export of
  `AmFm_Skd_API.dll` and copies the struct back. `MediaPlayer.createInstance(MediaType, IsBrowsingRequested)` calls
  `entMediaNativeSDK.dll` `NativeCreateInstance`; the finalizer calls `NativeDestroyInstance`. **Any side effect lives in the
  native DLLs** (a new ACS client beside the factory HMI), which only the unit can show.
- APIs used (exact signatures from the assemblies):
  - Radio `IAmFmTuner`: `GetStationInfo(ref AmFmStationInfo)` {PsName, PsNameType, TpInfo, Waveband, ProgramID, Frequency,
    Pty}, `GetSignalInfo` {SignalStrength, Quality}, `GetRdsRadioText(ref string)`, `GetRdsDateTime`, `AmFmTunerState`
    {Tuning, Tuned}, `Get{Am,Fm}PresetListSize/List`, `GetFmStationListSize/List`; commands `Seek(SeekUp|SeekDown)`,
    `SetPreset(Next|Previous|Position, n)`, `SetFrequency`, `SetWaveband`; events `RegisterAmFmClient(hWnd)` → `WM_BC_AMFM`.
  - Media `IMediaPlayer` (`MediaType` CD, USB_MTP_IPOD, USB_MTP_IPOD_2, ANALOGUE, BT_MEDIA, …): `GetDeviceInfo`,
    `GetDeckStatus`, `GetTrackInformation` {CurrentNumberOfTracks, CurrentRelativeTrackPosition}, `GetTimeInformation`,
    `GetTimePosition`, `GetAlbumArt/GetAlbumArtData`; metadata through `GetBrowsingControl()` → `BrowseMetaData` /
    `GetMetaData` {TitleName, ArtistName, AlbumName, …} (needs `IsBrowsingRequested = true`); commands `SetDeckStatus`,
    `SetTrackPosition(NEXT|PREVIOUS|EXPLICIT)`.
  - Audio `IAudio` (`AudioCoreFactory.getAudioCoreInterface()`): `CurrentEntertainmentAudioSource` (…TUNER_AM, TUNER_FM,
    USB, BT…), `CurrentEntertainmentSourceState`, `CurrentVolume`, `CurrentMuteState`, `GetEntertainmentSourceAvailability`.
    The source and mute reads have shipped callers (UConnectApp); the volume read has none.

## 3. Phases

| Phase | What | Where | Pass | Needs |
|---|---|---|---|---|
| **R1 reads** | `src/SvcProbe/Svc.exe` from the stick (`vp2shot.py svc STEP…`): `audio`, `radio`, `media:USB`, `media:BT`, each call timed and logged with every struct field; repeated polls; a `shot` before and after; RADIO/MEDIA keys still work afterwards | stick EXE (own process: its native clients end when it exits; no install, no restart) | Values match the factory screen (e.g. AM 576 kHz), no hang, no change on the factory screens or sound, factory keys still work | owner go (first contact with factory services) |
| R1b metadata | `createInstance(…, true)` + `BrowseMetaData`/`GetMetaData` for the current track, `GetAlbumArt` | stick EXE | title/artist/album match the Media screen; how long cover art takes | after R1 |
| R1c events | `Register*Client(hWnd)` with our own message window; log `WM_BC_AMFM`, `WM_MEDIA`, `WM_AUDIO` while the owner's source changes (keys `05`/`06`) | stick EXE | events arrive; no effect on the factory HMI | after R1 |
| R2 commands | one kind at a time: `Seek`, `SetPreset(Position)`, then `SetDeckStatus` PLAY/PAUSE, `SetTrackPosition` NEXT; verified on screenshots and the station/track reads. Sound: the owner, or the Redmi's microphone in the car (to be tried) | stick EXE | the factory screen shows the same change as when the user does it | **owner go per command kind** |
| R3 screens | `HelloRadio` plugin (`PLUG_HelloRadio_v…`): one tile; shows Radio or Media by the current entertainment source; reads by polling (or events if R1c passes) on a guarded worker, commands only on taps; Italian/English strings, night theme first | plugin | screens show live data on the car; factory screens unaffected | after R1–R2 |
| R4 polish | cover art, preset grid, day theme, transitions; later a 1-tap APPS shortcut (needs a hard-rule decision, docs/39 §2) | plugin | owner's judgement | — |

**R1 status (2026-12-24):** `Svc.exe` built and checked off-car: its compiled IL calls only `Get*`/`get_*` members, `MediaPlayer.createInstance(type, false)` and the empty `AmFmTuner` constructor (no `Set*`, `Seek`, `Register*`, browsing). Check again after every change (`monodis` with the three reference assemblies next to the EXE).

**R1 result (2026-12-25, owner's go; [docs/03](03-device-log.md)): PASS for Audio + Media, no side effect seen.** All reads
0–123 ms, no hang; factory Radio, MEDIA (06) and RADIO (05) normal afterwards, no restart. The reads match the factory Media
screen (USB, not playing, no file found, 0 tracks, time 0). Lessons for R1b and the plugin:
- **The probe stick itself is the USB media device** (`MSD`, no audio files), and its attach makes USB the entertainment
  source. So R1b needs a real track playing: either a few test audio files on the stick image (the unit may start playing
  them on attach: owner decision) or a phone streaming over BT (BT player read `LOAD_CONNECT`, nothing streaming).
- `CurrentEntertainmentAudioSource` read `USB` while the screenshots before and after showed Radio AM; which one is true at
  a given moment is for R1c (events) to settle. The plugin must not trust one read.
- .NET CF: no array initializers for enum arrays (`RuntimeHelpers.InitializeArray` → `ArgumentException`); fill element by
  element.

**R1b status (2026-12-25, owner chose test files on the stick; [docs/03](03-device-log.md)): partly done, ended in a
unit reset.** Learned:
- With `tools/make_test_music.py` tracks on the stick (`vp2shot.py svc … --music`) the unit plays them at once; deck,
  track count/number, total time and time position all read correctly (position advances in real time).
- **Browsing needs the first `createInstance` of that type in the process to ask for it**: the native SDK reuses the
  instance (1 ms) and ignores a later `true`. In the plugin: create the browsing player first, once.
- Browsing in a fresh process: capabilities Title/Artist/Album/File, `BrowseCurrentPlaylist` gives a handle, but the
  list is filled **asynchronously** (`TotalNumberOfResults=0` right after; `NumberOfResults` only echoes the request).
- **`GetCurrentPlaylist` on a list that is not ready kills the calling process at once**, and the unit **reset ~2 min
  later** (at the next USB insertion), then switched off (key out). Treat every native browse call as able to crash
  the caller; never in the HMI's plugin process until proven in a stick EXE. A plugin needs its own guard against this.
- `GetAlbumArt(ref h)`: each call makes a new request (h = 1, 2, 3 …) and returned `DATA_PENDING` for 10 s; probably
  answered by a `WM_MEDIA` message (R1c). Now: one request, then poll `GetAlbumArtData` (not run).
- Incident write-up and the guards added: [docs/58](58-incident-2026-12-25-media-probe-reset.md) (hard rule 9 in docs/01).
- Next R1b run (owner go needed, after the unit is back on): `wait:25000 meta:USB_MTP_IPOD` alone, with the fixed probe
  (polls `GetCurrentPlaylistInfo` up to 15 s for `TotalNumberOfResults > 0`, skips `GetCurrentPlaylist` otherwise).
  If the list never fills by polling, it needs R1c's message window first.

> **Correction (2026-12-25, [58](58-incident-2026-12-25-media-probe-reset.md) §8):** where this doc says that `NumberOfResults` echoes the
> request and `TotalNumberOfResults` tells when the list is ready, it is the other way round; and rows count from 1.

**R1c status (2026-12-25, off-car only):** the SDK confirms the asynchronous model: `WM_MEDIA_BROWSE_CURRENT_PLAYLIST`
(0x812) and `WM_MEDIA_CTRL_ALBUM_ART` (0x80E) exist beside the `WM_MEDIA_CTRL_*` state messages (0x800–0x81A) and
`WM_AUDIO_*` (0x750–0x757); clients register with `IMediaPlayer.RegisterMediaPlayerClient(hWnd)` /
`IAudio.RegisterAudioClient(hWnd)`. `Svc.exe` has a `listen:audio:S` / `listen:TYPE:S` step: a hidden 1×1 popup window
of our own (window calls as in Tap.exe, VERIFIED 2026-12-24; the hidden variant is new), one registration, every SDK
message logged by name with wParam/lParam and whether it was sent or posted, unregister in `finally`, at most 60 s.
Rehearsed against the fakes (`test_svc_probe.py`: notifications logged, unregister always last, `meta` works after a
media `listen` in the same process). What the unit actually sends, and when, is unknown until it runs.

*(Exact commands, pass and abort criteria: [docs/61](61-car-session-checklist.md); there runs 3 and 4 are split so that each
makes one new call.)*

**Car order once the unit is back on and unlocked (owner go for each; one new call per run, docs/01 rule 9):**

| Run | Steps | New on the unit | Pass |
|---|---|---|---|
| 1 | `svc listen:audio:20` | `RegisterAudioClient` + window | messages logged or none; `end` line; unit fine for 3 min |
| 2 | `svc wait:20000 listen:USB_MTP_IPOD:20 --music` | `RegisterMediaPlayerClient` | `WM_MEDIA_CTRL_TIME_POSITION` while the MP3 plays |
| 3 | `svc wait:25000 meta:USB_MTP_IPOD --music` | `GetCurrentPlaylist` (fixed) | 4 titles "Prova …", cover bytes |
| 4 | `svc wait:25000 evmeta:USB_MTP_IPOD:30 --music` (waits for 0x812 / 0x80E instead of polling; written and rehearsed 2026-12-25, to be reviewed after run 2) | — | as run 3, no polling |

**R2 status (2026-12-25): media commands proven on the unit** ([03](03-device-log.md)): pause, play, next, previous and Bluetooth as the source, each in
its own run with `vp2shot.py act` (`src/ActProbe/Act.cs`; the tool allows one new command per run, as the last one). `Svc.exe` stays read-only. In
the app since 0.14.0. Radio commands: not tried.

**App side of run 4 (2026-12-25, off-car only):** the event-driven path is written and rehearsed in the app behind
`VP2_EVENTS` (docs/59 §7): late, doubled, reordered and lost messages. In the app since 0.12.0.

**Effort:** R1–R2 high (unknown factory behaviour, careful device work); R3 medium; R4 low–medium.

## 4. Risks and fallbacks

- A native client beside the factory HMI could disturb it (wrong screen, lost audio, an `entRadio`/`entMedia` restart). R1
  runs in its own process with the watchdog; a remote restart (`vp2shot.py drive restart …`) is the fallback, already
  proven. Never two probes at once.
- Reads may fail while another source plays (tuner reads while on BT): R1 records that per source; the UI falls back to
  "open the factory screen" for what it cannot show.
- AVRCP metadata over BT may be missing (phone-dependent): the Media screen then shows only play state and time.
- No DAB on this unit (HardwareVariantInfo); DAB/SDARS assemblies are not used.
