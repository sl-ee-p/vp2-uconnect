# 56 — Remote control of the unit (no one in the car)

*2026-12-24. Everything here was seen on the owner's unit (12.00.24.01, Uconnect LIVE 5.18.2) unless marked STATIC.
Device record: [03](03-device-log.md). Tools: `tools/vp2stick.py`, `tools/vp2shot.py`, `tools/fb2png.py`.*

## 1. The loop

1. The spare Redmi sits on the car's USB port and presents a FAT32 image as a USB stick (`vp2stick.py`, WiFi adb, root).
2. `vp2shot.py <cmd>` builds a stick tree (`AutoLaunch\CMD.EXE` + `run.cmd` + our EXE), writes it into the phone image
   and attaches it. The unit's AutoLauncher runs `CMD.EXE /C run.cmd`, which runs our EXE with `\Hard Disk\AutoLaunch\S`
   as the output folder.
3. After a fixed wait, `pull` detaches the image and copies the results back over WiFi adb. PNGs are made by `fb2png.py`.

One round trip is about 35–60 s plus the steps. Everything runs in **one launch**: screens fall back to the audio source
after about a minute without input, so a navigation sequence cannot be split over two launches.

## 2. Commands

| Command | Program | What it does | Writes to the unit |
|---|---|---|---|
| `vp2shot.py drive STEP...` | `src/Drive/Drive.exe` | Step list in one launch (below) | No |
| `vp2shot.py net STEP...` | `src/NetProbe/Net.exe` | HTTP/1.0 GETs to 192.168.1.1:80 over PCF: `ips`, `get:PATH`, `bench:N` (checks the pattern), `wait:MS`; needs guarded answering on the phone | No |
| `vp2shot.py nav SECONDS [--it]` | `src/NavProbe/NavProbe.exe` | NavLink v1 client (`navlink/core`) polling the phone over PCF; logs snapshots and what the display would show; needs `answerNav=on` | No |
| `vp2shot.py act STEP... --first DRIVE_STEPS` | `src/ActProbe/Act.exe` | **Commands** to the factory media service: `pause`, `play`, `next`, `previous` (Bluetooth player), `bluetooth` (source); `state`, `watch:S`, `wait:MS` (docs/57 R2) | No, but it changes what plays |
| `vp2shot.py fb` | `src/FrameGrab/Fb.exe` | Full scan for the HMI's surfaces, dumps all blocks | No |
| `vp2shot.py proc list` | `src/ProcTool/Proc.exe` | Process list and top-level windows | No |
| `vp2shot.py proc restart-live` | same | Stop `UConnectApp.exe` (WM_CLOSE, then TerminateProcess) | No (process only). **Never run so far** |
| `vp2shot.py erg read KEYS [LEN]` | `src/ErgTool/Erg.exe` | Embedded Registry read (`ERG1:` IOCTL 1) | No |
| `vp2shot.py erg write KEY HEX OLD` | same | Guarded write (only if current == OLD), read back (IOCTL 9) | **Yes: coding. Needs the owner's go** |
| `vp2shot.py tap selftest` | `src/TapTool/Tap.exe` | GWES `mouse_event` into our own probe window | No |
| `vp2shot.py take` | `src/ScreenShot/Shot.exe` | GDI capture: **black** (HMI is on another OSD layer); kept for reference | No |
| `car_session.py next [--key-out]` | the public sticks of `make_release.py`; with the key out a line that switches the radio on again | Tries them step by step, follows them with `vp2stick.py peek` (a copy of the image, the stick stays in) | Yes: takes both apps out and installs them |
| `car_key_on.py plan`, then `health`, `media`, `restart` | `Drive.exe`, `Car.exe` | What only the car with its key on can show, the owner in the car: a picture every 5 s, one sheet a round; ends as soon as the stick's script has ended (`vp2stick.py done`) | No |
| `vp2plug.py install/remove/logs` + `vp2stick.py cycle/pull` | CMD scripts | Plugin install/removal, read-only logs | Install/remove: own folders only |

### `drive` steps

