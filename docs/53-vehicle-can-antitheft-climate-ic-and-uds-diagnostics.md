# 53 — Vehicle CAN, Anti-Theft, Climate, Instrument Cluster, EcoDrive & UDS Diagnostics (Static Reference)

> **HARD RULE #1 NOTICE:** This chapter is **100% STATIC OFFLINE DOCUMENTATION** derived solely from `VP2_CO_12.00.24.01` binaries and XML files. **We do NOT read or write CAN signals, PROXI coding, Anti-Theft, or UDS/Diagnostic Server on the owner's vehicle.** Any future read-only use of `Continental.VehicleFunctions` (`CarInMotionState`), `ECO1:`, `Proxi`, or `VIN` requires an explicit owner ruling under Hard Rule #1. Current truth: [24 §0](24-evidence-and-unknowns.md). **Since 2026-12-26 reading is allowed (docs/01 rule 1, docs/65).**

---

## 1. CAN Bus & Vehicle Access Layer (**STATIC**)

| Binary | Device | Exact Proven Role |
|---|---|---|
| **`ssw_ICanDrvProd.dll`** (366 KB XIP) | `DCAN1:` / `CAN1:` | Low-level TI DRA44x HECC CAN controller + transceiver driver (`TRCV CTRL EN`/`nSTB` via `GPI1:`), Network Management (`NM-thread`), signal dispatcher (`IOCTL_CAN_ADD_LISTENER`, `IOCTL_CAN_UNSUBSCRIBE_SIGNAL_EVENT`, `IOCTL_CAN_TRANSMIT_GROUP`, `IOCTL_CAN_GET_NETWORK_ID`), and ISO-TP diagnostic transport events (`CAN_DIAG_MSG_RX/TX/TX_ERR_EVENT`). Supports 5 Fiat/Chrysler CAN network architectures: **FGA Class B** (Giulietta 940), **FGA Class B EV**, **FGA NextGen**, **FGA Nano**, **Chrysler PowerNet**, and **Chrysler CUSW**. |
| **`DEVDRIVVEHICLEACCESS.DLL`** (138 KB NAND) | `VAC1:` | Filtered CAN signal access service (`SSW:VAC:`). Manages per-app subscriptions (`getAppID`), value mapping (`getValueSingle`, `getValueMapped`, `getSignalsGroup`), filtering (`filterMethod`, `OccurrenceCount` (`Get/SetSignalFilterOccurrenceCount`), `NotifyTimeout`), and strict TX whitelisting (`Signal is not allowed to send`). Wrapped by `SDKVEHICLEACCESS.DLL` (9 KB) → `Continental.VehicleEnvironment.VehicleSignal` (`IVehicleSignal`). |
| **`cvtoVehFuncDeviceEarly.dll`** (56 KB XIP) + **`CVTOVEHFUNCDEVICE.DLL`** (175 KB NAND) + **`CVTOVEHFUNCPROV.DLL`** (5.6 KB) | `VPE1:` / `VEH1:` | Early and main vehicle-function providers: **Trip Computer** (`veh_InitTrip`, `tripSynchronization`), **External Temperature** (`veh_InitExtTemp`), **Car-In-Motion** (`GetCarInMotionState` → `Continental.VehicleFunctions`). |

---

## 2. Vehicle Domain Controllers (`cvtoVF.exe` / `cvtoVF2.exe`) (**STATIC**)

| Binary | Device | Exact Proven Role |
|---|---|---|
| **`cvtoAntiTheft.dll`** (335 KB XIP) | `ATF1:` | Anti-theft radio lock / BCM binding state machine (`CAntiTheftContextFGA`, `CHR`, `NGen`, `NewNet`). Validates VIN against BCM (`ERG_VP2_CVTO_ATF_VIN_CURRENT` vs `ORIGINAL`), drives `<(AntitheftSystemBlockedP)` in `HS_VP2HMI`, synchronizes NOR writes via `MMP/NorWriteAllowedEvt`. |
| **`cvtoICDisplay.dll`** (182 KB XIP) | `ICD1:` | Instrument Cluster (IPC) repeater over CAN (`DCAN1:`): pushes Audio/Radio station name, Phone caller ID, Navigation turn-by-turn, Compass, and Browsing lists to the dashboard cluster (`displayapi.dll` → `ICD1:`). **Not on the Giulietta:** on FGA Class B only carlines 3 and 10 (docs/67 §5). |
| **`cvtoLtmIpcSetup.dll`** (470 KB XIP) | `SET1:` | Vehicle & user settings synchronizer across FGA/CHR/CUSW/NGen/Nano (`ClockMode`, `Units`, `Language`, `RadioOffDelay`, `KeyOffPowerDelay`, `DRL`, `AutoClose`, `Lights`, `Locks`, `Doors`, `EPBServiceMode`). Syncs with `ERG1:`, `DCAN1:`, and `DSR1:`. Wrapped by `CVTOLTMIPCSETUPWRAPPER.DLL` (9 KB) → `Continental.Configuration.IUserSettings`. |
| **`cvtoPersonalization.dll`** (56 KB XIP) | `PER1:` | Multi-driver profile manager (`loadDriverSettings`, `saveCurrentUser`, `ssw_ergUserCopyData`) coordinating `ERG1:` and `DCAN1:` key-fob driver IDs. |
| **`CVTOHVACCTRL.DLL`** (181 KB NAND) | `HVA1:` | Climate / HVAC controller over `DCAN1:` (`IOCTL_CAN_TRANSMIT_GROUP`). Checks carline/network compatibility (`hvac not supported` on cars like Giulietta 940 with standalone manual/dual-zone HVAC knobs). Not exposed in managed `.NET CF` SDKs. |
| **`CVTOECODRIVENATIVE.DLL`** (352 KB NAND) + **`CVTOECODRIVESDK.DLL`** (350 KB) + **`ECOTRIPDLL_WINCE5.DLL`** (35 KB) | `ECO1:` (`Order=4880`) | Real-time EcoDrive / EfficientDrive scoring engine (`BENativeIOCTL_GET_CUR_ECO_INDICES`, `GET_AVG_ECO_INDICES`, `GET_GEARBOX_MODE`). Directly subscribes to CAN via `DCAN1:`/`VAC1:` (`ssw_VecAccAddEventNotification`), configured by `\NAND Flash\CVTO\ECODRIVE\CONFIG\{ecoDriveDataMap.xml, ecoTripConfig.xml, ED.Application.Settings.xml}`, and writes trip logs to `\CVTO\ecoDrive\iFiat\ecoDrive\Data\edd.*`. Consumed by `PLUG_EcoDriveApp` via `Continental.EcoDriveService.dll`. |

