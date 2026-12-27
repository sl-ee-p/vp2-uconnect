# HANDOFF — VP2 Uconnect (2026-12-27)

**Read first:** [docs/01-status.md](docs/01-status.md) (state, hard rules), [docs/24 §0](docs/24-evidence-and-unknowns.md) (what is
seen on the unit and what is not) and [docs/02-plugin-guide.md](docs/02-plugin-guide.md) (recipe).

> ### ⚠ 2026-12-25: the unit was reset by our probe and is OFF
> Our `Svc.exe` read the media playlist before the SDK had filled it (a probe bug); the process died, the unit reset
> ~2 min later at the next stick attach and then switched itself off (key out). **Read
> [docs/58](docs/58-incident-2026-12-25-media-probe-reset.md) before any device contact.** New: hard rule 9 (docs/01),
> the crash lock (set now; `vp2stick.py unlock` after switch-on), fake-SDK rehearsal (`tools/tests/test_svc_probe.py`).

## START HERE (next session, written 2026-12-25)

**Current milestone: our own Media screen** — plan [docs/57](docs/57-radio-media-screens-plan.md) §0. **Media is the absolute
priority; radio and other screens wait until the owner says otherwise.** Recommended effort: **high** for R1–R2.

**R1 done (2026-12-25): PASS** (Audio + Media reads, no side effect; docs/03, docs/57 R1 result).

**R1b partly done (2026-12-25), ended in a unit reset — read docs/57 "R1b status" first.** With test MP3s on the stick
(`svc … --music`, owner chose this) the unit plays them and deck/track/time reads are right. Browsing works only when
the process's first `createInstance` asks for it. Then our probe called `GetCurrentPlaylist` before the list was ready
(its bug): the probe died, the unit **reset ~2 min later and switched itself off** (key out). Fixed in `Svc.cs`, not run.

**Next action** (checklist with exact commands, pass/abort criteria and the draft rule 5 lift: **[docs/61](docs/61-car-session-checklist.md)**):
1. **The owner switches the radio on in the car** (the unit is off since 2026-12-25 01:54 CET; nothing remote can wake it).
   Then: `adb shell dumpsys battery` → `USB powered: true`; `python3 tools/vp2stick.py unlock` (5 min power watch; the
   crash lock blocks every stick until then); `drive wait:6000 shot`; if the cold-boot disclaimer is up,
   `drive wait:6000 touch:200,150 wait:3000 shot`; then keys 06/05 as in R1.
2. **Then the checklist in order, each step with its own owner go:** A1, R1c runs 1, 2, 3a, 3b, 4a, 4b, A2, A2b. Runs 3 and 4 are
   split because the old single command made two new calls (rule 9). After a clean run still wait 3 min watching `USB powered`.
3. **A3 and A4 (APPS menu): done 2026-12-25.** New versions of the app: `vp2app.py update` (works, open LIVE first).

### Now (owner, 2026-12-26 evening): live driving data screen — plan **[docs/65](docs/65-drive-screen-plan.md)**

- **Rule 1 is lifted** (docs/01). **D1 (probe, off-car) and D2a (network type, on the unit) done:** `NetIdFgaClassB`, no reset. Probe `src/CarProbe`, `vp2shot.py car`, `tools/car_signals.py`, `test_car_probe.py`.
- **Radio at switch-on: settled, leave it alone** (owner). FM stands on the empty 87.90; no change to the app, no mute, "Auto-On Radio" untouched (docs/65 §3.3).
- **Done on the unit 2026-12-26:** D2b, D3 (engine off and running), D6b. Turbo pressure and acceleration sensors are sent (docs/65 §2.7).
- **Owner, 2026-12-27: ALL data the car sends is to be documented**, used or not: **[docs/66](docs/66-car-signals.md)**. The scan is ready (S1 parked with the engine running, S2 a drive), needs the owner in the car; they cannot run the car now. Engine: 1.6 JTDm-2.
- **VP2Drive 0.5.0 was installed before it** (scales measured on the drive of 26 Dec, docs/65 §2.9) and runs beside VP2Media (DEVICE). **Next: D7**, the owner drives with it: G numbers (twice those of 0.4.0), turbo (0.01 bar a step, INFERRED; the owner said "maybe some small turbo fix", ask what).
  Before pulling a stick after the phone was plugged in again: the unit re-runs it, wait for its end. Updates: `vp2app.py --drive update`. Offer, not decided: VP2Media in category 2, so that LIVE and MEDIA no longer close each other.
