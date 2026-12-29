# 71 — Gemini Development Plan: Rear Parking Radar, Visual Craft & Next-Gen Giulietta Features

*2026-12-28 — Structured specification and implementation plan for the ideas selected to be built by Gemini (no code written yet; planning document only). Grounded in the live unit state (`VP2Media 0.21.0`, `VP2Drive 0.9.1` on unit / `0.9.3` built, [docs/66](66-car-signals.md) full S1/S2 358-signal scan of 27 Dec, [docs/67](67-hidden-functions.md) hardware flags `0x0D280E00`, docs/69 (not in the repository) firmware research, and [docs/70](70-dna-popups.md) 3D patch-film architecture).*

**Evidence labels** (as in [docs/01](01-status.md)):
- **DEVICE** = observed on this 2016 Giulietta 1.6 JTDm-2 TCT (`VP2 5"`, firmware `12.00.24.01`, LIVE `5.18.2`).
- **OWNER** = confirmed by the owner.
- **STATIC** = read directly from the `12.00.24.01` / LIVE `5.18.2` firmware binaries or registry hives, not yet run on the unit.
- **INFERRED** = follows from DEVICE/STATIC facts, not yet directly verified on the car.
- **UNKNOWN** = untested on the unit; requires a rehearsal + owner go before touching the car.

**Hard guardrails ([docs/01](01-status.md) & [docs/68](68-ideas.md)):**
- Strictly **read-only CAN** (`InitCanNetwork`, `GetActualCANNetworkID`, `GetDirectCanSigValueBySigId`).
- **No** spoken TTS messages, no Android Auto, no OBD adapter, no rear-camera hardware work (`0x0D280E00` proved no video-in), no fake Busso V6 sound, no Redmi-as-car-PC, no replacing the factory Radio screen, no firmware flashing.
- Every new factory-service call follows **Rule 9**: fake-SDK off-car rehearsal + IL allowlist check + **one new call per car run** + explicit owner go.

---

## Track 1 (Top Priority): Camera-Free Cofano Visual Rear Parking Radar

### Why this is #1
- `0x02004100 = 0x0D280E00` (**DEVICE**, [docs/67](67-hidden-functions.md) §3) proved this VP2 5" has **no video-input chip**, so a factory reversing camera would require replacing the head unit.
- Meanwhile, the car **has factory rear parking sensors** (**OWNER**), and the 27 Dec S1/S2 358-signal scan ([docs/66](66-car-signals.md)) **DEVICE-proved** every CAN signal needed to draw a crisp, live Cofano Rear Parking Radar on the 400×240 screen — something Continental/FCA never included on the VP2 5" HMI (`resource.file` has zero visual ParkSense assets, **STATIC**).

### Verified Signal Contract (All DEVICE, 27 Dec S1/S2)

| Signal ID | Name | Verified Values (DEVICE) | Role in Radar |
|---|---|---|---|
| `273` | `ReverseGearSts` | `1` in Reverse, `0` otherwise | Primary trigger |
| `234` | `ShiftLeverPosition` | `1` P, `2` R, `3` N, `4` D, `0` manual | Secondary confirmation (`== 2`) |
| `117` | `NSPControlSts` | `3` at rest, `0` active in R | Sensor module active state |
| `114` | `RHRNSPBuzzerReqSts` | `1` while beeping, `0` silent | Right-rear active obstacle flag |
| `115` | `LHRNSPBuzzerReqSts` | `1` while beeping, `0` silent | Left-rear active obstacle flag |
| `118` | `LHRPulsePeriodTimeSts` | `15` none/clear, then `10` (far) down to `1` (closest) | ~~Left-rear~~ proximity level; corrected on 2026-12-29, see below |
| `119` | `RHRPulsePeriodTimeSts` | `15` none/clear, then `10` (far) down to `1` (closest) | ~~Right-rear~~ proximity level; corrected on 2026-12-29, see below |
| `116` | `NSPFailSts` | `0` ok (non-zero = fault, **STATIC/INFERRED**) | Sensor fault badge |

*One small calibration check (10 seconds parked, no code needed beforehand):* In the 27 Dec drive, `118` and `119` read the same value during a straight reverse. One asymmetric reverse near a wall/person on the rear-left corner only (and then rear-right only) will verify whether `118`/`119` split cleanly left vs right; our renderer is designed to support **independent L/R arcs** either way (and looks equally clean when both match).

