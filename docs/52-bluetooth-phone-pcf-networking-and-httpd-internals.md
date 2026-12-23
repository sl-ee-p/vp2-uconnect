# 52 — Bluetooth, Phone, PCF/iAP Transports, WinCE `HTTPD`, `EmRegWebEditor` & Ethernet Networking

> **Evidence note:** All findings below are **STATIC** extractions from `mainos/default.hv` ([43](43-wince-xip-hives-and-boot-configuration.md)) and `4010107` NAND binaries. Live-unit PCF behavior with LIVE 5.18.2 installed and real-car throughput remain **UNKNOWN** until M3/M4 (Hard Rule #6: **never** answer `192.168.1.100:50001`). Current truth: [24 §0](24-evidence-and-unknowns.md).

---

## 1. Bluetooth HCI, Profiles & Phone Manager Stack (**STATIC**)

| Binary | Service / Host | Exact Proven Internals |
|---|---|---|
| **`SSW_BTHCSRUART.DLL`** (72 KB) | `btd.dll` HCI H4 transport (`COM3:`) | Drives CSR Bluetooth chip via `ssw_SerDma2.dll` (`coldbaud=115200`, **warm `baud=3,250,000 bps`**), applies CSR BCCMD PSKEY patches (`BCCMD_PSKEY_PATCH154`, `BCCMD_PSKEY_PATCH155`, `PSKEY_PCM_FORMAT=100`, `PSKEY_PCM_CONFIG32=0x08800004`), defaults to **`MapSCOOverPCM=1`** (routes HFP SCO audio directly over hardware PCM to DSP/Dirana), monitors `BTH_NAMEDEVENT_CONNECTIONS_CHANGED`, and integrates with `SLS0:` lifecycle. |
| **`BTD.DLL`** (556 KB) + **`BTDRT.DLL`** (61 KB) | `MSFTBLUETOOTH.EXE` | Core WinCE 6.0 Bluetooth stack (HCI, L2CAP, RFCOMM, SDP, SCO/eSCO). |
| **`BTPAIRSVC.DLL`** (138 KB, `BTP:`) | `MSFTBLUETOOTH.EXE` | Secure Simple Pairing (`BthSSPPairRequest`, `UserConfirmation`, `Passkey`, `OOB`, legacy PIN), piconet coordination (`AccessOrder_BTAV`, `AccessOrder_HFP`, `AccessOrder_PAIR`), HID & PAN (`Software\Microsoft\Bluetooth\Device\pan`) support. |
| **`HFPSVC.DLL`** (234 KB, `HFP:`) | `MSFTBLUETOOTH.EXE` | Hands-Free Profile (`BthCreateSynchronousConnection`/`SCO`, `WM_CALLSTATE_CHANGE`, `DisableATSMSDownload`, `NREC`/`NS`, `Software\Microsoft\Automotive\HFP`). |
| **`BTAVSVC.DLL`** (342 KB, `BTA:`) | `MSFTBLUETOOTH.EXE` | A2DP Sink (`A2DP_SNK.REC`) + AVRCP Controller/Browsing (`AVRCP_CT.REC`, `BTIAVRCPBrowseConnectRspIn`, `TimeoutA2DP`, `TimeoutAVRCPConnection`, feeds `ADESBCDMO.DLL` on C64x+ DSP). |
| **`PBAPAPI.DLL`** (34 KB) + **`MAPMGRSVC.DLL`** (83 KB, `MMG1:`) + **`MNSSERVICE.DLL`** (`MNS1:`) + **`OPPSERVICE.DLL`** (`OPP1:`) + **`OBEXSRVR.DLL`** (`OBX0:`) | `servicesd.exe` | Phonebook Access (`x-bt/phonebook`, `PBAP_PCE.REC`), Message Access (`MAP_MNS.REC`, `SMS_GSM`/`SMS_CDMA`, `mnsprovider.dll` SDP UUID `0x1133`/`0x1134`, `SniffDisable`), Object Push (`oppinbox.dll` SDP UUID `0x1105`). |
| **`CVTOBTPHONE.DLL`** (610 KB, `BPM1:` — + `CVTOBTPHONESSPDEBUG.DLL`) | `CVTOBTPHONE.EXE` (`Order=4865`) | Continental's unified Bluetooth/Phone mediator: bridges `HFPAPI`, `SMSRouterApi`, `PBAP`, `BTAV`, K2L ACS/MOST (`entAudio` call audio), DSPLink VSP EC/NR (`\CVTO\ECNR\VSPCfgFGA_%02x_%02x[_2].bin`), and `NOH0:` watchdog. Exposes native SDK via `CVTOSDKAPPACCESS.DLL` (`PSDK_*`/`BTSDK_*`/`SSDK_*`/`PBSDK_*`) and HMI via `HS_CVTOFACTORYWRAPPER.DLL`. |

---

## 2. PCF Link, Connection Manager & iPhone iAP Transport (`CVTOPCF.EXE`) (**STATIC**)

| Binary | Device | Exact Proven Architecture |
|---|---|---|
| **`CVTOPCFLINKSRV.DLL`** (72 KB) | `PCF1:` (`Order=8630`) | Physical carrier + RAS/SLIP driver (`Drivers\BuiltIn\PCFLink\`). Supports two carriers: **`PCF BT`** (registers BT RFCOMM virtual port **`COM8:`** under `Software\Microsoft\Bluetooth\RegisteredCOMPorts\COM8`, dials `ExtModems\PCFBT\` using RFC 1055 SLIP with `RasIpA..D` = `192.168.1.2` / gateway `192.168.1.1`) and **`PCF IAP`** (iPhone External Accessory over USB/BT via `IPDAPI.dll` + `CVTOPCFIAP.DLL`). Reads `WorkaroundFlags` from registry and monitors `BPM1:`. |
| **`CVTOPCFCONNMGR.DLL`** (28 KB) | `PCM1:` (`Order=8631`) | Multi-client PCF session arbiter (`Drivers\BuiltIn\PCFConnMgr\`, wrapped by `CVTOPCFCONNMGRFE.DLL` and `Continental.Communication.CSDKPCFApp`). Allocates a unique client context per caller `HWND`, handles `auto start`, `syncConnectToPCF`, `syncDisconnectFromPCF` (including `"MS workaround active, no PHY shutdown"`), and `getConnectedDevice` (`type`/`state`/`address`/`name`). |
| **`CVTOPCFIAP.DLL`** (45 KB) | `PIP1:` | Virtual serial/A2A bridge for Apple iAP External Accessory (`IOCTL_PIP_CONNECT_IAP`, `IOCTL_PIP_DISCONNECT_A2A_SESSION`, `IOCTL_PIP_REQUEST_APP_LAUNCH`, plus standard `IOCTL_SERIAL_*` DCB/timeouts/purge so RAS/SLIP can bind over iAP). Uses message queues `pcf_a2a_msg_queue` and `pcf_events_msg_queue`. |
| **`IPDSVC.DLL`** (330 KB) + **`SSW_IPHONEAVAILABILITYDEV.DLL`** (19 KB, `IPA1:`) | `IPD1:` / `IPA1:` | `default.hv` configures `HKLM\Services\IPDSvc`: `AccessoryName="Microsoft Auto"`, `ModelNumber="Microsoft Auto 6.0"`, `MaxPayloadSize=1018`, `BundleSeedIDPrefToken="J5GKH52UFY"`. `IPA1:` watches `HCD1:` (`USB_New_Device_Connected`) for Apple USB VID/PIDs and notifies `Continental.Misc.iPhoneAvailability`. |

---

## 3. WinCE `HTTPD`, `SSW_EMREGWEBEDITOR.DLL`, `TELNETD`, `FTPD` & Ethernet Interfaces (**STATIC**)

Parsed directly from `mainos/default.hv` ([43](43-wince-xip-hives-and-boot-configuration.md)) and `\NAND Flash\WINDOWS\`:

### 3.1 Built-In Network Services (`HKLM\Services\*`)
| Service | DLL | Boot State (`default.hv`) | Ports / Configuration |
|---|---|---|---|
| **`HTTPD`** (`HTP0:`) | `HTTPD.DLL` (153 KB) | **ENABLED** (`Order=8`, `Keep=1`, no `Flags=4`) | Listens on **TCP 80** and **TCP 443**. `NTLM=1`, `Basic=0`, `AdminUsers="ADMIN"`, logs to `\temp` (max 32 KB). |
| **`TELNETD`** (`TEL0:`) | `TELNETD.DLL` (21 KB) | **DISABLED** (`Flags=4` = `DEVFLAGS_NOLOAD`) | Configured for TCP 23, `IsEnabled=1`, `UseAuthentication=0`, `UserList="user"` — inert because `Flags=4` prevents loading at boot. |
| **`FTPD`** (`FTP0:`) | `FTPD.DLL` (50 KB) | **DISABLED** (`Flags=4` = `DEVFLAGS_NOLOAD`) | Configured for `AllowAnonymous=1`, `AllowAnonymousUpload=1`, `DefaultDir="\"`, `BaseDir="\Windows"` — inert because `Flags=4` prevents loading at boot. |
| **`SMD`** (`SMD0:`) | `SSW_SWLMEDIADETECTOR.DLL` | **ENABLED** (`Order=16`, `Flags=2`) | Probes `192.168.1.100:50001` (`SWLInfoServer`, SMB `SWL_SHARE`) and `/Hard Disk/Auto/EcuOrder.txt` ([44](44-bootloaders-swl-recovery-and-autolauncher.md)). |
| **`CFG`** (`CFG0:`) | `SSW_ISYSCFG.DLL` | **ENABLED** (`Order=17`, `Flags=2`) | Embedded Registry System Configurator (`DefaultUserId=240`). |

### 3.2 `HTTPD` Virtual Roots (`HKLM\Comm\HTTPD\VROOTS`) & ISAPI Extensions
- **`/`** → `\windows\` (`a = 0`, anonymous access!)
- **`/Release`** → `\Release\` (`a = 0`, anonymous access!)
- **`/WebAdmin`** → `\windows\httpdadm.dll` (`a = 2`, NTLM Admin auth; backed by 28 `HTTPD-*.HTM` templates in `\WINDOWS\`)
- **`SSW_EMREGWEBEDITOR.DLL` (19,968 B, ISAPI `HttpExtensionProc`):** Shipped in `\WINDOWS\` alongside `SSW_EMREGWEBEDITOR{LOGIN,HEADER,FOOTER,ERRORMSG}.HTML` and `EMREGWEBEDITOR/TEMPLATES/TestTemplate.xml`. It is an ISAPI web front-end (`CREATEPAGE`, `CREATETOC`, `READEMREG`, `WRITEEMREG`) directly accessing **`ERG1:`** (`EmRegDatabase::GetEmRegItemById`), **not** mapped in `HKLM\Comm\HTTPD\VROOTS` by default.

### 3.3 Configured Ethernet / USB-Networking Drivers (`HKLM\Comm\*`)
| Driver | Hardware | Static IP / Subnet (`default.hv`) | Notes |
|---|---|---|---|
| **`SMSC9500.DLL`** (`LAN`) | USB 2.0 Fast Ethernet (**5 USB VID/PIDs**: VID `0x0424` (`1060`), PIDs `0x9500`, `0x9509`, `0x9E00`, `0x9E01`, `0xEC00` = Microchip/SMSC LAN9500/9512/9514/9730!) | **`160.48.199.99` / `255.255.255.128`** (`EnableDHCP=0`) | Pre-configured in `Drivers\USB\LoadClients` for Continental bench USB-Ethernet dongles (`NdisLoaded=0`). |
| **`KS8851ISA.DLL`** | Micrel KS8851 ISA Ethernet (dev board) | **`192.168.1.200` / `255.255.255.0`** (`EnableDHCP=0`) | Also used by `EBoot` (`image_0002.bin`). |
| **`RndisFn1`** (`rndisfn.dll` in SWL OS) | USB Function RNDIS | **`192.168.2.200` / `255.255.255.0`** | Active in SWL OS (`usbfn_jacinto.dll` + `rndisfn.dll`). |
| **`Smsc9118.dll`** | SMSC LAN9118 Ethernet | Route `SMSC91181` | Dev/eval board NIC. |
| **`REDIR.DLL`** (153 KB) | SMB/CIFS redirector | Used by `SSW_SWLMEDIADETECTOR` (`SWL_SHARE`) and `NET.EXE` | Active network client. |