- **The app: VP2Drive** (draft A; `src/DriveApp`, `media/drive`, `tools/build_drive_app.py`; docs/65 §2.4). Scales: docs/65 §2.9.
- Redmi: `adb connect 192.168.0.13:PORT` (the port changes; 38549 on 27 Dec; when all ports are closed, the owner has to switch Wireless debugging on again). Its Bluetooth is switched off.
- **Start-up animation:** checked, not possible without firmware changes (docs/65 §4). No work.
- **VP2Drive 0.8.0 was on the unit before (2026-12-27):** pages live, engine, trip, last trips, 0-100 (docs/65 §2.10, §2.11), and **the pop-ups for the DNA switch, second version, rendered in 3D ([docs/70](docs/70-dna-popups.md))**. The unit was restarted at 15:47 CET; its
  timer ends about 18:48.
- **The DNA pop-ups play with the real switch (OWNER, 2026-12-27);** signal 130 follows it (DEVICE). The factory's pop-up is switched off in Impostazioni, at the bottom of the list: "Messaggi DNA" (OWNER).
- **VP2Media 0.21.0 and VP2Drive 0.9.0 are on the unit since 2026-12-27, evening** (stick tests, installed, opened, no error; docs/03): DNA pop-ups over MEDIA, coolant and DNA mode in its lower corners (docs/70 §3, docs/59 §5); in DRIVE pop-ups "engine warm" and "let the turbo cool down"
  (docs/70 §6) and a page with 60-100 and 80-120 (docs/65 §2.12). `src/Common` holds what both apps share.
- **Done 2026-12-27, late evening, owner in the car, key on, engine off:** S1, all 358 signals while the controls were operated (docs/66 §2, table complete for "engine off"), and the DNA pop-ups in MEDIA with the real switch (docs/70 §5). Both logs read, no error.
- **NEXT: S2, a recorded drive** (docs/66 §2: `vp2shot.py car net rec:600:1000:$ALL`, started just after the engine; **the owner does not let the engine run while parked**, so everything ready before; its own go). On the same drive, DRIVE on the screen: trip computer reset before, km and l/100 km compared (D9c), one 0-100 and one full
  pull in third gear (manual mode) where it is allowed, cruise control with a set speed, music with MEDIA in front for the song change, parking near something so that the sensors beep. Then `vp2app.py read` and `--drive read`: did "engine warm" come after the cold start, did "turbo hot" come at the right moments (`media/drive/core/TurboHeat.cs`).
- **To correct in DRIVE (found by S1, not started, offered to the owner):** the turbo pop-up takes P from signal 233 = 15, which N reads too; 234 = 1 is P (docs/70 §6). New version, new installation, a go.
- **For the health page (D8):** service countdown (333, 334), glow plug fault (260, only seconds after key on), doors, messages of the panel as numbers. The owner's panel says: service due soon, "Far controllare candelette". Open: does it name the days to the service? To compare with 334.
- **Two phones on adb:** set `ANDROID_SERIAL` to the Redmi (192.168.0.13:PORT), or the stick tools stop with "more than one device".
- **Rendering the pop-ups again:** Blender 4.5 LTS in `~/dev/blender`, fonts in `~/research/vp2/design/exo2`: `DNA_FONTS=~/research/vp2/design/exo2 media/dna/build.sh --render` (about an hour).
- **Hardware flags read (docs/67 §3):** the unit has no video input, so no rear view camera without another unit.
- **Next step after the next recorded drive (owner, 2026-12-27): another DRIVE page for the car's health** (DPF, oil, service, brakes): docs/65 D8. Order: full scan (docs/66 S1, S2) together with D7, then drafts from the signals that proved real.
- **Song-change animation** (since VP2Media 0.20.0, docs/59 §5). **Not seen yet:** the animation itself (no phone was connected). After the owner's next drive with music: `vp2app.py read`, compare `whole` with 100 ms, ask how it looks.
- **The car is a TCT automatic and has parking sensors (OWNER, 2026-12-27).** Before, docs/65 and 66 assumed a clutch pedal; corrected.
- **Gemini's list of ideas** (`docs/69-gemini-ideas.md`, only on the dev box, kept out of git): checked against the firmware and the recorded drive on 2026-12-27, wrong claims corrected in it, table at its top. Its ideas are **not** approved. The check also corrected older documents:
  what empties the image cache (docs/33 §2), `image_0016.bin` (docs/46 §4), the headlight state in `ILM1:` (docs/49 §3), which signals are listed (docs/66). Useful next: a second read of coding keys (docs/67 §3, needs a go).
