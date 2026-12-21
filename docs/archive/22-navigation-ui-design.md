# NavLink v1: navigation interface design and mock-ups (Phase S / R2, 2026-12-17)

Off-device mock-ups for a 400 × 240 landscape screen (12.x logical resolution, doc 19 §6). The screen content is produced by the **real portable core** (`DisplayBuilder` + `Layout`, doc 21) as a draw list. An off-device rasteriser (`navlink/mockup/render.js`, headless Chromium) turns it into PNG. Nothing depends on the Continental UI framework; on the unit a thin adapter (not written) would replay the same draw list on `GraphicsContext`.

**Results:** `navlink/mockup/out/`
- `screens/*.png`: 48 screens at exactly 400 × 240 (12 states × English/Italian × day/night)
- `sheet_en_day.png`, `sheet_en_night.png`, `sheet_it_day.png`, `sheet_it_night.png`: review sheets at 2×
- `icons_sheet.png`, `icons/*.png`: the pre-rendered icon set
- `overflow_report.json`: text wider than its box when measured with the real font (empty: 0 overflows)

## 1. Constraints taken from the 12.x platform (doc 19 §6)

| Constraint | Consequence |
|---|---|
| `GraphicsContext`: `FillRectangle`, `DrawLine(s)`, `DrawImage`, `DrawString`, `MeasureString`; no polygons, ellipses or alpha shown | The draw list has only `rect`, `line`, `image`, `text`. Arrows and signs are **pre-rendered PNGs** at final size (no scaling) |
| Fonts: the 12.x GUI enum `FONT_14R…FONT_118R` (24 names read from `GAC_CONTINENTAL.GUI_V1_0_0_0_CNEUTRAL_1.DLL`: 14, 16, …, 52, 60, 62, 76, 118, plus `FONT_24B`) | Layout uses only these names. **Pixel size = the number in the name is an assumption (INFERRED);** the unit's typeface is unknown, so mock-ups use DejaVu Sans Condensed as a stand-in |
| CF 3.5 CPU and redraw cost unknown | No animation; redraw only when the display model changes (at most about 1 Hz) |

## 2. Layout grid (guidance screen)

```
x: 0        20            140 168                                     392 400
y:0 ┌──────────────────────────────────────────────────────────────────────┐
    │          ┌──────────┐     350  m        FONT_76R value + FONT_32R unit │ 10–86
    │          │  arrow   │     ████████░░░░  proximity bar (≤ 200 m only)   │ 98–106
    │          │ 120×120  │     Via Roma      next road, FONT_28R, ≤ 2 lines │ 110–172
    │          └──────────┘                                                  │
    │  (50) limit 44×44       Corso Italia  current road, FONT_18R, 1 line   │ 176–194
196 ├──────────────────────────────────────────────────────────────────────┤
    │ Arrival 17:42   22 min        12 km                         (✓) link 28 │ bar 44 px
240 └──────────────────────────────────────────────────────────────────────┘
```

- **Glance priority:** (1) arrow, (2) distance, (3) next road, (4) ETA and remaining, (5) link state. The arrow and the distance take more than half the screen.
- **Bottom bar:** `Arrival`/`Arrivo` label (FONT_16R), ETA (FONT_30R), remaining time (FONT_26R), remaining distance (FONT_26R, right-aligned, **dropped automatically if it does not fit**), link indicator.
- **Status screens** (no guidance): 96 px icon centred, title FONT_32R (shrinks to FONT_24R before truncating), subtitle FONT_22R, optional stale note, link indicator top-right.
- **Speed:** `spd` is not shown (the car has a speedometer; avoids clutter). The limit sign appears only when `lim` > 0.

## 3. Formatting rules (`DisplayBuilder`)

| Item | Rule | Examples |
|---|---|---|
| Distance to manoeuvre | < 300 m: 10 m steps; < 1 km: 50 m steps; < 10 km: 0.1 km; else whole km. Decimal comma in Italian | 44 → `40 m`, 974 → `950 m`, 975 → `1.0 km` / `1,0 km`, 123 456 → `123 km` |
| Remaining time | rounded minutes, ≥ 60 min as `h mm` | 1 290 s → `22 min`, 7 500 s → `2 h 05 min` |
| ETA | phone-local minutes → `HH:MM`, `+N` for later days | 1 062 → `17:42`, 1 445 → `00:05 +1` |
| Road names | word wrap to 2 lines, then ellipsis; never splits a surrogate pair | `Strada Statale / 36 del Lago di…` |
| Approaching | `dist` ≤ 200 m: distance in the accent colour + proximity bar | 80 m → bar 60 % |

