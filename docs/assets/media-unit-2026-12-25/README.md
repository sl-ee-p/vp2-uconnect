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
| `ours-bluetooth-title`, `-title-fading-in`, `-after-skip` | VP2Media 0.12.0, night theme, Bluetooth with title, artist and album |
| `cofano-bluetooth-title`, `-fading-in`, `cofano-reading` | VP2Media 0.13.0, the owner's design |

Not captured on the unit yet: covers (USB only: **Bluetooth has none**), Radio. As mock-ups:
[Italian day](../../../media/mockup/out/sheet_it_day.png), [Italian night](../../../media/mockup/out/sheet_it_night.png); all of it in motion:
`media/demo/vp2media-demo.html`.

## For a new design

- Canvas 400 × 240, 16-bit colour (RGB565): soft gradients can show steps.
- No transparency at run time: every image is opaque and cut from the background it sits on. Text, lines and filled rectangles are drawn live.
- The unit's own font, at fixed sizes (16, 18, 20, 24, 30 px and others). It is **narrower than the mock-ups assume**.
- **Bluetooth is the main source** (owner): title, artist, album, time and play state. No cover, no track number, no shuffle or repeat.
- A repaint always redraws the whole screen, 20–30 ms when opened from the menu (the first one about 0.7 s): 2 a second is fine, smooth animation is not possible.
- Colours come from `media/mockup/design.py` and `media/core/Palette.cs`, positions from `media/core/MediaLayout.cs`.

## Seen on these pictures

- Centred text sits too far left, by up to 26 px ("Nessun file multimediale" is centred on x = 174 instead of 200), because its width is
  estimated too large. The width table can now be corrected from these pictures; "Nessun file multimediale trovato" may then fit on one line.
