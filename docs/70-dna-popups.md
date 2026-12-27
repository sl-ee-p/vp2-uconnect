# 70 — Our own pop-ups for the DNA switch

*2026-12-27. Owner: "Start working on cool popups that have animation which make sense with their purpose. Make the animation really cool and Alfa inspired"; after the first films: "I want the animations to look even better, when done upload
everything to the unit". Only the DNA modes for now. **State: second version, rendered in 3D, in VP2Drive 0.8.0; installed on the unit since 2026-12-27; played there with simulated values. Not yet seen with the real switch.***

## 1. What they show

Each one shows what the driver sees in that mode, 2.6–2.9 s, the whole screen. The name of the mode as the car writes it, so there is nothing to translate.

| Mode | Scene | |
|---|---|---|
| **Dynamic** | The rev counter ("giri", chrome lip, turned metal, carbon around it). The eye starts close to the needle and is thrown back with it; a ring of light fills up behind it; it hits the red, sparks fly, the name shoots in; **then the engine stays on its limiter**: the needle is thrown back again and again | [film](assets/dna-dynamic.gif) |
| **Natural** | A pass in the mountains at blue hour. A car climbs the hairpins, red lights in front, a golden trail behind; the peaks take the first light; **then the sun comes out over the pass** where the road ends | [film](assets/dna-natural.gif) |
| **All Weather** | The windscreen full of snow, the headlights shining through it. One stroke of the wiper lays a winter road and the name free: two tracks, snow poles, firs, the red bonnet; **the snow keeps flying at the glass** | [film](assets/dna-weather.gif) |

At the end the picture falls out of the screen and the page behind it is back. A touch ends it at once. The films run at real speed, over the DRIVE screen. [Sheet](assets/dna-pictures.png). The first version (drawn in 2D) is in the history (`45b0463`).

## 2. How they are made (off-car)

- **`media/dna/studio/`: three scenes built from code** for Blender 4.5 (Cycles): `dynamic.py`, `natural.py`, `weather.py`, what they share in `studio.py`. No .blend files. `media/dna/build.sh --render` makes everything again, about an hour.
- **Movement at ten pictures a second** looks smooth because each one is exposed like a photograph: the shutter is open for most of the time a picture stands, and its last moments count for more, like a flash at the end of a long exposure.
  A fast needle is sharp and has a trail. The wiper's shutter is short, or its blade could not be seen.
- **A quick look:** `studio/SCENE.py -- OUT --only 3,8 --size 0.5 --samples 24` takes some 15 s a picture; the full quality 1 to 2 minutes.
- `finish.py` makes the pictures of the rendered light: glow of the lens, the rays of the sun, a film's colours, then the screen's 65,536 colours with a fine pattern against bands.
- Letters: Exo 2 (SIL Open Font License), only as pictures. No Alfa Romeo badge or lettering in them: the repo is public.

## 3. How they are played (`media/core/DnaPopup.cs`, tests `media/tests/DnaTests.cs`)

- **Ready-made pictures,** because the unit paints at most about ten a second (docs/64) and can draw only rectangles, lines, text and images. Which stands when: `media/dna/frames.json`, from it `media/core/DnaFilms.cs`.
- **Patches:** a picture is a whole screen, or one or two parts that lie on another picture. In All Weather each step of the wiper is such a part (`studio/strips.py` works out their places), in Dynamic the sparks; all three endings (limiter, sunrise,
  falling snow) are 3 to 5 patches, so the picture never stands still. What a patch covers is not painted again (`Canvas.Paint`).
- **The unit has room for 1.3 million pixels (DEVICE, 2026-12-27), for all our apps together.** When MEDIA or LIVE draws, DRIVE's pictures are gone; Radio and Phone leave them (STATIC, docs/33 §2). DRIVE sends them again whenever it comes up, so nothing is to be done. It keeps 5 MB and counts **four** bytes a pixel, not two as inferred before: that is 13.6 whole screens. Seen when 24 images were sent ahead and all whole pictures of Dynamic had been thrown
  out again before it played. Dynamic and All Weather together with the page need 1.26 million, Natural with the page 1.17.
- It gets the mode as often as it is read, starts a pop-up only when the mode changes (not when the app starts, not after a gap, not for a turn that happened while another app was in front, not in the first seconds before the pictures are read), follows
  the clock (a slow paint skips pictures), and ends by itself or at a touch.
- **Images are sent ahead,** because sending a whole screen costs about 0.1 s, as long as its picture stands. They are read from the flash when DRIVE first comes up (8.5 s, on a thread of its own), then sent a few every 0.35 s inside a repaint of a corner that the page
  then covers. **In Natural those of the other two modes, in these the ones of Natural:** the switch goes back to Natural in between (INFERRED). Straight from one to the other the film plays with fewer pictures.
- **DRIVE reads signal 130** with the others, only while it is in front; every change goes to its trace (`dna Natural -> Dynamic (2)`), and after each pop-up a line says how many pictures were painted, how long the slowest took and how many
  images had to be sent meanwhile.
- **Measured on the unit** (stick test, simulated car, 2026-12-27): Dynamic 24 of 24 pictures, Natural 18 of 18, All Weather 27 of 28; slowest repaint 127–161 ms; nothing sent while they played. Ready about 14 s after DRIVE has come up, 7–9 s after a turn of the switch.
- **A trap:** the unit's framework cannot fill an array of enum values (`new DnaMode[] { ... }` with three or more: `ArgumentException` in `RuntimeHelpers.InitializeArray`); Mono can. The first stick test died of it. A test now looks for such arrays in the compiled app.

## 4. Found on the way: transparency should be possible (STATIC)

The framework sends images in two ways (`Continental.GUI`, `ImageResource`):

- made from a `Bitmap`, as our apps do: sent as `APP_IMG_BUFFER_BGRX`, **transparency thrown away**. That is why ours are all opaque.
- made by `ImageLoader.LoadImageFromStream`: sent as `APP_IMG_BUFFER_BGRA`, and the HMI switches blending on for the texture (`0x1012ec00`, `0x1012ed0c`).

Never looked at on the unit: the benchmark of 25 December timed the second way with opaque images only. Not needed for the pop-ups as they are.

## 5. Next

| Step | What | Needs |
|---|---|---|
| ~~P2~~ | The owner has seen the first films and wanted them better | done 2026-12-27: second version |
| P3 | Into DRIVE (0.8.0), stick test with the simulated car, install | **done 2026-12-27**: three stick tests, installed, restarted (docs/03) |
| P1 | **Does the unit's signal 130 follow the switch?** It has been 0 in every recording (docs/67 §1). With 0.8.0 on the unit: DRIVE in front, key on, turn the switch; `vp2app.py --drive read` shows what it saw. If nothing comes: record all signals while it is turned, `tools/vp2shot.py car net rec:90:500:$ALL` (go given 2026-12-27) | owner in the car |
| P4 | Into MEDIA: the first time that app reads the car. After P1, so that it is known to work | owner's word |
| P5 | Switch the factory's pop-up off in the unit's settings, or it probably stands in front of ours (the factory's loading pop-up does, docs/64 §4.1) | owner |

**Not verified:** the real switch; colours in daylight and while driving; how the factory's pop-up and ours get along; whether the switch really goes back to Natural between the other two. If 130 stays 0: the second way in docs/67 §1.