## 4. States

Selection order (first match wins): incompatible → no service → [no data or data expired: disconnected if the link is lost, connecting if no data yet, otherwise data stale] → status from `st`. Guidance stays visible but **dimmed** while data age is 3–10 s or the link is lost with data younger than 10 s.

| # | Mock-up | Trigger | Shown |
|---|---|---|---|
| 01 | Normal navigation | st=1, fresh | arrow, distance, next and current road, ETA, time, distance, green ✓ |
| 02 | Approaching a turn | st=1, dist ≤ 200 m | accent-coloured distance, proximity bar |
| 03 | Recalculating | st=2 | recalculate icon + "Recalculating…" / "Ricalcolo…" |
| 04 | No active route | st=0 | pin + "No active route / Start navigation on the phone" |
| 05 | Phone disconnected | link lost and data > 10 s old (or none) | crossed phone, red ✗, "Reconnecting…" |
| 06 | Navigation data stale | link up, data > 10 s old | amber clock, "Check the navigation app" |
| 07 | Data ageing (extra) | 3–10 s | everything dimmed, amber "No update 5 s" / "Dati di 5 s fa" replaces the remaining values, amber ! |
| 08 | Long road names (extra) | | 2-line wrap with ellipsis, current road ellipsised |
| 09 | Arrived (extra) | st=3 | flag + destination road |
| 10 | Incompatible (extra) | VERSION / wrong `v` | phone + warning, "Update NavLink on the phone" |
| 11 | Connecting (extra) | before the first state | phone + signal, grey ring |
| 12 | No GPS (extra) | st=4 | crossed crosshair, "Waiting for GPS" |

Link indicator (28 px, distinguishable by shape as well as colour): green ✓ ok, amber ! ageing, red ✗ lost, grey ring = not connected or not applicable.

## 5. Day/night and colour

Day: background `#F2F2EE`, text `#101010`, accent `#C86400`. Night: background `#000000`, text `#FFFFFF`, accent `#FFA820`. Dimmed text and icons use pre-rendered grey variants (`_dx`, `_nx`), because no alpha blending is assumed. Theme: `dn` from the phone (1 day, 2 night), or for `auto` the unit-side hint (`DisplayConfig.UnitNightHint`, to be wired to the unit's illumination state; source UNKNOWN).

## 6. Icon set (pre-rendered)

`mockup/icons.py` draws original artwork from simple geometry (no third-party icons): 40 manoeuvre icons (120 px), 8 status icons (96 px), 4 link icons (28 px) and a limit ring (44 px), each manoeuvre/status icon in 4 variants (day, night, day-dim, night-dim). That gives 197 PNGs, about 0.8 MB of PNG in total. The unit would store only the PNGs, keyed by the names in `maneuvers.tsv`.

Known icon limitations (mock-up quality, to refine before any device work): roundabout exits 4–8 share one generic exit direction (the number in the ring carries the meaning); `rb_enter`/`rbcw_enter` are crude; merge icons are generic; no lane guidance (not in v1).

## 7. Italian layout check

All 24 Italian screens were rendered and checked: no overflow against the real font. Two strings were shortened after the first render because they were truncated: "App del telefono non compatibile" became **"App NavLink non compatibile"**, and the stale note "Nessun dato da 5 s" (which lost its number) became **"Dati di 5 s fa"**. A test now fails if any text other than a road name is ellipsised.

## 8. Open questions (need the device, closed)

- Real `FONT_xxR` pixel sizes and typeface; glyph coverage for `’`, `à` and `…`.
- Whether `DrawImage` honours PNG transparency and how fast it is; redraw cost at 1 Hz.
- Physical size and viewing distance of the 5-inch panel (legibility of 16–18 px text while driving).
- How the plugin reacts to Back/knob, and car-in-motion restrictions (doc 18).
