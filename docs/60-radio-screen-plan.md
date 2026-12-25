# 60 — Radio screen in VP2Media (plan, 2026-12-25)

*Owner (2026-12-25): after the Media screen, "start working on a different screen". Radio is next in docs/57 and its
APIs are mapped. It lives in the **same app** as the Media screen (docs/59): the APPS menu has at most four free
shortcut slots (docs/25 §3), and one app that shows Radio or Media by the current entertainment source needs one slot.
Same design system (background variants, tiles, ambient accent, chip, control bar).*

## 1. What exists (off-car)

| Part | Where | State |
|---|---|---|
| Display model: reading → model, IT/EN, RDS PTY names (31 codes, both languages) | `media/core/RadioDisplay.cs` | tests in `media/tests/RadioTests.cs` |
| Station tracker (no stale RDS after a station change) | `media/core/StationTracker.cs` | tests |
| Layout 400×240 | `media/core/RadioLayout.cs` | 36 mock-up screens, night and day (`media/mockup/out/screens/radio_*`, on the `sheet_*` review sheets), 0 overflows |
| Images | `media/mockup/design.py`: station tiles in 9 tints, radio chip icon, seek buttons, message icon | composited like the Media images (placement test) |
| Reader | `src/MediaApp/pending/RadioReader.cs` | **PENDING: not in the app build.** Compiles against the unit's `Continental.Broadcast`; its IL calls only the planned reads; rehearsed against the fake tuner (AM 576 like the unit, FM in three units, tuning, inactive) |

Screen: a 140 px station tile tinted by the station name with the frequency on it in large type (`102.5 MHz`,
`576 kHz`), band chip with signal bars, the RDS name (or "Nessun nome stazione"), two lines of RadioText, the programme
type in the accent colour, and a control bar with seek buttons and the first four presets of the band (current one
underlined in the accent; empty slots a short dash; "Nessuna preselezione memorizzata" when all are empty, as on the
owner's AM band; a preset name too wide for its 70 px slot shows its frequency instead of being cut). Seek and presets
are drawn disabled until R2. While tuning, three dots move under "Sintonizzazione…". The status screens (radio not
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

## 4. Device steps (owner go each; crash lock clear; one new call per run, docs/01 rule 9)

0. Split `svc radio` / `svc lists` into single-call steps first: as written they make eight and five new calls in one run
   (rule 9; docs/61 §2).
1. With the radio on: `vp2shot.py svc audio radio` (station, signal, RT, preset sizes), compared with the factory Radio
   screen; then `svc lists` (presets). Rehearsed already against the fakes (`test_svc_probe.py`).
2. Move `RadioReader.cs` into the app build, extend the IL allowlist with the proven calls, pass every
   model through `RadioMotion.Apply`, and let the screen pick
   Radio or Media by the entertainment source (Radio when `TUNER_AM`/`TUNER_FM`).
3. R2 commands (`Seek`, `SetPreset`) only with an owner go per command kind, then enable the bar.
