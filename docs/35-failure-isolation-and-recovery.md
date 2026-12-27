# 35 — Failure Isolation and Recovery Model

> **Evidence note (review 2026-12-22):** this is offline research. Unless a line says *Device*, *DEVICE* or *VERIFIED*, read
> "CONFIRMED" and "STRONG" here as **STATIC** (found in the code), not as behaviour seen on the unit. "SAFE" and "PROVEN" are not
> hardware test results either. Current truth: [24 §0](24-evidence-and-unknowns.md).

*Evidence-backed failure, watchdog, persistence, and recovery analysis derived from `image_0001.bin` (SecBL), `image_000b.bin` (SWL OS), `image_0019.bin` (Main OS `WDOG`), `CVTOAPPMANAGERDRV.DLL`, `HS_VP2HMI.DLL`, `UConnectApp.exe`, `UConnect.Utility.dll`, and `CVTOPCFLINKSRV.DLL`.*

---

## 1. Multi-Tier Watchdog & Boot-Recovery Architecture (**STATIC** — code paths read, none exercised)

> **Do not rely on any automatic recovery.** The bootloader fallback below is a code path in `image_0001.bin`. Its threshold, trigger conditions and real behaviour on this unit are UNKNOWN. **No recovery route is proven** if the unit stops booting before AutoLauncher starts.

The VP2 separates **hardware/OS survival** from **third-party application failures** by design:

1. **Layer 1 — Secondary Bootloader (`image_0001.bin` + backup `image_000d.bin`):**
   - `BL_get_nofBootfailure` (`0xb628`) reads the OS boot failure counter from the PIC MCU / InfoLog (resets `0xFF` → `0`).
   - `BL_FallbackEval` (`0x21298`–`0x214a8`) appears to escalate `FallbackLevel` across boot modes after repeated boot failures, with **`BM_SWL`** as the last resort (`"No fallback available for bootmode %d, using BM_SWL..."`).
   - `BL_BootModeEval` (`0x21590`–`0x215e0`) also honors PIC startup reasons `'ForcedSWL'` (boots UDLR/SWL OS `image_000b.bin`) and `'ForcedTSW'` (boots Test OS `image_000a.bin`).
   - Inside SWL OS (`image_000b.bin`), `SMDMediaWaitForRecoveryScreen` (`0x65bb10`) displays `ssw_SWLBasicGUI.dll`'s recovery screen waiting for a signed USB SWL update if NAND/OS is damaged.
2. **Layer 2 — WinCE OS Process Watchdog (`image_0019.bin` `WDOG` / `NOH`):**
   - Factory core processes (`entAudio`, `ADV7180`, `HS_VP2HSSERVICES`, `sswSysLifecycle`, etc.) register with **`ProcessWatchdogStart2`** (`0x479430`, `"WDOG: ProcessWatchdogStart2"`). A dead or hung OS-critical process triggers a hardware/PIC reset.
   - **Isolation (STATIC):** Neither Uconnect LIVE plugins (`PLUG_*`) nor standalone AppManager apps register with `WDOG` — they should not trigger an OS-level WDOG reset unless they crash or starve a shared system service (e.g., via malformed `HMI1:` `0x11012` buffers into `HS_VP2HSSERVICES.EXE`).
3. **Layer 3 — AppManager Watchdog (`CVTOAPPMANAGERDRV.DLL` `DAM1:` `0x22`/`0x25`):**
   - Monitors only registered AppManager EXEs that opt into `RegisterWatchdog` (`UConnectApp.exe` uses `65535 ms` timeout, refreshed every `10,000 ms`; `UpdateManager.exe` omits it).
   - Start timeout retry cap: **3 attempts** (`0x100432d4: cmp r0, #3; bhs`).
   - Watchdog timeout retry cap: **2 attempts** (`0x1003e91c: mov lr, #2`, decremented at `0x1003e8d8`; `"Max watchdog retries reached"`). After exhausting retries, AppManager stops restarting the app; factory Radio/CD/USB/BT/HMI remain untouched.
4. **Layer 4 — Uconnect LIVE Host Isolation (`UConnectApp.exe`):**
   - `InitDoneManager` enforces a **4.5-minute (270 s)** completion guard (`"Some threads did not notify their execution done status in 4.5 minutes. InitDoneMnager will be close"`). `UConnectApp.amf` sets `extendedInit = 255` s, so this guard is **longer** than the AppManager timer, not shorter. The effect if LIVE init ever stalls is UNKNOWN.
   - **Known Host Hazard (STATIC, IL only; not reproduced on the unit — why 0.1 was not shown was never isolated, 02 §5):** `UConnectApp.exe` invokes `PlugIn.InitOnHMIThread` at boot **with no `try/catch`** — an unhandled exception in a plugin's `InitOnHMIThread` crashes `UConnectApp.exe` (which AppManager restarts up to 2–3×). `SafePlugin` reduces this risk by building no UI in `InitOnHMIThread` and catching in its lifecycle overrides. It does **not** guard widget paint, button clicks, timers or worker threads.