- **Hidden functions looked for (owner, 2026-12-27): [docs/67](docs/67-hidden-functions.md).** The owner wants no camera for now. **All ideas so far and their state: [docs/68](docs/68-ideas.md)**; do not offer rejected ones again.
- **Phone link (companion): parked by the owner, 2026-12-27** ("doesn't seem worth the hassle unless more stuff could be done with it"). More uses were named to the owner in answer; do not start without their word.

### Performance (the owner's focus on 2026-12-26 until the evening) — plan and all results: **[docs/64](docs/64-performance-plan.md)** (§4.1)

- **Measured on the unit (2026-12-26, three sessions):** E1–E5 and the baseline of O3 done. Dropped: O1 (the unit tells the phone to play by itself), O3 (the factory screens answer in time
  while our app starts; the wait is the factory's own popup), O4 (no 20 s wait at boot).
- **Done: O2.** VP2Media **0.19.0 is on the unit**: first ring of a song 353 → 93 ms (median of 5). Day theme seen for the first time, right.
- **Next: the owner chooses from docs/64 §8.** Recommended first: G1, own phone as the favourite in the unit's Bluetooth list (needs the owner's phone; no software), then G2 (`CategoryID` 2, a go).
- **Open:** why a paused phone twice needed 3.2–3.5 s; E6 (memory over a drive); how long the owner's own phone takes to connect.
- **State left (2026-12-26, about 15:00 CET):** unit on, FM 94.20, our app in the background, test phone connected, no stick attached, no crash lock. Redmi: `adb connect 192.168.0.13:<port>`
  (the port changes; scan 30000–49999).
- **Keys:** press 06 before 05. RADIO while the radio plays changes the band; after an attach the unit can already be there.

### VP2Media (our Media and Radio app) — **0.21.0 on the unit** (2026-12-27)

- 0.18.0 opens with the last song and has its first picture ready while it waits unseen (docs/59 §4, §12; docs/03). Not seen: the owner's own phone.
- **Done on the unit (docs/03):** Hello test app removed (NavLink stays); **Uconnect LIVE no longer starts by itself** (undo: `vp2app.py live-auto`, restart); our app
  starts with the unit instead, waits unseen, and opens in about 1.6 s. Processor checks done: the unit is mostly idle, only starting an app is limited by the processor.
