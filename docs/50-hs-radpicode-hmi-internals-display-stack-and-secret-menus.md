# 50 — `HS_RADPICODE`, All 15 `HS_*` Bridges, HMI Secret Menus, Display/RVC Stack & NAV Variant

> **Evidence note:** All findings below are **STATIC** PE/ARM/XIP analyses of `VP2_CO_12.00.24.01` binaries. Secret menus and display/video drivers have not been programmatically invoked on the owner's unit (only factory Engineering Menu was viewed by the owner in [03-device-log.md](03-device-log.md)). Current truth: [24 §0](24-evidence-and-unknowns.md).

---

## 1. `HS_RADPICODE.DLL` (7.75 MB) — Myth Busted (**STATIC**)

Earlier high-level inventories assumed `HS_RADPICODE.DLL` (7,754,752 B, the single largest DLL on the unit) was a monolithic radio/media engine. Direct PE inspection proves otherwise:
- **Imports:** `COREDLL.dll` **only** (zero ACS/MOST, zero audio, zero HMI imports).
- **Exports:** Exactly **1 export** — **`GetStationNameForDynVocab`**.
- **C++ Classes:** **0**.
- **Contents:** A 7.75 MB compiled static lookup database mapping **FM RDS PI-Codes** and **SiriusXM channel names** (`BBC Radio 1`, `ESPN Radio`, `Fox Sports Radio`, `Elvis Radio`, `Bloomberg Radio`, etc.) to normalized spoken station names fed into the SVOX/Nuance Speech ASR dynamic vocabulary (`HS_VP2SPC.DLL`).

---

## 2. Complete Inventory of All 15+ `HS_*` Bridge & Wrapper DLLs (**STATIC**)

