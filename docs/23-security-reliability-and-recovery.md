# 23 — Security, Reliability, and Recovery Assessment

> **Evidence note (review 2026-12-22):** this is offline research. Unless a line says *Device*, *DEVICE* or *VERIFIED*, read
> "CONFIRMED" and "STRONG" here as **STATIC** (found in the code), not as behaviour seen on the unit. "SAFE" and "PROVEN" are not
> hardware test results either. Current truth: [24 §0](24-evidence-and-unknowns.md).

This chapter documents the platform's defensive trust boundaries, cryptographic verification architecture, operational failure modes, and recovery constraints so future engineering stays strictly within reversible, low-risk boundaries.

---

## 1. Platform Trust & Verification Boundaries (CONFIRMED, Static)

| Mechanism | Verification Applied | Where Checked | Architectural Consequence |
|---|---|---|---|
| **Firmware Updates (SWL)** | **RSA-1024** signatures (128-byte `.sig` per file/fragment + `CRC.16`) checked against embedded public keys (`FGA_public_KEY.DER`, `SWL_PUBKEY.DER`, `Sprint_Public_Key.DER`). | `SSW_SWLMEDIADETECTOR.DLL`, `SSW_SWLMANAGER.DLL`, `UPDATEVALIDATOR.DLL` | Unmodified signed firmware only; custom/patched fragments are rejected by SWL. |
| **AppManager CAB Install** | **RSA-1024** `.amf.sig` check (`checkPubkey`, `checkSignatureWithInternalPubKey`, `checkSignatureWithSWLPubKey`) + **SHA-1** check of CAB and 3 PNG icons + `checkEnvironment`. | `CVTOAPPMANAGERDRV.DLL` (`USBScan`, `OTAScan`, `PLAScan` **only**) | Official USB/OTA/PLA installation accepts only signed FCA/Continental packages (verified with LIVE 5.18.2). Boot (`dam_initThread`) and launch (`performStartApp`) do **not** re-verify RSA signatures. |
| **AutoLauncher (`ALA1:`)** | **Custom-IV SHA-256** digest of the target executable binary listed in `\Hard Disk\AutoLaunch\Autolaunch.txt` (does **not** hash command-line arguments or `.cmd` scripts). | `SSW_AUTOLAUNCHER.DLL` (custom IV at file offset `0x168c`–`0x16a8`) | Accepts the unit's own `CMD.EXE` (`d00e2ff5…` on 12.00.24.01) executing guarded `.cmd` scripts via `/C`. |
| **Uconnect LIVE Plugin Loader** | Descriptor protobuf parse (`PLUG_<Name>.bin`) + `Assembly.LoadFrom` on `*app.dll`. **No signature, strong-name, or ID allowlist check.** | `UConnectApp.exe` (`PluginEnumerator`, `LoadAppAssemblyInstance`) | Allows installing our own CF 3.5 plugins cleanly under `PROG\PLUG_<Name>\` (proven with `HelloApp 0.2`). |
| **CAN Diagnostics (`DSR1:`)** | AUTOSAR UDS `0x27` SecurityAccess (seed/key) + external-tester check (`"Coding over USB not allowed!!"`). | `ssw_DiagServer.dll` | Strictly off-limits (Hard Rule #1). |
| **CAN Signal Transmit** | Per-signal allowlist in `DEVDRIVVEHICLEACCESS.DLL` (`"Signal is not allowed to send"`). | `DEVDRIVVEHICLEACCESS.DLL` | Strictly off-limits (Hard Rule #1). |

---

## 2. Operational Reliability & Failure Modes

| Hazard | Technical Root Cause | Blast Radius | Mitigation in Place |
|---|---|---|---|
| **Plugin Exception at Boot (`InitOnHMIThread`)** | `UConnectApp.exe` `UpdateHomeForNotSubscriptionRelatedApps` invokes `InitOnHMIThread()` in a loop with **no `try/catch`**. | Crashes `UConnectApp.exe`; AppManager retries 3× then stops LIVE. | `SafePlugin` keeps `InitOnHMIThread()` a trace-only no-op and creates UI lazily on `Start()`. |
| **Plugin Worker-Thread Exception** | Unhandled exception on any .NET CF 3.5 background thread terminates the host process. | Kills all of Uconnect LIVE (EcoDrive + custom plugins). | Mandatory top-level `try/catch` around every worker loop, timer, paint and input handler. `SafePlugin` covers **only** its lifecycle overrides; each plugin must add the rest. |
| **HMI Thread Blocking / Watchdog Kill** | `UConnectApp.exe` registers a 65.5 s watchdog (`RegisterWatchdog(hWnd, 65535)`) refreshed every 10 s on a WinForms timer; `BasicPcfConnection` blocks up to 120 s if called synchronously. | Freezes LIVE UI and triggers AppManager watchdog kill/restart. | Never perform network/disk I/O on the HMI thread; use worker thread + `BeginInvoke` latest-wins updates. |
| **Answering `192.168.1.100:50001` over PCF** | `SSW_SWLMEDIADETECTOR.DLL` probes `192.168.1.100:50001` for SMB software-load/trace server (`SWL_SHARE`). | Could inadvertently trigger network SWL/trace behavior on the live unit. | **Hard Rule #6:** Companion must strictly allowlist `192.168.1.1:80` and drop all traffic to `.100` or port `50001`. |
| **CE `CMD.EXE` `IF EXIST` Folder Bug** | On WinCE 6.0 `CMD.EXE`, `IF EXIST "<folder>"` always evaluates **false** (broke stages 3 & 3c). | Aborts install/removal scripts or skips guards. | Never test folders with `IF EXIST`; test files only, create folders unconditionally with `md`, and run `tools/tests/test_autolaunch_s3.py` & `test_vp2plug.py` on every generated script. |
| **Locked Loaded DLL During Upgrade/Removal** | A DLL already loaded via `Assembly.LoadFrom` into running `UConnectApp.exe` can stay locked or shadow an updated DLL of the same name. | New build ignored or delete fails. | `tools/vp2plug.py` uses unique versioned folders & assembly names (`PLUG_<Name>_vM_m_p`, `<Name>_vM_m_pApp.dll`) and retires old versions by deleting only their `.bin` first. |
| **Corrupted Registry / System File (`HS_VP2HMI.DLL`, `resource.file`, `HKLM\Applications`)** | `HS_VP2HMI.DLL` owns display/focus/anti-theft; `dam_initThread` skips `.reg` import if `HKLM\Applications` exists. | Black screen, broken APPS menu, or boot failure before `ALA1:` starts. | **Hard Rule #5:** All writes restricted strictly to `PROG\PLUG_Hello*`. Any other folder name, such as `PLUG_VP2Nav`, needs the owner to extend the rule in writing. Never touch `\WINDOWS\`, `\ResFiat\`, or `HKLM` without explicit recovery proof and owner sign-off. |

---

## 3. Recovery Architecture & Limits

### 3.1 Built-In Firmware Redundancy (Static Analysis)
- **Dual Bootloaders (`image_0001.bin` & `image_000d.bin`)** and **Dual SWL OS Slots (`0x0B` & `0x18`)** exist specifically to survive interrupted firmware updates.
- **Boot-Failure Counter (`BL_get_nofBootfailure` in `image_0001.bin`):** Tracks consecutive boot failures in Infolog. Whether crossing the threshold automatically boots SWL OS (`0x0B`) to accept a USB recovery stick (`\Hard Disk\Auto\`) is a **HYPOTHESIS**. Static reading of `BL_FallbackEval` ([35](35-failure-isolation-and-recovery.md) §1) shows a path to `BM_SWL`, but its threshold and trigger are unknown. It has **never been verified** on a VP2 5" unit and must **never** be relied upon as a safety net.

### 3.2 Practical Recovery Tiers for Our Project
1. **Plugin-Level Rollback (Low Risk — Standard Operating Mode):**
   - `tools/s2/autolaunch.py remove-hello2` (`REMOVE_HELLO2_ALL_CMD`) and `tools/vp2plug.py remove <FOLDER>` delete `PLUG_<Name>.bin` **first** (immediately stopping `PluginEnumerator` discovery on next host load), then remove listed DLLs/icons and empty directories with plain `rd` (never `rd /S`).
   - *Note:* Neither removal script has been executed on the live unit yet (offline unit-tested only).
2. **If a Change Prevents Boot Before AutoLauncher Starts:**
   - **No recovery route is known** without opening the unit (which violates Hard Rule #3). Keeping all custom software strictly inside `PROG\PLUG_*` keeps our code out of the boot-critical files, so the OS, radio, Bluetooth and AutoLauncher are **expected** to start even if a plugin fails (STATIC). This is not a guarantee: a plugin still shares RAM, NAND and the HMI drawing service with the factory software, and plugin failure has not been tested on the unit.
