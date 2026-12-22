# 27 — Application Lifecycle, Focus, and Reliability Model

> **Evidence note (review 2026-12-22):** this is offline research. Unless a line says *Device*, *DEVICE* or *VERIFIED*, read
> "CONFIRMED" and "STRONG" here as **STATIC** (found in the code), not as behaviour seen on the unit. "SAFE" and "PROVEN" are not
> hardware test results either. Current truth: [24 §0](24-evidence-and-unknowns.md).

*Exact lifecycle, focus arbitration, hardware-key routing, ignition/power handling, watchdog supervision, and fault-isolation analysis for both Standalone AppManager applications and Uconnect LIVE plugins.*

---

## 1. Dual Lifecycle Comparison

```mermaid
stateDiagram-v2
    state "Standalone AppManager App (Separate Process)" as SA {
        [*] --> SA_Idle : Registered (AutoStart=0)
        SA_Idle --> SA_Starting : User taps AppSCButton2..5<br/>CreateProcessW("MANUAL")<br/>StartTimeout timer (3 retries)
        SA_Starting --> SA_Running : RegisterToAppManager(name, hwnd)<br/>[ExtendedInit=0 -> ready immediately]
        SA_Running --> SA_Focused : RequestFocus() -> WM_GUI_FM_SET_FOCUS (0x652)
        SA_Focused --> SA_Running : Hard key / Call / RVC / ReleaseFocus()<br/>WM_GUI_FM_REMOVE_FOCUS (0x653)
        SA_Running --> SA_Stopping : WM_APPMGR_STOP_APP (0x0604) or Close
        SA_Focused --> SA_Stopping : WM_APPMGR_STOP_APP (0x0604)
        SA_Stopping --> [*] : Deactivate() -> DeregisterFromAppManager()
    }

    state "Uconnect LIVE Plugin (In-Process in UConnectApp.exe)" as PL {
        [*] --> PL_Discovered : Boot: UConnectApp.exe AutoStart (prio 50)<br/>PluginEnumerator scans PROG\PLUG_*
        PL_Discovered --> PL_Init : LoadFrom -> ctor -> Init() [base.Init+Start]<br/>Try/Catch: failure silently drops tile
        PL_Init --> PL_Home : InitOnHMIThread() [NO CATCH! Keep no-op]
        PL_Home --> PL_Active : User taps tile -> Start()<br/>Lazy CreateWidget() -> CommunicationCode.Forward
        PL_Active --> PL_Home : ManageHardBack() / Close -> CommunicationCode.Back
        PL_Active --> PL_Bg : User presses Radio/Media/Phone bezel key<br/>(Plugin stays instantiated in UConnectApp.exe)
        PL_Bg --> PL_Active : User returns to LIVE
        PL_Home --> [*] : UConnectApp.exe shutdown (WM_APPMGR_STOP_APP)
    }
```

---

## 2. Focus and Screen Ownership (`HS_APPFOCUSMANAGERDLL.DLL`) (**CONFIRMED**)

Focus across `MAIN_GUI (1)` (`HS_VP2HMI.DLL`), `3RD_PARTY (2)` (`UConnectApp.exe` / standalone apps), and `NAV (3)` (TomTom) is coordinated via shared memory (`.GUIData`, `.FMListe`) and Win32 messages (`EWM_MAIN_GUI_ID`, `0x0650`–`0x065A`):