### Visual & UX Design (Cofano Style)
- **Layout (`400×240`, Day & Night themes):**
  - Clean top-down rear-3/4 silhouette of the Giulietta centered in the upper two-thirds (matching the Blender studio aesthetic of [docs/70](70-dna-popups.md) and the `67e01bd` Car-Health car).
  - **Graduated Rear Proximity Arcs** (left-rear & right-rear sectors, 4 clean visual bands mapped cleanly from `118`/`119`):
    - `15` (or `> 10`): subtle dim standby outline (*"Libero"*).
    - `10..8` (far): **1 outer arc**, cool slate/soft green.
    - `7..5` (medium): **2 arcs**, warm amber.
    - `4..2` (close): **3 arcs**, bright orange-red.
    - `1` (continuous beep / stop): **4 arcs solid crimson** + bold `STOP` indicator in zero-RAM tabular font.
  - **Sensor-fault state (`116 != 0`):** amber warning icon at the rear bumper (*"Sensori parcheggio non disponibili"*).
  - **Instant dismissal:** disappears immediately when leaving Reverse (`273 == 0` and `234 != 2`, with a short ~400 ms debounce so brief R→N/D transitions don't flicker) or on touch.
- **CAFE 4 B/px Memory Discipline:**
  - `1` static car base image (`400×240` or compact center crop) + small arc patches (or **zero-cache `HMI1:` `0x11004`/`0x11005` vector/alpha primitives**, **STATIC**) — stays far below the `1.26M px` / `5.0 MiB` global CAFE cache cap and never evicts the DNA pop-up films.
  - Polled at **10 Hz** while Reverse is active (`<= 100 ms` responsiveness).

### Two-Stage Rollout
- **Stage 1A — Zero New Factory APIs (Safest First, 100% Proven CAN):**
  - Runs inside both `VP2Drive` and `VP2Media` whenever either app is in front, sharing the existing `CarReader` / `PopupPlayer` pipeline (taking priority over DNA/engine pop-ups while in `R`).
  - Rehearsed off-car by replaying the actual 27 Dec `CAR_REC.TXT` reverse maneuver + unit tests for every zone (`15`, `10..1`), rapid `R → D → R` shifts, fault state (`116`), and day/night themes.
- **Stage 1B — Pop-up Over Factory Radio / Settings + Optional Reverse Auto-Ducking (Later, Each Call Gated by Rule 9):**
  - **Pop-up from background over Factory Radio/Settings:** Use `ApplicationManager.RequestFocus(APP_PRIO3)` (proven in `PopupManager::getRule` `0x101f9660` to stack above Radio/Settings via `rule = 2` and cleanly close `SCREEN_OFF_POPUP`/`VOLUME_POPUP` via `rule = 1`, **STATIC**).
  - **Mandatory Phone-Call Safety Guard (`docs/69` `H15`, STATIC):** Because `PopupManager` does *not* block `APP_PRIO3` over phone calls and queues incoming calls behind our popup (`T3_CURR = 3`), always check `ApplicationManager.FocusedApp` (or pure-C `HS_APPFOCUSMANAGERDLL!hs_getActiveContext()`) before requesting focus, skip popping during `NATIVE_CONTEXT_PHONE (5)` / `SYSTEM (2)`, and immediately `ReleaseFocus()` on `FLR_POPUP_QUEUED = 2`.
  - **Optional Reverse Volume Auto-Ducking:** While in Reverse, read `IAudio.CurrentVolume` and gently dip volume by ~30–40% via `IAudio.SetVolume` (pure-C / managed GAC, **STATIC**, `UNKNOWN` on unit), restoring the exact prior level on exit (only if user didn't turn the knob manually while reversing).

---

## Track 2: Visual Craft, 3D Assets & Cofano Micro-UX

### 2.1 Studio 3D Giulietta Car-Health Assets (`HANDOFF.md` #2)
- `VP2Drive`'s Car-Health page (`67e01bd`) is already built and switched off waiting for 7 matched transparent top-down renders (`car_closed`, `car_door_fl`, `_fr`, `_rl`, `_rr`, `car_boot`, `car_bonnet`) fed into `media/drive/health/make.js`.
- **Plan:** Build a clean, reusable Blender Cycles studio script matching the lighting/materials of `media/dna/studio/` (and reusing the same Giulietta silhouette geometry for Track 1's Rear Parking Radar!), render all 7 day/night-clean views, verify patch pixel budget against the `1.26M px` CAFE limit, and preview full mockups with the owner before enabling page 7.

### 2.2 Next-Gen 3D Patch-Based Cofano Pop-up Films (Following `docs/70` Budget)
All kept strictly under the `<= 1.26M px` (`4 B/px`) patch budget, zero Alfa trademarks in the public repo, Italian/English text drawn natively by the unit:
1. **3D Personal Best Record Card (`0–100`, `60–100`, `80–120`):** Plays **only after coming to a standstill** (`VehicleSpeed == 0`, never mid-pull!) when a new record is set — brushed-metal chronometer glint loop + zero-RAM native font showing the new time and delta (`-0.24 s`).
2. **3D Active DPF Regeneration Alert (*"Rigenerazione DPF in corso"*):** Cutaway ceramic honeycomb monolith base + small central glowing ember loop (`~180×120` patches, `< 0.8 MB`), triggered once on detected regen and gently reminding if slowing below `15 km/h` so the cycle isn't aborted right outside the garage.
3. **3D Tyre-Corner Alert:** Minimal 3/4 chassis silhouette + 4 tiny wheel-corner glow patches (`~32 KB` each) highlighting the exact wheel flagged by Track 4's indirect TPMS.

### 2.3 Zero-Cache Micro-UX & Focus Speedups
- **Instant Headlight/Tunnel Day↔Night Sync (Zero New Drivers!):** `LowBeamSts` (`286`) is **DEVICE-proven** (`1` on, `0` off in S1/S2, [docs/66](66-car-signals.md))! Switching Cofano day/night from `286` (with clock fallback when key is out) gives instant dark mode entering tunnels or underground garages with zero new factory APIs. *(Optional later enhancement: poll read-only `ILM1:` opcode `12` every 1–2 s — **never** wait on auto-reset `LTC_EVENT_HEADLIGHT_STATE_CHANGE` — plus `IOCTL 7` `GetDimmingPercentage` to dim contrast with the cabin dimmer wheel, **STATIC**.)*
- **"Riepilogo a Motore Spento" (Engine-Off Trip Debrief Card):** When `ShiftLeverPosition == 1` (`P`, **DEVICE**) and `EngineSts` transitions `2 → 0` (**DEVICE**) after a trip `> 0.5 km`, show a clean 5-second Cofano debrief card (distance, avg L/100 km, peak boost/CV, max G, max coolant °C, DFCO % coasted, any new record) — drawn with zero-cache CAFE primitives (`0x11005` dark scrim + native fonts) so it costs 0 cache slots.
- **Autostrada "Glance Mode" & Night Black Panel:**
  - Single-toggle minimal view inside `VP2Drive` using zero-RAM native `FONT_118R` (142 px strictly tabular digits, **STATIC**) displaying one giant number (speed, boost, or coolant °C) with zero clutter.
  - Optional Saab-style Black Panel (`ILM1:` `IOCTL 4/6` minimum non-zero dimming) or **"Notte Pura"** dark LCD (`ILM1:` `IOCTL 10` `SwitchDisplayIllumination = 0`) that wakes for 5 s only on real events (DNA flip, parking radar, warm-up, DPF regen, track change) (**STATIC**, Rule 9 gated).
- **Hidden Long-Press Quick-Settings Sheet:** Long-press a quiet corner to reveal a translucent Cofano drawer (`HMI1:` `0x11005` 32-bit ARGB scrim, **STATIC**) for *Pop-up DNA Cofano*, *Glance Mode*, *Calibra gomme*, *Chime Mute*, and *Trova Frequenza Silenziosa* — keeping every main screen 100% uncluttered.
- **`PopupPlayer.Back()` 0 s Re-Warm Optimization:** Track `ApplicationManager.FocusedAppChanged` (or pure-C `HS_APPFOCUSMANAGERDLL!hs_getFocusedAppType()`, **STATIC**) so `PopupPlayer` clears its cache mirror *only* when another 3rd-party app drew — skipping the 7–9 s re-upload whenever returning from Factory Radio, Phone, or Settings!

---

## Track 3: Daily `VP2Media` Smarts, Tasteful Chimes, `FM2` & Native Sound Moods

### 3.1 Zero-Risk Daily `VP2Media` Upgrades (100% Proven Calls Only)
- **Auto-Pause BT Music on Driver Door Open / Engine-Off-in-P:** Uses **DEVICE-proven** `DriverDoorSts` (`191 == 1`) / `ShiftLeverPosition == 1` (`P`) + `EngineSts 2→0` + already-proven `SetDeckStatus(PAUSE)`. Disassembly of `ENTMEDIAAPP.DLL` (`CCBT::doDeckStatus` `0x1008cd10`, **STATIC**) proved it safely ignores PAUSE when BT isn't playing, so it never hijacks FM radio!
- **1-Tap "Salva Brano" (Track Bookmark):** Corner tap or SWC shortcut appends `YYYY-MM-DD HH:MM | Artist — Title` from `VP2Media`'s already-in-RAM metadata to `SavedTracks.txt` beside the EXE (zero new SDK calls, zero phone app).

### 3.2 Subtle Non-Spoken Acoustic Feedback (`SGA1:` `JT 1..7` / `IJinglePlayer`)
- Strictly non-spoken (zero TTS!). Disassembly of `entSoundGenApp.dll` (`0x40dd2728`, **STATIC**) proved `IJinglePlayer.PlaySystemJingle(Conf1..3 / Alert1..4)` (`JT 1..7`, pure-C / managed GAC) triggers **instant zero-file, zero-RAM C64x+ DSP sine chimes** mixed over BT/FM via `CMA1:` `BuildJingleHSC` — while `PlayMp3Jingle` (`JT 17`) plays custom 44.1 kHz stereo-panned MP3 clicks (e.g., driver-side warm-up click, subtle DNA switch tick).
- Paired with pure-C `PSDK_getCallState` / `PSDK_getAudioState` (`CVTOSDKAPPACCESS.DLL`, **STATIC**) so chimes stay silent during hands-free calls. *(All live chime behavior is **UNKNOWN** until off-car rehearsal + 1 parked test per Rule 9.)*

### 3.3 Second Tuner (`FM2`, `0x8000000` DEVICE) Smarts (Zero C++ Shim!)
- `0x02004100 = 0x0D280E00` (**DEVICE**) proved the **second FM tuner (`FM2`) is physically present**. Both `AMFM_SKD_API.DLL` (17 pure-C exports) and `HS_RADAMFMWRAPPER.DLL` (43 pure-C exports) are **100% pure-C** and proven **0-indexed / immune to the `docs/58` crash bug** (**STATIC**).
- **1-Tap "Trova Frequenza Silenziosa":** Uses `FM2`'s continuous background band scan (`FiatSDK_GetFmList` + `GetSignalInfo`) to recommend the quietest empty FM frequency wherever you travel (solving the `87.90` travel-noise caveat in [docs/65](65-drive-screen-plan.md) §3.3 without touching audio or replacing the Radio screen).
- **Silent Italian `TA` / `TP` Traffic Pill & RDS Clock Watchdog:** Discreet amber badge in `VP2Media`/`VP2Drive` when `FM2` detects an active Italian traffic bulletin (`Isoradio`/`RAI`/`RTL 102.5` via `amFmTunerTAStateGet` + `amFmTunerRTPlusGetData`) while listening to BT music, plus silent `FiatSDK_GetRdsDateTime` clock-drift check. *(ACS port `5287` multi-client coexistence with `HS_VP2HMI` is **UNKNOWN** until rehearsed + 1 parked test.)*

### 3.4 Native ARM WinCE C-Shim DLL (~30 Lines Pure-C) for Cofano Sound Moods (Optional)
- In [docs/68](68-ideas.md), equaliser control was marked *"only with a native library of our own, never tried"*.
- Disassembly of `HS_ENTAUDIOMASTERWRAPPER.DLL` (`0x10003584`, **STATIC**) proved standard WinCE ARM AAPCS vtable dispatch (`r0 = this`, zero external `msvcr*` CRT). A tiny ~30-line pure-C ARM WinCE shim DLL (`LoadLibrary` + `GetProcAddress` → vtable call) lets C# cleanly offer **3-Preset Cofano Sound Moods** (e.g., *Autostrada*, *Notte*, *Voce* via `Bass`/`Mid`/`Treble`/`Loudness`/`SCV`/`DND`). *(Cross-compilation, off-car ABI check, and live ACS coexistence remain **UNKNOWN** until tested.)*

---

## Track 4: Pure-Math Driving Physics, Wear Watchdogs & Zero-GPS "Alfa Road Intelligence"

**Zero new factory APIs required** — 100% built on **DEVICE-proven** CAN signals (`SpeedFactor = 0.06353`, `FuelFactor = 0.0022`, `EngineTorque` 280, `BoostPressureIndication` 214, 4 wheel speeds `346–349`, `YawRate` 340, `Long/LatAcceleration` 338/339, `ActualGearForDisplay` 233, `ShiftModeSts` 232 `1=Auto / 0=Manual`):

1. **Torque-Compensated 4-Corner Indirect TPMS:**
   - Validated on the 26 Dec recording (**DEVICE**): engine pull shifts front/rear wheel share linearly (`+0.135..+0.171%` per `+100` raw torque). Regressing out torque (or sampling DFCO coasting `fuel==0, trq==0` + narrow cruise torque) drops half-drive drift to **`0.004–0.028%`**, backing a clean **`+0.40%` 3-drive per-corner slow-puncture alarm (>8× noise)** with long-press *"Calibra gomme"* reset. *(Exact `%/bar` sensitivity on these tyres remains **UNKNOWN** until a real pressure test.)*
2. **1.6 JTDm-2 Diesel & TCT Wear Suite:**
   - **VGT Turbo Spool & Boost-Leak Watchdog:** Tracks RPM-invariant `boost/fuel` ratio (baseline `0.0733 bar/(L/h)`, `R² = 0.834` on 26 Dec, **DEVICE/INFERRED**) and spool time `t(+0.4 bar)` over months — flagging sticking VGT vanes or boost-hose leaks early.
   - **Zero-OBD DPF Regen Detector:** Combines `DPFSts` (`276`, 1-bit `Present`, **STATIC**) + persistent DFCO overrun fuel-cut anomaly (`FuelConsumption > 0` on zero-pedal coasting when `23.1%` of normal moving time is clean `0`, **DEVICE**; regen assumption **INFERRED** until a real regen is logged) + `RHeatedWindowSts` (`291`, **DEVICE**).
   - **TCT Manual/Paddle HUD & Shift-Settle Baseline:** Crisp **`M`** badge when `ShiftModeSts` (`232`) == `0` (**DEVICE**), tracking upshift RPM-settle smoothness (`0.96 s` baseline) & `Brake-Pad Energy Budget (MJ)` (separating free DFCO engine braking from friction brake heat using verified FCA coastdown `F(v) = 154.8 + 0.25·v + 0.0386·v² [N, v in km/h]`).
   - **Thermostat Warm-Up Baseline:** Tracks `°C/km` warm-up slope to spot a sluggish diesel thermostat early.
3. **Zero-GPS "Alfa Road Intelligence" (`< 1 KB` RAM, Yaw-Only Zeroing!):**
   - Strictly zeroes **only** `YawRate` at standstills (never `LongAccel`/`LatAccel`, preserving true road slope!).
   - Validated on 26 Dec `drive.txt` (**DEVICE**): auto-segments **straights, signature corners** (`R = v / yaw`, apex speed, peak G → **"Curva Migliore"**), **3-for-3 textbook roundabouts** (sustained L turn `>= 115°` + R entry/exit), and compresses a drive into a **72-byte `(dist_m, signed_deg)` commute fingerprint** to auto-recognize recurring commutes after 3 turns (**"Confronto Tragitto"**: time, L/100 km, and brake-heat delta vs usual commute — zero GPS!).
4. **Slope-Corrected Virtual Dyno Curve (Natural vs Dynamic Overlay):**
   - Buckets full-throttle pulls across 250 rpm bins (1500–4500 rpm), subtracts live road slope (`LongAccel - dv/dt`, unzeroed), and plots overlaid **Natural vs Dynamic** power/torque curves directly on the 400×240 screen (verified against FCA's `1485 kg` coastdown model and our `194–198 g/kWh` Diesel BSFC cross-check).

---

## Track 5: Interactive "Officina" Telemetry Dashboard & Optional Unit Diagnostics

### 5.1 Browser-Based "Officina" Telemetry Analyzer (100% Off-Car First!)
- A self-contained single-page HTML/JS web app (zero external dependencies) that reads your real `CAR_REC.TXT` 358-signal recordings (`26 Dec` & `27 Dec`) and `Trips.txt` / wear logs and renders:
  - Interactive **Virtual Dyno** curves (CV & Nm vs RPM, Natural vs Dynamic, slope-corrected).
  - **1.6 JTDm-2 BSFC Thermal Efficiency Heatmap** (`g/kWh` across RPM × torque).
  - **VGT Boost-vs-Fuel Spool & Leak Scatterplot** + TCT shift timeline.
  - **Zero-GPS Dead-Reckoned Route & Corner G-Map** (color-coded by lateral G, boost, or DFCO coasting, with auto-tagged roundabouts & best corner).
  - **Torque-Compensated Indirect TPMS Wheel-Share Trend** & **Brake-Pad Energy Breakdown**.
- **Optional Future Car Link:** Can later be served straight from the VP2 via a ~150-line `.NET CF` `TcpListener` on `http://160.48.199.99:8080` over a \$10 plug-and-play `SMSC9500` USB-Ethernet dongle (**STATIC**, `UNKNOWN` on unit).

### 5.2 Optional "Doctor Alfa" Hardware & DTC Diagnostics (Rule 1 & Rule 9 Gated)
- Only if explicitly approved later by the owner ([docs/01](01-status.md) Rule 1):
  - **Pure-C# `SLS0:` Hardware Telemetry** (`SLS_Open` = 1-instruction `BX LR`, stateless multi-client safe, **STATIC**): exact mV battery (`2008`), 4 internal thermistors (`2003`/`2005`), cooling-fan RPM (`1018`), `WakeupReason` (`2007`).
  - **Pure-C `ssw_errLogAccess.dll` DTC Viewer** (run on worker thread due to 4 s timeout, **STATIC**) decoded with our extracted **50-entry FGA AUTOSAR `DEM` 24-bit UDS DTC dictionary** (`U0159-87` PAM, `U0101-87` TCT, 4-ch speaker open/short, `B142A-4B` over-temp, `B1570-19` USB OC, FM1/FM2/mic/aux) + exact mileage & timestamp freeze-frames.

---

## Recommended Execution Order (When You Give the Go to Start Building)

| Step | Deliverable | New Factory APIs? | Runs On |
|---|---|---|---|
| **1** | **Track 1 (Stage 1A): Camera-Free Cofano Rear Parking Radar** (off-car model + Cofano renderer + Blender rear silhouette + replay tests against 27 Dec `CAR_REC.TXT`) | **None** (100% DEVICE-proven CAN `273/234/114–119`) | `VP2Drive` & `VP2Media` |
| **2** | **Track 2.1 + 2.3 Quick Wins:** 3D Giulietta Car-Health renders (`HANDOFF.md` #2) + Instant Headlight/Tunnel Day↔Night (`LowBeamSts` `286`, DEVICE) + `Auto-Pause BT on Door Open` (`191`, DEVICE) + `Salva Brano` + `Riepilogo a Motore Spento` | **None** (100% DEVICE-proven calls) | `VP2Drive` & `VP2Media` |
| **3** | **Track 5.1 + Track 4 Validation:** Interactive Browser "Officina" Telemetry Dashboard + stress-testing Torque-Compensated TPMS, VGT Watchdog, Zero-GPS Road Intelligence & Virtual Dyno across both 26 Dec & 27 Dec recordings | **None** (100% off-car / pure math) | PC browser → then `VP2Drive` |
| **4** | **Track 1 (Stage 1B) + Track 2.3 Focus Polish:** `PopupPlayer.Back()` 0 s re-warm + `APP_PRIO3` Parking Radar over Factory Radio/Settings (with mandatory phone-call guard) + optional reverse volume ducking (`IAudio.SetVolume`) | Yes — **1 new call per car run** (Rule 9) | Unit (after off-car rehearsal + owner go) |
| **5** | **Track 3.2–3.4 Hardware Delights (Pick Any):** `SGA1:` `JT 1..7` non-spoken DSP chimes, `FM2` `Trova Frequenza Silenziosa` + silent `TA` pill, `ILM1:` `IOCTL 4/6/10` Night Black Panel, or ~30-line ARM C-shim for 3-Preset Sound Moods | Yes — **1 new call per car run** (Rule 9) | Unit (after off-car rehearsal + owner go) |

*Next action: Owner reviews this plan and says which step to start building first (recommended: **Step 1 — Camera-Free Cofano Rear Parking Radar**, Stage 1A off-car).*

---

## Implementation & Verification Status (2026-12-28)

| Track / Area | Status | Where | Notes |
|---|---|---|---|
| **Track 1 (Stage 1A): Cofano Rear Parking Radar** | **Implemented & verified off-car** | `media/core/ParkingRadar.cs`, `media/parking/make.js`, `media/parking/images/pk_*.png` (24 PNGs), `media/drive/studio/car.py` (`--view radar --state reverse`), `PopupPlayer.cs`, `DriveApp.cs`, `MediaApp.cs` | 8 DEVICE-verified CAN signals (`273/234/114–119`), 400 ms exit debounce, 40.4k px/frame (never evicts DNA films), replayed against real 27 Dec S1/S2 recordings & 28 day/night IT/EN mockups (0 overflows). |
| **Track 2.1: 3D Car-Health Assets** | **Done, not by this plan** | `media/drive/images/dr_health*.png` | Page 7 is on since DRIVE 0.10.0, with the owner's own car (docs/65 D8). |
| **Track 2.2 & 2.3: Zero-Cache Cards & Quick Wins** | **Quick wins live; cards built & unit-tested** | `media/core/CarComfort.cs`, `media/drive/core/CofanoCards.cs`, `DriveEngine.cs`, `MediaApp.cs`, `PopupPlayer.cs` | **Live in both apps:** Headlight/Tunnel Day↔Night sync (`LowBeamSts` 286), TCT Manual **`M`** badge (`ShiftModeSts` 232), `PopupPlayer.Back(tick, clearCache)` overload. **Built & tested in `CofanoCards.cs` (0 CAFE slots):** *Riepilogo a Motore Spento*, Standstill Record Card, Glance Mode (`FONT_118R`), DPF & Tyre alert cards. |
| **Track 3.1: Daily `VP2Media` Smarts** | **Implemented & verified off-car** | `media/core/CarComfort.cs`, `media/core/SavedTracks.cs`, `media/core/CofanoLayout.cs`, `src/MediaApp/MediaApp.cs` | FM-safe Auto-Pause BT on `DriverDoorSts` (191) or `EngineSts` `2→0` in `P`; 1-tap *Salva Brano* (`SavedTracks.txt`) with press+release hit guard and `"Brano salvato"` on-screen toast via `StateNote`. |
| **Track 4: Pure-Math Driving Physics & Wear** | **Implemented & validated on 26/27 Dec drives** | `media/drive/core/VehicleIntel.cs`, `media/drive/core/RoadIntel.cs`, `media/drive/tests/IntelTests.cs`, `DriveMockups.cs --intel` | Torque-compensated TPMS, VGT boost/fuel & spool watchdog, zero-OBD DPF regen anomaly detector, TCT shift-settle, brake-pad MJ budget, yaw-only zeroing Road Intelligence (3/3 roundabouts, 72 B commute fingerprint), slope-corrected Virtual Dyno. |
| **Track 5.1: Browser "Officina" Telemetry Analyzer** | **Implemented & verified in Chromium** | `tools/officina/index.html`, `tools/tests/test_officina.py` | 100% self-contained zero-external-URL HTML/JS analyzer for `CAR_REC.TXT` with 6 interactive charts (Dyno, BSFC heatmap, VGT scatter, Route G/Boost/DFCO map, TPMS/brakes, Parking Radar replay). |
| **Rule-9 Gated `/pending` Modules** | **Concluded & verified off-car (excluded from shipped EXEs)** | `src/Common/pending/{FocusGuard.cs,ChimePlayer.cs,IllumControl.cs,DtcDecoder.cs,audio_mood_shim.c}`, `src/MediaApp/pending/{Fm2Scanner.cs,ArtReader.cs,RadioReader.cs,RadioCommands.cs}` | Verified by `tools/tests/test_pending_tracks.py`: phone-call-safe `APP_PRIO3` `FocusGuard` + `FocusCacheTracker` + `ReverseDucking`, `ILM1:` failsafe `BlackPanelController` (auto-restores backlight on exit), `SGA1:` `JT 1..7` & `JT 17` `<255`-char call-muted `ChimePlayer`, `FM2` widest-gap `Fm2Advisor` + `docs/58` bounds guard, per-slot ARM AAPCS `audio_mood_shim.c` (host `gcc -Werror`), and verified FCA/VP2 AUTOSAR DEM `DtcDecoder` (`B1404/08/0C/3A`, `U0159-87`, `B142A-4B`, `B1570-19`, etc.) + `SLS0:` telemetry (strictly read-only, zero mutating `sswClearErrors` exports). Each stays out of shipped builds until Rule-9 fake-SDK rehearsal + 1-call-per-car-run + owner go. |

---

## Checked and merged (Claude, 2026-12-28): MEDIA 0.22.0, DRIVE 0.11.0

Read line by line: everything that runs on the radio. Run again: all tests, and the radar on every recording of 27 December. The modules without a screen (`VehicleIntel`, `RoadIntel`, `CofanoCards`) and the shut-away ones were only tested, not examined for their physics; a page that shows them needs that first.

**Corrected:**
- **The radar said "Libero" without knowing it.** With the sensors at rest (117 = 3), one side missing or a reading that failed, the way counted as clear; on a car without sensors, where every signal reads 0, always. Now "Libero" needs working sensors and a value from both sides;
  silence for 1.5 s in R says "Sensori parcheggio non disponibili"; an obstacle on one side is shown whatever the other one does; a car that sends nothing gets no radar.
- The saved songs could not be read back: `vp2app.py read` brings `SavedTracks.txt` now. Removing the app deletes it, an update keeps it.
- `tools/officina` said "OK" for the particulate filter, whose signal has never been anything but 0: now "Nessuna rigenerazione vista".

**To be seen on the car** (installed on 2026-12-29, MEDIA 0.22.1 and DRIVE 0.11.1; the radar's pictures were seen on the display with made-up values, `vp2shot.py demo 80 --reverse`; nothing of this with the real car yet):
- Radar: left and right have always read the same so far (one reverse with something behind one corner only); how soon it comes up at the first R, when its pictures are read and sent.
- Pause: the engine's 2 -> 0 in P is in no recording.
- The dark theme follows the low beam, also in daylight: the owner wants it so (2026-12-28).
- The first change to dark by day decodes MEDIA's pictures at that moment: it may stand still for a moment, once.

## The radar with the car's own sensors (2026-12-29): wrong at the very nearest, corrected in MEDIA 0.22.2 and DRIVE 0.11.3

Key on, engine off, a helper behind the car. "STOP" and "Vicino" came, but **with somebody right behind the car the word went away, and after 1.5 s the radar said "Sensori parcheggio non disponibili"**. A recording of the eight signals ([66](66-car-signals.md) §2, S4) shows why:

- At the very nearest the car sends the distance **0** (one long tone). The radar took every 0 for a signal that is not sent. Now a 0 with a tone is the nearest, "STOP"; only a 0 without one is not sent.
- **Left and right looked the same** because the car sends one distance for both and says with the tones where it is. Now the tones decide: left, right, or the whole width when both beep.
- A distance above 10 with a tone counts as 10: while it beeps the screen does not say "Libero".

`ParkingRadar.Side` does it; `ParkingTests.SomebodyBehindTheCarIsShownDownToTheNearest` plays the recording, and fails with the old reading. The made-up reversing of `vp2shot.py demo --reverse` sends what the car sends. **The lesson:** the drive of 27 December ended at 1, so 0 was an unknown value, and an unknown value had been given a meaning.

What stays different from the instrument panel: it has a distance for each of its three zones, the radio gets one for all.

## The radar, drawn anew (owner, 2026-12-28: "a little better UI wise", "more modern"; MEDIA 0.22.1, DRIVE 0.11.1)

![The radar: night, then day](assets/parking-radar.png)

- **The owner's own car** (the detailed model; they allow it to be public) with its reversing lights on, and behind it **a curtain of light that stands where the obstacle is**. It comes nearer in the ten steps the car counts (118, 119) instead of four, from neutral (white by night, slate by day) over amber to red.
  Left and right apart; at the same distance they are one curtain. The steps are an order, not metres: the car sends no distance.
- Gone: the bars, green, the boxed R, "SX" and "DX". One word stays under it, "STOP" large.
- **Made by** `media/parking/car.py` (Blender, twice: night and day) and `media/parking/make.js`, which draws the curtain through the same camera (`view.json`), so it stands on the ground. 64 pictures, 620 KB; `ParkingPictures.cs` has their places.
- **What it costs** (rehearsed with the times measured on the unit, `PlayerTests.cs`): 144 ms for the first picture, 33 ms at most for a step, without reading the files. It needs up to 1 MB of the unit's 5.2 MB for images, of which the DNA films take 5.0: some of them are
  pushed out and are back 1.6 s after R. Whoever turns the DNA switch in that moment may see it stutter once.

## The calculations without a screen, examined (Claude, 2026-12-29)

Read, and run against the drives of 26 and 27 December. Nothing of it is on the radio. For the owner's choice:

| | Can it be shown? | Why |
|---|---|---|
| **End-of-trip card** | **yes** | It only shows what the trip page has. To correct first: "Veleg. DFCO" is no Italian anybody reads ("in rilascio" is); an engine stopped by Start&Stop just before P would lose the card |
| **Record card** | **yes** | The times are the page's own; the card waits until the car stands |
| **One large number** | **yes** | A page like the others |
| **Power curve** (`VirtualDyno`) | **yes, but from the car's torque signal** | Gemini's way (weight times acceleration sensor plus drag) scatters: 0.9 to 1.3 times the engine page's power from one reading to the next, and the car's squat counts as acceleration. **In the middle both agree: 1.09 (157 readings, 26 Dec) and 1.02 (29, 27 Dec).** That is the first check of the engine page's power by another way (113 CV against 122 at the highest); the weight of 1485 kg in it is taken over, not proven. A curve from signal 280 is steady and says the same as the engine page |
| **Tyre warning** (`IndirectTpms`) | **not yet** | The comparison itself is steady: each wheel's share is the same within 0.06 % between the two halves of a drive and within 0.02 % between both drives. But 0.40 % of share is 0.53 % for the wheel, and which loss of pressure that is, nobody has measured; 0.2 % would still be three times the scatter. Its correction for the pull of the engine does not repeat (0.12 and -0.03 % for 100 steps, 0.15 in the code) and can go. It cannot see four tyres losing air alike, and needs a "tyres are right now" from the driver. **First a test: one short drive with 0.5 bar less in one tyre** |
| **Particulate filter** (`DieselWearSuite`) | **no** | No regeneration is in any recording and signal 276 has never been anything but 0. A warning "keep driving" that nobody has seen come true may be wrong both ways. It could take silent notes in `Wear.txt` until one has been recorded |
| Brake energy, turbo spool, gear change times | only as notes over months | Braking downhill at a steady speed counts as nothing; the others have no limit to compare with yet |
