# 10 — Complete Factory HMI and User-Interface Architecture

> **Evidence note (review 2026-12-22):** this is offline research. Unless a line says *Device*, *DEVICE* or *VERIFIED*, read
> "CONFIRMED" and "STRONG" here as **STATIC** (found in the code), not as behaviour seen on the unit. "SAFE" and "PROVEN" are not
> hardware test results either. Current truth: [24 §0](24-evidence-and-unknowns.md).

This chapter documents the **entire factory user interface** of the Continental Uconnect VP2 5" (12.00.24.01) — not only Uconnect LIVE, but every factory screen, popup, hardware button, touch path, and inter-application transition.

---

## 1. High-Level HMI Ownership Model

The VP2 user interface is **not** a collection of independent WinForms executables. Instead, it has a **centralized native C++ factory HMI** with **two hosted external-app slots**:

| UI Domain | Owning Process & Binary | Implementation Type | Graphics / Framework | Confidence |
|---|---|---|---|---|
| **Early Boot Splash** | XIP Reg 2 (`hs_EarlySplashApp.dll` + `ssw_gfxInit.dll`) | Native C++ (early boot) | Direct VPBE OSD0/OSD1 framebuffer write before `HS_VP2HMI` starts | **CONFIRMED (Static)** |
| **All Factory Screens** (Home/More, APPS menu, Radio, CD, USB/SD/AUX/BT Media, Phone/SMS, Audio Settings, General/Vehicle Settings, Trip, DNA, Climate, Popups, Engineering/Dealer) | `HS_VP2HSSERVICES.EXE` → **`HS_VP2HMI.DLL`** (`5,221,888 B`, exports `HMI_Init/Open/Close/IOControl/Deinit`, device `HMI1:`) | Native C++ compiled state machine (**917 states/screens**) + binary resource pack `\ResFiat\resource.file` (33.18 MB) | **CAFE Graphics** (`CafeGraphics565_8`) + `ILayerManager` (`eCLIB_server.dll` `ECS1:` + `DSPLink`) | **CONFIRMED (Static)** |
| **Voice / Speech Dialog Engine** | `HS_VP2SPCSERVICES.EXE` → **`HS_VP2SPC.DLL`** (`4,689,408 B`, device `SPC1:`) | Native C++ + SVOX TTS (`svoxdll.dll`) + Nuance/speech models (`401013e`, `4010141`–`4010145`) | Sends speech popup/command-list updates to `HS_VP2HMI.DLL` via `HMI_IOControl` (`Received SPC CMD/MSG`) & `hs_DialogAccessWrapper.dll` | **CONFIRMED (Static)** |
| **Uconnect LIVE & Plugins** (Efficient Drive / EcoDrive, MyCar, TuneIn, Deezer, Reuters, Twitter, Facebook, HelloApp 0.2) | `UConnectApp.exe` (AppManager-launched) + in-process `PROG\PLUG_*\*.dll` | Managed **.NET CF 3.5** | `Continental.GUI` (`Screen`/`Widget`/`GraphicsContext`) → proxies drawing through `hs_CafeGraphicsAccessDLL.dll` → **`HMI1:`** (`HS_VP2HMI.DLL`) | **CONFIRMED (Static + Device)** |
| **Update Manager** | `UpdateManager.exe` (AppManager-launched) | Managed **.NET CF 3.5** | `Continental.GUI` → `HMI1:` | **CONFIRMED (Static)** |
| **Factory Navigation** *(absent on Giulietta non-nav)* | `NAVTTAPPSLOADER.EXE` → TomTom (`4010108`/`401010a`, dummy on non-nav) | Native TomTom engine | Coordinates focus via `hs_AppFocusManagerDll.dll` (`APP_TYPE_NAV = 3`, `requestNavView`) | **CONFIRMED (Static)** |

