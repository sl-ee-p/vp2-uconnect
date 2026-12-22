# 32 — Bluetooth and PCF Protocol Deep Analysis

> **Evidence note (review 2026-12-22):** this is offline research. Unless a line says *Device*, *DEVICE* or *VERIFIED*, read
> "CONFIRMED" and "STRONG" here as **STATIC** (found in the code), not as behaviour seen on the unit. "SAFE" and "PROVEN" are not
> hardware test results either. Current truth: [24 §0](24-evidence-and-unknowns.md).

*Complete static protocol analysis of `RegPCFDriverType0/1/2.REG`, `CVTOPCFCONNMGR.DLL`, `CVTOPCFCONNMGRFE.DLL`, `CVTOPCFLINKSRV.DLL`, `CVTOPCFIAP.DLL`, `UConnectApp.exe`, `UConnect.Utility.dll`, `PcfAuthCS.dll`, `PLUG_NavigatorManager`, and `android/VP2Companion/`. Distinguishes confirmed static behavior, confirmed pre-LIVE car observations (Stage A/B/B2), and unverified post-LIVE car behavior (Experiment M3).*

---

## 1. Regional PCF Profiles (`\NAND Flash\CVTO\PCF\RegPCFDriverType*.REG`) (**CONFIRMED**)

Inspection of all three factory registry templates reveals how Continental switches the entire PCF transport by region/vehicle configuration:

| File | Variant | Transport / Protocol | RFCOMM UUID | IP / Route Config | Notes |
|---|---|---|---|---|---|
| `RegPCFDriverType0.REG` | Disabled | `Flags = 4` (`DEVFLAGS_NOLOAD`) on `PCFIAP`, `PCFLink`, `PCFConnMgr` | None | None | Completely disables PCF |
| **`RegPCFDriverType1.REG`** | **EU FIAT / Nuance PCF v1 (Giulietta 940 baseline)** | `PCFIAP\ProtocolName = "com.nuance.pcf.fiat.eu.v1"`; iOS MFi `BundleSeedIDPrefToken = "J5GKH52UFY"` | **`{2AA1B750-4346-420E-80CF-8F38CE1AD163}`** | Unit `192.168.1.2` (`RasIp A=2, B=1, C=0xA8, D=0xC0`), Dest `192.168.1.0`, Gateway **`192.168.1.1`** | Matches Stage A/B/B2 live car captures byte-for-byte |
| `RegPCFDriverType2.REG` | NAFTA Airbiquity MIP (`com.fca.uconnect`) | `PCFIAP\ProtocolName = "com.airbiquity.mip"`; `BundleSeedIDPrefToken = "98UTR6NN69"` | `{C63AD5C0-77D9-11E3-84CF-0002A5D5C51B}` | Unit `192.168.0.2`, Dest `192.168.0.0`, Gateway `192.168.0.3`, `WorkaroundFlags = 5`, `TcpTimedWaitDelay = 0` | Not active on EU Giulietta |

---

## 2. End-to-End Connection Establishment & HFP Dependency

```mermaid
sequenceDiagram
    participant Phone as Android Phone (VP2 Companion)
    participant BT as WinCE BTD / CVTOBTPHONE
    participant PLS as CVTOPCFLINKSRV (PCFLink)
    participant PCM as CVTOPCFCONNMGR (PCM1:)
    participant Live as UConnectApp.exe (5.18.2)

    Note over Live,PCM: At boot (AutoStart=true, prio=50):
    Live->>PCM: RegisterApplication(hWnd) [0x310005]
    Live->>PCM: Connect(hWnd) [0x330005]
    Phone->>BT: Classic BT HFP connect
    Note over BT,PLS: ~9 s delay (confirmed Stage A/B)
    PLS->>Phone: SDP query UUID 2AA1B750 (x2)
    alt SDP absent
        Note over PLS: Cached negative until next ignition cycle
    else SDP returns RFCOMM channel
        PLS->>BT: Register COM8: (flocal=0, ch=0xFE, encrypted)
        PLS->>Phone: RFCOMM client connect + RasDial (RASFP_Slip, MTU 4096)
        PLS->>PLS: Assign 192.168.1.2 + CreateIpForwardEntry(192.168.1.0/27 -> 192.168.1.1)
        PLS->>PCM: Link UP
        PCM->>Live: WM_PCF_LINK_DEVICE_CONNECT (0x0BA0+)
        Live->>Phone: GET http://192.168.1.1/app/properties?... (via proxy 192.168.1.1:80)
        Phone-->>Live: HTTP 200 XML (//results/status=0, network_type=6)
    end
```

