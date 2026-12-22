# 28 — Bluetooth, PCF, and Phone Communication Findings

> **Evidence note (review 2026-12-22):** this is offline research. Unless a line says *Device*, *DEVICE* or *VERIFIED*, read
> "CONFIRMED" and "STRONG" here as **STATIC** (found in the code), not as behaviour seen on the unit. "SAFE" and "PROVEN" are not
> hardware test results either. Current truth: [24 §0](24-evidence-and-unknowns.md).

*Synthesis of newly completed IL analysis of `UConnect.Utility.dll` (5.18.2.21993) and `CVTOPCFCONNMGR.DLL` / `CVTOPCFLINKSRV.DLL` combined with verified live car observations (S1 Stages A, B, B2). Nothing has been transmitted to the live head unit.*

---

## 1. Does Uconnect LIVE 5.18.2 Initiate a Connection to `192.168.1.1:80`?

**Static Answer:** **YES — CONFIRMED by IL** (`UConnectApp.exe` + `UConnect.Utility.dll`).
**Live Car Status:** **UNKNOWN — NOT YET OBSERVED** (requires passive Experiment M3).

### Exact Static Execution Chain (**CONFIRMED**)
1. `UConnectApp.amf` configures `autoStart = true` (`autoStartPriority = 50`), so AppManager starts `UConnectApp.exe` automatically at boot (**CONFIRMED**).
2. `UConnectApp.PresenterController::InitializationCompletionSteps` unconditionally calls `ConnectionManager.Init(hWnd)` and `ConnectionManager.StartMonitoring()` at startup — **without requiring a Uconnect LIVE account or the user opening the LIVE menu** (**CONFIRMED** IL).
3. `UConnect.Utility.ConnectionManager::Init` (`IL_0033`–`IL_0110`):
   - Calls `IPCFClient.RegisterApplication(hWnd)` (`CVTOPCFCONNMGR.DLL` `PCM1:`).
   - Calls `CSDKBTApp.RegisterApplication(hWnd)` and `CSDKPhoneApp.RegisterApplication(hWnd)`.
   - Calls **`IPCFClient.Connect(hWnd)`** to request the PCF link.
   - Checks `IPCFClient.get_PCFLinkState() == 3` (`CONNECTED`).
4. When `WM_PCF_LINK_DEVICE_CONNECT` arrives (or `PCFLinkState == 3`), `ConnectionManager.CheckServiceHandlerProcedure` immediately polls **`http://192.168.1.1/app/properties?...`** (via `WebProxy("192.168.1.1")`, 15 s request timeout; 60 s wait on valid XML `//results/status == 0`, 15 s retry × 4 on failure).

