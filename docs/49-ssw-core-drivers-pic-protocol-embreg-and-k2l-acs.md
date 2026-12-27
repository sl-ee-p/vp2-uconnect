# 49 — SSW Core Drivers, PIC SPI Protocol, Embedded Registry, Crypto & K2L ACS/MOST Bus

> **Evidence note:** All findings below are **STATIC** extractions from decompressed XIP modules (`image_0019.bin`), NAND DLLs (`4010107`), and `SSW/SYSCFGCONFIG/*.xml`. None of these low-level SSW/PIC/EmbReg interfaces have been called from custom code on the owner's unit. Current truth: [24 §0](24-evidence-and-unknowns.md).

---

## 1. System Lifecycle (`L7e_ssw_sysLifecycle.dll`, `SLS0:`) (**STATIC**)

`L7e_ssw_sysLifecycle.dll` (509,440 B XIP Region 1, hosted in `sswSysLifecycle.exe`) is the central power, thermal, voltage, clamp, fan, and key-combo state machine of the entire head unit.

### 1.1 Product PowerGraph State Machine (`PLS: PwrGr:`)
States extracted directly from `L7e_ssw_sysLifecycle.dll`:
- `sleep_0` (`0-Sleep`) → wakes via `evClampActive` or `evOnOff` (`WakeupReason=OnOff`, `WakeupReason=4(STP)`, or CAN wakeup) → `pseudo1_1`
- `securityCheck_1` → validates ignition/body/anti-theft or falls back to `Standby_9`
- `fullOperational_3` (normal running; handles `RVC_NormFullOp` / `RVC_VirtFullOp` / `RVC_VirtFullOp_VPB`)
- `timedOnEntPhone_4` (key-off entertainment/active-phone hold; `sleepDelay`, `phoneDelay`, `powerDown`)
- `LogisticsShipMode_6` (`6-LogisticsMode`, persisted in EmbReg)
- `timedOnPowerDown_7` & `FlashMode_8` (`SWL` flashing mode)
- `Standby_9` (`9-Standby`, `EnterStandby9Timeout`)
- `BenchMode_Active` (`EngineeringLine Connected` — reloads timers infinitely on bench)

### 1.2 Three-Phase Controlled Shutdown (`PMC`)
When entering `Standby`, `Suspend`, `StandbyFast`, or `StandbyQuick` (or on `OverTemperature`, `UnderTemperature`, `OverVoltage`, `UnderVoltage`, unless `ECall active`):
1. `PPN_APPLICATION_SHUTDOWN` (wait `ApplTout`)
2. `PPN_DEVICE_SHUTDOWN` (wait `DevTout`)
3. `PPN_PERSISTENCY_SHUTDOWN` (flushes `WTI1:`/`WTI2:` Wear-Tolerant InfoLog and `ERG1:` EmbReg, wait `PersTout`) → triggers PowerGraph + PIC sleep command (`SLS: PIC SH FctId 0x250 SET`).
- `SLS_RestartDelay` enforces a minimum uptime before executing `IOCTL_SLS_REQ_SYS_RESTART2`.

### 1.3 PIC Shadow & Environmental Supervision
- Connects to two K2L ACS/MOST shadows bridged over SPI to the PIC MCU: **`PLTF_LIFECYCLE_MD_PIC`** (platform PIC: `FctId 0x250` LifecycleControl, `FctId 0x270` SupplyLifecycleControl, `FctId 0x290` Heartbeat/InhibitNodeShutdown, RTC `GetTime`/`GetDate`, GPIO, PWM, ADC) and **`PROD_LIFECYCLE_MD_ProductPIC`** (product PIC: `UBatt`/`UBatt1`/`UBatt2`/`UBatt3` supply voltages, `Main`/`PowerAmp`/`Front`/`CdDvd` thermal sensors, cooling fan PWM `pps` controller, `KisuStartupCounter`).
- **Four Secret System Key Combos (`PLS: CC:`):** `L7e_ssw_sysLifecycle.dll` registers four multi-button hold combos with `ssw_InputDevicesService.dll` via `IDAL` (`initializeSingleCombo` / `RegisterButtonsOfCombos`):
  1. `ENGMD` (`EngineeringMode`) — blocked if `DealerMode` is already active
  2. `DLRMD` (`DealerMode`) — blocked if `EngineeringMode` is already active
  3. `Calibration` (`EngmodeCalibration`)
  4. `SCRSHT` (`ScreenShot`)
  *(Notifies `HS_VP2HMI.DLL` via `pEngineeringModeStatusListener`, `pDealerModeStatusListener`, and `pComboLongPressListener` — see [50](50-hs-radpicode-hmi-internals-display-stack-and-secret-menus.md) §3.)*

