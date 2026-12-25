# Screens captured from the unit, 2026-12-25

True pixels of the display's frame buffer, 400 × 240. Start with [overview.png](overview.png).

| File | Screen |
|---|---|
| `ours-usb-0m06` … `0m40` | VP2Media 0.11.9, day theme, USB track without a title, at four positions |
| `ours-no-files`, `ours-radio-active` | VP2Media status screens |
| `factory-media-no-files`, `factory-radio`, `factory-apps`, `factory-settings` | factory screens, for comparison |
| `factory-apps-with-ours` | the factory APPS menu with our tile |
| `ours-from-apps-usb`, `ours-from-apps-radio-active` | VP2Media 0.11.10 opened from that menu |
| `factory-closing-app` | what the unit shows while it closes LIVE for our app, or the other way round |

Not captured on the unit yet: our night theme, titles, covers, Bluetooth, Radio. As mock-ups:
[Italian day](../../../media/mockup/out/sheet_it_day.png), [Italian night](../../../media/mockup/out/sheet_it_night.png); all of it in motion:
`media/demo/vp2media-demo.html`.

## For a new design

- Canvas 400 × 240, 16-bit colour (RGB565): soft gradients can show steps.
- No transparency at run time: every image is opaque and cut from the background it sits on. Text, lines and filled rectangles are drawn live.
- The unit's own font, at fixed sizes (16, 18, 20, 24, 30 px and others). It is **narrower than the mock-ups assume**.
- A repaint always redraws the whole screen, about 100 ms: 2 a second is fine, smooth animation is not possible.
- Colours come from `media/mockup/design.py` and `media/core/Palette.cs`, positions from `media/core/MediaLayout.cs`.

## Seen on these pictures

- Centred text sits too far left, by up to 26 px ("Nessun file multimediale" is centred on x = 174 instead of 200), because its width is
  estimated too large. The width table can now be corrected from these pictures; "Nessun file multimediale trovato" may then fit on one line.