| Step | Meaning |
|---|---|
| `shot` | Read the six 400x240 RGB565 surfaces → `SHOT_<n>_<i>.RAW` (→ `SHOT_<n>.png`). Fast path: known addresses checked by their headers; full scan only if they moved |
| `key:KC` | Bezel key press + release by **key code** (hex), §3 |
| `touch:X,Y` | HMI touch (down + up) at screen pixel X,Y, §4 |
| `tap:X,Y` | GWES `mouse_event` tap. **Does not reach the HMI**; only ordinary windows |
| `wait:MS` | Sleep |
| `load:MS` | Processor time per process and thread over MS milliseconds, free memory (read-only) |
| `threads` | When every thread was made and the processor time it has used since: per process in the log, all of them in `THREADS.TXT` (read-only). *Not run on the unit yet* |
| `react:KC`, `react:X,Y` | Press a key (never 03) or touch, then look at every 8th line of the GUI surfaces until nothing changes for 1 s (8 s at most): time to the first change, to the last large one ("screen") and to the last. **While an app opens read the `ms:lines` list instead:** "screen" is then the popup or the app, not the pressed screen (misread once, docs/64 §4.1) |
| `files` | Read the EXE and images of our own app twice, with times (read-only). *Not run on the unit yet* |
| `restart` | Controlled system restart as the diagnostic ECU reset requests it: `SLS0:` IOCTL **0x2D** `{mode 0, reason 5}` (`sls_RequestSystemRestart2`; reason 5 → PIC code 3; reason 2 is NOH's watchdog restart → PIC code 9, not used). Only with uptime ≥ 3 min |
| `poweron` | If GUI surfaces 0/1/2/4 are all black (standby after a restart with the key out), press ON/OFF (key 03) once; else nothing |
| `boot` | The steps after it are for a start of the unit (uptime under 3 min); at any other time the list ends here. Not together with `restart`. For sticks whose own program restarts the unit (2026-12-29: twice, radio on 51 s after the start) |

Steps are written to `S\STEPS.TXT` and passed as `@STEPS.TXT`: **CE passes at most 256 characters of arguments**.
`Drive.exe` refuses to run when the unit has been up for **less than 3 minutes** (a reset re-runs the attached stick at boot), except for a list that contains `restart` or `boot`: at boot it runs only the steps after that one.

**Remote reboot (VERIFIED 2026-12-24):** `vp2shot.py drive shot restart wait:40000 poweron wait:6000 shot --wait 240`. The unit goes down ~25 s after the request (normal shutdown), is back ~5 s later; with the key out it boots into standby (black screen) and would power off after ~107 s, so `poweron` at ~50 s turns the radio on. A cold boot shows the disclaimer "Importante … **Accetta**": touch **(200,150)**.

**PCF observe (M3) from the dev box:** `adb shell am start -S -n com.slp.vp2companion/.MainActivity --es observe start` (Redmi stays awake on USB; Observe never sends), log `/data/data/com.slp.vp2companion/files/s1-observe.log` (root; contains VIN and MACs: keep outside the repo), stop with `am broadcast -n com.slp.vp2companion/.ObserveControlReceiver -a com.slp.vp2companion.OBSERVE --es cmd stop`.

## 3. Bezel key codes (Giulietta 940 front, `front_cst_000E.xml`)

Injection: `IDS1:` IOCTL **0x14** → `pgmAMTIN`, the input queue every source feeds (PIC keys, SWC, touch). 12-byte
message as `sendBtnMsg` builds it: `{0x00 type=button, pressed 1/0, 0xFF priority, key code, u32 0 (IDS fills the
timestamp), u32 0}`. Byte 3 is the **key code** = index into `ERG_PRD_FRONT_KEYID_MAPPING_TABLE` (`0x01008280`); IDS maps
it to the common key ID. This is **not** a diagnostic job (IOCTLs 0x28–0x32 are the DiagJob "stimulation"; unused, Rule 1).

| Key code | Common ID | Key (seen on the unit) | Notes |
|---|---|---|---|
| `00` | `00` | no visible effect (Radio screen) | |
| `01` | `01` | **MUTE** (toggle) | mute is reset at power-up |
| `02` | `02` | **SCREEN OFF** ("Toccare lo schermo per accendere") | a touch wakes it |
| `03` | `03` | **ON/OFF** | **Never with the key out: the unit shuts down 11–22 s later** (twice) |
| `04` | `04` | **BACK** | in a LIVE plugin: `ManageHardBack`, returns to the LIVE menu |
| `05` | `08` | **RADIO** | also from inside LIVE |
| `06` | `0B` | **MEDIA** | toggles USB / BT audio |
| `07` | `07` | source → Radio from Media | **ignored while LIVE has focus** |
| `08` | `0E` | **SETTINGS** (Impostazioni) | `0x0E` = `SSW_IDEVS_COMMON_KEYID_SETTINGS` (HMI) |
| `09` | `05` | **PHONE** | |
| `0A` | `0F` | **MORE / APPS** (Orologio, Trip, Uconnect LIVE) | |

`05` while the radio already plays changes the band (FM/AM). A `drive` step `load:MS` measures processor time per process and thread and free memory
(`src/Drive/Load.cs`, read-only, same system calls as the factory's `ssw_PerformanceMonitor.exe`; run on the unit 2026-12-25, docs/03). Its `idle` figure stays 0 on
this unit: use the sum of the threads. The stick stays at least as long as the steps take (`least_wait` in `tools/vp2shot.py`).

Other common IDs named in the HMI: `0x0D` COMPASS, `0x2B` TRIP (not on this front). STATIC: hold combos registered on this
front: 8+11+7 or 1+5+7 (Engineering), 8+1+5 (Dealer) by common ID — **never inject overlapping holds**. The screenshot
combo (34+35+38) exists only on ICS fronts.

## 4. Touch

`IDS1:` IOCTL 0x14 with the message `sswStimulateTouchScreen` builds: byte 0 = **0x52 down**, **0x12 up** (0x13 move),
`u16 x` at +2, `u16 y` at +4 (12-bit, screen pixels 0..399 / 0..239), rest 0. GWES `mouse_event` reaches GWES windows
but **not the HMI or LIVE**.

| Screen | Target | X,Y |
|---|---|---|
| More (after key 0A) | Orologio / Trip / **Uconnect LIVE** | ~(70,140) / ~(205,140) / **(330,140)** |
| More with VP2Media installed (since 2026-12-25) | 2 × 2: Orologio, Trip / **Uconnect LIVE**, **MEDIA (ours)** | ~(130,120), ~(265,120) / **(130,185)**, **(265,185)** |
| Media (factory), buttons | Suppor. → CD / AUX / USB / **Bluetooth** | (124,207) → **(264,140)** |
| LIVE (top bar) | back arrow "←" | (37,60): from the LIVE menu it **leaves LIVE** |
| LIVE menu | rows: Efficient Drive / **Hello** / Uconnect LIVE | ~(150,115) / **(150,164)** / ~(150,210) |
| LIVE menu with HelloNav (since 2026-12-24) | rows: Efficient Drive / Hello / **NavLink** (Uconnect LIVE scrolled below) | ~(150,115) / (150,164) / **(150,214)** |
| Hello 0.3.0 | **Tap** / **Close** | **(105,185)** / **(295,185)** (buttons 150x50 at (30,160) / (220,160)) |
| Radio | ◄◄ / ►► | ~(45,140) / ~(355,140) |
| Cold-boot disclaimer | **Accetta** | **(200,150)** |
| Settings (after key 08) | rows Display / Comandi vocali / Orologio & Data / Luci; ▲ ▼; ✕ | ~(205,66) / (205,112) / (205,158) / (205,204); (355,30) (355,200); (45,200). Always opens on page 1; ▼ and rows used 2026-12-26 |
| Settings, page 2 / page 3 | Porte / Opz. spegn. veicolo / **Audio** / Telefono·Bluetooth — page 3: Configurazione radio / Ripristino Impost. / **Canc. dati personali** / Ripristino applicazioni | same rows. **Row 3 of page 3 clears the personal data: never touch (205,158) without knowing the page** |
| Settings → Audio | page 1: Equalizzatore / Balance·Fader / Volume·Velocità / Loudness — page 2: Volume·Velocità / Loudness / **Auto-On Radio** / Compens. vol. AUX | same rows; Auto-On Radio: On ~(80,118), Off ~(200,118), Ricorda stato Radio ~(325,118) |

LIVE reopens the **last app** (Hello, Efficient Drive or the menu): take a `shot` after opening LIVE before touching.
Open LIVE needs ~7 s; the LIVE menu ~3 s. **Since 2026-12-25:** LIVE no longer runs from the start (first opening within 20 s), and Hello is removed: the menu is
Efficient Drive / NavLink ~(150,164) / Uconnect LIVE ~(150,214).

## 5. Screenshots

`hs_vp2hmi.dll` (in `hs_vp2HSServices.exe`, base `0x41150000`) draws with its built-in CAFE layer into blocks from
`eCLIB_AllocShared` (DSPLink pool 0, header `{size, virt, phys, 0x900DF00D}` at virt-0x80). Six 400x240 RGB565 surfaces
(192000 B, stride 800) at `0x004F11C0, 0x00538900, 0x00580040, 0x005C7780, 0x0060EEC0, 0x00656600` — the same on every
boot so far. Surfaces 0–2 and 4 carry GUI frames (rotating; the newest content is the current screen), 5 is the Alfa
Romeo background, 3 is often the CAFE key colour `0xF81F` (magenta). 99840-byte blocks next to them are 8-bit planes
(stride 416, likely alpha). Which surface is on screen right now is not decoded.

Gotchas: GDI (`GetDC(NULL)`) is black; Toolhelp module walks need `TH32CS_GETALLMODS` and a 0x434-byte
`MODULEENTRY32`; the `vpss` display struct at RVA `0x6de124` is unused (no buffers).

## 6. Safety rules learned

1. **AutoLauncher runs one launch at a time.** A hung EXE blocks every later stick until power-off: every EXE arms
   `src/Common/Watchdog.cs`. Never call `GetWindowText` on another process's window (it blocks).
2. **A reset re-runs the attached stick at boot.** Detach (`pull`) after every run; `Drive.exe` has the 3-minute guard.
3. **One unexplained reset** (16:17:38 UTC) happened during a full HMI memory scan; since the fast path no scan has
   run and no reset recurred. Avoid full scans while the HMI is busy.
4. **Never key 03 (ON/OFF) with the key out**; key sweeps exclude it.
5. Each stick attach counts as a USB insertion: the HMI may jump to the Media screen.
6. Forbidden calls: `HMI1:` `0x11012`, `HMI1:` `0xFFF00` (**Clear Personal Data**), IDS DiagJobs (0x28–0x32).
7. The unit stays on 180 min after the radio is switched on with the key out (Radio Off Delay coding `02`, owner
   decision 2026-12-24; was 20 min). Unpowered USB on the phone (`online 0`) marks a real power-off.
8. **A crash in a factory media client can reset the unit** (2026-12-25: `GetCurrentPlaylist` on a list not ready
   killed `Svc.exe`; the unit reset ~2 min later at the next stick attach and then switched itself off with the key
   out; only the owner can switch it back on; [docs/58](58-incident-2026-12-25-media-probe-reset.md)). **Enforced by the
   tools:** `vp2stick.py pull` checks every EXE log for its end line (and Drive's uptime ABORT, watchdog kills) and
   sets the crash lock `~/research/vp2/STICK_LOCK.TXT`; `attach`/`cycle` refuse while it is set and whenever the phone
   sees no USB power; `vp2stick.py unlock` clears it only after 5 minutes of unbroken USB power with no stick attached.
   Never delete the lock file by hand.

## 7. M4 guarded answering (companion 0.5.0)

`adb shell am start -S -n com.slp.vp2companion/.MainActivity --es answer start --es answerPeers <MAC>[,<MAC>]` starts it
(from the open app; the allowlist is mandatory), `am broadcast -n com.slp.vp2companion/.ObserveControlReceiver -a
com.slp.vp2companion.OBSERVE --es cmd answer-stop` (or `answer-status`) stops it. Log: `/data/data/com.slp.vp2companion/files/m4-guarded.log`
(VIN redacted in peer names; MACs not). It holds the PCF UUID: not together with Observe or the PCF · Bluetooth mode.
The car dials the PCF record every 3–5 s while it is up, so any test with another peer must keep the car out of the
allowlist (it is then closed at once with nothing sent).

**Car test 2026-12-24: PASS.** Started with the car's MAC as the only peer; the car connected within 4 s. It polls
`GET http://192.168.1.1/app/properties?network_type=…&access_token=…&expiration_date=0&current_date=0&user_name=…&fiat_id=…&environment=PROD`
once a minute on a new TCP connection (first poll `network_type=Unknown` with `0` placeholders; after our answer
`network_type=6`, empty strings). It closes each connection with FIN and then a RST. Nothing else was asked. With
`network_type=6` LIVE shows a crossed-out connection icon and its menu and our Hello plugin work normally.

**Throughput 2026-12-24 (companion 0.5.1, `vp2shot.py net`):** our stick EXE reaches the phone with plain sockets while
the PCF link is up (the unit's only address is 192.168.1.2). 256 KB in 1.66 s = **154 KB/s**, 64 KB ≈ 135 KB/s, connect
35–70 ms (842 ms for the first one), MSS 966. The phone answers `/bench?n=N` only in guarded mode.

**NavLink 2026-12-24 (companion 0.6.0):** `adb shell am start -S -n com.slp.vp2companion/.MainActivity --es route start
--es speed 5 --es answer start --es answerPeers <car MAC> --es answerNav on`, then `vp2shot.py nav 120 --it`. The
whole mock route arrived on the unit at 1 Hz, 0 invalid, 86–243 ms per request.

**HelloNav plugin 2026-12-24:** after a stick attach the unit jumps to Media for a few seconds, so start with `wait:6000`:
`vp2shot.py drive wait:6000 key:0A wait:2500 touch:330,140 wait:8000 touch:150,214 wait:6000 shot … key:04` (BACK
closes it and stops its polling). Start the phone first (`--es route start --es speed 1 --es answer start
--es answerPeers <car MAC> --es answerNav on`, one `-S` launch).