---

## 2. PIC SPI Transport (`ssw_PowerIcc2.dll`, `RTP1:`) & Watchdog (`ssw_NodeObserverHost.dll`, `NOH0:`) (**STATIC**)

- **`ssw_PowerIcc2.dll` (`RTP1:`, 45 KB XIP):**
  - Opens **`SPI2:`** (`ssw_ISpi2Drv.dll`) with two dedicated threads (`threadPrioAcs2Pic`, `threadPrioSpiReader`).
  - **Wire Protocol:** Encapsulates K2L ACS/MOST frames (`fb:%02x inst:%02x funcid:%04x`) inside CRC-protected SPI frames (`haveSofNotFound`, `haveCrcError`, `havePlausibilityError`, `rtpResendLastMessage`) matching the PIC bootloader's `SPI : MOST frame` / `CLEAR_TO_SEND` / `WAIT_FOR_ACK` / `NACK_FRAME` state machine in `image_0117.bin`.
  - Drives the hardware watchdog trigger (`RTP_WDogTrigPeriodHeavy`, `RTP_WDogTrigPeriodLazy`, `RTP_WDogTrigPercentage`), waiting for `MMP/SSW_SLS_NodeObserverHostRunning`.
- **`ssw_NodeObserverHost.dll` (`NOH0:`, 21 KB XIP):**
  - Reads pre-registered watched services from `HKLM\System\SysHealth\CPMPreReg` (`Param`, `Wait`, `Period`) and `Drivers\BuiltIn\NOH` (`StartTimeout`, `RestartTimeout`, `Heartbeat2Pic_RefreshTimeout`).
  - Uses `TMR1:` (`ssw_ITimerDrv.dll`) to send periodic heartbeats to the PIC; tracks registered clients via `ProcessWatchdogInit2` / `ProcessWatchdogStart2` / `Refresh`.
  - **Failure Action:** Writes a crash dump (`NOH: DumpFile created OK`), optionally launches **`ssw_ThrowNullPointerException.exe`** to force a kernel/Watson exception capture, or calls `sls_RequestSystemRestart2`.

---

## 3. Input, Touch & Illumination Drivers (`IDS1:`, `IDG1:`, `TSD1:`, `ILM1:`) (**STATIC**)

- **`ssw_TouchScreenDriver.dll` (`TSD1:`, 31 KB XIP):**
  - Talks to the resistive touch controller over **`SPI3:`**, monitors PenIRQ via **`GPI1:`** (`IOCTL_GPI_SUBSCRIBE_GPIO_CHANGE`), debounces with **`TMR1:`**, reads calibration from **`ERG1:`**, and posts coordinates to **`TOUCH_SCREEN_EVENT_QUEUE`**.
  - Exposes `IOCTL_START_GET_EVENT`, `IOCTL_STOP_GET_EVENT`, and `IOCTL_SET_RAW_MODE` (used by HMI touchscreen calibration).
- **`ssw_InputDevicesService.dll` (`IDS1:`, 92 KB XIP) + `ssw_InputDevicesGwes.dll` (`IDG1:`):**
  - Consumes three input sources: (1) bezel buttons & rotary encoders from PIC via `RTP1:` (`paiGetRealData: RV=%d, RM=%d, KC=0x%X`), (2) steering-wheel controls (SWC) from CAN via `DCAN1:`, and (3) touch events from `TOUCH_SCREEN_EVENT_QUEUE`.
  - Translates raw keycodes via `ERG_PRD_FRONT_KEYID_MAPPING_TABLE` (`ssw_GetCommonKeyIdFromKeyCode`), runs `ButtonDB` for priority/long-press/combo/stuck-button detection (`ERG_PRD_IDEVS_STUCK_BUTTONS_MASK`, `ERG_VP2_SSW_DTC_TOUCH_SCREEN_LOCK_IS_ACTIVE`), enforces `Secure Park` (disables SWC MODE/PRESET), and dispatches via `IDS_CNTRL_LGC_QUEUE` to `IDG1:` (GWES) and registered `IDAL` clients.
  - Supports diagnostic stimulation (`sswIDSDiagJobsDispather`: button/touch/rotary stimulation and readback).