- **Limits:** whichever of the two apps was running at switch-off starts at the next switch-on. Only one of the two runs at a time.
- **Not seen on the unit:** a real switch-off and -on with the key (only remote restarts); the volume popup (no key code for the knob); the owner's own phone with 0.17.
- **After 0.18 (owner's list, not started):** smoother movement (progress ring; **the change from one song to the next**, asked for again on 2026-12-26); one app with several screens; album covers from the phone. For covers: measure the link while music
  plays, and ask which phone the owner uses in the car (the companion runs on Android only).
- **Parked by the owner:** keeping LIVE open next to ours (`CategoryID` 2). The car stats screen is no longer parked (docs/65). **Dropped:** Android Auto, OBD.

Standalone app, not a LIVE plugin (owner, 2026-12-25). Everything about it: [docs/59](docs/59-media-app-plan.md) (§1 what exists,
§7 build switches, §8 robustness), Radio [docs/60](docs/60-radio-screen-plan.md), car steps [docs/61](docs/61-car-session-checklist.md).
- **In the shipped EXE:** only proven calls. Titles (Bluetooth also artist and album), times, messages, status screens; since 0.14.0 play/pause,
  next, previous, and **opening the app goes to Bluetooth by itself** (docs/59 §10). Hard keys are only logged.
- **Built and rehearsed, not in it** (`src/MediaApp/pending/`): covers (USB only), Radio screen, radio commands.
- **0.16.1 is on the unit and tested** (docs/03): Bluetooth by itself, buttons, partial repaint.
- **After that, each with a go:** (1) `CategoryID` 2, so that LIVE is not closed and the app opens in about 3 s: `vp2app.py remove`, `install`, restart
  (docs/63 §3; `remove` has not yet run on the unit since AppManager saved our section); (2) notifications: the owner chooses between the ways of docs/63 §1; (3) with the
  owner in the car: hard keys, their own phone. The radio stands on FM 94.20 instead of AM 576 (our stray tap).
- **Before each commit:** `tools/checkpoint.sh MESSAGE_FILE` (all suites, leak scan, commit, push; about 3 min). The
  tests need Mono with `libgdiplus` and `libmono-system-drawing4.0-cil` (installed on the dev box 2026-12-25) and `ffmpeg`; the
  mock-ups need `playwright-core` in `/tmp/pw` (`npm install --prefix /tmp/pw playwright-core@1.57.0` if /tmp was cleared).

**Car session of 2026-12-25 (day): unit on, lock cleared, opening check, A1 (docs/61 §4.3) and R1c runs 1 and 2 passed; 3a and 4a ended cleanly without titles. Cause found off-car: rows count from 1 (docs/58 §8), probe corrected. **4a repeated: titles read, no crash.** Artist and album come back wrong (docs/03): keep them out of the app until understood. **A2 passed: the full design shows on the unit (0.11.8), but a repaint takes 300 ms; 0.11.9 uses the factory's image cache: 101 ms. Pictures in docs/assets/media-unit-2026-12-25. Centred text corrected in 0.11.10 with the unit's real font widths (not yet seen on the unit). The owner wants to rework the design with them. Next: A3a passed; the **first install had no effect** (the registry is rebuilt from AppManager's files at boot; LIVE unharmed). On the unit now: our folder and an empty application key, harmless. Corrected tool rehearsed with simulated restarts. **The second install works: A3 and A4 passed. VP2Media is installed on the unit, opens from the APPS menu (touch 265,185; LIVE is now at 130,185) and shows USB live; LIVE unharmed, but only one of the two runs at a time.** The app's log: `vp2app.py read`. **The owner uses Bluetooth, not USB. 0.13.0 is on the unit: the owner's design "Cofano" (docs/59 §5, `media/cofano`) with titles over Bluetooth; touch reaches the app. Next, each with a go: play/pause/skip (docs/57 R2, first commands ever sent); with the owner in the car: hard keys (docs/61 A2b) and their own phone. Not seen on the unit yet: day theme, long titles, pressed buttons. Then the Radio screen in the same look, if wanted.** Before 4b read docs/61 §2 "From run 2".**

**RESUME HERE (written 2026-12-25, end of the second off-car session, VP2Media 0.11.7):** the off-car backlog and its stretch list are
**finished**; nothing is half done, everything is pushed. The next step needs the owner and the car:
1. The owner switches the radio on → [docs/61](docs/61-car-session-checklist.md) §0.1 (power check, `unlock`, screenshots).
2. Then A1, and the runs in the order of docs/61 §0, **one owner go each**. To see beforehand what each command prints:
   `python3 tools/car_dryrun.py [TEXT]`.
3. After each run, its "write down" list in docs/61 decides which switch in `src/MediaApp/Wiring.cs` may become part of the app
   (move the file out of `pending/`, add the proven calls to `PROVEN` in `tools/tests/test_media_app.py`).

Decisions that are the owner's: a go per device step; the rule 5 text for A3 (docs/61 §4; also: may the app start while driving?); each
kind of command (docs/57 R2). Off-car work that is possible but was **not** asked for: splitting `svc radio` / `svc lists` into single-call
steps (docs/60 §4 step 0, needed before the first tuner read). The A3 install and removal tools wait for the A1 files.

**Backlog of 25 Dec (second session):**

| # | Item | State |
|---|---|---|
| 1 | Album covers | done, 0.10.0, docs/59 §9 |
| 2 | Controls layer, off | done, 0.11.0, docs/59 §10 |
| 3 | Two skips within one read | answered, 0.11.1, docs/59 §4: polling cannot prevent it; at most 1.4 s now |
| 4 | Docs up to date | done |
| 5 | Code-quality pass, no behaviour change | done, 0.11.2: draw lists byte-identical in all 128 modes |
| 6 | Test gaps | done, 0.11.3: `tools/cs_coverage.py`, 70 gaps → 5 unreachable ones (docs/59 §8) |
| 7 | Mock-up review: IT/EN, day/night, Flat, Ambient off | done, 0.11.4: `media/mockup/review.py`, no findings left (docs/59 §5) |
| 8 | Memory budget | done, 0.11.5: worst case 9.7 MB (docs/59 §8), `media/tests/BudgetTests.cs` |
| 9 | docs/61 dry run | done: `tools/car_dryrun.py` runs every command off-car, `test_car_dryrun.py` holds doc and tools together |
| S1 | Stretch: demo | done, 0.11.6: open `media/demo/vp2media-demo.html` in a browser (docs/59 §11) |
| S2 | Stretch: user guide in Italian | done: [docs/62](docs/62-guida-vp2media.md), its texts tested against the app |
| S3 | Stretch: paint cost | done, 0.11.7: a third fewer repaints, half the ops on the dial screen (docs/59 §12) |

**Not verified (needs the unit):**
- Drawing: whether our window comes up over the HMI, text over images, paint time (logged; what to do: docs/59 §12), day colours in
  sunlight, whether 9.7 MB of images fit (docs/59 §8), the width of the unit's font (texts are measured with an estimate).
- The unit's date and time: the theme depends on them.
- Input: touch in our window, which hard keys arrive, and whether the factory acts on them too.
- Every call behind a switch; how the SDK's messages really look; how far titles and covers lag (assumed: less than 4 s).
- The unit's own JPEG/PNG decoder, its speed and memory. Off-car the covers were decoded by Mono's.
- `CurrentEntertainmentAudioSource` once read `USB` while Radio AM was on the factory screen: the choice of screen rests on it.

**Rules to remember:** docs/01 hard rules; every device contact needs a go (the owner gave full permission for tests on
24 Dec, but factory-service calls are new: ask once); never key 03 with the key out; start `drive` lists with `wait:6000`
(stick attach jumps the unit to Media); VIN is in the unit's BT/host name and in research logs: never commit it.

**Also decided, parked:** Google Maps as the NavLink source via its notification ([docs/05](docs/05-companion-and-pcf.md) §3
item 4), not started. HelloNav 0.1.1 is active on the unit (tile "NavLink"); companion 0.6.0 is on the Redmi.

## Where we are

- **HelloApp 0.2 runs on the unit** (`PROG\PLUG_Hello2`): tile, screen, touch. Record: [docs/03](docs/03-device-log.md).
- **Off-car code (2026-12-23, Gemini; reviewed the same day): built and tested off-car only, nothing installed:**
  - `src/PluginKit/SafePlugin.cs`: guards for paint, events, timers and threads (`GuardPaint`, `GuardEvent`, `GuardTimer`,
    `RunSafeThread`); `PluginTrace` per plugin/version (`Hello_v0_3_0Trace.txt`, `M2BenchTrace.txt`), rotating to `.prev` at 16 KB.
    Collection sticks now copy the `.prev` files too.
  - HelloApp 0.3.0 on these guards; `src/M2Bench/` (`PLUG_HelloM2Bench_v0_1_0`, ID 990200): read-only M2a benchmark, ready for after M1/M3.
  - VP2 Companion **0.4.5** (source only): `SystemClock.elapsedRealtime` for the PCF answering stack, NavLink and the throughput test.
    Not built, installed or rehearsed. The Redmi keeps the rehearsed **0.4.4** for M3. **M4 itself is not started.**
  - `tools/wince_xip_extract.py` (decompresses XIP files, LZX + E8 translation) and `vp2_platform_audit.py hive` (root names fixed).
- **Docs 06–41 (2026-12-21, reviewed 2026-12-22) and docs 43–55 (Gemini, 2026-12-23, reviewed 2026-12-23)** are offline static research. 43–55 map the 12.00.24.01 + LIVE 5.18.2 stack: registry hives (reproducible with the tools above), bootloader and SWL, HMI and resource.file, native SDKs, drivers, BT/PCF/HTTPD, CAN/UDS (static only), the LIVE plugins and GAC APIs, and the plugin contract ([55](docs/55-interoperability-formats-and-plugin-contract.md)). Docs 06–55 were verified against the package on 23 Dec (sizes, names, values, strings, addresses, instructions; the errors found are fixed); what remains Gemini's reading is listed in [docs/24 §1.4](docs/24-evidence-and-unknowns.md). All **STATIC** until seen on the unit.
- **Phone-as-stick (2026-12-24, `tools/vp2stick.py`, [docs/02 §6](docs/02-plugin-guide.md)): VERIFIED on the unit.** The spare Redmi on the car's USB port, driven over WiFi adb: enumeration (high speed, 500 mA) plus the read-only legacy `logs` stick (`G9_DONE`, results pulled back from the phone). It replaces the TC1 stick round trip. Only the legacy `logs` script has run from it; installs and removals through the phone are still untried.
- Device contact 2026-12-24 ([03](docs/03-device-log.md)), all through the phone-stick with nobody in the car: enumeration, read-only `logs`, **M1 session 1: HelloApp 0.3.0 installed**; after the owner's power cycle **0.3.0 loads** (`Hello_v0_3_0Trace.txt`: ctor, Init, InitOnHMIThread; 0.2 not loaded). **Own unsigned EXEs run**: `Shot.exe` (GDI, black), `Proc.exe` (process/window list), `Tap.exe` (self-test passed). The unit stays on with the key out while the radio is on; unpowered USB (`online 0` in the phone's watcher) marks a real power-off. **Next:** a software trigger for the HMI screenshot (or the owner finds the combo), then session 2 checks 2.5–2.8 with `Tap.exe tap X Y` once coordinates are known; M3 Observe can be started over adb (`am start -S … --es observe on`; phone stays awake on USB). **Later the same day:** full remote control works: screenshots (`vp2shot.py fb`/`drive shot`), bezel keys and HMI touches via `IDS1:` IOCTL 0x14 (`drive key:KC`, `touch:X,Y`). M1 2.4–2.7 PASS remotely (2.8 screens normal, audio unchecked). Session 3 done: `PLUG_Hello2` removed, **M1 PASS**. **M3 POSITIVE** (2026-12-24): LIVE sends SYN to 192.168.1.1:80 over PCF (before and after a remote restart, nothing answered). The unit can now be **rebooted remotely** (`drive … restart … poweron`). **M4 step 1:** companion **0.5.0** guarded answering built, installed on the Redmi and **Pi-rehearsed: PASS** (docs/03, docs/05). **M4 car answering test PASS** (same day): the car polls `/app/properties` once a minute and accepts `network_type=6`; LIVE and Hello work during answering; only TCP .1:80 → .2 ever sent. **Throughput measured** (companion 0.5.1 `/bench` + our `Net.exe` on the unit, `vp2shot.py net`): **154 KB/s** phone → unit over PCF, connect 35–70 ms; any process on the unit can reach 192.168.1.1:80 while the link is up. **NavLink over the car link PASS** (companion 0.6.0 `answerNav=on` + `vp2shot.py nav`, `navlink/core` as a stick EXE): whole mock route at 1 Hz, 0 invalid, 86–243 ms per request. **NavLink plugin on the unit:** **HelloNav 0.1.1** (`PLUG_HelloNav_v0_1_1`, tile "NavLink" at (150,214) in the LIVE menu) draws the full guidance screen from the phone's mock route ([screenshots](assets/navlink-car-2026-12-24/)); lessons: no `StringFormat` `DrawString`, PNG alpha ignored (flatten icons). **Decided, not started:** Google Maps as the route source via its navigation notification ([docs/05](docs/05-companion-and-pcf.md) §3 item 4). **Owner's current focus: own Radio/Media screens ([docs/57](docs/57-radio-media-screens-plan.md)).** R0 done (APIs from the firmware assemblies); R1 read-only probe `Svc.exe` built and IL-checked, **awaiting the owner's go to run on the unit**. Other open items: OsmAnd as the source for a real route; a non-guarded answering mode for real drives (guarded stops after 10 min / 3 links); day theme; find why a second `route start` intent did not restart the mock route. **Reference for all of this: [docs/56](docs/56-remote-control.md)** (key codes, touch coordinates, message formats, tools, safety rules). **One unexplained unit reset** during a memory scan (docs/03): keep scans short (fast path), never leave a step list attached across a reboot (Drive now refuses < 3 min uptime).
- **Coding change on the unit (owner lifted Rule 1 for it, 2026-12-24):** Radio Off Delay SOT bytes `0x010081AE`, `0x010084AD`, `0x0100859A` = `02` (180 min instead of 20). Check after the next power cycle that they persist and that the timer is longer. Undo: `tools/vp2shot.py erg write <KEY> 00 02`.
- **Public repo:** https://github.com/sl-ee-p/vp2-uconnect. History was rewritten before publishing: VIN and Bluetooth addresses redacted,
  `archive/15` (third-party forum posts) left out. **Before every push, check new stick listings and logs for the VIN and MACs.**

## Conclusions to build on

| Topic | Conclusion | Evidence | Doc |
|---|---|---|---|
| Direction | Hybrid: our dashboard and navigation in a LIVE plugin; factory screens stay | Plugin route DEVICE, the rest STATIC | [39](docs/39-custom-ui-architecture-options.md) |
| Limits | No Home replacement, no overlay on Radio/Media, no reskin; no API for EQ, settings, brightness, climate or answering calls | STATIC | [37](docs/37-ui-revamp-feasibility.md), [38](docs/38-factory-service-integration.md) |
| Leaving our UI | Bezel keys RADIO, MEDIA, SETTINGS, PHONE, APPS. **No TRIP key** | Keys DEVICE (photo), focus switch STATIC | [40](docs/40-ui-input-focus-and-lifecycle.md) |
| Radio, media, audio, phone, TTS | Real-looking backends. Radio/media have no shipped callers, and reads may have side effects | STATIC | [34](docs/34-factory-api-and-hidden-capabilities.md), [38](docs/38-factory-service-integration.md) |
| Graphics | Draw in one persistent widget; avoid caching changing images (the HMI keeps 50, longest unused goes first); the cache is shared by all apps that are not the factory's and emptied when another of them draws | STATIC | [33](docs/33-graphics-and-multimedia-performance.md), [41](docs/41-ui-performance-and-rendering-constraints.md) |
| PCF | LIVE should poll `192.168.1.1:80` from boot; polling only, no push | STATIC; unseen on the car | [28](docs/28-phone-integration-findings.md), [32](docs/32-pcf-protocol-deep-analysis.md) |
| APPS shortcut (standalone EXE) | Credible later route. Needs a live `.reg` readback, unsigned-EXE proof, two-layer rollback (live HKLM + `.reg`) and a Rule #5 change | STATIC | [06](docs/06-appmanager-reverse-engineering.md), [25](docs/25-standalone-app-implementation-spec.md), [30](docs/30-appmanager-complete-reference.md) |
| Recovery | Bootloader fallback (`BL_FallbackEval` 6×5 table) and `DeleteFolder.exe` scope decoded in code only. **Do not rely on it** | STATIC, behaviour UNKNOWN | [35](docs/35-failure-isolation-and-recovery.md), [44](docs/44-bootloaders-swl-recovery-and-autolauncher.md) |
| Full static software map | CSR BT warm baud `3.25 Mbps`, OS `CertMod`/`LVMod` absent (unsigned EXE likely runs: INFERRED), `HTTPD` on TCP 80/443 (`/`=`\windows\`), `MainView` hides the 36 px top bar when `h == 240` and no popup is visible, `ECO1:` reads **and can send** CAN signals (`ProdVehicleAccess`/`DCAN1:`), `HS_RADPICODE` is an RDS ASR lookup table, dual-MCU (`HC08`+`78K0R`), all 8 LIVE plugins and the 22 Continental-key GAC assemblies mapped, plus byte-level `resource.file`/plugin-host/PCF/940 SysCfg contracts | STATIC; unverified on the unit | [43](docs/43-wince-xip-hives-and-boot-configuration.md)–[55](docs/55-interoperability-formats-and-plugin-contract.md) |
| Forbidden calls | `HMI1:` `0x11012` (`hs_changeImgResource`): no bounds checks in the factory HMI. `HMI1:` `0xFFF00` = **Clear Personal Data** | STATIC | [31](docs/31-hmi-extension-point-catalogue.md) |
| Screenshots | **Working:** `tools/vp2shot.py fb` (`src/FrameGrab/Fb.exe`, read-only `ReadProcessMemory` on the HMI): six 400x240 RGB565 surfaces in the HMI's DSPLink pool blocks (header `0x900DF00D`); three rotating GUI frames, one background layer. Which one is on screen now is not decoded yet (use the newest content). GDI capture is black; the HMI's own screenshot combo is not registered on the 940 front | DEVICE | [03](docs/03-device-log.md) |
| Input | Taps: `mouse_event` (self-test on own window). Bezel keys: `Drive.exe key:KC` → `IDS1:` IOCTL 0x14 (input queue, no diag job); KC = key code: 01 MUTE, 02 SCREEN OFF, **03 ON/OFF (never with the key out: the unit shuts down)**, 04 BACK, 05 RADIO, 06 MEDIA, 07 source/radio (ignored in LIVE), 08 SETTINGS, 09 PHONE, 0A MORE/APPS, 00 no visible effect. Touch: `drive touch:X,Y` (IDS). LIVE button on More = (330,140); Hello tile = (150,164); Hello Tap (105,185), Close (295,185) | DEVICE | [03](docs/03-device-log.md) |

## Next milestone: finish M1 on the car, with M3 on the same ignition cycle

**Plan: [docs/42](docs/42-m1-m3-test-plan.md) (draft, awaiting approval).** It has four separate goes (A–D), and per step the action, expected
result, failure condition and rollback. Three points that are easy to miss:

- Judge HelloApp 0.3.0 only **after** the ignition cycle: it looks like 0.2, and 0.2 may stay loaded until a restart.
- Companion **0.4.4** holds one Observe link for 3 minutes (0.4.2: 3 × 10 s, too short to prove silence). Rehearsed on the locked Redmi against
  the Pi: passed. The future answering build is called **0.5.0**.

**On hold: no access to the car for now (owner, 2026-12-22).** Settled: longer Observe hold, test Redmi, current stick and TC1 port. All
off-car preparation that needs no stick is done. **Open:** goes A–D. Whether HelloApp covers LIVE's top bar will come from the session 2 photo.

## After that

- **M2a — rendering:** read-only benchmark plugin (`src/M2Bench/`, `PLUG_HelloM2Bench_v0_1_0`) built and verified off-car; ready after M1/M3 to measure draw and decode times, free memory, knob and hard keys, focus loss and return on the unit.
- **M2b — factory services:** parked, one API at a time, simplest first.
- **Before M2 (code — DONE off-car 2026-12-23, untested on unit):**
  - `SafePlugin` now guards paint, clicks/events, timers, and threads (`GuardPaint`, `GuardEvent`, `GuardTimer`, `RunSafeThread`).
  - `PluginTrace` now rotates on size limit (`.prev`), isolates files per plugin/version (`Hello_v0_3_0Trace.txt`, `M2BenchTrace.txt`), and is collected by `vp2plug.py report`.
- **Before M4 (code — DONE off-car 2026-12-23, untested on locked phone/Pi/car):** answering PCF stack (`:pcf`), NavLink engine (`:navlink`), and `:app` (`CompanionApp`, `BluetoothLink`, `OsmAndConnector`) now use injectable elapsed-realtime clocks (`SystemClock::elapsedRealtime` / `elapsedRealtimeNanos`) instead of `System.nanoTime()`, backed by 8 new `SleepClockTest` JVM tests. Still rehearse on locked phone against Pi before M4 car test.
- **M4 — navigation on the dash:** guarded phone answer mode (only `192.168.1.1:80`, Pi rehearsal first), then a throughput test, then the
  NavLink plugin. Voice over phone A2DP is probably silent while listening to FM; factory TTS is the candidate fix.
- **Rule questions for the owner:** Rule #1 (motion state, `ECO1:`, `Proxi`/`Powernet*`, VIN) and Rule #5 (folder names other than
  `PLUG_Hello*`).
- **Later:** dashboard framework and standalone EXE, only after M1–M2 results.

## Not verified

- On the unit via the phone-stick: anything other than the legacy read-only `logs` script (installs, removals, `vp2plug.py` trees).
- On the unit: `vp2plug.py`, HelloApp 0.3.0, `M2Bench` (`PLUG_HelloM2Bench_v0_1_0`), the deep-sleep clock fix in `VP2Companion` (needs locked-phone Pi rehearsal + car test), and every removal script. The full list is in [docs/24 §0](docs/24-evidence-and-unknowns.md).
- Verified off-car (review, 2026-12-23): `tools/tests/` 93 (91 passed, 2 optional Pillow tests skipped), `navlink/run_tests.sh` 70/70, Gradle `:pcf` 69/69 + `:navlink` 73/73 and `:app:compileDebugKotlin`. How docs 06–55 were verified, and what was not: [docs/24 §1.4](docs/24-evidence-and-unknowns.md).
