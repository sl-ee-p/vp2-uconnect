# 15 — Networking and Communication Protocols

> **Evidence note (review 2026-12-22):** this is offline research. Unless a line says *Device*, *DEVICE* or *VERIFIED*, read
> "CONFIRMED" and "STRONG" here as **STATIC** (found in the code), not as behaviour seen on the unit. "SAFE" and "PROVEN" are not
> hardware test results either. Current truth: [24 §0](24-evidence-and-unknowns.md).

This chapter documents the VP2 TCP/IP, SLIP/RAS, HTTP/PCF, NavLink v1, and built-in Windows CE network service stacks, including the safety-critical distinction between the LIVE HTTP gateway (`192.168.1.1:80`) and the SWL trace/software-load endpoint (`192.168.1.100:50001`).

---

## 1. PCF Transport Stack (SLIP / IPv4 / TCP / HTTP)

Confirmed by ARM disassembly of `CVTOPCFLINKSRV.DLL` (`CRASClient::connect` at `0x100079a4`), `CVTO/PCF/RegPCFDriverType1.REG`, IL analysis of `UConnect.Utility.dll`, and live packet capture in S1 Stage B2 (`docs/archive/49`, `64`):

```mermaid
sequenceDiagram
    participant Phone as Android Companion (192.168.1.1)
    participant BT as VP2 BT / COM8: / RAS (SLIP)
    participant TCP as WinCE TCP/IP (192.168.1.2)
    participant SWL as SSW_SWLMEDIADETECTOR (HARD RULE: IGNORE!)
    participant LIVE as UConnectApp.exe + Plugin (NavLink)

    BT->>Phone: Encrypted RFCOMM connect (UUID 2AA1B750)
    Note over Phone,BT: Optional UNIMODEM DCC: 'CLIENT' -> 'CLIENTSERVER'<br/>(Phone answers if seen before first 0xC0 END)
    BT->>TCP: RASCS_Connected -> Add route 192.168.1.0/27 via 192.168.1.1
    SWL->>Phone: SLIP/TCP SYN 192.168.1.2:49155 -> 192.168.1.100:50001
    Note over Phone: HARD RULE #6: NEVER ANSWER .100 or port 50001!<br/>Drop silently or reject non-.1.1 destinations.
    LIVE->>Phone: HTTP/1.1 GET http://192.168.1.1/app/properties?... (every 60 s)
    Phone-->>LIVE: HTTP 200 XML (<results><status>0</status>...</results>)
    LIVE->>Phone: HTTP/1.1 GET http://192.168.1.1/navlink/v1/hello (or /state)
    Phone-->>LIVE: HTTP 200 JSON (NavLink v1 guidance state)
```

### Layer-by-Layer Specification

