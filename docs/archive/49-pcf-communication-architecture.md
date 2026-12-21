# 49 — PCF communication architecture (Phase S0.2, offline)

> **S0.3 update:** the phone side is now implemented in Kotlin (docs 53–55). New static fact: the host tests `x-pcf-code` with `IsNullOrEmpty` before comparing, so an absent header is fine; the simulator no longer sends an assumed `500` on refusals (doc 54 §4).

Phase S0.2 Track B (2026-12-19). Static analysis of the **12.00.24.01** package only: native CE binaries disassembled with capstone
(ARMv4, read-only, nothing executed), managed assemblies read with the project's IL tools, registry import files read as text. No car,
no VP2, no Bluetooth, no PCF traffic. The 13.x reference (`moppeeer/enhance-uconnect-5`, AGPL-3.0) was **read only** for comparison;
nothing from it is copied. Raw outputs: `~/research/vp2/s02/` (strings, disassembly helpers `xref.py`/`dis.py`/`blscan.py`/`il_dis.py`;
outside the project, not committed).

**Labels.** **CONFIRMED** = read in a 12.x file here (location given). **INF** = follows from confirmed facts plus standard Windows CE
behaviour. **REP-13** = only the 13.x reference says so. **ASSUMED** = simulator choice, no evidence. **UNK** = unknown.
Paths below are relative to `frg12/4010107/MMP_MID/VP2/PROG/4010107/data/NAND Flash/` unless they start with `PROG/`
(= `uconnectapp12_tree/Applications/UConnectApp/PROG/`). Addresses are virtual addresses in the named PE file (image base 0x10000000).

> **Bottom line.** The 12.x unit opens an **RFCOMM client** connection to the phone's PCF service (UUID `2AA1B750-…`) once the phone's
> **HFP** connection is up, exposes it as virtual port `COM8:`, and dials it with Windows CE RAS as a **"direct" null-modem connection
> with SLIP framing** (`RASENTRY.dwFramingProtocol = RASFP_Slip`). The unit takes the fixed address 192.168.1.2 and routes
> 192.168.1.0/27 to the phone at 192.168.1.1; the host and every plugin then talk plain HTTP/1.1 **through a proxy at 192.168.1.1**.
> This settles doc 46 Q1 / doc 43 Q4 in favour of **SLIP** (high confidence, static). It also **corrects doc 37 §3**: the
> `460800/921600,N,8,1` strings belong to the SiriusXM (SDARS) radio driver, not to Bluetooth, so the Bluetooth UART rate is **UNK**.

## 1. Layer stack

```
 Phone (PCF endpoint, ours)                                          VP2 12.x
 ┌───────────────────────────────┐                     ┌────────────────────────────────────────────────────────────┐
 │ HTTP server + forward proxy    │◄── HTTP/1.1 ───────│ UConnect.Utility: ConnectionManager (host), BasicPcfConn.,  │
 │  192.168.1.1:80                │   proxy form        │   JsonRequest, FileUploader (plugins)  WebProxy(192.168.1.1)│
 │ minimal TCP/IPv4               │◄── TCP/IPv4 ───────│ CE TCP/IP  unit 192.168.1.2, route 192.168.1.0/27 → .1.1   │
 │ SLIP codec (RFC 1055)          │◄── SLIP ───────────│ RAS (PPP.DLL) entry "direct", framing SLIP                  │
 │ ("CLIENT" → "CLIENTSERVER"?)   │◄── text ───────────│ UNIMODEM null modem "PCF BT" (DCC exchange, see §3)         │
 │ RFCOMM server, UUID 2AA1B750-… │◄── RFCOMM ─────────│ BTD.DLL virtual port COM8:, client, SDP by UUID, encrypted  │
 │ (paired, HFP connected)        │◄── BR/EDR ACL ─────│ CSR controller over H4 UART (SSW_BTHCSRUART), rate UNK      │
 └───────────────────────────────┘                     └────────────────────────────────────────────────────────────┘
```

## 2. Bluetooth link and connection mechanism