- **`ssw_Illu.dll` (`ILM1:`, 99 KB XIP):**
  - Controls display backlight, bezel button, ON/OFF button, and AUX illumination PWM via `RTP1:` (`PIC`), reading day/night dimming curves from `ERG1:` (`VariantCfgCstFile.xml`: `ERG_PRD_ILLU_DAY/NIGHT_MAPP_VALUES_*`) and CAN headlight state (`LTC_EVENT_HEADLIGHT_STATE_CHANGE` via `DCAN1:`). Note: **not** exposed to `.NET CF` plugins (`Continental.GUI` has no brightness API).
  - **Commands of `ILM1:` (read 2026-12-27, table `0x4030b8e8`; never called on the unit):** 0 set illumination, 1 value range, 2/3 set/get control mode, 4–9 dimming, 10 display light on/off, 11 reversing camera active, **12 headlight state** (one byte, reading only).
  - **Do not wait for the event `LTC_EVENT_HEADLIGHT_STATE_CHANGE`:** it is created as auto-reset (`0x40311198`–`0x403111a4`), so each signal wakes one waiter only, and the factory HMI waits for it (`VehicleAccessListener`, `HS_VP2HMI.DLL` `0x1043bfe0`, `0x1043c440`). A second waiter would take signals away from it. Ask with command 12 from time to time instead.

---

## 4. Storage, Embedded Registry (`ERG1:`), `SysCfg` & Boot Enumerator (**STATIC**)

- **`ssw_IEmbReg.dll` (`ERG1:`, 58 KB XIP) & `ssw_IEmbRegL7.dll`:**
  - Unified key/value persistence layer aggregating **four physical/logical backing stores**:
    1. **`INF:` (`ssw_InfoLogDrv.dll`):** CRC-16–verified NOR InfoLog (boot mode, `BM_SWL`, SWL fragment status, logistics).
    2. **`WTI1:` / `WTI2:` (`ssw_IWTInfolog.dll`):** Wear-Tolerant InfoLog (`UseLateWtInfolog`, `WtiRamDefragThread`, `WtiFlashDefragThread`), flushed on `IOCTL_POWER_SET` unless `Cancel Shutdown` arrives.
    3. **`HWI:` (`ssw_HWInfoDrv.dll`):** Factory read-only Hardware Info block mapped from NOR/shared RAM.
    4. **`VLO:` (`ssw_Vlow.dll`):** Low-latency/volatile storage.
  - All NOR writes synchronize on named event **`MMP/NorWriteAllowedEvt`**. Supports multi-user profiles (`MaxNbrOfUsers`, `ssw_ergUserCopyData`, `ssw_ergGetCurrentUser`).