---

## 2. Twelve-Scenario Failure Isolation & Recovery Matrix

| # | Failure Scenario | Immediate Impact | Affects Factory Radio/CD/USB/BT/Phone? | Severity | Recovery Mechanism & Confidence |
|---|---|---|---|---|---|
| **1** | **LIVE Plugin Init/Startup Exception** (e.g., unhandled throw in `InitOnHMIThread`) | `UConnectApp.exe` drops plugin (in `Init`) or crashes & restarts (in `InitOnHMIThread`, up to 2–3×) | **No** (separate process from `HS_VP2HMI`, `entAudio`, `entRadio`, `CVTOBTPHONE`) | **Low–Medium** | **CONFIRMED:** AutoLauncher stick deletes `PROG\PLUG_<Name>.bin` & folder; `SafePlugin` lowers the chance of a host crash (lifecycle overrides only). Removal scripts have never run on the unit. |
| **2** | **Standalone App Startup Failure** (crash before `RegisterToAppManager`, or `StartTimeout` expires) | AppManager retries up to **3×** (`0x100432d4`), then marks app failed. If `AutoStart=0`, **never triggers at boot**. | **No** | **Low** (with `AutoStart=0`) | **STRONG:** User presses hardware Back/Radio; remove app files + two-layer registry rollback. |
| **3** | **Runtime Crash or Hang** (unhandled exception / infinite loop on UI thread) | Plugin: stalls/crashes `UConnectApp.exe` (`65.5 s` watchdog kills & restarts up to 2×). Standalone (`AutoStart=0`): process exits or stays hung until user switches away. | **No** (DSP/audio/BT/HMI unaffected) | **Low** (standalone) / **Medium** (plugin) | **CONFIRMED:** Hardware `RADIO`/`MEDIA`/`Back` immediately reclaims HMI focus (`FLR_USER_INPUT`); ignition cycle clears process state. |
| **4** | **AppManager Restart / Hang (`CVTODAM.EXE`)** | APPS shortcuts fail over to `HS_VP2HMI` `getSCListFromRegistry` (`0x10273184`); `UConnectApp` won't launch until reboot. | **No** (Radio/CD/USB/BT/Settings unaffected) | **Medium** | **STRONG:** Ignition cycle restarts `CVTODAM.EXE`. |
| **5** | **Watchdog Timeout** (`UConnectApp` fails to refresh within `65.5 s`) | `CVTOAPPMANAGERDRV` terminates & restarts `UConnectApp.exe` (max **2×**, `0x1003e91c`). | **No** | **Low–Medium** | **CONFIRMED:** Never block UI thread on network/file I/O — run HTTP/decode on background thread and `BeginInvoke` quick paint only. |
| **6** | **Focus Loss & Recovery** (RVC engage, incoming HFP call, Volume popup, hardware `RADIO`/`MEDIA`) | `HS_APPFOCUSMANAGERDLL` revokes focus (`FLR_USER_INPUT`/`FLR_OTHER`); `HS_CAFEGRAPHICSACCESSDLL` (`0x10001524`) rejects draw calls cleanly (error 4); the images stay cached unless another app that is not the factory's draws meanwhile (corrected 2026-12-27, [33](33-graphics-and-multimedia-performance.md) §2). | **No** (factory RVC/Call always wins priority!) | **Negligible** | **CONFIRMED:** Handle `VisibilityChanged`/`FocusChanged`, pause timers when hidden, re-invalidate on regain (the framework sends images again where needed). |
| **7** | **Screen Rendering Failure / Video Heap Exhaustion (`ECS1:`)** | `cafeuAllocBitmap` fails (`not enough video memory`) if app abuses `LoadImageToCache`; malformed `0x11012` (`ChangeImgRes`) could crash `HS_VP2HSSERVICES.EXE`! | Normal `DrawImage` fail: **No**. Crashing `HS_VP2HSSERVICES`: **YES (HMI black/reboots!)** | **Low** (normal GUI) / **CRITICAL** (`0x11012`) | **CONFIRMED:** Never call `0x11012`; never cache dynamic frames in `LoadImageToCache`; keep `ImageResourceCache` to small static icons. |
| **8** | **RAM Exhaustion (`OutOfMemoryException`)** | WinCE 6.0 has 2 GB per-process VA and 167.18 MB physical RAM (`0x81950000`–`0x8C07E000`). Managed leak throws `OOM` in app/host; extreme native leak (`IMAGING.DLL` undisposed bitmaps) degrades whole OS until reboot. | Mild: **No**. Severe OS-wide leak: **Degrades BT/HMI** | **Medium** | **CONFIRMED:** Deterministically `.Dispose()` every `Bitmap`/`IImage`/`Stream`; cap working set `< 4 MB`; monitor via `GlobalMemoryStatus`. |
| **9** | **NAND Storage Exhaustion** | AppManager/hive saves (`RegFlushKey`), trace logs, or subscription XML writes fail. | Potential **hive-flush failure** or factory settings loss | **High** | **STRONG:** Never write unbounded trace logs to `\Applications\` or `\NAND Flash\`; cap/rotate trace files to `< 64 KB` or write only to USB stick. |
| **10** | **Registry Corruption (`HKLM\Applications` vs WinCE System Hive)** | Corrupted `HKLM\Applications` breaks APPS menu / `UConnectApp` launch; corrupted `boot.hv`/`default.hv` or `EmbReg` could stop the unit booting; whether `BM_SWL` fallback would then help is UNKNOWN. | `HKLM\Applications`: **APPS menu only**. System hive / `EmbReg`: **ENTIRE UNIT** | **High** (`HKLM\Applications`) / **CRITICAL** (System hive) | **CONFIRMED:** Because `dam_initThread` (`0x100283cc`) skips `.reg` import while `HKLM\Applications` exists, live `HKLM` edits require a verified two-layer rollback (live key delete + `.reg` restore). Never touch system hives or `EmbReg`. |
| **11** | **Ignition Shutdown Mid-Activity** | `CPowerStateMgr` sends `WM_APPMGR_STOP_APP (0x0604)` + power/clamp notifications; after shutdown delay, WinCE flushes TFAT/hives and cuts power. | **No** (if app does not hold open writes to NAND) | **Low** | **CONFIRMED:** Avoid writing to NAND during driving; close files immediately; exit cleanly on `0x0604`. |
| **12** | **Bluetooth / PCF Disconnection** | `CVTOPCFLINKSRV` tears down RAS/`COM8:` and redials ~0.8 s later; `UConnectApp` resets poll timer to `LongWait` (60 s) and uses cached XML; pending `HttpWebRequest` times out (`15 s` or custom `2 s` timeout). | **No** (Radio/CD/USB unaffected; HFP/A2DP independent) | **Negligible** | **CONFIRMED (Static + Stage B2):** Use short HTTP timeouts (`1.5–2 s`) on worker thread and render clean "Phone Disconnected" UI state. |

---

## 3. Credible Rollback Path vs. Irrecoverable Brick Risk

| Change Category | Rollback Path | Brick Risk | Verdict |
|---|---|---|---|
| **`PROG\PLUG_<Name>` LIVE Plugin** (Rule #5: `PLUG_Hello*` only) | AutoLauncher USB script deletes `PLUG_<Name>.bin` + folder (`vp2plug.py` / `remove-hello2`). Even if `UConnectApp` crashes, `ALA1:` (`SSW_AUTOLAUNCHER.EXE`) runs independently! | **Low (STATIC); removal never run on the unit** | **SAFEST KNOWN TIER** — Rule #5 currently covers `PLUG_Hello*` names only |
| **Standalone AppManager EXE (`AutoStart=0`, `AppSCButton2..5`)** | AutoLauncher USB script deletes `\Applications\<AppName>\`, deletes live `HKLM\Applications\<AppName>` + `HKLM\Application_Manifests\<AppName>`, restores backed-up `.reg` files. | **Low–Moderate** (if live `.reg` backup & two-layer rollback verified first) | **Deferred Tier 2** (needs live `.reg` dump + owner lift of Rule #5) |
| **Modifying `\ResFiat\resource.file`, `HS_VP2HMI.DLL`, system DLLs, WinCE hives (`boot.hv`/`default.hv`), `EmbReg`, CAN/PROXI, or flashing firmware** | No guaranteed user-level rollback if `HS_VP2HSSERVICES` or `SSW_AUTOLAUNCHER` fails to start; a signed SWL recovery stick (`BM_SWL`) might help but is unproven; the worst case is bench NAND/JTAG repair. | **CRITICAL (Bricking risk)** | **DO NOT ATTEMPT** |
