# 60 — Radio screen in VP2Media (plan, 2026-12-25)

*Built off-car up to VP2Media 0.11.1; the tuner has never been read on the unit. Owner (2026-12-25): after the Media screen, "start
working on a different screen". Radio is next in docs/57 and its APIs are mapped. It lives in the **same app** as the Media screen (docs/59): the APPS menu has at most four free
shortcut slots (docs/25 §3), and one app that shows Radio or Media by the current entertainment source needs one slot.
Same design system (background variants, tiles, ambient accent, chip, control bar).*

## 1. What exists (off-car)

| Part | Where | State |
|---|---|---|
| Display model: reading → model, IT/EN, RDS PTY names (31 codes, both languages) | `media/core/RadioDisplay.cs` | tests in `media/tests/RadioTests.cs` |
| Station tracker (no stale RDS after a station change) | `media/core/StationTracker.cs` | tests |
| Layout 400×240 | `media/core/RadioLayout.cs` | 52 mock-up screens, night and day, with and without controls (`media/mockup/out/screens/radio_*`, on the `sheet_*` review sheets), 0 overflows |
| Images | `media/mockup/design.py`: station tiles in 9 tints, radio chip icon, seek buttons, message icon | composited like the Media images (placement test) |
| Reader | `src/MediaApp/pending/RadioReader.cs` | **PENDING: in the app only with the build switch `VP2_RADIO`** (docs/59 §7), which the shipped build never sets (IL test). Compiles against the unit's `Continental.Broadcast`; its IL calls only the planned reads; rehearsed against the fake tuner (AM 576 like the unit, FM in three units, tuning, inactive). Presets are read on a band change and every 10 s, not on every poll |
| Choice of screen | `media/core/Engine.cs`, §5 | built (0.9.0), rehearsed and soak-tested |

Screen: a 140 px station tile tinted by the station name with the frequency on it in large type (`102.5 MHz`,
`576 kHz`), band chip with signal bars, the RDS name (or "Nessun nome stazione"), two lines of RadioText, the programme
type in the accent colour, and a control bar with seek buttons and the first four presets of the band (current one
underlined in the accent; empty slots a short dash; "Nessuna preselezione memorizzata" when all are empty, as on the
owner's AM band; a preset name too wide for its 70 px slot shows its frequency instead of being cut). Seek and presets
are built but off (docs/59 §10): seek is drawn grey, taps do nothing. While tuning, three dots move under "Sintonizzazione…". The status screens (radio not
active, waiting, not available) use the shared status design (docs/59 §5, teal/amber tones).

**Long RadioText (VP2Media 0.6.0):** a text longer than its two lines (one under a two-line name) rolls up one line every
3 s, resting 6 s at the start and at the end, then starts again; the new line fades in, the others stay still. A gap in the
RDS data does not restart it, a new text does; line breaks and end marks inside the RadioText become spaces. No sideways
marquee: whether `DrawString` clips on the unit is unknown, it would repaint constantly, and it would keep moving in the
driver's view. A text that fits causes no repaints (test). Mock-ups: `radio_text_*`.

## 2. Unknowns the first radio read settles (docs/57 R1 `radio` + `lists` steps, never run)

- **FM frequency unit:** `RadioDisplay.Frequency` recognises kHz (87500–108000), 10 kHz steps, 100 kHz steps and MHz by
  range, so any of them displays right; the read tells which one it is.
- **Signal scale:** clamped to 0..100 and shown as 0–4 bars; the read gives the real range.
- **Preset order and `Empty`:** assumed slot order, `Empty != 0` or frequency 0 = empty.
- AM has no RDS on this unit (the factory screen shows none).

## 3. No stale station name or text (same rule as the Bluetooth track change, docs/59 §4)

Car radios often keep the previous station's RDS name or RadioText for seconds after tuning. `StationTracker`:
identity = band | frequency; on a change the PS, RadioText and PTY go **on that same poll**; a PS or RadioText equal to
the previous station's is held back for up to 4 s (the decoder still holding old groups), then shown (two transmitters
of one network share a name); nothing from RDS is shown while tuning.

`RadioMotion` (docs/59 §5) keeps the old station's **colour** while tuning and until the new name arrives (at most 4 s after
the tuner stops), shows dots instead of flashing "Nessun nome stazione" for the first 2 s, and fades the new name in.

**Quick changes (0.9.0, the rules of docs/59 §8):** a station left within 4 s, before its name came, may deliver that name to the
next one, so nothing from RDS is trusted for 4 s then; frequencies passed while seeking do not count. The same holds when
the radio comes back on another station than the one we last saw. Limit: opening the app within seconds of a retune.

## 4. Device steps (owner go each; crash lock clear; one new call per run, docs/01 rule 9)

0. Split `svc radio` / `svc lists` into single-call steps first: as written they make eight and five new calls in one run
   (rule 9; docs/61 §2).
1. With the radio on, one call per run in this order: `new AmFmTuner` + `AmFmTunerState`, `GetStationInfo`, `GetSignalInfo`,
   `GetRdsRadioText`, preset list sizes, preset lists; each compared with the factory Radio screen. Rehearsed against the fakes
   (`test_svc_probe.py`).
2. Move `RadioReader.cs` to `src/MediaApp/`, drop the `VP2_RADIO` conditions, add the proven calls to `PROVEN` and let the screen pick
   Radio or Media by the entertainment source (Radio when `TUNER_AM`/`TUNER_FM`).
3. R2 commands (`Seek`, `SetPreset`; `pending/RadioCommands.cs`) only with an owner go per kind, then `ControlsEnabled` for that
   kind. Open: whether `SetPreset(Position, n)` counts from 0.

## 5. One app, two screens (0.9.0)

`MediaEngine` publishes one frame per change: the Radio screen while `CurrentEntertainmentAudioSource` is `TUNER_AM` or
`TUNER_FM`, else the Media screen; other tuners (DAB, satellite) keep the message screen. The tuner is read only while it is the
source, and the media players only while they are, on the same 500 ms poll, so a switch shows within one poll. A failing tuner
says "Radio non disponibile" and does not affect the Media screen. A source that reads `UNKNOWN` for a moment keeps the
screen for 2 s. Both screens share the image budget (docs/59 §8).

**As shipped, without `VP2_RADIO`, nothing changes:** the app says "È attiva la radio" and never touches the tuner. Open for
the car (docs/57 R1): the source once read `USB` while the factory screen showed Radio AM. If that is common, this choice needs
a second sign.