- **`ssw_SHMDrv.dll` (`SHM1:`, 12 KB XIP):** Read-only shared-memory bridge (`IOCTL_SHM_READ_DATA`; `WRITE` returns not-supported) passing bootloader-to-kernel structures (`ProdVariant`, wakeup reason, boot-failure counter).
- **`ssw_ISYSCFG.DLL` (`CFG0:`, 93 KB NAND):** Loads XML `MapFile.xml` / `CstFile.xml` / `MapCodingFile.xml` pairs from `\NAND Flash\SSW\SysCfgConfig\` (cached as `SysCfgVariantMap.dat`). Across all 37 XML files, `SysCfgMapFile.xml` defines **504 unique `ERG_*` keys** (including **72** `ERG_PRD_COMPACT_CODING_*` keys), `VariantCfg` defines 19 illumination keys, `SpeechCfg` defines 15 speech keys, `HMICfg` defines 9 HMI keys, `CVTOCfg` defines 7 app/PCF/EcoDrive keys, and `EcNrFGA940` defines Giulietta 940 acoustic EC/NR parameters.
- **`VP2_BusEnum.dll` (23 KB XIP):** Custom bus enumerator replacing stock `busenum.dll` with a variant `DeviceFilter` backed by `ssw_IEmbRegL7.dll` (`BusEnum: do not load: %s:%s` skips drivers for absent hardware options like DAB/SDARS/NAV).
- **`AutoFlashMDD.dll` (206 KB XIP):** Flash MDD with compactor threads, partition locking (`IOCTL_FLASH_LOCK_PARTITIONS`), and secure-wipe support (`IOCTL_FLASH_SET_SECURE_WIPE_FLAG`).

---

## 5. Security, Crypto & `SSW_AUTOLAUNCHER.DLL` Hash Proof (**STATIC**)

- **`DEVDRIVSDKCRYPTO.DLL` (`CRY1:`, 15 KB) & `SDKCRYPTOACCESS.DLL` (20 KB):**
  - Managed `Continental.General.Crypto` (`ICryptography`) wraps 4 exports: `FiatSDK_CertAddCertificateToStore`, `FiatSDK_CertdeleteCertificateFromStore`, `FiatSDK_CertSerializeCertificateStoreElement`, and `FiatSDK_GetRandomKey`.
  - Uses WinCE `CRYPT32.dll` against `HKEY_CURRENT_USER\Comm\Security\SystemCertificates` and serializes registry state to **`Windows\ms_ce.reg`** (`CRY_Init` reloads `ms_ce.reg` on boot). `GetRandomKey` uses `ERG1:`.
- **`SSW_AUTOLAUNCHER.DLL` SHA-256 Implementation (`0x10002000`–`0x10003AD0`):**
  - Fully unrolled ARM SHA-256 compression routine (`ror #17/19/18/7/11/6/25/13/22/2`, `lsr #10/3`) with the exact standard 64 SHA-256 round constants `K[0..63]` (`K[0] = 0x428a2f98` at file offset `0x1ef8`, `K[1] = 0x71374491`, negated/positive literal pool entries at `0x1ec4`–`0x1ef8` and `0x10003ac8`+).
  - All 8 standard FIPS 180-4 initial hash words (`0x6a09e667`..`0x5be0cd19`) are **completely absent** from the binary — confirming Continental's non-standard SHA-256 IV (which produces the verified `d00e2ff5…` digest for `CMD.EXE` used by `tools/s2/autolaunch.py`).

---

## 6. K2L ACS / MOST Internal IPC Bus (**STATIC**)

Nearly every native multimedia, radio, audio, speech, and PIC subsystem communicates over **K2L Automotive Communication System (ACS)** running virtual MOST FunctionBlocks (`FBlock`) and Shadows (`Shadow`) inside the head unit:

| Module | Layer | Role & Key Internals |
|---|---|---|
| **`k.ACSMOSTDriver.dll`** (`ACS1:`, 130 KB XIP) | Kernel driver | Central ACS/MOST message router (`Node1MOSTDeviceID` from `\Drivers\BuiltIn\ACSMOST\ACSServerConfiguration`). Maintains `MACRegistry`, `FBlockListForMAC`, `AddFBlocks`/`RemoveFBlocks`/`AddShadows`/`RemoveShadows`, `JoinChannels`/`LeaveChannels`, and routes between internal processes, external MOST (if fitted), and `PIC` (`ACS_Trace_Pic_DeviceId1`). |
| **`k.K2LUGW.dll`** (111 KB XIP) | Kernel gateway | Universal Gateway (`ugwapi::UGW`, `UGWControl`) routing diagnostics (`MostDiagnosticsDeviceList`, `MostTesterList`, `VirtualFBlockList`) and CAN bridge timers (`CANDisableBusInput`/`Output`/`CycleTimer`). |
| **`ACSCLIENT.dll`** (25 KB XIP, + `k.`) | Client transport | Opens `ACS1:` (`CACSClient::ConnectApplicationToBus`), dispatches incoming frames via `CActiveMessageDispatcher` or `CPassiveMessageDispatcher` to `IMessageListener` callbacks. |
| **`ACSMOST.dll`** (451 KB XIP, + `k.`) | MOST protocol | Full MOST 2.5/3.0 serialization (`CFunctionBlockBase`, `CShadowBase`, `CDynamicInstanceIDResolver`, `CMOSTArrayWindow`, `CMOSTBitField`, `CMOSTClassifiedStream`, `CMOSTRecord`). Enforces addressing sanity (`0x00`/`0xFF` FBlock/Instance checks). |
| **`ACSTINYMOST.dll`** (31 KB XIP, + `k.`) | Lightweight client | Minimal shadow/FBlock connector (`CACSTinyMOSTConnector`, `CShadowFunctionFilterConfiguration`) used by lightweight services. |
| **`ACSEVENTS.dll`** & **`ACSTRACE.dll`** | Events & trace | Event notification sources (`IACSMOSTEventListener`) and trace capture (`CACSTraceMOSTProtocol`, `CACSTraceEventProtocol`). |