| Layer | Confirmed 12.00.24.01 Configuration | Evidence | Confidence |
|---|---|---|---|
| **Serial Framing** | **RFC 1055 SLIP** (`END=0xC0`, `ESC=0xDB`, `ESC_END=0xDC`, `ESC_ESC=0xDD`), **not PPP**. `RASENTRYW`: `dwFramingProtocol = 2 (RASFP_Slip)`, `dwfOptions = 2 (RASEO_SpecificIpAddr, no VJ/CSLIP)`, `dwFrameSize = 4096`, `dwfNetProtocols = 4 (RASNP_Ip)`, `szDeviceType = "direct"`. | `CVTOPCFLINKSRV.DLL` `0x100079a4` + live Stage B2 SLIP frame capture (`C0 45 00 ... C0`). | **CONFIRMED (Static + Device)** |
| **DCC Handshake** | `UNIMODEM.DLL` supports `CLIENT` → `CLIENTSERVER` (`DCCRetries=3`). Not observed before the SYN in Stage B2; answering exact `CLIENT` only if received before the first `0xC0` is safe. | `UNIMODEM.DLL` disassembly + Stage B2 capture. | **CONFIRMED (Code) / UNSEEN (Device)** |
| **IPv4 & Routing** | Unit IP: **`192.168.1.2`** (`RasIpA..D = 2,1,A8,C0`); Phone gateway: **`192.168.1.1`**; Route added via `CreateIpForwardEntry`: **`192.168.1.0 / 255.255.255.224 (/27)`** → `192.168.1.1`. *(NAFTA Type 2 profile uses `192.168.0.2` → `192.168.0.3` and UUID `C63AD5C0-…`, inactive on EU Giulietta.)* | `RegPCFDriverType1.REG` + `CVTOPCFLINKSRV.DLL` + Stage B2 packet header (`192.168.1.2`). | **CONFIRMED (Static + Device)** |
| **ICMP & TCP** | Standard WinCE `TCPSTK.DLL`. No ARP/DHCP (point-to-point SLIP). Phone stack implements IPv4/TCP checksums, MSS handling, RST on closed ports, and ICMP echo replies. | `TCPSTK.DLL`, `android/VP2Companion/pcf/`, `tools/pcf_sim.py`. | **CONFIRMED (Static + Test)** |
| **HTTP/1.1 Proxy Mode** | `UConnect.Utility` sets **`WebProxy("192.168.1.1")`** on all `HttpWebRequest` calls. Requests therefore arrive in **absolute-form** (`GET http://192.168.1.1/app/properties?... HTTP/1.1`). HTTPS URLs are downgraded to HTTP with header **`x-pcf-ssl: true`**. `User-Agent: Mozilla/5.0 (Windows; U; MSIE 9.0; Windows NT 9.0; en-US)`. | `UConnect.Utility.dll` `BasicPcfConnection.Connect`, `ConnectionManager`. | **CONFIRMED (Static)** |

---

## 2. Critical PCF Endpoints & Protocol Contracts

### 2.1 Host Service-Handler Endpoint (`192.168.1.1:80/app/properties`)
- **Caller:** `UConnect.Utility.ConnectionManager` (background monitoring thread inside `UConnectApp.exe`).
- **Polling Cadence:** 15 s request timeout; **60 s** wait after a valid reply (`LongWait`); **15 s** retry after failure (up to 4 short retries, then back to 60 s).
- **Query Keys:** `network_type`, `access_token`, `expiration_date`, `current_date`, `user_name`, `fiat_id`, `environment=PROD`, `force_refresh`, plus optional `gps=1` (`GetGpsPosition` → `lat,lon` / `NO_GPS` / `GPS_ERROR`) and `lock_superapp=0|1` (retried every 3 s).
- **Expected XML Response:** `//results/status` = `0`, `//results/data/items/item` child key/value pairs. Header `x-pcf-code` is checked with `IsNullOrEmpty` first; values `302`/`303`/`304` trigger `pcfACL error`.
- **Network Type Enum (`NetworkTechnologyEnum`):** `0` Disabled, `5` WiFi, `6` NoInternetConnection, `7` Unknown, etc.

### 2.2 SWL Trace / Software-Load Endpoint (`192.168.1.100:50001`) — HAZARD
- **Observed on Live Giulietta (Stage B2, 2026-12-20):** Immediately after RFCOMM connect, the unit sent `192.168.1.2:49155 → 192.168.1.100:50001` TCP SYN.
- **Origin:** `SSW_SWLMEDIADETECTOR.DLL` / Log & Trace SMB software-load probe (`SWL_SHARE`, `ServerAddress`, `SMBEnable`).
- **Hard Rule #6:** The phone companion **must never answer `192.168.1.100` or port `50001`** (explicitly drop/refuse any destination IP other than `192.168.1.1`).

