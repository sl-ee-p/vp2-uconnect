# 70 — Our own pop-ups for the DNA switch

*2026-12-27, off-car. Owner: "Start working on cool popups that have animation which make sense with their purpose. Make the animation really cool and Alfa inspired." Only the DNA modes for now. **State: drawn, animated and played off-car by the
code that will play them on the unit; not in an app yet, nothing has run on the unit.***

## 1. What they show

Each one shows what the driver sees in that mode, about 2.5 s, the whole screen. The name of the mode as the car writes it, so there is nothing to translate.

| Mode | Scene | |
|---|---|---|
| **Dynamic** | The rev counter ("giri", hooded, chrome ring) in front of the bonnet with its two creases: the needle is thrown into the red, sparks, the picture takes the blow, the name comes in at speed; then the needle falls back | [film](assets/dna-dynamic.gif) |
| **Natural** | A winding road at blue hour: two tail lights draw their trail along it, its edges light up, it dawns behind the pass, the name settles | [film](assets/dna-natural.gif) |
| **All Weather** | The windscreen full of snow: one stroke of the wiper lays the road and the name free. Two tracks in the snow, snow poles, the bonnet's creases in cold light; it goes on snowing | [film](assets/dna-weather.gif) |

The films run at real speed, over the DRIVE screen. All 31 pictures: [sheet](assets/dna-pictures.png).

## 2. How it works, and why so

- **Ready-made pictures.** The unit paints at most about ten pictures a second (docs/64) and can draw rectangles, lines, text and images. So every picture is made off-car (`media/dna/scenes.js`, `render.js`, times in `frames.json`) and shipped.
- **Movement at ten pictures a second** looks smooth because each one is exposed like a photograph: 24–72 moments averaged, the last one brighter, like a flash at the end of a long exposure. Then it is brought to the screen's 65,536 colours
  with a fine pattern, against bands in the glows.
- **The player** is `media/core/DnaPopup.cs`, for both apps: it gets the mode as often as it is read, starts a pop-up only when the mode changes (not when the app starts, not after a gap in the readings), follows the clock (a slow paint skips
  pictures), and ends by itself or at a touch. Tests: `media/tests/DnaTests.cs`.
- **Images have to be sent ahead.** Sending one whole screen costs 129–148 ms (DEVICE, docs/64), longer than most pictures stand. `Ahead()` names those of the two modes that are not on: at most 21, 4.0 MB at two bytes a pixel. The unit keeps 50 images
  and 5 MB for an app. Two bytes a pixel is INFERRED: the unit makes 16-bit textures of what an app sends (`HS_VP2HMI.DLL` `0x1012ead8`).
- **Whole screen,** because it then needs no transparency, and because a pop-up over a factory screen would have to be one anyway (docs/67 §1).

`media/dna/build.sh` makes the films, `--frames` also the pictures. Letters: Exo 2 (SIL Open Font License), only as pictures.

## 3. Found on the way: transparency should be possible (STATIC)

The framework sends images in two ways (`Continental.GUI`, `ImageResource`):

- made from a `Bitmap`, as our apps do: sent as `APP_IMG_BUFFER_BGRX`, **transparency thrown away**. That is why ours are all opaque.
- made by `ImageLoader.LoadImageFromStream`: sent as `APP_IMG_BUFFER_BGRA`, and the HMI switches blending on for the texture (`0x1012ec00`, `0x1012ed0c`).

Never looked at on the unit: the benchmark of 25 December timed the second way with opaque images only. If it works, a pop-up can float over the live screen with soft edges. Needs one stick run and a go.

## 4. Next

| Step | What | Needs |
|---|---|---|
| P1 | **Does an app see the mode?** Key on, engine off or running: `tools/vp2shot.py car net rec:90:500:$ALL` (all 358 signals, docs/66). The owner turns the switch: 15 s as it is, Dynamic 15 s, Natural 15 s, All Weather 15 s, Natural. Signal 130 has been 0 in every recording (docs/67 §1); with all signals recorded, another one that follows the switch shows too | **go given 2026-12-27**, owner in the car |
| P2 | The owner has seen the films and likes them, or says what to change | owner |
| P3 | Into DRIVE: read 130, send the images in quiet moments, play. First as a stick test with the simulated car: how many pictures a second does the unit manage? | go |
| P4 | Into MEDIA: the first time that app reads the car; one new call | go |
| P5 | Switch the factory's pop-up off in the unit's settings, or it probably stands in front of ours (the factory's loading pop-up does, docs/64 §4.1) | owner |

**Not verified:** everything on the unit: speed, colours in daylight, whether the memory suffices, how the factory's pop-up and ours get along. If 130 stays 0: the second way in docs/67 §1.