1. **Registration:** `ApplicationContainerScreen..ctor` creates a `MessageWindow` (`_msgWin`) and calls `registerFocusListener(_msgWin.Hwnd, 1)` + `SetAppHandle(_msgWin.Hwnd)` (**CONFIRMED** IL).
2. **State Machine (`EAppFocusStateID`):** `UNDEFINED (0)` → `INVISIBLE (1)` → `FOCUS_REQUESTED (2)` → `VISIBLE (3)` → `IN_FOCUS (4)`.
3. **Focus Transitions:**
   - **Gain:** `HS_VP2HMI.DLL` transitions to `More3rdPartyAppFullScreen` or `More3rdPartyAppStatusBarScreen`, sends `WM_GUI_FM_SET_VISIBLE (0x650)` + `WM_GUI_FM_SET_FOCUS (0x652)`. `HS_CAFEGRAPHICSACCESSDLL.DLL` unlocks drawing (`0x10001524`).
   - **Loss (`EFocusLostReason`):** Forced loss (incoming call, Rearview Camera `SLS_RVC_ACTIVE_EV`, Speech `More3RDFocusReleasedDueToSPC`, user pressing Radio/Media/Phone/Climate hard key) sends `WM_GUI_FM_REMOVE_FOCUS (0x653)` and `WM_GUI_FM_SET_INVISIBLE (0x651)`. `ApplicationManager.FocusChanged` fires with `FLR_USER_INPUT (0)`, `FLR_POPUP_DELETED (1)`, `FLR_POPUP_QUEUED (2)`, or `FLR_OTHER (3)`.
   - **Rejection:** If focus is denied (e.g., RVC/AntiTheft active), `WM_GUI_FM_SET_FOCUS_NOT_ALLOWED (0x656)` fires `ApplicationManager.FocusRequestRejected`.

---

## 3. Hardware Back, Close, and Hard-Key Handling

- **Physical Keys Routed to Managed Apps (`Continental.GUI.HardKeys`, CONFIRMED):** `Back = 8`, `Enter = 50`, `PresetDown = 68`, `Preset = 80`, `Voice = 83`, `PresetUp = 85`, `ScanDown/SeekDown = 99`, `ScanUp/SeekUp = 105`, plus rotary encoder `KnobTurn`. `Continental.GUI.Screen..ctor` installs low-level WinCE mouse/keyboard hooks (`_hHook`, `_hHookKeyboard`) to capture touch and hard keys cleanly (**CONFIRMED** IL).
- **LIVE Plugin Back & Close (`SafePlugin`):**
  - Setting `args.HardBackIsManagedByApp = true` on `CommunicationEventArgs(..., CommunicationCode.Forward, ...)` routes the bezel Back key to `PlugIn.ManageHardBack()` (**CONFIRMED** static; **unverified on live unit**).
  - Both `ManageHardBack()` and an on-screen `Close` button raise `OnApplicationCommunication(this, new CommunicationEventArgs(AppCode, CommunicationCode.Back, (PopupData)null))`, returning to the Uconnect LIVE menu.
- **Standalone AppManager App Back & Close:**
  - Closing or pressing Back on the top screen should call `ApplicationManager.ReleaseFocus(ENativeScreenID.SCREEN_ID_APP_LIST)` (returns cleanly to the factory APPS menu while keeping the app alive or exiting cleanly). Calling `Screen.Close()` exits `Application.Run()`, triggering `Deactivate()` + `DeregisterFromAppManager(hwnd)` (**STRONG**).

---

## 4. Ignition Shutdown, Power States, and Restart Behavior (**CONFIRMED** Static)

`sswSysLifecycle.exe` notifies `CVTOAPPMANAGERDRV.DLL`, which forwards `WM_APP_MANAGEMENT` messages (`0x0600`–`0x0604`) to registered `hWnd`s (and `IAppLifecycle.RegisterLifecycleStateNotification`):

| Message | Value | Meaning & Required App Response |
|---|---:|---|
| `WM_APPMGR_POWER_STATUS` | `0x0600` | `SLEEP(0)`, `SECURITY_CHECK(1)`, `IDLE(2)`, `FULL_OPERATIONAL(3)`, `STANDBY(9)` — pause polling/rendering when leaving `FULL_OPERATIONAL` |
| `WM_APPMGR_CLAMP_STATUS` | `0x0601` | `OFF(2)`, `RADIO(3)`, `ON(4)`, `ENGINE_START(5)` — flush state on `OFF` |
| `WM_APPMGR_SUPPLY_STATUS` | `0x0602` | Battery voltage state (`NORMAL=4`) — shed background work on low voltage |
| `WM_APPMGR_THERMAL_STATUS` | `0x0603` | Thermal state (`NORMAL=6`) — stop heavy decode/animation if hot |
| `WM_APPMGR_STOP_APP` | `0x0604` | **Mandatory graceful shutdown:** close screens, stop worker threads, deregister watchdog, exit `Application.Run()` cleanly |

