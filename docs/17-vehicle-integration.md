# 17 — Vehicle Integration and Safety Boundaries

> **Evidence note (review 2026-12-22):** this is offline research. Unless a line says *Device*, *DEVICE* or *VERIFIED*, read
> "CONFIRMED" and "STRONG" here as **STATIC** (found in the code), not as behaviour seen on the unit. "SAFE" and "PROVEN" are not
> hardware test results either. Current truth: [24 §0](24-evidence-and-unknowns.md).

> **Project Hard Rule #1 (Binding):** No CAN manipulation, no vehicle-data access, no UDS/PROXI coding, and no Diagnostic Server use on the owner's vehicle. This chapter documents the vehicle-integration architecture **strictly from offline static inspection** to establish clear technical boundaries between infotainment and vehicle-critical systems. **Since 2026-12-26 reading is allowed (docs/01 rule 1, docs/65).**

---

## 1. CAN Hardware and Driver Stack

| Layer | Binary (`image_0019.bin` / `\WINDOWS\`) | Architectural Role | Confidence |
|---|---|---|---|
| **Bootloader CAN NM** | `image_0001.bin` (`ssw_CANDispatcherInitBoot`, `IRQ_HECC1_INT0/1`, `BL_CanAliveSent`) | Initializes the TI Jacinto **HECC1** CAN controller during early boot to respond to vehicle Network Management (NM) wake-up before Windows CE loads. | **CONFIRMED (Static)** |
| **OS CAN Driver** | `ssw_ICanDrvProd.dll` (XIP Reg 2) | Production CAN bus driver handling frame Rx/Tx with the vehicle body/infotainment CAN network. | **CONFIRMED (Static)** |
| **Vehicle Access Driver** | `DEVDRIVVEHICLEACCESS.DLL` (138,240 B) + `SDKVEHICLEACCESS.DLL` (9,216 B) | Signal abstraction layer (`SSW:VAC`). Maps Continental numeric signal IDs to CAN frames (`Register`, `UnRegister`, `getValueSingle`, `getValueMapped`, `setValue`). Enforces an internal transmit allowlist (`"Signal is not allowed to send"`). | **CONFIRMED (Static)** |
| **Vehicle Functions Service** | `cvtoVF.exe` (`cvtoVehFuncDeviceEarly.dll`, `cvtoAntiTheft.dll`, `cvtoPersonalization.dll`, `cvtoICDisplay.dll`) + `CVTOVF2.EXE` (`CVTOVEHFUNCDEVICE.DLL`, 175,104 B) | Implements higher-level vehicle features: Trip Computer (`veh_InitTrip`, `IOCTL_TRIP_*`), vehicle personalization settings, anti-theft PIN state, Alfa Romeo **DNA** mode popups (`DnaDynamic`/`Natural`/`AllWeather`), instrument-cluster display (`cvtoICDisplay`), and car-in-motion status. | **CONFIRMED (Static)** |
| **Climate / HVAC Service** | `CVTOHVACCTRL.DLL` (181,760 B) | Interfaces CAN climate signals with `HS_VP2HMI.DLL` (`Climate*`, `evHvac*`). | **CONFIRMED (Static)** |
| **EcoDrive / Efficient Drive** | `CVTOECODRIVENATIVE.DLL` (352,256 B), `CVTOECODRIVESDK.DLL` (350,208 B), `ECOTRIPDLL_WINCE5.DLL` (35,840 B), `CVTO/ECODRIVE/CONFIG/ecoTripConfig.xml` (562 KB), `ecoDriveDataMap*.xml` (134 KB) | Collects driving efficiency telemetry (gear shift, acceleration, braking, fuel economy) for both legacy HMI (`MPlECODrive`) and managed `PLUG_EcoDriveApp` (`Continental.EcoDriveService.dll`). | **CONFIRMED (Static)** |
| **Diagnostics (UDS / PROXI)** | `ssw_DiagServer.dll` (827,904 B, fragment `4010132`), `ssw_DiagSvcPlatform.dll`, `ssw_DiagPrtHdlr.dll`, `L7_SSW_DIAGSVHK.DLL` | **AUTOSAR DCM/DEM UDS (ISO 14229)** diagnostic server over CAN ISO-TP (services `0x10`, `0x11`, `0x27` SecurityAccess, `0x28`, DTCs, PROXI configuration for BCM/ECM/IPC, EmbReg/VIN). Explicitly rejects non-tester / USB coding (`"Coding over USB not allowed!!"`). | **CONFIRMED (Static)** |

---

## 2. Managed Vehicle APIs (GAC)

| Assembly | Public Entry Points | Shipped Usage & Safety Policy | Confidence |
|---|---|---|---|
| `Continental.VehicleFunctions` | `IVehicleFunctions.GetCarInMotionState` (+ `WM_CAR_IN_MOTION_CHANGED` notification) | **SHIPPED** in `UConnectApp.exe`, `FbCheckInApp`, `TwitterApp`, `ReutersApp`, `MyCarApp`. Read-only driver-distraction signal; use by our code **needs an owner ruling under Hard Rule #1** (vehicle-data access). | **CONFIRMED (Static)** |
| `Continental.VehicleBus` (73,728 B) | `VehicleSignal`: `InitCanNetwork`, `GetActualCANNetworkID`, `RegisterSignal`, `UnRegisterSignal`, `GetDirectCanSigValueBySigId`; **Write methods:** `SetSignalValue`, `ConfirmSignalGroup` | Read-only subscription (`RegisterSignal`) is **SHIPPED** in `MyCarApp` (cluster warning indicators). **Write methods are API-ONLY and strictly forbidden.** Exact Giulietta 940 Class-B signal scaling/units are **UNKNOWN** (the 12.x enum has ~360 fields vs 13.x's 374). | **CONFIRMED (Static)** |
| `Continental.Configuration` (81,920 B) | `IDeviceIdentification` (`get_SWversion`, `get_HWversion`, `get_CarType`, `get_VIN`, `get_MACaddressBT`, `get_MarketConfiguration`), `IUserSettings` (`get_Language`, `get_DistanceUnit`, `get_TemperatureUnit`, `get_ConsumptionUnit`, `get_ClockMode`) | Read-only configuration queries backed by `SDKCONFIGURATION.DLL` / `CVTOVEHFUNCDEVICE.DLL`. | **CONFIRMED (Static)** |

---

## 3. Infotainment vs. Vehicle-Critical System Boundaries

1. **Physical Isolation:** The VP2 sits on the **Body/Infotainment CAN bus** (B-CAN), separated by the vehicle's **Body Computer Module (BCM)** gateway from high-speed powertrain/chassis/braking CAN (C-CAN). Nevertheless, B-CAN carries instrument-cluster indicators, vehicle settings (lights, doors, park assist, EPB service mode), climate requests, anti-theft handshake, and PROXI alignment.
2. **Software Safety Boundary for Custom Code:**
   - **Permitted (offline research & safe infotainment):** Pure infotainment plugins (`SafePlugin`), phone-assisted navigation (`NavLink`), and display/touch benchmarks.
   - **Undecided:** reading `GetCarInMotionState` for driver-distraction lockouts **needs an owner ruling under Hard Rule #1** (vehicle-data access).
   - **Out-of-Scope / Strictly Prohibited:** Any call to `SetSignalValue`, `ConfirmSignalGroup`, `ssw_DiagServer.dll` (`DSR1:`), `ssw_ICanDrvProd.dll`, `EMBREGTOOL.EXE` writes, or PROXI/vehicle settings mutation.
3. **Anti-Theft & Power Coupling:** Because `cvtoAntiTheft.dll` and `sswSysLifecycle.exe` rely on CAN and PIC MCU heartbeats, never interfere with `cvtoVF.exe`, `ssw_ICanDrvProd.dll`, or `sswSysLifecycle.exe` — disrupting them can lock the head unit into `AntitheftDisplayLockedP` or drain the vehicle battery by preventing sleep.
