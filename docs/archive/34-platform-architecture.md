# 34 — VP2 platform architecture (Phase AA, projection research)

Phase AA (2026-12-18) is offline, static research into phone-powered projection on the owner's unit. Nothing was installed, run or
connected to the head unit. This document maps the platform. Docs 35–43 build on it.

## 0. Evidence legend for docs 34–43

| Tag | Meaning |
|---|---|
| **PKG** | Confirmed in the 12.00.24.01 package (file present, string, registry export, metadata). Says nothing about the running unit beyond "this is what the package installs". |
| **STATIC** | Confirmed by static code analysis of 12.x managed IL or native strings (project tools in `tools/`, raw output kept outside the project in `~/research/vp2/phaseAA/`). |
| **TEST** | Confirmed by an existing off-device test in this project (NavLink suite, `tools/tests`). |
| **REP** | Reported by a public project or source (mainly the AGPL reference `moppeeer/enhance-uconnect-5`, which targets 13.00.78.01 on a MiTo). Not replicated. |
| **INF** | Inferred from the evidence above. |
| **UNK** | Unknown. |
| **DEVICE** | Owner-observed on the unit (only: 12.00.24.01 in the engineering menu, boots, BT music works; doc 32). |

The baseline for development is **12.00.24.01** (DEVICE). The unit's post-update Uconnect LIVE and Update Manager versions have **not** been
read (doc 32 §1.5), so "LIVE 5.18.2" below is the **package's** version (PKG), not a reading.

## 1. Layered view

```
┌──────────────────────────────────────────────────────────────────────────┐
│ Plugins (PLUG_*):  Deezer TuneIn Reuters Twitter FbCheckIn EcoDrive      │  managed, in-process
│                    MyCar NavigatorManager  [+ custom: HelloApp, NavLink] │  (doc 35)
├──────────────────────────────────────────────────────────────────────────┤
│ UConnectApp.exe (Uconnect LIVE 5.18.2 host)  UConnect.Utility 5.18.2     │  .NET CF 3.5
│ UConnect.Controls / AudioService / UpdateSvc, protobuf-net, Json.Compact │  \Applications\UConnectApp\PROG
├──────────────────────────────────────────────────────────────────────────┤
│ Continental GAC: GUI, Audio, Media(.Streaming), Communication.SDKcvtoApp │  .NET CF 3.5 GAC
│ SDKPCFApp, VehicleBus, VehicleFunctions, Lifecycle, Speech, Broadcast…   │  \Windows\GAC_*.DLL
├──────────────────────────────────────────────────────────────────────────┤
│ Native: GWES + touch driver, GFX/OSD framebuffer, IMAGING.DLL (codecs),  │  Windows CE 6.0
│ BT stack (BTH*.DLL, HCI H4 UART → CSR controller), PPP/RAS, CVTOPCF*,    │  TI Jacinto (DRA44x)
│ SSW_* services (AutoLauncher, SWL update manager, lifecycle, DTC), DSPLink│
├──────────────────────────────────────────────────────────────────────────┤
│ Hardware: 400×240 display (logical), touch panel, knob/keys, CSR BT,     │
│ MOST/CAN gateways, NAND, USB host                                         │
└──────────────────────────────────────────────────────────────────────────┘
```

## 2. Component inventory