### Layer-by-Layer Verification

1. **HFP Trigger & SDP Cache (`CVTOPCFLINKSRV.DLL`):**
   - `CPCFLink::connectDevice` monitors `CONN_HFP` device status (`"CD:... undesired HFP conn"`, `"PCF BT HFP device is not IDLE"`). Without an active HFP connection, `CVTOPCFLINKSRV` never starts Bluetooth SDP discovery (**CONFIRMED** Static + Device Stage A/B).
   - ~9 seconds after HFP connects, VP2 issues 2 SDP queries for `{2AA1B750-4346-420E-80CF-8F38CE1AD163}`. If the phone is not advertising that UUID at the moment HFP connects, the negative result is cached until the next ignition cycle (**CONFIRMED** Device Stage A/B).
2. **RFCOMM Channel Allocation & DCC/SLIP (`CBTPort` / `CRASClient`):**
   - `CBTPort::registerCOMPort` (`0x10006a6c`) registers virtual serial port **`COM8:`** under `HKLM\Software\Microsoft\Bluetooth\RegisteredCOMPorts\COM8` (`flocal=0`, `channel=0xFE` dynamic SDP lookup, `uiportflags=2` encrypted).
   - `CRASClient::connect` (`0x100079a4`) calls WinCE `RasDial` over `COM8:` using `unimodem.dll` and **`RASFP_Slip`** (RFC 1055 raw SLIP, no VJ/CSLIP header compression, MTU 4096).
   - **DCC `"CLIENT"` handshake:** Standard WinCE `unimodem.dll` Direct Cable Connection (`DCC`) may emit ASCII `"CLIENT"` before the first `0xC0` SLIP frame; `VP2 Companion` handles optional `"CLIENT"` → `"CLIENTSERVER"` cleanly, but whether the live unit emits `"CLIENT"` before `0xC0` when LIVE 5.18.2 initiates HTTP remains to be confirmed in M3 (**UNKNOWN** on car; observed raw `0xC0` SLIP frames in Stage B2).
   - **Reconnection cadence:** When RFCOMM drops, `CVTOPCFLINKSRV` redials ~0.8 s later (**CONFIRMED** Device Stage B2). `WorkaroundFlags` in `CVTOPCFLINKSRV` supports `aqWorkaround 1/3/4` (quasi-disconnect / skip RAS teardown) for Type 2 Airbiquity iAP/WIAP only; Type 1 leaves `WorkaroundFlags` unset (**CONFIRMED** Static).
3. **IP Addressing, Routing & Hazard (`192.168.1.100:50001`):**
   - `CRASClient::connect` assigns `192.168.1.2` to the RAS SLIP interface and calls `CreateIpForwardEntry` for **`192.168.1.0/27 → 192.168.1.1`** in WinCE `TCPSTK.DLL` (**CONFIRMED** Static + Device Stage B2).
   - Because `192.168.1.100` is outside `192.168.1.0/27` (`192.168.1.0`–`.31`), traffic to `192.168.1.100:50001` (`SSW_SWLMEDIADETECTOR.DLL` / Log & Trace SMB probe) only traverses SLIP as default gateway traffic — **Hard Rule #6: NEVER answer `192.168.1.100` or port `50001`** (**CONFIRMED** Device Stage B2).

---

## 3. Complete `PCM1:` IOCTL Map (`CVTOPCFCONNMGR.DLL::PCM_IOControl`, `0x10004384`) (**CONFIRMED**)

