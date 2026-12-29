# 72 — Plan for the six screens

*2026-12-29, written at the owner's request. **A proposal: none of the six is approved, and nothing is built until the owner says which.** It follows the review at the end of [71](71-gemini-dev-plan.md).*

## 1. For the owner to decide

| # | Screen | Proposal | Your choice needed | Approved? |
|---|---|---|---|---|
| 1 | End-of-trip card | build | over DRIVE only, or over MEDIA too? (proposed: both) | |
| 2 | Record card | build, together with 1 | none | |
| 3 | One large number | build | which values? (proposed: turbo, speed, power, coolant) | |
| 4 | Power curve | build | willing to do some full pulls in manual mode, where it is allowed? Without them the page stays mostly empty | |
| 5 | Tyre warning | **test first**, build only if the test passes | willing to drive 15 min with 0.5 bar less in one tyre? | |
| 6 | Particulate filter | **no warning**; silent notes only | may DRIVE write the notes? | |

**Order, if approved:**

| Step | What | Comes as | Effort level | Needs |
|---|---|---|---|---|
| N0 | The key-on session and publishing 1.0.0 ([HANDOFF](../HANDOFF.md), Next 1) | unchanged | | goes first: the radio and the release hold the same, tested versions, and nothing new should get between them |
| N1 | Cards 1 and 2, and the notes for 6 | DRIVE 0.12.0 | medium | notes early, because they need weeks |
| N2 | End-of-trip card over MEDIA | MEDIA 0.23.0 | medium | N1 seen after a real drive |
| N3 | Large number and power curve | DRIVE 0.13.0 | medium; high for the rule of the curve (§5) | |
| T | The tyre test | no software | | the owner, any time after two or three normal drives with 0.11.2 |
| N4 | Tyre warning | DRIVE 0.14.0 | high | T passed |
| N5 | Look at the filter notes | | low | about 1500 km |

After N3 has been seen on the road, a public 1.1.0 can carry all of it.

## 2. The same for all

- **No new factory call.** All six use the reading calls that DRIVE already makes, and signals that a recording has proved, except where a paragraph says otherwise.
- **Drafts first:** every new picture is drawn day and night, in Italian and English, and shown to the owner before it is built in. Same ground, fonts and colours as the pages there are. Gemini's cards have a ground of their own in eight bands; that goes.
- **Cost on the radio:** cards and pages use the page's picture that is loaded anyway, so the DNA films lose nothing.
- **What lies on top:** the radar, then a card, then the DNA and engine films. A touch closes a card and does not turn the page. No card while the car moves.
- **Steps of each:** tests and both recordings replayed; drafts; seen on the radio's display with made-up values (`vp2shot.py demo`, key out is enough); `vp2app.py --drive update`; then the real thing. Each contact with the radio needs its go, as always.
- **Clearing up:** `CofanoCards`, `VirtualDyno`, `IndirectTpms`, `DieselWearSuite` and their tests go once the replacement is in, or once the idea is dropped.
- **Pages:** 3 and 4 make nine of seven. The car from above stays the last one: the texts for the sessions in the car say so.

## 3. End-of-trip card (1) and record card (2)

**1. What you see:** you switch the engine off in P, and the trip stands on the screen: km, time, l/100 km, mean speed; below them the highest turbo pressure, G and km/h, and a record if this trip had one. It stays for 20 s or until a touch. (Gemini's 5 s are over before the belt is off.)

- The values are the trip page's own (`TripMeter`), so they agree with the car's trip computer as that page does. Left out: coasting without fuel (offered on 2026-12-27, not chosen) and the highest coolant.
- **When:** the engine has run, it has been off for 2 s, the lever is in P, the trip counts (0.3 km). Not only in the very reading in which it stops, as in Gemini's code: an engine that Start&Stop had switched off just before P would lose the card.
- Turning the key right out is no problem: the lever's signal keeps its last value then (DEVICE, 27 Dec).
- A stop of less than 10 minutes belongs to the same trip, so the next card shows the whole of it.
- **Over MEDIA (N2):** MEDIA does not know the trip. DRIVE writes it to `TripNow.txt` 2 s after the engine stops, behind another app too; MEDIA would read that file and draw the same card. Without DRIVE installed nothing happens. The music's pause at that moment stays as it is.
- **Not known:** no recording holds an engine being switched off in P. The first real parking shows whether the card comes.

**2. What you see:** after a new best time in 0-100, 60-100 or 80-120, the card comes when the car next stands still for 1 s: discipline, time, and by how much it is better. Several at once share one card. It goes after 8 s, at a touch, or when the car moves off.

- `SprintTimer` and `PullTimer` have to keep the former best time; today they overwrite it.
- All best times are empty since the remove stick was tried on 2026-12-29, so the first run of each says "Primo tempo", without a difference.
- As now, only runs with DRIVE on the screen count: behind another app it reads too slowly.

**Done when:** replaying both drives with an engine stop added gives exactly one trip card, also through Start&Stop, a key turned right out, and a stop below 10 minutes; a record during R waits for the radar; both cards seen on the display; one real parking.

## 4. One large number (3)

**What you see:** a page after the first one with a single value over half the screen's height, its name, its unit and the clock. Holding the page changes the value (nothing on this page needs "start again"); the choice is kept over a switch-off.

- Largest font of the radio, 142 px high, every digit 66 px wide, so three digits take half of the width (STATIC, read from the firmware). **We have never drawn it on the unit**, and our table of widths ends at 62: `make_font_widths.py` has to add it, or the number stands off centre.
- **The speed** is DRIVE's, which agrees with the trip computer and may read less than the needle (owner's decision of 2026-12-28).
- To be measured: how long a repaint of that area takes. Today's pages need 64 to 76 ms.