| Fact | Evidence | Label |
|---|---|---|
| Service UUID `{2AA1B750-4346-420E-80CF-8F38CE1AD163}`, read from `Drivers\BuiltIn\PCFLink\Guid` | `CVTO/PCF/RegPCFDriverType1.REG`; `WINDOWS/CVTOPCFLINKSRV.DLL` init reads `Guid` | CONFIRMED |
| Three device kinds: `BT_HFP`, `IAP` (wired iPod Accessory Protocol), `WIAP` (wireless iAP). The Android path is the **BT_HFP** kind | `CVTOPCFCONNMGR.DLL` `CPCFPolicyEngine:getPreferredDevice` strings; `CVTOPCFLINKSRV.DLL` `CPCFLink:connectDevice:PCF BT HFP device connecting` | CONFIRMED |
| The BT port is driven by HFP state: `CBTPort:handleBTNotif:HFP connected / HFP not connected / HFP connection status change`. PCF over BT therefore needs the phone **paired and connected for hands-free** first | `CVTOPCFLINKSRV.DLL` strings; managed `ConnectionManager.MsgReceived` calls `CSDKBTApp.get_HFPServiceStatus` | CONFIRMED (that HFP triggers it); exact sequencing INF |
| `CBTPort::registerCOMPort` (0x10006a6c) writes `HKLM\Software\Microsoft\Bluetooth\RegisteredCOMPorts\COM8`: `Dll=btd.dll`, `Prefix=COM`, `Index=8`, `Tsp=unimodem.dll`, `DeviceType=0`, `FriendlyName="PCF BT"`, `DevConfig` (25 bytes), and `ExtModems\PCFBT\`: `port=COM8:`, `DeviceType=0`, `FriendlyName="PCF BT"` | disassembly 0x10006aa8–0x10006da8 | CONFIRMED |
| It then calls `ActivateDeviceEx` on that key with a 56-byte `PORTEMUPortParams`: `channel = 0xFE`, `flocal = 0` (**client**), `device` = the phone's BD_ADDR from the device list, `uuidService` = the PCF GUID, `uiportflags = 2` (`RFCOMM_PORT_FLAGS_ENCRYPT`) | 0x10006db4–0x10006e24 (memset 0x38, stores at +0x2c..+0x60) | CONFIRMED (field values); meaning of channel 0xFE for a client = INF (CE resolves the channel by SDP on `uuidService`) |
| Opens `COM8:` and polls `DeviceIoControl(0x1B0060)` up to 5× every 500 ms, logging `RFCOMM port allocated:%d:%d` | 0x10006e50–0x10006f30 | CONFIRMED; IOCTL meaning (get RFCOMM channel) INF |
| **Phone = RFCOMM server** advertising the UUID in SDP; **unit = client**. Matches the reference ("Paired secure Classic RFCOMM") | above + reference README | CONFIRMED (12.x) / REP-13 |
| Modem `DevConfig` = `10 00 00 00 05 00 00 00 00 00 00 00 00 84 03 00 00 00 08 00 00 00 00 00 00`: version 0x10, call-setup-fail timer 5 s, no modem options, **230400 baud, 8N1**, no pre/post-dial terminal | bytes stored 0x10006b18–0x10006c14, layout = CE `DEVMINICFG` | CONFIRMED (bytes) / INF (layout). On an RFCOMM virtual port the baud value is nominal |

## 3. Framing: SLIP, not PPP

`CRASClient::connect` (`CVTOPCFLINKSRV.DLL` 0x100079a4) zeroes a 0xD90-byte `RASENTRY` on the stack (base `sp+0x18`) and fills it. Field offsets
match the CE `RASENTRYW` layout exactly (anchors: `ipaddr` at +0x12C, `szDeviceType` at +0x764, `szDeviceName` at +0x786):

| RASENTRY field (offset) | Value | Meaning | Label |
|---|---|---|---|
| `dwfOptions` (+0x04) | 2 | `RASEO_SpecificIpAddr` only; **no** `RASEO_IpHeaderCompression` (8), so no VJ/CSLIP | CONFIRMED |
| `ipaddr` (+0x12C) | bytes from `RasIpA..D` = 2,1,0xA8,0xC0 → **192.168.1.2** (code falls back to the same constants) | unit's own address | CONFIRMED |
| `dwFrameSize` (+0x140) | 4096 | SLIP frame size | CONFIRMED |
| `dwfNetProtocols` (+0x144) | 4 | `RASNP_Ip` | CONFIRMED |
| **`dwFramingProtocol` (+0x148)** | **2** | **`RASFP_Slip`** (`RASFP_Ppp` = 1) | CONFIRMED |
| `szDeviceType` (+0x764) | `"direct"` | null-modem/direct connection | CONFIRMED |
| `szDeviceName` (+0x786) | from the port object (the "PCF BT" modem) | | CONFIRMED (copy), value INF |

Then `RasSetEntryProperties`/`RasDial` (coredll ordinals) and the `WM_RASDIALEVENT` handler (`RASCS_OpenPort` → `RASCS_PortOpened` →
`RASCS_Connected`). On `RASCS_Connected` the link service patches the IP table: `GetAdapterIndex` + `CreateIpForwardEntry` with
`IpAddrDest` 192.168.1.0, mask **255.255.255.224** (default in code; the registry has no `IpAddrMask` for type 1), gateway 192.168.1.1
(log `ipaddrdest:index:%d:%s:ipmask:%s:ipaddrgat:%s`). CONFIRMED.

**Consequences for the phone side (INF from the above):**
- Frames are RFC 1055 SLIP: `END 0xC0`, `ESC 0xDB`, `ESC_END 0xDC`, `ESC_ESC 0xDD`; each frame carries one raw IPv4 datagram; no
  link-level header, checksum, address negotiation, LCP/IPCP or keepalive (SLIP has none). The reference's phone side also uses SLIP
  with IPv4, ICMP and TCP (REP-13). `PPP.DLL` contains no SLIP strings, but on CE the SLIP framing is selected through the RASENTRY,
  and the 12.x code selects it explicitly.
- IP checksums are the only integrity check. RFCOMM itself is reliable and ordered, so loss should appear only on disconnect.
- MTU: 4096 is the RAS frame size. The TCP MSS the unit announces is UNK (the reference handles MSS options; REP-13).
- **"CLIENT"/"CLIENTSERVER" (open).** `UNIMODEM.DLL` contains the CE Direct Cable Connection handshake: on an outgoing null-modem
  call it sends `DCCRequest` (default `"CLIENT"`), waits for `DCCResponse` (default `"CLIENTSERVER"`), and retries `DCCRetries`
  (default 3) times per attempt (0x100094b8; answer side 0x10005ae0). No `DCCRequest`/`Settings` override was found in the link service or in
  uncompressed image data. Whether unimodem runs this exchange for this RFCOMM port is **UNK**: the reference bridge does not answer it
  and reportedly works on 13.x (REP-13). A phone endpoint should therefore **answer an exact `CLIENT` seen before the first SLIP `END`
  with `CLIENTSERVER`, and otherwise ignore pre-frame bytes**. That is harmless either way. The simulator (§8) does exactly this.

## 4. Connection establishment, session, loss and retry

| Stage | Behaviour | Evidence | Label |
|---|---|---|---|
| Trigger | HFP connected → `CPCFLink::connectDevice` (refuses if an IAP/WIAP or another BT_HFP device is connected/connecting) | `CVTOPCFLINKSRV.DLL` strings | CONFIRMED |
| Policy | `CPCFPolicyEngine` picks the preferred device (WIAP / IAP / BT_HFP, `m_fAppActivated`), `startAutoConnect`, `autoConnectRetry`; front end `PCFConnMgr` device `PCM1:` | `CVTOPCFCONNMGR.DLL` | CONFIRMED (names); retry interval UNK |
| Dial | register COM8 → RAS dial → `RASCS_Connected` → IP route patched → native `WM_PCF_LINK_DEVICE_CONNECT` → managed `ConnectionManager.MsgReceived` "PCF: CONNECTED" → `StartMonitoring` | link service + `PROG/UConnect.Utility.dll` | CONFIRMED |
| Drop | `onRASMessage: PCF Connection dropped, clean up RAS, and deregister BT COM port` → `WM_PCF_LINK_DEVICE_DISCONNECT` → `HandlePcfOff` ("Sending LOGOUT", poll back to long wait) | strings / IL | CONFIRMED |
| Keepalive | **None at the link level** (SLIP). The host's `/app/properties` poll is the only periodic traffic (§5). RAS ends the link when the RFCOMM port closes | inference from SLIP + code | INF |
| Voice calls | `CSPAUTORAS.DLL` (Connection Manager RAS provider) refuses "dial data while in voice call". PCF dials `RasDial` directly, not through Connection Manager, so whether a call blocks or drops PCF is **UNK** | `CSPAUTORAS.DLL` strings | CONFIRMED string / UNK effect |
| Sessions | No PCF-level session id. Each HTTP request is independent; the NavLink `sid` is ours (doc 20) | absence in code | INF |

## 5. Host behaviour the phone must satisfy (`PROG/UConnect.Utility.dll`)

| Topic | Finding | Label |
|---|---|---|
| Addressing | `WebProxy("192.168.1.1")` for **every** request (host and plugins); requests to 192.168.1.1 itself also go through the proxy, so the phone receives **absolute-form** request lines (`GET http://192.168.1.1/app/properties?... HTTP/1.1`) | CONFIRMED proxy / INF request form (HTTP/1.1 proxy rule; the reference also parses absolute form, REP-13) |
| Request headers | `User-Agent: Mozilla/5.0 (Windows; U; MSIE 9.0; Windows NT 9.0; en-US)`, `Content-Type: application/xml`, method `GET`, `KeepAlive` set; https URLs are rewritten to http and get **`x-pcf-ssl: true`** (phone does TLS upstream) | `BasicPcfConnection.Connect`, `retrievesubscription.GetWebRequest` | CONFIRMED |
| Replies | `x-pcf-code` read on every reply and logged as "PCF ERROR CODE"; on `/app/properties` HTTP 200 with `x-pcf-code` **302/303/304** → "pcfACL error" → `SendAclError` | `CheckServiceHandler`, `GetWebResponse` | CONFIRMED |
| `/app/properties` poll | URL `http://192.168.1.1/app/properties?` + `key=value&…` for `network_type, access_token, expiration_date, current_date, user_name, fiat_id, environment=PROD, force_refresh` | `BuildServiceHandlerUrl`, `AppURLsSettings.LoadDefaultValues` | CONFIRMED |
| Response format | XML: `//results/status` must be `0`; `//results/data/items/item` children = key (first child) and value (last child) | `ParseServiceHandlerInfo` | CONFIRMED |
| Values used | `environment` (enum, default Prod), `expiration_date`/`current_date` (UInt64), `access_token`, `user_name`, `fiat_id`, `network_type` (→ `NetworkTechnology`), `force_refresh` | `UpdateStatus` | CONFIRMED keys. `NetworkTechnologyEnum` (12.x, Constant table): 0 DataConnectivityDisabled, 1 Gprs, 2 UmtsHspa, 3 Edge, 4 Lte4g, 5 WiFi, 6 NoInternetConnection, 7 Unknown, 8 MobileDataConnectivityEnabled, 9 Roaming, 10 NoRoaming. A phone that does not proxy the internet should report **6** (the host's reaction to 6 is UNK); the reference reports 5 (REP-13) |
| Timing | request timeout **15 s**; after a good reply wait **60 s** (LongWait); after a failure wait 15 s, and after 4 short attempts reset to 60 s | `CheckServiceHandler(Procedure)`, `ResetTimeout` | CONFIRMED |
| GPS | `…?gps=1` → XML item value `lat,lon`, `NO_GPS` or `GPS_ERROR` | `GetGpsPosition`, `ParseGpsResponse` | CONFIRMED |
| Phone app lock | `…lock_superapp=0|1` sent from a background thread, retried every 3 s until answered | `ManageLockOnPhone` | CONFIRMED |
| Other host traffic | `SubscriptionManager.ConnectToSDPServer` and the subscription/notification URLs (`uconnect.mobility-managed.com`, Nuance) go through the same proxy with `x-pcf-ssl` | `AppURLsSettings` | CONFIRMED; what the host does when they fail: partly UNK |
| Plugin defaults | `BasicPcfConnection` timeout 20 s, read/write 120 s; `ImageGetter` 4 KB chunks, 200 KB cap (doc 37 §2) | | CONFIRMED |

## 6. Phone-side requirements (derived)

1. RFCOMM server with SDP record for UUID `2AA1B750-…`, on a phone that is **paired and HFP-connected** to the unit. Encryption is
   required by the unit's port flags. Android: `BluetoothAdapter.listenUsingRfcommWithServiceRecord(name, uuid)` (secure) fits; that is
   an API fact, not yet tried with the car.
2. Optional DCC answer (`CLIENT` → `CLIENTSERVER`), then a SLIP codec.
3. A small IPv4 + TCP server at 192.168.1.1:80 (no ARP, no DHCP: point-to-point). ICMP echo is advisable (the reference answers it;
   REP-13). Reject anything not addressed to 192.168.1.1.
4. HTTP/1.1 server that accepts **origin-form and absolute-form** targets, and keep-alive.
5. Routes: `/app/properties` (answer the keys asked, status 0; `gps=1` → `NO_GPS` unless the user opts in to share location);
   `/navlink/*` → the unchanged NavLink endpoint; anything else → refuse with an HTTP error (forwarding the host's internet traffic is
   **not** needed for NavLink and is deliberately out of scope).
6. **Gap found in our code:** the Kotlin `MiniHttpServer` passes the raw target to the endpoint, so `http://192.168.1.1/navlink/state?…`
   would be a 404. The future PCF transport must normalise absolute-form to origin-form before calling `NavLinkEndpoint.handle` (no
   NavLink change needed). The offline simulator does this (`origin_form`).

## 7. Coexistence with Uconnect services

- **On the unit:** only the host (`UConnect.Utility.ConnectionManager.Init`) registers with PCF (`IPCFClient.RegisterApplication`,
  `Connect`). No shipped plugin does: TuneIn, Deezer, Reuters, Facebook, Twitter, EcoDrive, MyCar, NavigatorManager only use
  `BasicPcfConnection`, `JsonRequest`, `FileUploader` or `ConnectionManager` (byte scan of `PROG/**`). So there is **one shared IP link** and
  no per-application session. A custom plugin would be one more HTTP client on it, alongside the host's 60 s poll, the lock thread and
  subscription calls (CONFIRMED structure; concurrency limits per host = 2 connections in CF, INF).
- **On the phone:** only one app can own the RFCOMM server for the UUID. The owner does not use the Uconnect LIVE phone app, so no conflict
  is expected; with it installed, the two would compete (INF).
- **The host keeps polling** `/app/properties` whether or not anyone uses LIVE apps. Answering with status 0 and neutral values should keep it
  quiet; refusing makes it retry every 15 s and log "FillStream = KO" (CONFIRMED loop). What it shows the user on failure (popups
  `PCFNotConnectedStandard`, etc., doc 19) is only partly traced. Live vehicle services are **not** replaced or disabled: the phone only
  answers requests that arrive.
- Verdict: a custom companion can **coexist** on the shared link; it does **not** need, and cannot get, a dedicated PCF application session.
  It must implement the host's minimal contract (§5) so that host traffic does not fail noisily.

## 8. Bluetooth audio and bandwidth

- A2DP, AVRCP, HFP and RFCOMM/PCF all run over the **same ACL link** to the phone, on one CSR controller behind an H4 UART
  (`SSW_BTHCSRUART.DLL`: `HCI:h4:*`, CSR BCCMD/PS keys). SCO for calls defaults to the PCM interface ("sco over pcm",
  `MapSCOOverPCM`), so call audio normally does not cross the UART (CONFIRMED strings; runtime value UNK).
- **Correction to doc 37 §3 / doc 34 / doc 40:** the only `…,N,8,1` strings in the OS images (`1846154, 1230769, 921600, 460800, 230400,
  57600`) sit in the SiriusXM SXi radio driver (`…\_SDARS\SoftwareLoader\sms\…\radio.c`, also in `SDARSAPPDEVICEDRIVER.DLL`). They say
  nothing about Bluetooth. The BT transport boots at **115200** (default `coldbaud`, constant 0x1C200 at 0x1000fce4) and switches to a
  warm rate read from registry value **`baud`**, with **no compiled-in default** (0x1000fd00). That registry value is not stored uncompressed
  in the package. **The Bluetooth UART rate is UNK**, and the "46/92 KB/s" ceiling in docs 37 and 40 is withdrawn.
- A2DP is the large consumer (≈ 40–45 KB/s at high SBC bitpool, REP/arithmetic). Under the H4 UART it competes with PCF, and the share
  depends on the unknown rate and the controller's scheduling. No figure here is a measured throughput.
- AVDTP calls `BthExitSniffMode`; MAP/PBAP set `SniffDisable`. Sniff policy can affect PCF latency (INF).
- NavLink's 1 Hz state (≈ 0.3–0.6 KB/s including HTTP over TCP/IP/SLIP) is small against any plausible rate. The simulator counts it:
  ≈ 300 B up and 350 B down per keep-alive poll (SLIP + IPv4 + TCP + HTTP + NavLink JSON, ACKs included; §9).

## 9. Offline simulator (`tools/pcf_sim.py`, tests `tools/tests/test_pcf_sim.py`)

Built because the framing is now established. Python stdlib only, virtual clock, no sockets and no Bluetooth. Original code written from
RFC 1055/791/793 (nothing from the AGPL reference).

- **Unit side ("virtual VP2"):** optional DCC `CLIENT`, SLIP, IPv4 192.168.1.2, minimal TCP client, HTTP GET in proxy form with the host's
  User-Agent, `x-pcf-ssl: true` for https, 15 s request timeout.
- **Phone side:** DCC answer, SLIP decoder (bad escape or oversized frame → frame dropped), IPv4/TCP checksum verification, RST on closed
  ports, HTTP accepting both target forms, `/app/properties` (12.x XML shape), `gps=1` → `NO_GPS`, `/navlink/*` → the **unchanged**
  Python NavLink phone (`navlink_sim.phone.Phone`), anything else → 502 with `x-pcf-code: 500` (value ASSUMED).
- **TCP subset (ASSUMED, enough for tests):** handshake with MSS, in-order delivery, go-back-N retransmission with RTO 1 s doubling,
  5 retries, FIN/RST. Real CE TCP behaviour (window, delayed ACK, timers) is UNK.
- **Faults:** drop or corrupt every n-th chunk, latency, silent phone, one-way loss, RFCOMM cut and redial, phone app restart.
- **Results (23 tests):** SLIP escapes and resync, IPv4/TCP checksum rejection, proxy-form routing, host-style XML parse, https flag,
  malformed HTTP → 400 with the link intact, garbage and wrong destination counted, closed port reset, loss recovered by retransmission,
  corruption dropped and recovered, silent phone → timeout at 15 s, dead link → timeout, redial keeps the NavLink session (phone app
  alive), phone restart → 410 → re-hello. Every NavLink body is checked by the reference validator.

Gaps the simulator cannot close: real CE TCP options and timers, whether DCC runs, RFCOMM flow control and MTU, ACL scheduling against
A2DP, and what the host does with refused upstream requests.

## 10. Confidence summary

| Finding | Confidence |
|---|---|
| RFCOMM client on the unit, UUID 2AA1B750, encrypted, COM8, triggered by HFP | High (code + registry) |
| SLIP framing, IPv4 only, no header compression, unit 192.168.1.2, gateway 192.168.1.1, /27 route | High (RASENTRY fields at verified offsets) |
| DCC `CLIENT`/`CLIENTSERVER` exchange on this port | Low–medium (code present; reference works without it) |
| Host HTTP contract (`/app/properties` XML, timings, x-pcf headers) | High (IL) |
| Absolute-form request targets | Medium–high (HTTP proxy rule + reference) |
| BT UART rate, real PCF throughput, A2DP impact | Unknown (old ceiling withdrawn) |
| Effect of voice calls on PCF | Unknown |