### 2.3 NavLink v1 Protocol (`/navlink/v1/*`)
- Designed and unit-tested off-device (`navlink/` — 46 C# + 24 Python tests; `android/VP2Companion/navlink/` + `pcf/` — 119 Kotlin JVM tests):
  - `GET /navlink/v1/hello` → establishes session ID (`sid`) and capabilities.
  - `GET /navlink/v1/state?sid=<id>&seq=<n>` → compact JSON carrying active/idle status, maneuver ID (`maneuvers.tsv`), distance, street name, ETA, remaining distance, and age.
  - Phone HTTP router normalizes absolute-form proxy targets (`http://192.168.1.1/navlink/v1/...`) to origin-form (`/navlink/v1/...`).
  - Overhead verified in `tools/pcf_sim.py`: ~300 B upstream / ~350 B downstream per 1 Hz keep-alive poll (including SLIP + IPv4 + TCP + HTTP + ACKs).
- **Upstream Host Traffic Refusal:** Requests from `UConnectApp.exe` / `UpdateManager.exe` to external retired hosts (`uconnect.mobility-managed.com`, Nuance) are refused cleanly by the companion (no internet forwarding needed).

---

## 3. Available Socket APIs & Built-In WinCE Network Services

### 3.1 Managed Networking APIs (.NET CF 3.5)
- `UConnect.Utility.ConnectionUtilities`: `BasicPcfConnection` (20 s connect, 120 s read/write timeout), `JsonRequest`, `FileUploader`, `ImageGetter` (4 KB chunks, **200,000-byte hard cap**).
- `System.Net`: `HttpWebRequest`, `WebProxy`, `System.Net.Sockets.Socket` / `TcpClient` (present in `GAC_SYSTEM_V3_5`, though **no shipped 12.x assembly calls raw `Socket`/`TcpClient`**; CF default concurrent HTTP connection limit per host is 2).

### 3.2 Native Windows CE Network Daemons Present in `\WINDOWS\` (Static Inventory)
The 12.00.24.01 image ships standard WinCE and Continental network services (intended for bench/Ethernet/RNDIS diagnostics; **not** verified active on the production vehicle):
- **`HTTPD.DLL` + `HTTPDADM.DLL` + `SSW_EMREGWEBEDITOR.DLL`:** WinCE HTTP server with admin pages (`HTTPD-*.HTM`) and Continental's ISAPI extension **`SSW_EMREGWEBEDITOR.DLL`** (`READEMREG` / `WRITEEMREG` web interface to Embedded Registry).
- **`TELNETD.DLL` & `FTPD.DLL`:** WinCE Telnet and FTP daemons.
- **`ENTHMISERVER.EXE`, `EQTOOLSERVERPROD.EXE`, `VSPSERVER.EXE`:** Continental TCP bench servers for HMI shadow testing, audio EQ, and EC/NR capture.
- **`REDIR.DLL` / `NETBIOS.DLL`:** SMB client used by `SSW_SWLMEDIADETECTOR.DLL` (`SWL_SHARE`).
- **NIC Drivers:** `SMSC9118.DLL`, `SMSC9500.DLL`, `KS8851ISA.DLL`, `RNDISFN.DLL` (bench Ethernet / USB RNDIS; not exposed in standard Giulietta cabin USB port without explicit driver activation).

---

## 4. Connection Lifecycle, Failure Handling, and Open Gaps

- **Reconnection:** When RFCOMM drops, `CVTOPCFLINKSRV.DLL` logs `"PCF Connection dropped, clean up RAS, and deregister BT COM port"`, posts `WM_PCF_LINK_DEVICE_DISCONNECT`, and `ConnectionManager` triggers `HandlePcfOff` (`Sending LOGOUT`). On phone app restart, `NavLink` returns HTTP `410 Gone` forcing a clean re-`hello` handshake (tested in `test_pcf_sim.py`).
- **Gaps Requiring Live Observation:**
  1. Confirm whether `UConnectApp.exe` (now installed at 5.18.2) initiates `192.168.1.1:80` traffic during an Observe-mode ignition cycle (Experiment M3).
  2. Verify real WinCE TCP window/MSS/delayed-ACK timing and `KeepAlive` reuse against the Kotlin TCP implementation.
  3. Confirm exact `UConnectApp.exe` UI reaction (if any popup appears) when external `uconnect.mobility-managed.com` requests are refused while `/app/properties` succeeds.