| Area | What | Evidence | 12.00.24.01 | 13.x | Owner's unit |
|---|---|---|---|---|---|
| OS | **Windows CE 6.0**: build paths `C:\WINCE600\platform\J1-DDR\…` in the OS images (fragments 4010101/4010102/401010d) | STATIC (new, Phase AA) | PKG | REP (CE, version not stated) | INF |
| SoC | **TI Jacinto family "DRA44x"**: strings `DRA44XGEM`, `*_jacinto.dll` (edma, sdhc, usbfn, nor, dspload, buses), DSPLink (ARM + DSP), `CDrx4xxSerial`. Core type and clock **not stated** in the package. TI's public DaVinci DM644x (ARM926EJ-S 297 MHz + C64x+ 594 MHz) has the same DSPLink architecture, so an **ARM9-class core** is plausible but INF only | STATIC + INF | PKG | UNK | UNK |
| RAM | not stated anywhere in the package | UNK | — | — | UNK |
| Managed runtime | .NET Compact Framework 3.5 (`v2.0.50727`, `mscorlib 3.5.0.0`) | STATIC (doc 04 §4) | PKG | REP | INF |
| Main app | `UConnectApp.exe` = Uconnect LIVE host, loads plugins in-process, registers an OS watchdog | STATIC (doc 17) | PKG (5.18.2) | REP (5.21.0) | version unread |
| Plugin host | `PluginEnumerator` → `PLUG_*` dirs → `*app.dll` → `Assembly.LoadFrom` → `PlugIn` | STATIC (docs 04 §6, 17) | PKG | REP | UNK (never loaded a custom plugin) |
| AutoLauncher | `SSW_AUTOLAUNCHER.EXE/.DLL`; `\Hard Disk\AutoLaunch\Autolaunch.txt`, digest of executable only | STATIC (docs 03, 33) | PKG (CMD digest `d00e2ff5…`) | REP (`8e075651…`) | never run |
| Graphics | `Continental.GUI` (WinForms-based `Screen`/`Widget`, `GraphicsContext`), `System.Drawing` CF, `IMAGING.DLL` (JPEG/PNG/GIF/BMP/ICO/TIFF codecs), GFX framebuffer flip in the OS image | STATIC (doc 36) | PKG | REP (plugin draws Bitmaps) | UNK |
| DirectX | `GAC_MICROSOFT.WINDOWSMOBILE.DIRECTX_V3_5` present; display driver `DDI.dll`/`DDI_NOP.DLL`; no shipped managed caller found | PKG; use UNK | PKG | UNK | UNK |
| Touch | GWES touch driver, `TouchPanel*` calibration exports, `HARDWARE\DEVICEMAP\TOUCH`, DTC events `SSW_TOUCH_SCREEN_LOCK_DTC_*`; GUI mouse events; shipped controls play a "touch beep" | STATIC | PKG | REP (RFB pointer events from touches) | **owner can confirm by use** (assumed yes for the 5" Uconnect) |
| Bluetooth | `BTHUNIV/BTHUART/BTHCSR/SSW_BTHCSRUART/BTHAMB/BTHSC/BTHUSB.DLL`; HCI over **H4 UART**; only rates in the image: `460800,N,8,1`, `921600,N,8,1` *(S0.2: these are the SDARS radio driver's, not Bluetooth's; BT rate UNK, doc 49 §8)* | STATIC (doc 37 §3) | PKG | UNK | DEVICE: BT music works |
| PCF | `CVTOPCF`/`CVTOPCFCONNMGR`, RAS/PPP (`PPP.DLL`, `CSPAUTORAS.DLL`), RFCOMM GUID `{2AA1B750-…}`, gateway `192.168.1.1`, protocol `com.nuance.pcf.fiat.eu.v1` | STATIC (doc 19) | PKG | REP (same GUID) | UNK |
| Media | `Continental.Media`, `.Media.Streaming`, `Continental.Audio`, `UConnect.AudioService` | STATIC (doc 18) | PKG | REP | partly DEVICE (BT audio) |
| Phone | `Continental.Communication.SDKcvtoApp` (`IPhone`, `IPhonebook`, `ISMS`, `IBluetooth`) | STATIC (doc 18) | PKG | — | UNK |
| Vehicle | `Continental.VehicleBus` (`RegisterSignal` … and **write** methods, never to be used), `VehicleFunctions.GetCarInMotionState` | STATIC (doc 18 §5) | PKG | REP | UNK |
| Lifecycle | `Continental.Lifecycle`, `L7e_ssw_sysLifecycle.dll`, `UConnectApp.amf` (`startTimeout 120`, `requiredRAM 19000`) | STATIC (doc 17) | PKG | — | UNK |
| Logging | `Continental.General.Logger`, `ULogger.PrintLog` | STATIC | PKG | — | — |
| Storage | `\Applications\UConnectApp\PROG` (plugins), `\Hard Disk`/`Storage Card` (USB volumes, AutoLauncher), `NAND Flash`, FAT | STATIC (docs 04, 33) | PKG | REP | UNK |
| Libraries | `Newtonsoft.Json.Compact`, `protobuf-net`, `Ionic.Zip.CF`, `System.Core/Data/Messaging/ServiceModel/Web.Services/Runtime.Serialization` (CF 3.5), `Microsoft.VisualBasic` | PKG | PKG | REP (subset) | UNK |

## 3. Process and data-flow view (as relevant to projection)

```
 Phone ──BT RFCOMM (PCF GUID)──► CSR controller ──H4 UART ≤921.6 kbaud──► CE BT stack
                                                                           │ PPP/RAS
                                                         192.168.1.2 ◄─────┘ (unit)  ⇄  192.168.1.1 (phone)
                                                                           │
 UConnectApp.exe ── host polls http://192.168.1.1/app/properties (STATIC, doc 19)
   └─ plugin (in-process) ── HttpWebRequest via UConnect.Utility.BasicPcfConnection / ImageGetter
        └─ Continental.GUI Widget.OnWidgetPaint(GraphicsContext) ── DrawImage ──► GUI screen buffer ──► GFX framebuffer flip
 Touch panel ── GWES ── Widget.OnMouseDown/Move/Up ── plugin ── (HTTP/TCP back to phone)
 A2DP music ── same BT controller and same UART (shares bandwidth with PCF)
```

## 4. What is confirmed on 12.00.24.01 vs known only from elsewhere

- **Confirmed in the package (PKG/STATIC):** everything in §2 marked PKG. Phase AA adds CE 6.0, DRA44x/Jacinto, the H4 UART rates, the touch
  stack, the imaging codecs, the `ImageGetter` download-and-decode path (doc 36 §3) and the HTTP timeouts (doc 37).
- **Known only from 13.x (REP):** a custom plugin rendering RFB/JPEG frames and sending touches over PCF, a raw TCP socket from a plugin, the
  phone-side PCF endpoint (SLIP/TCP/HTTP/RFB), AutoLauncher installation. None of this has been replicated on 12.x by anyone we know of.
- **Unknown on the owner's unit:** whether the plugin host loads a third-party plugin at all, the LIVE version, BT UART rate in use, RAM,
  CPU clock, and the real PCF throughput.