```mermaid
flowchart TB
    subgraph Inputs["Physical & Touch Inputs"]
        TCH["Resistive/Capacitive Touch Panel<br/>ssw_TouchScreenDriver.dll -> GWES"]
        KEYS["Front Bezel Hard Keys (front_cst_000E.xml)<br/>+ Rotary Knobs + CAN SWC<br/>ssw_InputDevicesService / Gwes"]
    end

    subgraph FactoryHMI["HS_VP2HSSERVICES.EXE -> HS_VP2HMI.DLL (HMI1:)"]
        SM["Master Finite State Machine (917 states)<br/>Radio | Media | Phone | More/Apps | Settings |<br/>Trip | Climate | AntiTheft | Popups | Eng/Dealer"]
        FM["FMCtrl (Focus Manager Controller)<br/>MAIN_GUI (1) | 3RD_PARTY (2) | NAV (3)"]
        RM["RM / ResourceLoader / Skins<br/>\ResFiat\resource.file (33.2 MB)<br/>Bitmaps | 24 Fonts | 18 Langs | 17 Skins"]
        CGA["CafeGraphics565_8 + LMW (LayerManagerWrapper)"]
        SM --> RM & CGA & FM
    end

    subgraph ManagedHost["UConnectApp.exe (APP_TYPE_3RD_PARTY = 2)"]
        UC["MainView + PresenterController<br/>(Continental.GUI)"]
        PL["In-Process Plugins<br/>EcoDrive, HelloApp 0.2, ..."]
        PL --> UC
    end

    subgraph SpeechProc["HS_VP2SPCSERVICES.EXE"]
        SPC["HS_VP2SPC.DLL (SVOX + VR)"]
    end

    TCH & KEYS --> SM
    TCH & KEYS -. "When APP_TYPE_3RD_PARTY focused" .-> UC
    UC -- "hs_CafeGraphicsAccessDLL (HMI1:)" --> CGA
    UC <--> FM
    SPC -- "HMI_IOControl SPC CMD/MSG" --> SM
    CGA -- "ECS1: / DSPLink POOL" --> OSD["TI Jacinto VPBE<br/>OSD0 + OSD1 -> 400x240 LCD"]
```

---

## 2. Screen-by-Screen Ownership & Implementation Analysis

The table and detailed breakdown below answer all **10 architectural questions** for every factory screen and UI subsystem. All evidence is **CONFIRMED (Static)** from `HS_VP2HMI.DLL` (917 extracted `<(State)` / `>(State)` tokens, PE import table, and wrapper DLLs) unless explicitly marked otherwise.

### Summary Matrix (Questions 1–4 & 8)