| IOCTL | Handler VA | Name | Managed Method (`IPCFClient`) | Payload |
|---:|---|---|---|---|
| `0x00310005` | `0x10004620` | `IOCTL_PCM_REGISTER_HWND` | `RegisterApplication(IntPtr hWnd)` | 4 B `hWnd` — allocates per-`hWnd` client context |
| `0x00320005` | `0x100045ac` | `IOCTL_PCM_UNREGISTER_HWND` | `UnregisterApplication(IntPtr hWnd)` | 4 B `hWnd` |
| `0x00330005` | `0x10004560` | `IOCTL_PCM_CONNECT_DEVICE` | `Connect(IntPtr hWnd)` | 4 B `hWnd` — requests PCF link activation |
| `0x00340005` | `0x10004514` | `IOCTL_PCM_DISCONNECT_DEVICE` | `Disconnect(IntPtr hWnd)` | 4 B `hWnd` |
| `0x00350005` | `0x100044b4` | `IOCTL_PCM_GET_LINK_STATE` | `get_PCFLinkState()` | Out 4 B `uint32` (`3` = `CONNECTED`) |
| `0x00360005` | `0x10004420` | `IOCTL_PCM_GET_CONNECTED_DEVICE` | `get_PCFConnectedDevice()` | Out `0x118` B (`type`, `state`, `uint64 btAddr`, `wchar_t name[]`) |

---

## 4. Exact Uconnect LIVE 5.18.2 HTTP Behavior: Pure Polling, No Push (**CONFIRMED**)

Deep inspection of `UConnect.Utility.dll` (`ConnectionManager`, `BasicPcfConnection`, `JsonRequest`, `FileUploader`, `ImageGetter`, `NuanceApiUtils`) and `PcfAuthCS.dll` establishes:

1. **Unconditional Boot-Time Activation:** `UConnectApp.exe` (`AutoStart=true`, `autoStartPriority=50`) calls `ConnectionManager.Init(hWnd)` (`RegisterApplication` + `Connect`) and `StartMonitoring()` at boot — **no Uconnect LIVE login or user menu tap is required** (**CONFIRMED** IL; live TCP SYN still awaits M3).
2. **Polling Only — Zero Server-Push Support:**
   - **Negative Finding (**CONFIRMED**):** There is **no** WebSocket, HTTP long-poll, SSE, inbound TCP listener, or push-notification channel anywhere in `UConnect.Utility.dll` or `UConnectApp.exe`. The FCA `"notification-center"` URL (`https://uconnect.mobility-managed.com/mms/uconnect/rest/notification-center/hu/1.0.0/`) is also strictly client-polled REST.
   - `ConnectionManager.CheckServiceHandlerProcedure` polls **`http://192.168.1.1/app/properties?`** via HTTP/1.1 proxy mode (`WebProxy("192.168.1.1")`, sending absolute-form request URIs `GET http://192.168.1.1/app/properties?... HTTP/1.1`):
     - Request timeout: **15 s**.
     - **Parsed XML XPaths (`#US` confirmed):** `//results/status` (must equal `0`), `//results/message`, `//results/data/numItems`, `//results/data/utcTimestamp`, `//results/data/items/item` (including `network_type`).
     - **Cadence & Backoff:** **60 s** (`LongWait`) when healthy (`status == 0`); **15 s** (`ShortWait`) up to **4 attempts** on failure (`"Resetting Timeout after 4 attempts"` → back to `LongWait`; on PCF disconnect, immediately resets to `LongWait` and clears `IsWebConnected`).
3. **Custom Proxy Headers & HTTPS Tunneling:**
   - Outbound HTTPS endpoints (retired FCA servers `uconnect.mobility-managed.com`, `nuance-prd-an-services.tweddletech.com`, plus `nist.time.gov`) are sent over **plaintext HTTP to `192.168.1.1:80`** with custom headers **`x-pcf-ssl: true`** (phone proxy terminates TLS), **`x-pcf-code`**, and **`PCF-Access-Token`** (HMAC-SHA1 signed by `PcfAuthCS.dll`).