### Why Stage B2 (2026-12-20) Saw Only `192.168.1.100:50001` (**INFERRED**; LIVE's absence is DEVICE)
- During Stage B2 (`archive/64`), **Uconnect LIVE 5.18.2 was NOT yet installed on the Giulietta** (confirmed by Stage 2/2b listing `archive/66`: `\Applications\UConnectApp` did not exist; LIVE was installed later that same day in `archive/67`).
- Because `UConnectApp.exe` was absent, `CVTOPCFLINKSRV.DLL` brought up the RFCOMM/SLIP link (`192.168.1.2`), and the only process initiating traffic was `SSW_SWLMEDIADETECTOR.DLL` probing **`192.168.1.100:50001`** (SMB SWL/trace server — **Hard Rule #6: never answer**).
- Now that `UConnectApp.exe` 5.18.2 is installed, passive Experiment M3 (Observe mode after an ignition cycle) is expected to see TCP SYN to **`192.168.1.1:80`** in addition to `.100:50001`. **Do not assume this works until M3 actually captures that SYN on the car.**

---

## 2. How the PCF Connection Is Established and Maintained (**CONFIRMED**)

| Step | Mechanism | Source / Evidence | Status |
|---|---|---|---|
| **1. HFP Trigger** | Phone pairs and connects HFP; ~9 s later VP2 sends 2 SDP queries for UUID `{2AA1B750-4346-420E-80CF-8F38CE1AD163}`. Negative result is cached until next ignition cycle. | `CVTOPCFLINKSRV.DLL` + S1 Stage A/B captures (`archive/62`–`63`) | **CONFIRMED (Device + Static)** |
| **2. RFCOMM Client** | `CBTPort::registerCOMPort` (`0x10006a6c`) registers `COM8:` (`btd.dll` / `unimodem.dll`), dials phone as **encrypted RFCOMM client** (`flocal=0`, `channel=0xFE`, `uiportflags=2`). Redials ~0.8 s after disconnect. | `CVTOPCFLINKSRV.DLL` + S1 Stage B2 (`archive/64`) | **CONFIRMED (Device + Static)** |
| **3. SLIP & Route** | `CRASClient::connect` (`0x100079a4`) configures `RASFP_Slip` (RFC 1055, no VJ/CSLIP, MTU 4096), IP **`192.168.1.2`**, and inserts WinCE kernel route **`192.168.1.0/27 → 192.168.1.1`** (`CreateIpForwardEntry`). | `CVTOPCFLINKSRV.DLL` + `RegPCFDriverType1.REG` + Stage B2 SLIP frames | **CONFIRMED (Device + Static)** |
| **4. Keepalive & Drop** | SLIP has no link-layer keepalive; RAS stays up while RFCOMM stays open. Host's 60 s `/app/properties` poll acts as application-level heartbeat. On drop, `onRASMessage` cleans up RAS & `COM8:` and posts `WM_PCF_LINK_DEVICE_DISCONNECT`. | `CVTOPCFLINKSRV.DLL` + `UConnect.Utility.dll` | **CONFIRMED (Static)** |

---

## 3. Sharing the PCF Connection Across Plugins & Standalone Apps (**CONFIRMED** Static)

- **System-Wide WinCE IP Route:** Once `CVTOPCFLINKSRV.DLL` brings up RAS/SLIP and adds the `192.168.1.0/27 → 192.168.1.1` route in `TCPSTK.DLL`, **`192.168.1.1:80` is reachable by standard IPv4/TCP from ANY process on Windows CE** — both in-process `PLUG_*` plugins inside `UConnectApp.exe` and future standalone AppManager `.exe` processes.
- **No Dedicated Session Needed for Plugins:** None of the 8 factory plugins call `IPCFClient.RegisterApplication`; only `UConnect.Utility.ConnectionManager` owns PCF registration, while plugins simply issue HTTP requests via `BasicPcfConnection` / `HttpWebRequest` (**CONFIRMED**).
- **Multi-Client `PCM1:` Support for Standalone Apps:** Disassembly strings in `CVTOPCFCONNMGR.DLL` confirm `CPCFConnectionManager` allocates a unique client context per calling `hWnd` (`"allocated unique client context 0x%08X"`, `"mapped client device context to client window"`), so a standalone app can either passively use the already-up IP route or register its own `IPCFClient` status listener cleanly (**STRONG**).
- **CF 3.5 HTTP Connection Limit:** .NET CF defaults to `ServicePointManager.DefaultConnectionLimit = 2` concurrent HTTP connections per host. A plugin sharing `UConnectApp.exe` with the host's `/app/properties` poll should use short-lived or single-keepalive sequential 1 Hz NavLink polls (`navlink/` design) so it never starves the host (**STRONG**).

---

## 4. Coexistence: Bluetooth A2DP Audio, HFP Calls, and PCF Data

| Interaction | Technical Findings | Evidence Status |
|---|---|---|
| **A2DP Music + PCF Data** | Share the same BR/EDR ACL link and CSR H4 UART. A2DP SBC uses ~40–45 KB/s. CSR H4 boots at `115200` baud (`0x1000fce4`) and switches to registry `baud` (value **UNKNOWN**). NavLink v1 1 Hz JSON uses **~0.6 KB/s** (300 B up / 350 B down per poll, verified in `pcf_sim.py`), which is negligible relative to A2DP; continuous JPEG projection (1–5 fps) would compete directly with A2DP. | **CONFIRMED (NavLink math & cold baud) / UNKNOWN (warm baud & live A2DP impact)** |
| **HFP Voice Calls + PCF Data** | SCO call audio defaults to hardware PCM (`MapSCOOverPCM`), keeping voice PCM off the H4 UART. `CSPAUTORAS.DLL` refuses `"dial data while in voice call"`, but `CVTOPCFLINKSRV.DLL` dials `RasDial` directly rather than via Connection Manager. Whether an active voice call drops or pauses an active PCF link is **UNKNOWN**. | **CONFIRMED (Strings) / UNKNOWN (Runtime effect)** |
| **Official Uconnect LIVE Phone App** | Only one Android app can own the RFCOMM SDP record for UUID `2AA1B750`. Because the owner does not use the retired official app, `VP2 Companion` has exclusive, conflict-free ownership. | **CONFIRMED (Android BT model)** |
| **NavLink v1 + Host `/app/properties` Coexistence** | `VP2 Companion` (`pcf/` Kotlin stack) answers `/app/properties` with minimal valid 12.x XML (`status=0`, `network_type=6`), normalizes absolute-form proxy targets (`http://192.168.1.1/navlink/v1/...`), routes `/navlink/v1/*` to `NavLinkEndpoint`, refuses retired FCA upstream URLs cleanly, and **hard-drops `192.168.1.100` / port `50001`**. | **CONFIRMED (Offline tests: 50 `:pcf` + 69 `:navlink` + 23 `pcf_sim.py` tests) / UNTESTED (Car)** |

---

## 5. Evidence Still Required from Passive Car Observation (Before Any Active Traffic)

1. **M3 (Passive Observe with LIVE 5.18.2 installed):** Confirm whether the VP2 now sends TCP SYN to **`192.168.1.1:80`** after an ignition cycle, and whether `UNIMODEM` sends `"CLIENT"` before the first SLIP `0xC0` byte.
2. **Real-car WinCE TCP parameters:** Observe SYN options (MSS, window size, retransmission cadence) from the live unit to verify exact compatibility with `android/VP2Companion/pcf/Tcp.kt`.
3. **Post-M3 (Only after M3 succeeds and guarded v0.4.3 is rehearsed on Pi):** Measure real-car PCF throughput (idle vs during A2DP music), verify zero host error popups when `/app/properties` returns `status=0` and external URLs are refused, and verify behavior across an HFP voice call.
