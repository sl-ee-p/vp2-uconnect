# 14 — Bluetooth and Phone Integration

> **Evidence note (review 2026-12-22):** this is offline research. Unless a line says *Device*, *DEVICE* or *VERIFIED*, read
> "CONFIRMED" and "STRONG" here as **STATIC** (found in the code), not as behaviour seen on the unit. "SAFE" and "PROVEN" are not
> hardware test results either. Current truth: [24 §0](24-evidence-and-unknowns.md).

This chapter documents the VP2 Bluetooth hardware/driver stack, supported profiles, phone & messaging middleware, the **PCF (Phone Connectivity Framework)** RFCOMM channel, audio/data coexistence, and what has been confirmed statically versus observed on the live Giulietta.

---

## 1. Bluetooth Hardware and Driver Stack

| Layer | Binaries (`\WINDOWS\` / XIP) | Role & Findings | Confidence |
|---|---|---|---|
| **BT Controller & Transport** | `SSW_BTHCSRUART.DLL` (72,192 B), `BTHCSR.DLL`, `BTHUART.DLL`, `BTHUNIV.DLL`, `BTHAMB.DLL`, `BTHSC.DLL`, `BTHUSB.DLL`, `bthsdio.dll` | **CSR** Bluetooth chip attached via **HCI H4 UART**. Boots at cold baud **115,200** (`0x1C200` at `0x1000fce4` in `SSW_BTHCSRUART.DLL`), then switches to a warm baud rate read from registry value `baud` (no compiled-in default; warm baud value is **UNKNOWN** — earlier `460800`/`921600` strings were proven to belong to the SDARS driver, not BT; see `archive/49` §8). SCO call audio defaults to hardware PCM (`MapSCOOverPCM`). | **CONFIRMED (Static) / UNKNOWN (Warm Baud)** |
| **WinCE Core BT Stack** | `BTD.DLL` (556,544 B), `BTDRT.DLL`, `k.BTDRT.DLL`, `BTDINTRFSVC.DLL`, `BTDHCIINTRFSVC.DLL`, hosted via `MSFTBLUETOOTH.EXE` | Microsoft Windows CE 6.0 Bluetooth core (HCI, L2CAP, SDP, RFCOMM, virtual COM port emulation `PORTEMUPortParams`). | **CONFIRMED (Static)** |
| **Pairing & Device Management** | `BTPAIRSVC.DLL` (138,752 B), `BTPAIRCORESVC.DLL`, `BTPAIRAPI.DLL`, `BTPAIRCOREAPI.DLL` | Pairing, SSP (Secure Simple Pairing), PIN management, trusted device list (`TrustedPhoneDeviceList`, `TrustedMediaDeviceList`). | **CONFIRMED (Static)** |
| **Audio Profiles (A2DP / AVRCP)** | `BTA2DP.DLL`, `BTAVDTP.DLL`, `BTAVCTP.DLL`, `BTAVSVC.DLL` (342,016 B), `BTAVAPI.DLL`, `SBC.DLL`, `SBCDMO.DLL`, `ADESBCDMO.DLL`, `A2DP_SNK.REC`, `AVRCP_CT.REC` | A2DP Sink (SBC decode) and AVRCP Controller (track metadata, play/pause/skip). `BTAVDTP` calls `BthExitSniffMode`. Verified working daily on the Giulietta (BT music). | **CONFIRMED (Static + Device)** |
| **Hands-Free & Telephony (HFP)** | `HFPSVC.DLL` (234,496 B), `HFPAPI.DLL`, `HANDSFREE.REC`, `CSPBTVOICE.DLL`, `PHONECORE.DLL`, `TAPI.DLL`, `RIL.DLL` | HFP Hands-Free unit profile; triggers PCF connection upon HFP link-up. | **CONFIRMED (Static + Device)** |
| **Phonebook, Messaging & OBEX** | `PBAPAPI.DLL`, `MAPMGRSVC.DLL`, `MAPAPI.DLL`, `OBEXSRVR.DLL`, `OBEXAPI.DLL`, `OPPSERVICE.DLL`, `OPPINBOX.DLL`, `OPPAPI.DLL`, `SYNCMGRSVC.DLL`, `SMSDRV.DLL`, `SMSROUTER.DLL` | PBAP (contacts/call lists), MAP (SMS read/send), OPP (object push), SyncML. MAP/PBAP set `SniffDisable`. | **CONFIRMED (Static)** |
| **Continental Phone Middleware** | `CVTOBTPHONE.EXE` → `CVTOBTPHONE.DLL` (610,816 B, plus `CVTOBTPHONESSPDEBUG.DLL`, `CVTOBTPHONEMSFTREG.DLL`), `CVTOSDKAPPACCESS.DLL` | Coordinates BT stack (`BTM1`), pairing, HFP/PBAP/MAP/A2DP state machines, watchdog supervision, and exposes native (`hs_cvtoFactoryWrapper.dll`) and managed (`Continental.Communication.SDKcvtoApp`) interfaces. | **CONFIRMED (Static)** |
| **PCF RFCOMM & Policy Layer** | `CVTOPCF.EXE` → `CVTOPCFLINKSRV.DLL` (72,704 B), `CVTOPCFCONNMGR.DLL` (28,160 B, `PCM1:`), `CVTOPCFCONNMGRFE.DLL`, `CVTOPCFIAP.DLL` (45,568 B) | Manages phone data link across `BT_HFP` (Android), `IAP` (wired iPhone), and `WIAP` (wireless iAP). On EU/FGA (`RegPCFDriverType1.REG`), dials RFCOMM UUID `{2AA1B750-4346-420E-80CF-8F38CE1AD163}` over virtual port `COM8:`. | **CONFIRMED (Static + Device)** |

---

## 2. PCF over Bluetooth RFCOMM Mechanism

Confirmed statically in `CVTOPCFLINKSRV.DLL` (`0x10006a6c`–`0x10006f30`) and **verified on the owner's Giulietta** (S1 Stages A, B, B2 — `docs/archive/62`–`64`):

1. **Trigger:** Phone pairs and connects **HFP** (`CBTPort:handleBTNotif:HFP connected`).
2. **SDP Discovery (VERIFIED on Giulietta):** Approximately **9 seconds** after HFP connects, the VP2 performs **two SDP searches** for UUID `2AA1B750-4346-420E-80CF-8F38CE1AD163`. If the phone does not advertise the UUID, the VP2 caches the negative result and does **not** retry until a **fresh ignition cycle**.
3. **Virtual COM Port Allocation (CONFIRMED Static):** `CBTPort::registerCOMPort` writes `HKLM\Software\Microsoft\Bluetooth\RegisteredCOMPorts\COM8` (`Dll=btd.dll`, `Tsp=unimodem.dll`, `FriendlyName="PCF BT"`, nominal `DevConfig` 230,400 8N1) and calls `ActivateDeviceEx` with `PORTEMUPortParams`:
   - `flocal = 0` (**VP2 is the RFCOMM client; phone must be the RFCOMM server**).
   - `channel = 0xFE` (resolve channel dynamically via SDP on `uuidService`).
   - `uiportflags = 2` (`RFCOMM_PORT_FLAGS_ENCRYPT` — encrypted Classic RFCOMM required).
4. **Connection & Redial (VERIFIED on Giulietta, Stage B2):** When the phone advertises the UUID (VP2 Companion in Observe mode) before an ignition cycle, the VP2 immediately opens the encrypted RFCOMM channel and transmits SLIP-framed TCP SYN packets. If the RFCOMM link closes, the unit redials after **~0.8 seconds**.

---

## 3. Bluetooth Audio & Data Coexistence

- **Shared Physical Channel:** HFP control, A2DP audio streaming, AVRCP metadata/control, PBAP/MAP sync, and PCF RFCOMM data all share the **same Bluetooth Classic ACL link** and the **same CSR H4 UART** between the Bluetooth chip and TI Jacinto DRA44x.
- **Voice Call Audio Exception:** HFP SCO voice audio defaults to a dedicated hardware PCM bus (`MapSCOOverPCM`), keeping voice PCM off the H4 UART (*CONFIRMED strings; live setting UNKNOWN*).
- **A2DP Bandwidth Competition:** High-bitrate SBC A2DP consumes roughly **40–45 KB/s** over ACL/H4. While our bench Pi-to-phone RFCOMM throughput measured ~225 KB/s (uncontended), real-car PCF throughput depends on the unknown H4 warm baud rate and A2DP contention:
  - **NavLink v1 structured telemetry** (~0.3–0.6 KB/s at 1 Hz) fits comfortably alongside A2DP at any plausible UART rate.
  - **Continuous JPEG screen projection** (1–5 fps) would compete directly with A2DP and must be benchmarked on the live car in a guarded answering test (after M3; M3 only listens).
- **Voice Call Impact on PCF:** `CSPAUTORAS.DLL` contains `"dial data while in voice call"` refusal logic, but PCF invokes `RasDial` directly rather than via Connection Manager. Whether an active HFP voice call pauses or drops PCF is **UNKNOWN** and requires live observation.

---

## 4. Companion & Plugin Interfaces

- **Managed Phone/BT SDK (`Continental.Communication.SDKcvtoApp`, GAC):**
  - `CSDKBTApp` / `IBluetooth`: `get_HFPServiceStatus`, `get_MediaServiceStatus`, `get_ModuleState`, `get_TrustedPhoneDeviceList`, `get_TrustedMediaDeviceList`, `get_LocalBTFriendlyName` (*SHIPPED read-only in `UConnectApp.exe`*); `ReqShowTDScreen` (*API-ONLY*).
  - `CSDKPhoneApp` / `IPhone`: `get_PhoneState`, `get_AudioState`, `get_CallState`, `get_MissedCall` (*SHIPPED status*); `DialNumber`, `HangupCall` (*API-ONLY — do not invoke without explicit safety review*).
  - `CSDKPBApp` / `IPhonebook` & `CSDKSmsApp` / `ISMS`: contacts, call logs, SMS lists/send (*API-ONLY, untested*).
- **Managed PCF SDK (`Continental.Communication.SDKPCFApp`, GAC):**
  - `CSDKPCFApp` / `IPCFClient`: `RegisterApplication`, `Connect`, `Disconnect`, `get_PCFConnectedDevice`, `get_PCFLinkState`. Owned exclusively by `UConnect.Utility.ConnectionManager` (no factory plugin registers directly with `IPCFClient` — plugins share the single IP link via HTTP).
- **Phone-Side Companion Contract:** Only **one** Android app can own the RFCOMM SDP record for UUID `2AA1B750-…` (`BluetoothAdapter.listenUsingRfcommWithServiceRecord` secure). Because the owner does not use the retired official Uconnect LIVE phone app, `VP2 Companion` can own the UUID cleanly without conflict.

---

## 5. Established vs. Requiring Live-Device Observation

| Topic | Status |
|---|---|
| Unit is encrypted RFCOMM client for `2AA1B750`, triggered ~9 s after HFP, requires ignition cycle to retry | **CONFIRMED (Device + Static)** |
| Unit redials RFCOMM ~0.8 s after close and sends SLIP/TCP packets | **CONFIRMED (Device)** |
| Post-LIVE-install behavior: does `UConnectApp.exe` now dial `192.168.1.1:80` over PCF? | **UNKNOWN — Priority Experiment M3** |
| Real-car PCF throughput (idle vs during A2DP music) and H4 warm baud rate | **UNKNOWN — Requires live test** |
| Effect of incoming/active HFP voice call on live PCF session | **UNKNOWN — Requires live test** |