---

## 3. AUTOSAR Diagnostic Server (`ssw_DiagServer.dll`, `DSR1:`) & Housekeeping (`DHK1:`) (**STATIC**)

Fragment `4010132` installs the FGA-specific **`ssw_DiagServer.dll`** (827,904 B, `DSR1:`, `Order=773`, `UserProcGroup=7`), paired with XIP `ssw_DiagPrtHdlr.dll`, `ssw_DiagSvcPlatform.dll`, `ref_ssw_DiagSvcDataAccess.dll`, and NAND `L7_SSW_DIAGSVHK.DLL` (`DHK1:`).

### 3.1 Proven AUTOSAR Stack Architecture inside `ssw_DiagServer.dll`
- **Transport (`DiagNetworkSink`):** Runs UDS over CAN ISO-TP (`SendIsoPt`, Physical & Functional addressing, default ECU ID `0x87`, S3 keep-alive timer, Suppress-Positive-Response bit handling, NRC `0x22`/`0x31` remapping).
- **UDS Services (DCM) Evidenced in Binary Strings** *(hex IDs `0x10`, `0x11`, `0x14`, `0x22`, `0x27`, `0x28`, `0x31` appear verbatim in `AUTOSAR:DCM`/log strings; `0x19`, `0x2E`, `0x2F`, `0x3E`, `0x85` are inferred from the functional strings noted below)*:
  - `0x10` — DiagnosticSessionControl (`AUTOSAR:DCM 0x10 DiagSession change`)
  - `0x11` — ECUReset (`AUTOSAR:DCM 0x11 EcuReset` → `ECU Manager: ResetECU()`)
  - `0x14` — ClearDiagnosticInformation (`AUTOSAR:DCM 0x14 %x %x %x Fault Memory Clear request`)
  - `0x19` — ReadDTCInformation (DEM fault memory, freeze frames, `FirstDTCStored`, `LastDetectedDTC`)
  - `0x22` — ReadDataByIdentifier (logistics DIDs: VIN, SincomAndFactory, Boot SW ID/Fingerprint, HW/SW Supplier ID, Flash rewrite counter, Odometer at last flash, Fiat Coding Job `0x22 0x10 0x2A`)
  - `0x27` — SecurityAccess — **two distinct security levels**: **`VINSecurityAccess`** and **`SupplierSecurityAccess`**
  - `0x28` — CommunicationControl (`AUTOSAR:DCM 0x28 ComControlService`)
  - `0x2E` / `0x2F` / `0x31` — WriteDataByIdentifier (PROXI), InputOutputControlByIdentifier, RoutineControl (EOL Display Test, Audio/Speaker/Antenna/Touch/Fan/Watchdog routines via `SLS0:`/`IDS1:`/`SGA1:`/`HMI1:`)
  - `0x3E` / `0x85` — TesterPresent (`Keep-alive logic`) & ControlDTCSetting (`Enable/Disable DTC storage`)
- **PROXI Alignment & Coding Engine (`CODING:`):**
  - Validates PROXI length, 5-char Configuration Code CRC (`sswPROXICrcCheck`), maps PROXI bytes/bitmasks into `ERG1:` (`PROXI data was mapped to Logical Embedded Registry`), sets EOL status in CAN NM message, checks node `33 LTM` presence, and resets ECU on coding change.
  - Exposes `IOCTRL_DSR_PRIV_CODING_OVER_SWL` (used by SWL post-processing, with explicit guard `"Coding over USB not allowed!!"`).
  - Post-processing registry key `HKLM\Drivers\BuiltIn\DIAG_SERVER\POST_PROC` triggers `AMA1:` (`1942027`) and `DAM1:` (`65536`) after SWL updates.
- **NVM & DEM:** Persists AUTOSAR NvM blocks to `ERG1:`/`WTI` (`NvM_EmbReg_Read`, locks NVM writes if `WTI` unavailable).
- **`L7_SSW_DIAGSVHK.DLL` (`DHK1:`, 29 KB):** Diagnostic housekeeping monitoring USB port Open-Circuit and Overcurrent DTCs gated by vehicle conditions (`USB Open circuit DTC`, `USB OC VehCond not met`).