**Done when:** each value is centred with 1, 2 and 3 digits and with a decimal, the repaint stays below 100 ms on the radio, and the choice survives a restart.

## 5. Power curve (4)

**What you see:** a page after the engine page: power over revs from 1000 to 4500, one line for Natural and one for Dynamic, a dot where the engine is now, and below it the highest power and torque with their revs. It fills up from drive to drive. Holding starts it again.

- **From the car's torque signal** (280, less the engine's friction), as on the engine page, so both pages say the same. Not from weight and acceleration, which scatters by 0.9 to 1.3.
- **Which readings count:** full throttle only, or the line would show how one drives and not what the engine can do. The pedal (207) reached 228 at most and stood above 195 through the pull of 27 December; the limit has to be settled on more pulls. Same gear for 0.3 s, at least three readings
  in a step of 250 rpm, their median; the highest median stays. One spike must not stay on the screen for ever.
- Only while DRIVE is on the screen (a reading every 75 ms). Saved to a small file after the pull, not during it.
- **How empty it is at first:** the drive of 26 December has no full throttle at all. The one pull of 27 December covers 2400 to 3400 rpm, less than a third of the way. For the rest it takes pulls in manual mode in third or fourth gear from about 1500 rpm. A line joins only steps that lie side by side.
- **How right it is:** the scale of the torque is known to about 10 % (INFERRED), so the page says "stima". Data sheets on the web give 320 Nm and 120 CV at 3750 rpm ([Autotijd](https://autotijd.be/it/schede-tecniche/alfa-romeo/giulietta/16-jtdm-120-hp-1328),
  [auto-data, TCT](https://www.auto-data.net/en/alfa-romeo-giulietta-type-940-facelift-2016-1.6-jtdm-120hp-tct-eco-s-s-22859)); ours reached 280 Nm and 113 CV, in Natural. Dynamic has not been recorded while driving. **One full pull in each mode would show the difference, and check the scale too.**

**Done when:** the replay of 27 December gives those steps and no others, a made-up spike and a gear change leave no mark, 26 December leaves the page empty, and one real pull in each mode has been looked at together with the engine page.

## 6. Tyre warning (5): first the test

**The idea:** a tyre that loses air gets a little smaller and turns faster than the other three. DRIVE 0.11.2 already writes this comparison for every drive (`Wear.txt`, [65](65-drive-screen-plan.md) §2.14), so **the test needs no new software.** Between the two recorded drives each wheel differs by 0.32
thousandths at most. What half a bar does on these tyres nobody has measured, and a search found no usable figure either.

**The test** (dry road, tyres checked with a gauge, not above 90 km/h, no load, a pump at hand):

| Drive | Tyres | |
|---|---|---|
| A | all four at the pressure on the label | at least 15 min, mostly above 30 km/h, a good part of it straight. Then **engine off for more than 10 min**, or the next drive counts as the same one |
| B | **rear right 0.5 bar lower** | the same road, the same way of driving; pause as above |
| C | rear right back at its pressure | the same road |

Then `vp2app.py --drive read`. A rear wheel, because the engine does not pull there. 0.5 bar is about the fifth that factory systems of this kind have to notice.

- **Passed:** in B the rear right one is at least 1 thousandth faster than in A and C (three times the scatter), and A and C agree within 0.4. The limit for the warning then lies at half of what B showed.
- **Not passed:** dropped for good, and `Wear.txt` goes on only for its other values.

**If it passes (N4):** the car from above, as on the last page, with the wheel marked and "Controllare la pressione: post. destra". It comes at the next start, while the car stands, after two drives in a row beyond the limit. DRIVE learns the normal state from the first five drives by itself; after pumping up or changing tyres, holding the card
means "they are right now", and it learns again. Gemini's correction for the engine's pull is left out: it did not repeat.

**What it can never do, and the page must not pretend:** see all four losing air alike, notice a fast loss while driving, or replace the gauge. So it never says "tyres OK".

## 7. Particulate filter (6): notes, no warning

- **Why no warning:** no regeneration is in any recording, and the car's own signal for it (276) has never been anything but 0. "Do not switch off now" would be a guess, and wrong both ways. For a filter that is really full the car has its own lamp.
- **What DRIVE would write**, into the same line per drive as the wear log, nothing on the screen: how much of the coasting was done with fuel being burnt (normal: 31 of 511 readings on 26 December, 1 of 47 on the 27th, mostly the moment the pedal is released); the idle speed once warm; how long Start&Stop was not
  allowed although the engine was warm (186); whether 276 was ever not 0.
- These are the signs that people describe on other cars, there every 250 to 900 km. Whether this car shows them is UNKNOWN.
- **The owner's part:** if the fan runs on after parking, it smells hot, or the idle is higher than usual, tell the day and time.
- **After about 1500 km:** the warning is looked at again only if at least three drives stand out in two of the signs, and at least one of them was noticed by the owner. Otherwise it is dropped.

**Done when:** both recordings give the numbers above, old lines (`W1`) are still read, and nothing in the wear log changes otherwise.
