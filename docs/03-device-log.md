# 03 — Device log: every contact with the car and head unit

Chronological. **Result** uses: VERIFIED (seen on the unit or in data from it), OWNER (owner's observation), FAILED. The detailed
write-up of each step is the linked archive doc; raw outputs are in `docs/assets/` and `~/research/vp2/`.

## Unit

- 2016 Alfa Romeo Giulietta, Continental Uconnect VP2 5" (non-nav, EURO, BT/FM/AM/CD, no DAB). This is the owner's daily car;
  treat it with the stricter rules.
- Before: baseline 11.02.00.00, LIVE 5.9.6, Update Manager 5.4.1, TPI 5214, HW 0.0.3.1, FW 0.0.0.2.
- **Now:** 12.00.24.01, Uconnect LIVE **5.18.2**, HelloApp 0.2 installed.

## Log

| Date | Step | What was done | Result | Doc |
|---|---|---|---|---|
| 2026-12-17 | Firmware update | Owner ran the official-format 12.00.24.01 package from a verified stick (456/456 files by hash, 49 signatures OK) | OWNER: success; engineering menu 12.00.24.01; BT had to be re-paired; BT music OK | archive/32 |
| 2026-12-20 | S1 Stage A | Spare phone paired with the car (HFP), btsnoop on, PCF service not advertised | VERIFIED: ~9 s after HFP connects, the VP2 SDP-searches UUID 2AA1B750 twice, then never again in that session | archive/62 |
| 2026-12-20 | S1 Stage B | Observe-only PCF listener on, BT toggled | No new search, 0 links (negative result cached per session, INFERRED) | archive/63 |
| 2026-12-20 | S1 Stage B2 | Observe on **before** an ignition cycle | VERIFIED: the VP2 connected RFCOMM and sent SLIP/TCP SYN 192.168.1.2:49155 → **192.168.1.100:50001** (SWL MediaDetector/LT server: **never answer**); redials 0.8 s after close | archive/64 |
| 2026-12-20 | HelloApp stage 1 | AutoLauncher probe stick (stick-only writes, 3 argument forms) | VERIFIED: launcher active, volume `\Hard Disk`, digest gate accepts `d00e2ff5…`, `CMD.EXE /C` works, no `/C` fails | archive/65 |
| 2026-12-20 | Stage 2 / 2b | Read-only `dir` listing stick | VERIFIED: no `\Applications\UConnectApp`; the LIVE host exists only as the signed CAB in `\preloadedApps` (never activated) | archive/66 |
| 2026-12-20 | LIVE install | Official USB app path: genuine signed `UConnectApp.CAB/.amf/.amf.sig/.png` in `\Applications\` on the stick | OWNER: "Installazione applicazioni effettuata"; Uconnect LIVE 5.18.2 in APPS | archive/67 |
| 2026-12-21 | Stage 3 install | Guarded `install.cmd`: listing, host/layout guards, `md`, copy | FAILED (`I9_FAILED`). VERIFIED: `PROG` exists with the 8 factory plugins, 82.6 MB free. Stopped at `if not exist "<folder>"`; no copy ran. Left 2 empty folders | archive/68 §7 |
| 2026-12-21 | Stage 3c | `install2.cmd`: accepts the empty folder, four copy forms | FAILED (`J9_FAILED`), same folder test. **Root cause VERIFIED: CE `IF EXIST` is false for folders** | archive/68 §9 |
| 2026-12-21 | Stage 3c corrected | Folder tests removed | VERIFIED `J9_INSTALLED`: 5 files of HelloApp 0.1 in `PLUG_HelloApp`, sizes match | archive/68 §10 |
| 2026-12-21 | 0.1 load test | Owner opened the LIVE menu | OWNER: only "Uconnect LIVE" + "Efficient Drive"; **no Hello** (photos `assets/helloapp-s4/`) | archive/68 §11 |
| 2026-12-21 | Stage 4 logs | Read-only stick: `dir` + copy `DATA\*` to the stick, empty `uconnectlogs\`, ignition off with the stick in | VERIFIED: `DATA` = only `UconnectApp.usersettings`; no host log (ignition off does not call `SaveLog`) | archive/68 §11 |
| 2026-12-21 | **Stage 5: HelloApp 0.2** | EcoDrive-shaped plugin in a new folder `PLUG_Hello2`; old `PLUG_HelloApp.bin` deleted | **OWNER: WORKS.** Hello appears in the LIVE menu, opens, Tap raises the counter. No ignition cycle needed (LIVE took longer to open, then Hello was there). VERIFIED: `K9_INSTALLED`, old `.bin` gone; plugin trace: ctor/Init 20:13:41 (same minute as the install), InitOnHMIThread, Start on tap, widget created, no exception (`assets/helloapp-s5/`) | [02](02-plugin-guide.md) |

| 2026-12-21 | Regression | Owner checked the unit after 0.2 | OWNER: everything works | — |
| 2026-12-24 | **Phone as stick** (1) | Spare Redmi via `tools/vp2stick.py`, FAT32 image with one text file, no AutoLaunch, on the car's USB port | VERIFIED: the unit configured the gadget at high speed with 500 mA in about 1 s; on re-insertion it read about 1 MB in 71 requests (FAT + directory) and wrote nothing (gadget thread `/proc/<pid>/io`) | [02](02-plugin-guide.md) §6 |
| 2026-12-24 | **Phone as stick** (2) | Legacy read-only `logs` stick (`autolaunch.py logs`), `cycle` then `pull` over WiFi adb | VERIFIED `G9_DONE`: AutoLauncher ran `CMD.EXE` from the phone within 10 s (about 61 KB written to the image). Unit tree vs 21 Dec: only the expected `PLUG_Hello2` and `HelloTrace.txt`; free 82.3 MB. Trace: LIVE loaded Hello 0.2 on this boot (ctor, Init, InitOnHMIThread). No `COUNT` file seen on the stick. Raw output in `~/research/vp2/readback/20261224-phonestick-logs/` | [02](02-plugin-guide.md) §6 |
| 2026-12-24 | **M1 session 1: HelloApp 0.3.0 install** (go B) | `vp2plug.py install` tree (DLL `d2bd7b66…`) on the phone-stick, attached remotely 14:09 UTC, owner not in the car | VERIFIED `N9_INSTALLED`: `PLUG_Hello_v0_3_0` with 5 files, sizes match the build; `PLUG_Hello2.bin` deleted (no other change); 82.2 MB free. Script finished within 10 s. No `Hello_v0_3_0Trace.txt` yet (LIVE not opened; 0.2 still loaded from this boot). NOT done: plan steps 1.2 (pre-check of radio/BT/LIVE) and 1.4 (open LIVE) | [42](42-m1-m3-test-plan.md) |
| 2026-12-24 | Check after session 1 | Owner opened Hello ("works"), then a read-only `logs` stick via the phone | OWNER: Hello works. VERIFIED: that was **0.2 from memory**: `HelloTrace.txt` (0.2) has Start 16:16 and 16:17 (unit clock) with no new ctor since 15:56 (no ignition cycle); no `Hello_v0_3_0Trace.txt` exists. 0.3.0 files still in place. 0.3.0 still to be judged after an ignition cycle | [42](42-m1-m3-test-plan.md) |
| 2026-12-24 | **Own EXE: Shot.exe** (screenshot, read-only) | `tools/vp2shot.py take` via the phone-stick; `CMD.EXE /C shot.cmd` runs `"\Hard Disk\AutoLaunch\Shot.exe"` (unsigned .NET CF 3.5, built with mcs) | **VERIFIED: an unsigned managed EXE from the stick runs on the unit** (log, rc=0, about 0.35 s); `GetSystemMetrics` = **400x240**. The GDI capture (`GetDC(NULL)` + `BitBlt`) was **all black** (every byte 0) while the radio was on with the key out: either the display was dark, or the HMI draws on a layer GDI cannot see (UNKNOWN) | — |
| 2026-12-24 | Shot.exe context | Owner: the screen **was on** (radio) during the black capture | VERIFIED: GDI `GetDC(NULL)`/`BitBlt` does not see the factory HMI; it draws on a layer GDI cannot read (likely the display controller's overlay, INFERRED) | — |
| 2026-12-24 | **Proc.exe list** (read-only) | Own EXE: Toolhelp process list + top-level windows | VERIFIED: 27 processes incl. `hs_vp2HSServices.exe` (owns the visible `MIBE_APP_WINDOW` "Fiat VP2" = factory HMI), `UConnectApp.exe` (one process, CF forms `#NETCF_AGL_BASE_`), `ssw_AutoLauncher.exe`, `cvtoPCF.exe`, `cvtoDAM.exe`. **Then it hung**: `GetWindowText` on another process's window sends WM_GETTEXT and blocks if that thread does not pump | — |
| 2026-12-24 | AutoLauncher blocked | Next two sticks (Proc list v2, proven `logs`) | VERIFIED: the unit mounts and reads the stick (about 1 MB) but **runs nothing**: AutoLauncher starts one launch at a time and our hung Proc.exe/CMD.EXE still holds it. Cleared only by a power cycle. Fix: `src/Common/Watchdog.cs` (self-terminate after a deadline) in every own EXE; no cross-process `GetWindowText`. Option A (LIVE restart) not run | — |
| 2026-12-24 | Power cycle (owner) | Owner's ignition cycle with the radio off; phone watcher on USB state | VERIFIED: USB unpowered 14:34:51–14:35:57 UTC (66 s), then a fresh boot (new PIDs, AutoLauncher free). The stick ran early in boot, before `cvtoDAM`/`cvtoPCF`/LIVE existed. With the radio on and the key out the unit had stayed up | — |
| 2026-12-24 | **0.3.0 load** (M1 2.4, first half) | Read-only `logs` stick after the power cycle | VERIFIED: `Hello_v0_3_0Trace.txt` ctor 16:39:42, Init appCode=990100, InitOnHMIThread; `HelloTrace.txt` (0.2) has no new entry. Screen checks 2.4–2.8 still open | [42](42-m1-m3-test-plan.md) |
| 2026-12-24 | **Tap.exe selftest** | Own 40x40 topmost non-activating window; `WindowFromPoint` check, then `mouse_event` tap | VERIFIED: the window got WM_LBUTTONDOWN at (20,20) and WM_LBUTTONUP; foreground unchanged; nothing reached the factory UI | — |
| 2026-12-24 | **Erg.exe read** (read-only) | Own EXE: `ERG1:` IOCTL 1 (`IOCTL_ERG_READ_DATA`, in `{0xFF, key}`) as the lifecycle does | VERIFIED: Radio Off Delay coding SOT = `00` (20 min) on `0x010081AE`, `0x010084AD`, `0x0100859A`; user ROD byte `0x0500814D` = `01`. STATIC: boot timer = `MapRodToDelayTime(GetIndexConfig)`: SOT 0/1/2 → 20/60/180 min; the menu (Off/20 min) only writes the user byte | — |
| 2026-12-24 | **Radio Off Delay coding change** (owner lifted Rule 1 for these 3 bytes, in writing, 2026-12-24) | `Erg.exe write KEY 02 00` (IOCTL 9 `IOCTL_ERG_WRITE_DATA_EX`, guarded by current == `00`, read back) | VERIFIED: `0x010081AE`, `0x010084AD`, `0x0100859A` now `02` (SOT 2 = 180 min, STATIC). Read at boot, so effective from the next start; persistence across a power cycle still to check | — |
| 2026-12-24 | **Fb.exe: real screenshots** (read-only) | Own EXE: `ReadProcessMemory` on `hs_vp2HSServices.exe`, full user-space scan (64 KB probes, ~15 s) for `eCLIB_AllocShared` headers `{size, virt, phys, 0x900DF00D}` | VERIFIED: 73 shared blocks in the HMI heap (`0x004F11C0`..), six 400x240 RGB565 surfaces (192000 B, stride 800) + 99840 B 8-bit planes (stride 416, likely alpha). Three surfaces show the live Radio screen (AM 576 kHz, clock 17:20/17:21), one the Alfa Romeo background, two are empty. Toolhelp module walk needs `TH32CS_GETALLMODS` + 0x434-byte `MODULEENTRY32`; the vpss display struct is unused (zero buffers) | `tools/vp2shot.py fb` |
| 2026-12-24 | **Bezel key injection** | `Drive.exe key:KC`: `IDS1:` IOCTL 0x14 with `{0x00, pressed, 0xFF, keycode}` (sendBtnMsg layout); byte 3 is the **key code** (front map index), not the common ID | VERIFIED: kc 08 opened Impostazioni (SETTINGS, common ID 0x0E); kc 01 = MUTE (icon; mute is reset at power-up); kc 02 = SCREEN OFF ("Toccare lo schermo per accendere"); **kc 03 = ON/OFF**: twice the unit shut down 11–22 s after it (key out). Radio Off Delay bytes still `02` after a power cycle | — |
| 2026-12-24 | **Remote navigation + M1 2.4/2.5** | `Drive.exe`: key 0A (MORE/APPS) → IDS touch (330,140) Uconnect LIVE → LIVE menu → touch Hello tile; 5 IDS touches on Tap (105,185) | VERIFIED: key codes 04/05/00 no effect on Radio, 06 MEDIA, 07 RADIO, 09 PHONE, **0A MORE/APPS**. GWES `mouse_event` does not reach the HMI; **IDS touch messages do** (`{0x52 down / 0x12 up, 0, x, y}`). Hello 0.3.0 opens from the LIVE menu, full 400x240 (LIVE top bar not drawn), **Taps: 5** after five touches (2.5 PASS). LIVE reopens its last app; screens fall back to the audio source after about a minute idle. Drive arguments are cut at 256 chars → `@STEPS.TXT` | [42](42-m1-m3-test-plan.md) |
| 2026-12-24 | **Unexpected reset** | Next `Drive.exe` run, during its first full HMI memory scan (16:17:13 UTC) | VERIFIED: USB power lost 16:17:38–16:17:44 (whole-unit reset, clock back to 2014-01-01); the still-attached stick re-ran at boot on a blank standby HMI; unit off at 16:19:31. Cause UNKNOWN; most likely the 15 s ReadProcessMemory scan of `hs_vp2HSServices.exe` tripping the process watchdog (docs/35 layer 2), not proven. Mitigations: Drive refuses to run with uptime < 3 min; known surface addresses checked by header (fast path), full scan only as fallback | — |

## What is on the unit now (beyond factory + LIVE)

| Path | Content | Evidence |
|---|---|---|
| `\Applications\UConnectApp\PROG\PLUG_Hello_v0_3_0\` | `Hello_v0_3_0App.dll` (0.3.0), `PLUG_Hello_v0_3_0.bin`, `ICONS\` ×3 | VERIFIED (N7 listing, 2026-12-24) |
| `\Applications\UConnectApp\PROG\PLUG_Hello2\` | `Hello2App.dll` (0.2) + `ICONS\` ×3; **`.bin` deleted 2026-12-24** (retired, not loaded from the next start) | VERIFIED (N_PROG_S) |
| `\Applications\UConnectApp\PROG\PLUG_HelloApp\` | 0.1 `HelloApp.dll` + `ICONS\` ×3; `.bin` deleted by stage 5 | VERIFIED (K1/K7) |
| EmbReg `0x010081AE`, `0x010084AD`, `0x0100859A` (Radio Off Delay coding SOT) | `02` (factory `00`). **Undo:** `vp2shot.py erg write <KEY> 00 02` for each key | VERIFIED (read back 2026-12-24) |
| `\Applications\UConnectApp\DATA\HelloTrace.txt` | 0.2 step trace (≤ 16 KB) | expected (the stick copy was read) |

## Lessons

1. Run **read-only probes before any write**, and send **every** command's output to the stick. The silent `copy` in stage 3
   cost a car trip.
2. On CE, **test files, never folders**.
3. When the host drops a plugin silently, **copy a factory plugin's shape** (EcoDrive) and **trace inside the plugin**. The
   host's own log is not reachable at ignition off.
4. Each stick result was read **before** the next ignition cycle. Keep doing that.
5. **Every own EXE needs a self-kill watchdog.** One hang blocks the AutoLauncher until the unit powers off, and with it every later stick.