- **Key-Off Delay (`SetKeyOffDelay`):** Never request extra shutdown delay unless strictly necessary; holding power on after ignition-off risks battery drain.
- **Host Logging Caveat (CONFIRMED Device):** Ignition off does **not** trigger `CloseUCApp()` / `ULogger.SaveLog` on `UConnectApp.exe` (Stage-4 log stick verified empty `\Hard Disk\uconnectlogs`). Custom apps/plugins must write bounded, flushed self-diagnostics (`PluginTrace`, ≤16 KB).

---

## 5. Watchdog, Timeouts, Crashes, and Recovery Matrix

| Failure Mode | AppManager / Host Response | Blast Radius | Concrete Prevention |
|---|---|---|---|
| **Start timeout** (`StartTimeout × 1000` ms) | Terminates process; retries up to **3×** (`0x10043238: cmp r0, #3`), then gives up (**CONFIRMED**). | Single app only (`AutoStart=0` never impacts boot) | Register immediately at top of `Main()`; set `ExtendedInit = 0`. |
| **Watchdog timeout** (`RegisterWatchdog` period elapsed) | Terminates process; retries up to **2×** (`0x1003e91c: mov lr, #2`), then stops restarting (**CONFIRMED**). | Single app only | Either omit `RegisterWatchdog` (as `UpdateManager.exe` does) or refresh on 10 s timer with 65,535 ms period and zero blocking I/O on HMI thread. |
| **Plugin throws in `Init()` / `LoadFrom`** | `UConnectApp.exe` catches exception, logs internally, **silently drops tile** (**CONFIRMED**). | Custom plugin only (LIVE stays healthy) | Follow EcoDrive/SafePlugin pattern; trace every step to `DATA\<Name>Trace.txt`. |
| **Plugin throws in `InitOnHMIThread()`** | **NO `try/catch` in host loop** (`UpdateHomeForNotSubscriptionRelatedApps`) — crashes `UConnectApp.exe` (**CONFIRMED**). | All of Uconnect LIVE (EcoDrive + plugins) | Keep `InitOnHMIThread()` an empty trace-only no-op (`SafePlugin`). |
| **Unhandled exception on worker thread** | .NET CF 3.5 terminates the entire process (**CONFIRMED**). | In-process plugin kills `UConnectApp.exe`; standalone EXE kills only itself | Wrap every thread entry point, callback, and timer tick in `try/catch (Exception)` + `PluginTrace.Fail`. |
| **Corrupted `HKLM\Applications` / `HS_VP2HMI.DLL` / `resource.file`** | Can break APPS screen, display server, or boot before `ALA1:` starts (**CONFIRMED**). | **System-wide (potential brick)** | Keep Tier 1 strictly inside `PROG\PLUG_*`; never touch `\WINDOWS\` or `\ResFiat\`; never edit `HKLM` without live `.reg` backup and verified rollback. |

---

## 6. Safest Architecture for Zero Factory Interference

1. **Zero-Interference Core Rules (Applicable to Both LIVE Plugins & Future Standalone Apps):**
   - Never block the HMI thread (all HTTP/TCP/JPEG decode on a single background worker thread; hand decoded frames to HMI via `BeginInvoke` latest-wins).
   - Never call `SetEntertainmentSource`, `SetVolume`, `SetMute`, `DialNumber`, `SetFrequency`, or any `Continental.VehicleBus` write method — leave all audio/radio/phone/CAN state untouched.
   - Always honour `WM_CAR_IN_MOTION_CHANGED` / `GetCarInMotionState` to lock out complex touch input while driving. Reading motion state **needs an owner ruling under Hard Rule #1** (vehicle-data access).
   - Always dispose `Bitmap`/`ImageResource` objects explicitly (keep ≤2 full-screen 400×240 frame buffers = ≤750 KB alive).
2. **Process-Isolation Verdict:**
   - **Today (Proven Safe):** A `SafePlugin`-based LIVE plugin (`PluginKit`) carries the lowest installation/recovery risk (pure folder drop in `PROG\PLUG_<Name>_vM_m_p\`, zero registry writes, verified on the unit).
   - **Long-Term (Best Runtime Isolation):** Once live `.reg` inspection and rollback are proven, a standalone AppManager `.exe` with `AutoStart = 0` gives **superior runtime crash isolation** (a crash should not take down `UConnectApp.exe`; untested, and a bad registry entry could still break the APPS menu).