4. **Behavior When Phone or Cloud Is Unavailable (`UConnect.Utility.dll` `#US` confirmed):**
   - When the phone is absent: `ConnectionManager` waits quietly on `WM_PCF_LINK_DEVICE_CONNECT`; no error popups interrupt factory Radio/Media; plugins that don't require cloud (like `EcoDriveApp` and `HelloApp`) run normally.
   - When `192.168.1.1:80` returns `status=0` for `/app/properties`, `UConnectApp` attempts subscription retrieval (`retrieve-subscriptions-process`). On HTTP 500/401/CVP_505 (or refused connection), it retries (15 s / 3 min) and then **falls back to its local cached XML subscription file** (`"SetPluginsSubscriptionInfo ... --> using cached subscription"`, `"Using Local XML Subscription file."`). **Exact behavior on the live unit when FCA cloud URLs are refused by `VP2 Companion` must still be verified after M3 (UNKNOWN on device).**

---

## 5. Multi-App PCF Sharing & Audio/Call Coexistence

- **Standalone App & Multi-Plugin Access (**CONFIRMED** Static):**
  - Proof from factory architecture: `PLUG_NavigatorManager/NavigatorManager.dll` explicitly sends **`IPCSP_TN_CONNECTIONACTIVE`** (`rguIPProxy`, `ushPortProxi`, `byCommunicationChannel`) over WinCE `P2PMessageQueue` (`UC.ToTomTomNav`) to the separate native TomTom navigation process so TomTom can share the exact same `192.168.1.1:80` PCF HTTP proxy over WinCE's system-wide `192.168.1.0/27` route!
  - Therefore, **both** in-process `PLUG_*` plugins and standalone AppManager `.exe` apps can issue standard `HttpWebRequest` / `System.Net.Sockets.TcpClient` connections to `192.168.1.1:80` whenever PCF is up, and a standalone app can optionally register its own `hWnd` with `PCM1:` (`0x310005`) to receive `WM_PCF_LINK_DEVICE_CONNECT`/`DISCONNECT`.
  - Keep `ServicePointManager` sequential (1 connection at a time) inside `UConnectApp.exe` so CF 3.5's default 2-connection limit per host never starves `ConnectionManager`'s 60 s `/app/properties` poll.
- **A2DP Audio + HFP Call + PCF Data Coexistence:**
  - **A2DP + NavLink v1 JSON (~0.6 KB/s):** Negligible (~1.4% of A2DP SBC's ~45 KB/s), expected to be safe because the load is so small (**INFERRED**; the warm H4 baud and the live effect are **UNKNOWN**).
  - **A2DP + Map/Image Streaming:** Possible audio stutter; headroom and frame rate are **UNKNOWN**. *Correction: earlier figures assumed 460,800 or 921,600 baud, but those strings belong to the SDARS radio driver ([14](14-bluetooth-and-phone-integration.md) §1), so no fps figure can be derived from them.* Needs a throughput test in the guarded answering stage (M4); listen-only M3 cannot measure it.
  - **HFP Voice Call:** SCO voice defaults to hardware PCM (`MapSCOOverPCM`), off the H4 UART. Whether an active HFP call pauses or tears down an active `RasDial` SLIP link on the live unit is **UNKNOWN** until tested post-M3.
- **What Still Requires Live Car Evidence (Not Proven Until Observed):**
  1. **M3 (Passive Observe):** Capture TCP SYN to `192.168.1.1:80` with LIVE 5.18.2 installed; check for `UNIMODEM` `"CLIENT"`; inspect real WinCE TCP SYN MSS/window.
  2. **Post-M3 Guarded Answer Test:** Confirm `UConnectApp` stays silent (no popups) when `/app/properties` returns `status=0` and retired FCA cloud URLs are refused; measure real-car PCF throughput with and without A2DP music and across an HFP voice call.
