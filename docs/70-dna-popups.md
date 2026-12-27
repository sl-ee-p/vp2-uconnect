# 70 — Our own pop-ups: the DNA switch, a warm engine, a hot turbo

*2026-12-27. Owner: "Start working on cool popups that have animation which make sense with their purpose. Make the animation really cool and Alfa inspired"; after the first films: "I want the animations to look even better, when done upload
everything to the unit". **State: the DNA pop-ups are in VP2Drive 0.8.0 on the unit and play with the real switch (OWNER, 2026-12-27). On the unit since the same evening, played there with made-up values: the same in MEDIA (0.21.0), and two new ones for the engine in DRIVE (0.9.0), §6.***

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
- **The same player in both apps since 0.9.0 / 0.21.0** (`src/Common/PopupPlayer.cs`, `FilmImages.cs`; plan of what is sent when: `media/core/SendAhead.cs`). The framework learns from the HMI which images it has thrown out (`ImageResource`, STATIC); our app cannot ask, so it
  keeps the same account itself (50 images, 5 MB, the one not drawn for the longest time goes). When the page needs a new image and one of the pop-up's is gone, those that are left are drawn once more before the missing one is sent, so that the page's old images go and
  not the pop-up's. **Before, that was not looked after: turning a page in DRIVE could cost a picture of the next pop-up.** Simulated: half an hour of music in MEDIA, 23 turns of the switch, nothing sent while a pop-up played.
- **In MEDIA** the pictures are read once the unit has run for 90 s and the app has been on the screen for 4 s, sent again from 1 s after a pop-up on, and never while a song is changing or a finger is on a button. A touch ends the pop-up and presses no button.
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
| ~~P1~~ | **Yes (DEVICE, 2026-12-27):** the trace says `dna Natural -> AllWeather (3)`, `Dynamic (2)`. 0.14 s later the factory's pop-up took the screen for 5 s, and ours stopped with it. *Before:* **does the unit's signal 130 follow the switch?** It has been 0 in every recording (docs/67 §1). With 0.8.0 on the unit: DRIVE in front, key on, turn the switch; `vp2app.py --drive read` shows what it saw. If nothing comes: record all signals while it is turned, `tools/vp2shot.py car net rec:90:500:$ALL` (go given 2026-12-27) | owner in the car |
| ~~P4~~ | Into MEDIA (0.21.0) | **done 2026-12-27:** stick test, installed; **plays with the real switch** (OWNER; log: 6 films, slowest picture 181–233 ms, 4 to 11 images sent while one played, because the switch was turned before all were ready) |
| P6 | The two pop-ups of the engine (§6, DRIVE 0.9.0) | **installed 2026-12-27** after a stick test. **"Motore in temperatura" came on the drive of that night** (OWNER and log: 15 pictures, slowest 160 ms). Still to be seen: a real hot turbo (the average reached 0.40 bar, 0.45 is the limit) |
| ~~P5~~ | The factory's pop-up stands in front of ours, so it has to be off | **done by the owner, 2026-12-27: "now custom popups work"** (**Impostazioni, at the bottom of the list: "Messaggi DNA" → off**, OWNER). Without ours in MEDIA there is now none at all outside DRIVE |

## 6. The engine's pop-ups (owner, 2026-12-27: "Ok do 1,2,3,4"; DRIVE 0.9.0, on the unit since 2026-12-27)

| | When | Scene | |
|---|---|---|---|
| **Motore in temperatura** | The coolant reaches 80 °C after a start below 60 °C; once | The coolant gauge under ice. The needle breaks loose, the ice melts away from it, drops run down the glass, the light turns from blue to red | [film](assets/ev-warm.gif) |
| **Fai raffreddare il turbo**, with the seconds; then **Ora puoi spegnere** | Lever in P, engine running, turbo hot | The turbocharger. Its wheel turns, the housing behind it pales from orange to dark iron while the seconds run | [film](assets/ev-turbo.gif) (6 s; really 24 to 60) |

- **They only come while DRIVE is on the screen,** and wait for a DNA pop-up that plays; the DNA switch comes first. A touch ends them, the turbo's then stays away until the next stop.
- **"Hot" is our estimate (INFERRED), no signal says it:** the average turbo pressure of about the last minute. From 0.45 bar on it counts as hot, down to 0.30 bar as cool; the seconds are how long that takes at idle, 60 at most (`media/drive/core/TurboHeat.cs`). On the ordinary drive of
  26 December the average never went above 0.31 bar, so nothing would have come. The pressure scale itself is INFERRED too (docs/65 §2.9). Whether the limits suit this car, the first motorway drive will show.
- **P is signal 234 = 1** (P 1, R 2, N 3, D 4, manual 0; docs/66), since 0.9.1. It is only read while the turbo is hot. 0.9.0 took 233 = 15, which N reads too: with a hot turbo its pop-up would have come in neutral as well.
- **Words are written by the unit,** not part of the pictures: Italian and English (`DnaPopup.Of`).
- **Memory:** the unit has some 35 MB free, a film read into memory takes 2 to 4. The turbo's is read when it gets hot, the other when it is due, and both are dropped afterwards. Their images take the place of the DNA ones on the unit, which are then sent again.
- **How soon (measured on the unit, made-up values):** the turbo's 1.4 s after the lever is in P, the other 9 s after 80 °C.
- Scenes: `media/dna/studio/warm.py` and `turbo.py`; `dial.py` is the instrument that Dynamic and the gauge share.

**Measured:** 29.5 MB of memory free with MEDIA and DRIVE both open (37.7 with DRIVE 0.8.0 and MEDIA 0.20.0); both read the car at the same time without trouble, so far with the key out.

**Not verified:** the switch in MEDIA; both engine pop-ups with the real engine, and whether "hot" comes at the right moments; colours in daylight and while driving; whether the switch
really goes back to Natural between the other two.