Every `HS_*.DLL` in `\NAND Flash\WINDOWS\` (excluding the core 5.22 MB `HS_VP2HMI.DLL`, 4.69 MB `HS_VP2SPC.DLL`, and 7.75 MB `HS_RADPICODE.DLL`):

| DLL | Size (B) | Exports | Backend IPC / Transport | Exact Role |
|---|---:|---:|---|---|
| **`HS_CAFEGRAPHICSACCESSDLL.DLL`** | 11,776 | 9 | `HMI1:` (`0x11000`–`0x11009`) + `hs_CGAMutex` + `getFocusedAppHandle` | Managed `Continental.GUI` drawing proxy ([45](45-hmi-graphics-resource-file-and-live-host-internals.md)) |
| **`HS_APPFOCUSMANAGERDLL.DLL`** | 17,408 | 37 | `HMI1:` (`0x11100`+) | Focus arbitration, `requestFocus`, `releaseFocus`, `requestAppView`, `getFocusLostReason` ([31](31-hmi-extension-point-catalogue.md)) |
| **`HS_RESOURCEACCESSDLL.DLL`** | 6,656 | 3 | `HMI1:` (`0x11012`/`0x11013`) | `hs_changeImgResource` (**UNSAFE, no bounds checks — do not call**), `hs_discardChanges`, `initResourceAccess` |
| **`HS_REGISTRYACCESSDLL.DLL`** | 8,192 | 4 | `HMI1:` + `hs_RAEvent0..15` | `getRegValue`, `setRegValue`, `registerCallback`, `unregisterCallback` (`ERA_TOUCH_SCREEN_BEEP`, `ERA_SHOW_TIME_STATUS`) |
| **`HS_IMAGEDECODER.DLL`** | 8,704 | 4 | COM `IImagingFactory` (`ole32`) | `hs_getImageFile`, `hs_getImageFileExtent`, `hs_getImageStream`, `hs_getImageStreamExtent` |
| **`HS_ENTAUDIOMASTERWRAPPER.DLL`** | 52,224 | 1 | K2L ACS/MOST → `entAudio.exe` (`AMA1:`) | HMI-internal `IentAudioMaster_API_cmd` (`set/getBass`, `Midrange`, `Treble`, `Balance`, `Fader`, `Volume`, `Loudness`, `SCV`, `Surround`, `DNDMode` — **NOT** exposed in managed `Continental.Audio`; the one export returns a C++ object, which a C# app on .NET CF cannot call without a native library of ours) |
| **`HS_ENTCONNMASTERWRAPPER.DLL`** | 45,568 | 1 | K2L ACS/MOST → `CMA1:` + `SHM1:` | HMI-internal `IentConnectionMaster_API_cmd` (`HMI_toggleEntSrc`, `HMI_getConnTable`, `HMI_resCreateConn`, `HMI_setMediaSrc`, `HMI_setBCSrc`, `HMI_handleUserMute`) |
| **`HS_ENTMEDIAWRAPPER.DLL`** | 205,824 | 1 | K2L ACS/MOST → `entMedia.exe` (`MEA1:`) + `DCAN1:` + `ERG1:` | HMI-internal `IentMediaControl_API_cmd` (`CD`, `USB1/2`, `SD`, `BT`, `iPod`, `AUX`, `ViaMobile`) |
| **`HS_ENTSOUNDGENWRAPPER.DLL`** | 28,160 | 1 | K2L ACS/MOST → `SGA1:` | HMI-internal `IentJingleCtrl_API_cmd` (`mapHMIJingletoACSJingle`) |
| **`HS_ENTVIDEOAPPWRAPPER.DLL`** | 24,576 | 1 | `VCE1:` + `VSK1:` + `Global\VCTRL_*` events | HMI-internal `IentVideoApp_API_cmd` (`startVideo`, `stopVideo`, `getVideoState`, `get/setBrightness`, `getContrast`) |
| **`HS_RADAMFMWRAPPER.DLL`** | 171,520 | 43 | K2L ACS/MOST → `entRadio.exe` (`RAT:`) | HMI-internal AM/FM/RDS/RT+ control (`amFmTuner*`) |
| **`HS_RADDABWRAPPER.DLL`** | 202,240 | 48 | K2L ACS/MOST → `DAB:` | HMI-internal DAB control (`DAB_*`, ensembles, announcements, autostore, PTY) |
| **`HS_RADSDARSWRAPPER.DLL`** | 32,256 | 64 | `SDR1:` | HMI-internal SiriusXM control (`Sdars_AccessLib_*`, GameZone, Replay, Favorites) |
| **`HS_CVTOFACTORYWRAPPER.DLL`** | 86,528 | 8 | `BPM1:` (`CVTOBTPHONE.DLL`) | HMI-internal C++ factory for Bluetooth, Phone, Phonebook (`ABCJump`), SMS, and ACSW |
| **`HS_CVTOVEHFUNCWRAPPER.DLL`** | 216,576 | 18 | `ATF1:`, `SET1:`, `VEH1:`, `ECO1:`, `PER1:`, `ERG1:` | HMI-internal C++ factory for AntiTheft, LtmIpcSetup, Trip, ExtTemp, HVAC, ICDisplay, ICBrowsing, ICCompass, EcoDrive, Personalization, AppMgr |
| **`HS_TTSACCESSWRAPPER.DLL`** | 24,576 | 12 | WinCE MsgQueue `TTSPipeClient`/`TTSPipeService` → `SPC1:` | **Managed SDK** TTS prompter backend (`Continental.Speech.TtsAccess`) |
| **`HS_TTSACCESS.DLL`** | 23,552 | 6 | `TTSPipeClient`/`TTSPipeService` → `SPC1:` | Native HMI/NAV TTS prompter (`hs_playNaviPrompt`, `hs_abortNaviPrompt`) |
| **`HS_DIALOGACCESSWRAPPER.DLL`** | 25,088 | 65 | `HS_APPACCESWRAPPER.DLL` + SharedMem | Managed `Continental.Speech.DialogInterface` ASR dialog bridge |
| **`HS_APPACCESWRAPPER.DLL`** | 49,152 | 4 | `SPC1:` + `Speech_Ext_*` MsgQueues | Speech dynamic vocabulary & global grammar proxy (`registerClientProxyDll`, `setGlobalGrammarProxyDll`) |
| **`HS_SPCLPENU.DLL`** | 22,016 | 1 | In-process (`ccb_lexy_process`) | English phonetic/lexical pre-processor for `HS_VP2SPC` |
| **`HS_SWLUSERACTIONNOTIFIERDLL.DLL`** | 4,096 | 3 | `SWLUserActionMutex` + `SWLUserAction_evName` | Bridges SWL user confirm/cancel input between `HS_VP2HMI` and `SSW_SWLMANAGER` |

---

## 3. `HS_VP2HMI.DLL` Secret Menus, Engineering/Dealer Combos & Screenshots (**STATIC**)

Disassembly of `HS_VP2HMI.DLL` (`0x10122f8c`–`0x101232dc`) proves how all four hidden modes are triggered and routed:

1. **Detection lives in `L7e_ssw_sysLifecycle.dll` (`PLS: CC:`):** Multi-key hold combinations are registered with `ssw_InputDevicesService.dll` (`IDS1:`), which monitors held keys and timers (`StartupComboTimer`).
2. **Polling & Dispatch in `HS_VP2HMI.DLL` (`LCM::`):**
   - `0x10122f8c`: Calls `plsGetEngineeringModeStatus` (`0x1028ed6c`); on change, logs `"LCM:: EngineeringMode - Combo pressed"` and injects internal HMI event **`(4, 243, 5)`** (`evHkEngineeringMode`) → opens `<(EngineeringMode)` / `<(EngineeringModeMainMenu)` (`CEngModeMediaScreen`, `CEngModeMicrophoneScreen`, `CEngModePhoneScreen`, `AMFM XDebug`, `AUD_ENG:AMA_SetEngMode`, `DAB_EngMenu_Init`, `POS_EngineeringMenu_Init`, `SPC:EngMenuScreenModel`).
   - `0x10123070`: Calls `plsGetDealerModeStatus` (`0x1028ec8c`); on change, logs `"LCM:: Dealermode - Combo pressed"` and injects internal HMI event **`(4, 244, 5)`** (`evHkDealerMode`) → opens `<(DealerMode)` / `<(DealerModeMainMenu)` / `<(DealerModeEngineeringArea)`.
   - `0x10123154`: Handles `"LCM:: EngmodeCalibration - Combo pressed"` (`evHkCalibration` → `InitCalibrationMode()` / `SetNextPoint()` / `StartCalibration()` / `StopCalibration()` / `DeinitCalibrationMode()`).
   - `0x101232xx` & `0x10138108`: Handles `"LCM:: Screenshot - Combo pressed"` (`Doing screenshot for :` / `Doing screenshot for popup:`), encoding the current CAFE framebuffer using the statically linked **`libpng 1.0.15`** inside `HS_VP2HMI.DLL`.
3. **Combo table (re-read 2026-12-24, `L7e_ssw_sysLifecycle.dll` in `image_0019.bin`, data `0x403f0bf0` after LZX, setup `0x403bca2c`, dispatch `handleCombos` `0x403bc4e4`, ICS test `0x403bc17c`):** descriptors `[comboId, keyCount, commonKeyIDs…]`. ICS fronts (front version `0x0C`, `0x14`, `0x1C`–`0x1F`): 0 = 34+35, 1 = 34+35+39, 2 = 34+35+7 (Calibration), **4 = 34+35+38 (ScreenShot)**. Other fronts: 3 = 8+11+7 or 5 = 1+5+7 (Engineering mode family, chosen by a variant value 0x12), 6 = 8+1+5 (Dealer mode). **The Giulietta 940 front (`0x0E`) is not ICS, so the screenshot combo is not registered there.** The HMI side pushes event `(4, 0xF1, 1)` at `0x10123294` after logging "Screenshot - Combo pressed" (`0x1012322c`); output goes to `\Hard Disk\HMIShots\HMISShot*` (the USB stick).
4. **Mutual Exclusion:** `L7e_ssw_sysLifecycle.dll` enforces that `DealerMode` cannot enter while `EngineeringMode` is active (and vice versa), and cancels pending `EngineeringMode` combo timers if another combo fires.

---

## 4. Complete Display, Video, Splash & Reverse Camera (RVC) Pipeline (**STATIC**)

| Layer / Binary | Device / Key | Exact Proven Internals |
|---|---|---|
| **`ssw_gfxInit.dll`** (29 KB XIP) | `\System\Graphic\LayerManager\SwapOSDLayers` | Initializes TI DRA44x VPSS/VPBE hardware registers (`VPSS_CLKCTL`, `OSDCLK0/1`, `OSDHADV`, `VIDCTL`, `CLUTRAMCR`, `W0OSD*`, `W1OSD*`, `OSDWIN1YL`), reads panel timings from `ERG1:` HWInfo, and assigns `IMAGE_WINCE_DISPLAY_PA` to **`OSD1`** when `SwapOSDLayers = 1` (default in `default.hv`) or `OSD0` when `0`. |
| **`ddi_jacinto_conti.dll`** (192 KB XIP) | `vpbegpe.cpp` | WinCE GWES display driver (`DisplayPowerClass`, `MemBase = 0x80140000`, `MemLen = 5 MB`, `VPBETiming`, `UseVPBEInstance`, `VSyncIrqThread` syncing to VPBE VSync SYSINTR). |
| **`eCLIB_server.dll`** (33 KB XIP) | `ECS1:` (`Drivers\BuiltIn\EclibServer`) | Waits for `DspReadyEvent` on `DSL1:`, manages physically contiguous display buffers via DSPLink `POOL_translateAddr()`, initializes video layers (`vlayer_inithw`), and accepts client message queues. |
| **`LAYERMANAGERPROXY.DLL`** (60 KB NAND) | Client of `ECS1:` | Exports `Init`, `Deinit`, `FlipToScreen` (`SwapOSDLayers`, `cafe_x_exit`): copies a 400 × 240 RGB565 picture into a buffer of its own and flips a hardware layer to it. *(Corrected 2026-12-27: `HS_VP2HMI.DLL` does not use it, and no other program in the firmware names it; so nothing shows that it works on this unit.)* |
| **`hs_EarlySplashApp.dll`** (26 KB XIP) | Early boot (`SLS0:`, `DCAN1:`, `IIO`) | Runs before `HS_VP2HMI` is ready; reads brand splash bitmap (`\ResFiat\FiatLogo` / NOR image via `ssw_iioReadImage`), toggles `SPLASH_FB_TYPE_ON/OFF`, and yields immediately if `RVC activated`. |
| **`ADV7180.dll`** (38 KB XIP) | `VIN1:` (hosted in `ADV7180.exe`) | Analog Devices **ADV7180** analog CVBS video decoder driver over I2C (`ssw_I2CReadByte`/`WriteByte`, `IDENT=0x%02X`). Checks `ProdVariant_GetStatus()` at boot and **unloads itself** if RVC hardware is not built in. |
| **`entVideoSink.dll`** (139 KB XIP) | `VSK1:` (`entVideoSink.exe`) | Video capture sink (`VCA`), input pin selector, brightness/contrast/param IOCTLs (`StartVid`, `StopVid`, `SignalState`, `SigTestStart`), monitors CAN ignition state. |
| **`entVideoAppCE.dll`** (321 KB XIP) | `VCE1:` (`entVideo.exe`) | RVC controller (`CVideoControl`, `CVehicleAnalyser`, `CVideoOverlayMngr`): listens to CAN `RevGear`, `ShftLevPos`, `HatchSTS`, `BedExtFailSts`, vehicle speed, and draws parking guidelines/text overlay using **EGL (`eglMakeCurrent`, `eglGetSurfaceBitmapTES`)** coordinated via `HMI_RVC_OVERLAY_MUTEX_NAME_RVC` / `_SPL`. |

---

## 5. TomTom NAV Variant Architecture (`4010108` + `401010a`, Not Installed on Non-Nav) (**STATIC**)

Documented for 100% completeness of the `12.00.24.01` package (the owner's Giulietta 940 is non-nav, so `4010108_DUMMY` and `401010a_DUMMY` apply instead):
- **Launchers:** `NAVTTAPPSLOADER.EXE` hosts `nav_TTN_AppLoader.dll` (`TTN:`) and `nav_SCM_AppLoader.dll` (`SCM:`), which read `\Temp\HMIstartupTimer.txt` and launch `\windows\ttn.exe` (24.45 MB TomTom NavCore) and `\windows\SceneComposer.exe` (889 KB **Qt 4** UI process linking `QtCore4.dll` 2.11 MB, `QtGui4.dll` 4.82 MB, `SceneRenderer.dll` 2.86 MB, `dsplinkapi.dll`, and 4 `FrutigerNext_*.ttf` fonts). `start_nav.bat` executes `start ttn.exe` + `start SceneComposer.exe`.
- **IPC with Uconnect LIVE:** `ttn.exe` exchanges binary structs over WinCE P2P message queues **`UC.ToTomTomNav`** and **`UC.FromTomTomNav`** with `PLUG_NavigatorManager` (`NavigatorManager.dll`) to share PCF internet connectivity and Live Services subscription status (see [54](54-live-plugins-and-complete-gac-api-reference.md)).
- **`nav_pasda.dll` (143 KB XIP):** Positioning / dead-reckoning bridge feeding `POSDLL.DLL` (`Continental.Navigation.Position`, `IPosition`).