| Screen / UI Component | Owner Binary | Key States / Classes | Native vs Managed | Shared UI Libs | Customizable? |
|---|---|---|---|---|---|
| **Boot & Splash** | `hs_EarlySplashApp.dll` + `HS_VP2HMI.DLL` | `ATFStartSplashScreen`, `LateSplashScreenAfterPowerOn`, `Disclaimer`, `ERG_PRD_HMI_SPLASHSCREEN_INDEX` | Native + resource-driven | `ssw_gfxInit`, `resource.file`, `RESFIAT/FiatLogo` | Resource/EmbReg only (high risk) |
| **Main Home / Domain Switcher / Status Bar** | `HS_VP2HMI.DLL` | `SystemOn`, `SystemRunning`, `MoreDomainSwitchToGUI`, `More3rdPartyAppStatusBarScreen`, `More3rdPartyAppFullScreen` | Native C++ FSM + `resource.file` | `CafeGraphics565_8`, `RM` | No supported API; native only |
| **APPS Menu & Shortcuts** | `HS_VP2HMI.DLL` (`AppMgrCon`) + `CVTOAPPMANAGERDRV.DLL` | `MorePlusAppMgrMain`, `AppSCButton1..5`, `MorePlusAppMgrInstall/Delete/Options/SysInfo` | Native UI reading AppManager (`DAM1:` IOCTL `0x18` / `HKLM\Applications`) | `CafeGraphics565_8`, `CVTOAPPMGRFENATIVE` | **Extensible** via AppManager registration (up to 5 slots, untested) |
| **Radio (AM/FM/DAB/SDARS)** | `HS_VP2HMI.DLL` | `InitRadio`, `EnterAndCheckRadio`, `FMDirectTune*`, `AMDirectTune*`, `FMScanningStationsP`, `FMTrafficAnnoucementPopupShown`, `DAB*`, `StSirius*` | Native C++ FSM + `resource.file` | `hs_radAmFmWrapper`, `hs_radDabWrapper`, `hs_radSdarsWrapper`, `ACSCLIENT`/`ACSMOST` | No native override; alternative UI possible as plugin via `Continental.Broadcast` (*API-ONLY, untested*) |
| **CD / Disc Media** | `HS_VP2HMI.DLL` | `IpcDomainDisc*`, `DiscHotPopup`, `DiscKOPopup`, `MdCDFileNotExis*` | Native C++ FSM | `hs_entMediaWrapper`, `hs_entConnMasterWrapper` | No native override; `Continental.Media` (*API-ONLY*) |
| **USB / SD / AUX / iPod Media** | `HS_VP2HMI.DLL` | `IpcDomainUsb*`, `IpcDomainSD*`, `IpcDomainAux*`, `MdUSB*`, `MdSD*`, `MdAuxError` | Native C++ FSM | `hs_entMediaWrapper`, `hs_ImageDecoder` (album art) | No native override; `Continental.Media` (*API-ONLY*) |
| **Bluetooth & Pairing** | `HS_VP2HMI.DLL` | `evSkSettingsBtAddDevice`, `evSkSettingsBtChangePin`, `BTNowConnectedPopup`, `evBtSSPPairingStarted`, `IpcDomainBluetooth*`, `ACSW*` | Native C++ FSM | `hs_cvtoFactoryWrapper` (`IcvtoBluetooth`, `IcvtoACSW`) | No native override; `SDKcvtoApp.IBluetooth` (status read *SHIPPED*, `ReqShowTDScreen` *API-ONLY*) |
| **Phone & Calling / SMS** | `HS_VP2HMI.DLL` | `ActiveCallHeldCall`, `ActiveCallWaitingCall`, `IncomingCallPopupMulticall`, `MultipleCall`, `NoPhoneConnectedP`, `evSkPhone*`, `evSkPhoneSms*` | Native C++ FSM | `hs_cvtoFactoryWrapper` (`IcvtoPhone`, `IcvtoPBookAccess`, `IcvtoSMSAccess`) | No native override; `SDKcvtoApp.IPhone/IPhonebook/ISMS` (*API-ONLY*) |
| **Audio & Sound Settings** | `HS_VP2HMI.DLL` | `AudioSettings`, `AudioMute`, `AudioMuteScreenOn/OFF`, `VolumePopupActive`, `VolLimitPopupAct` | Native C++ FSM | `hs_entAudioMasterWrapper`, `hs_entSoundGenWrapper` | No native override; `Continental.Audio` (`SetEntertainmentSource` *SHIPPED*, `SetVolume/Mute` *API-ONLY*) |
| **General Settings** | `HS_VP2HMI.DLL` | `StDisplay*`, `StDisplayUnitsFiat*`, `StSystemInfo`, `evMorePlusSetClock`, `evSettingsDisplayTouchBeepSelected` | Native C++ FSM | `hs_cvtoVehFuncWrapper`, `hs_RegistryAccessDLL`, `ssw_IEmbReg` | No native override; `Continental.Configuration` (read-only) |
| **Vehicle Settings, Trip & DNA** | `HS_VP2HMI.DLL` | `Trip`, `MPlMonoFuelTripA/B`, `MPlMonoFuelFuel`, `DnaDynamic/Natural/AllWeatherPopup`, `StSafetyAssistance*`, `StSettingsDoors*`, `StSettingsLight*`, `EPBServiceMode*`, `Climate*` | Native C++ FSM | `hs_cvtoVehFuncWrapper` → `CVTOVEHFUNCDEVICE.DLL`, `CVTOHVACCTRL.DLL` | No native override; read-only telemetry possible via `Continental.VehicleBus` (excluded by Rule #1) |
| **Efficient Drive & Factory LIVE Apps** | `UConnectApp.exe` + `PLUG_EcoDriveApp` (+ 7 others) | `EcoDriveApp.EcoDrivePlugIn`, `MyCarPlugIn`, `TuneInPlugIn`, `DeezerPlugin`, `ReutersPlugin`, `TwitterPlugin`, `FbCheckInPlugin`, `NavigatorManager` | **Managed CF 3.5** (note: `HS_VP2HMI` also has legacy native `MPlECODrive`/`ECODrive*` states) | `Continental.GUI`, `UConnect.Utility`, `UConnect.Controls`, `Continental.EcoDriveService` | **Fully extensible** by adding sibling `PLUG_*` plugins (**CONFIRMED Device**) |
| **Popups, Overlays & Notifications** | `HS_VP2HMI.DLL` (system/prio) + `Continental.GUI.Templates` (managed) | `AppLow/Mid/HighPrioPopupShown`, `VolumePopupActive`, `FMTrafficAnnoucementPopupShown`, `Dna*Popup`, `AmplifierHotPopup`, `DisplayHotPopup`, `Speech*P` | Native (system-wide) + Managed (`MessageBox`, `OptionsPopup`) | `FMCtrl`, `CafeGraphics565_8`, `ILayerManager` | Managed apps can show popups & trigger `ESCREEN_VOLUME_POPUP` / `MEDIA_SOURCE_POPUP` |
| **Engineering & Dealer Modes** | `HS_VP2HMI.DLL` | `EngineeringMode`, `EngineeringModeMainMenu`, `EngineeringArea`, `DealerMode`, `DealerModeMainMenu`, `EngineeringCalibration*` | Native C++ FSM | `hs_radDabWrapper` (`DAB_EngineeringMenu_Init`), `ssw_HWInfoDrv`, touch calibration | Built-in diagnostic menus; exit Dealer Mode via Radio+Phone+Mute 5 s |

---

### Detailed Answers to Questions 5–10 (Across Factory HMI vs. Managed Apps)

#### 5. How graphics, icons, fonts, colours, and layouts are loaded
- **Factory HMI (`HS_VP2HMI.DLL`):**
  - Opens `file://\ResFiat\resource.file` (33.18 MB) via `ResourceLoader` (`RM::setSkin`, `RM::setLanguage`).
  - **Images & Icons:** Loaded by numeric `resId` from Section `id=1` (732+ compressed RGB565/RGB565+A8 bitmaps) and Section `id=5` (primary/secondary skin overrides for brands & themes). Dynamic images (album art, AppManager shortcut PNGs `<AppName>_SC.png`/`_SCD.png`, `\ResFiat\digits\0.PNG..9.PNG`) are decoded via `hs_ImageDecoder.dll` (`IImagingFactory` / `IMAGING.DLL`).
  - **Fonts:** Loaded from Section `id=3` of `resource.file` — **24 pre-rasterized bitmap fonts** (`FONT_118R`, `FONT_14R`…`FONT_76R`, ~2,832 glyphs each), NOT rendered at runtime from TrueType (though `ARIAL.TTF` and `GUI.TTF` exist in `\WINDOWS\` for WinCE/GDI/managed fallback).
  - **Colours & Themes:** Selected at startup via vehicle brand (`sVehBrand`, `ERG_VP2_HMI_MANUAL_COLOR_SCHEME`, `RM::setSkin(...)`), choosing the appropriate primary/secondary skin table in `resource.file` Section `id=5` and Section `id=4` metadata.
  - **Layouts:** Compiled directly into `HS_VP2HMI.DLL` C++ screen classes/tables (widget names like `AppSCButton1`–`5` are hardcoded strings in `.text`/`.data` rather than external XML layout files).
- **Managed Apps (`UConnectApp.exe` / `PLUG_*`):**
  - Load icons from their own folders (`PLUG_<Name>\ICONS\*.png`) via `ImageLoader.LoadImageFromFile/Stream` (`IImagingFactory`) or embedded `Continental.GUI.Resources.Images` (266 built-in icons) and `Images_DAY`.
  - Draw text using `ContiFontTypes.Fonts` enum (`0..23`), which maps 1-to-1 to the 24 bitmap fonts inside `HS_VP2HMI.DLL` when proxied over `hs_CafeGraphicsAccessDLL.dll`!
  - Layouts are constructed programmatically in C# (`Widget.Size`, `Location`, `Controls.Add(...)`).

#### 6. How touch events and hardware button events are handled
- **Touch Input:**
  - `ssw_TouchScreenDriver.dll` (XIP Region 2) captures single-point touch coordinates, feeds GWES (`HARDWARE\DEVICEMAP\TOUCH`), and raises touch-screen-lock DTCs (`SSW_TOUCH_SCREEN_LOCK_DTC_*`) if stuck at ignition-on.
  - When `APP_TYPE_MAIN_GUI` (`HS_VP2HMI.DLL`) has focus, GWES delivers touch messages to `HS_VP2HMI.DLL`'s main window, dispatching softkey events (`evSk*`, e.g., `[SYS]evSkMorePlusApps`, `evSkSettingsBtAddDevice`) and playing touch beep via `hs_entSoundGenWrapper.dll` (`ERG_VP2_HMI_TOUCHSCREEN_BEEP_2`).
  - When `APP_TYPE_3RD_PARTY` (`UConnectApp.exe`) has focus, GWES delivers touch to the active `Continental.GUI.Screen` / `Widget` (`OnMouseDown`/`OnMouseMove`/`OnMouseUp`/`OnClick`, plus `MouseLongDown`/`Hold`, `WndProcHooker` low-level mouse hook).
- **Front Bezel Hard Keys & Rotary Knobs:**
  - Physical bezel keys and rotary encoders are read via PIC SPI / GPIO by `ssw_InputDevicesService.dll` and bridged to GWES by `ssw_InputDevicesGwes.dll` (`EnableRotaryKnobControl`, `HandleRotary`, `inputDeviceBtnCallback`).
  - **Giulietta (Type 940) Key Map (`40101a0/FrontVersionMappings/front_cst_000E.xml`, `FIAT 940 EU`):** Maps 11 active bezel keys via `ERG_PRD_FRONT_KEYID_MAPPING_TABLE` (`0x01008280`): `00 01 02 03 04 08 0B 07 0E 05 0F FF FF FF FF FF` (identical to `330 EU w/o NAV` and `955 EU Mito`; slot 8 = `0x0E` MORE/APPS instead of `0x09` NAV).
  - **Key Combo:** `HS_VP2HMI.DLL` monitors multi-key holds (e.g., `LCM:: EngineeringMode - Combo pressed`; `Radio + Phone + Mute for 5 seconds` exits Dealer Mode).
  - **Steering Wheel Controls (SWC):** Arrive over CAN (`ssw_ICanDrvProd.dll` → vehicle/input service) and map to volume, seek/preset, voice, and phone events (*exact CAN-to-HardKey translation path: STRONGLY SUPPORTED, not traced instruction-by-instruction*).
  - **Managed App Key Delivery:** `Continental.GUI` delivers `KnobTurn` (`KnobEventArgs`) and `HardKeys` (`Back=8`, `Enter=50`, `PresetDown=68`, `Preset=80`, `Voice=83`, `PresetUp=85`, `Seek/ScanDown=99`, `Seek/ScanUp=105`) to the focused 3rd-party app; in `UConnectApp.exe`, `HardBackIsManagedByApp = true` routes Back to `PlugIn.ManageHardBack()`.

#### 7. How UI communicates with underlying services
- **`HS_VP2HMI.DLL`** calls 12+ dedicated C++ wrapper DLLs (`hs_radAmFmWrapper`, `hs_radDabWrapper`, `hs_entMediaWrapper`, `hs_entAudioMasterWrapper`, `hs_entConnMasterWrapper`, `hs_entSoundGenWrapper`, `hs_entVideoAppWrapper`, `hs_cvtoFactoryWrapper`, `hs_cvtoVehFuncWrapper`, `hs_DialogAccessWrapper`, `hs_RegistryAccessDLL`, `CVTOAPPMGRFENATIVE` / `DAM1:`), plus direct K2L ACS/MOST shadows (`ACSCLIENT`/`ACSMOST`) and `ssw_IEmbReg`.
- **Managed Apps** call the 19 `Continental.*` GAC assemblies, which P/Invoke native front-end DLLs (`cvtoAppMgrFENative.dll`, `cvtoSDKAppAccess.dll`, `entAudioSDK_API.dll`, `entMediaNativeSDK.dll`, `AMFM_SKD_API.DLL`, `SDKVehicleAccess.dll`, `cvtoPCFConnMgrFE.dll`, etc.).

#### 8–10. Customizability, Requirements, and Breakage Risks
- **Supported & Safe Extension (`PLUG_*` inside Uconnect LIVE):** Requires only a C# CF 3.5 DLL + protobuf `.bin` + 3 PNG icons in `PROG\PLUG_<Name>\`. Zero modification to `HS_VP2HMI.DLL` or `resource.file`. Risk: in-process crash terminates `UConnectApp.exe` (partly mitigated by `SafePlugin`, which guards lifecycle overrides only).
- **Standalone AppManager Screen (`AppSCButton2..5`):** Requires a standalone CF 3.5 `.exe` implementing `Continental.AppManagement` + `Continental.GUI` plus AppManager registry entries. Risk: corrupting `HKLM\Applications` / `AppsRegSave_*.reg` could break the entire APPS screen or Uconnect LIVE launch.
- **Modifying `HS_VP2HMI.DLL` or `\ResFiat\resource.file`:** Would require replacing signed/NAND system files. **High brick risk:** `HS_VP2HMI.DLL` owns anti-theft PIN entry, rearview camera overlay transitions, climate/thermal alerts, focus management, and CAFE Graphics rendering for *all* apps (including `UConnectApp.exe`!). A broken `HS_VP2HMI.DLL` or malformed `resource.file` leaves the unit with a black screen and potentially unusable recovery. **Not recommended.**

---

## 3. Screen Transitions & Inter-App Focus Arbitration

`HS_APPFOCUSMANAGERDLL.DLL` (shared sections `.GUIData` and `.FMListe`) arbitrates which process owns the 400×240 screen:

1. **Normal State:** `HS_VP2HMI.DLL` holds focus (`EFocusedAppType.APP_TYPE_MAIN_GUI = 1`) and switches internally among Radio, Media, Phone, Climate, Trip, Settings, and `MorePlusAppMgrMain`.
2. **User Taps `Uconnect LIVE` (`AppSCButton1`):**
   - `AppMgrCon` calls `IcvtoAppMgrHMICtrl::startApplication()` (`DAM1:`). If `UConnectApp.exe` is already running in background (due to `autoStart = true`), AppManager brings it forward.
   - `UConnectApp.exe` calls `ApplicationManager.RequestFocus(...)` → `hs_AppFocusManagerDll.dll` notifies `HS_VP2HMI.DLL` (`evFocusRequest`).
   - `HS_VP2HMI.DLL` transitions `MoreDomainSwitchTo3RD` → `More3rdPartyAppStatusBarScreen` or `More3rdPartyAppFullScreen` and updates `focusedAppHandle` to `UConnectApp.exe` (`APP_TYPE_3RD_PARTY = 2`).
   - `HS_CAFEGRAPHICSACCESSDLL.DLL` checks `getFocusedAppHandle()` before allowing `UConnectApp.exe` to issue CAFE drawing commands to `HMI1:`.
3. **System Interruptions (Calls, Volume, DNA Mode, Speech, RVC, Hard Keys):**
   - High-priority native events (incoming call, Rearview Camera `SLS_RVC_ACTIVE_EV`, Speech `More3RDFocusReleasedDueToSPC`, user pressing Radio/Media/Phone bezel key) cause `FMCtrl::switchFocusTo main GUI, forced=1`.
   - `Continental.GUI` receives `FocusChanged` with `EFocusLostReason` (`FLR_USER_INPUT`, `FLR_POPUP_QUEUED`, `FLR_POPUP_DELETED`, `FLR_OTHER`) and pauses rendering until focus returns.
4. **Native Screen Requests from Managed Apps:**
   - `Continental.GUI` exposes `ENativeScreenID` (`SCREEN_ID_DEFAULT_SCREEN = 0`, `SCREEN_ID_APP_LIST = 1`, `MEDIA_SOURCE_POPUP = 3`) and `ENativeScreens` (`ESCREEN_VOLUME_POPUP = 0`) — managed apps **cannot** jump directly to arbitrary native Radio/Phone/Settings screens via any public enum, only back to the default/APPS screen or trigger the volume/media-source popup. (*Static: CONFIRMED*.)
