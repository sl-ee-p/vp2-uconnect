# 37 — Bluetooth and PCF transport for projection

Extends doc 19 (which decoded PCF: RFCOMM GUID, 192.168.1.1, `BasicPcfConnection`, host `/app/properties` poll, `PcfChanged`). Doc 19 is
not repeated here. Legend: doc 34 §0.

## 1. Stack (STATIC unless marked)

```
Phone app (RFCOMM server, PCF UUID 2AA1B750-…)            [phone side: doc 23 / doc 39]
   │ Bluetooth BR/EDR ACL
CSR controller ──HCI H4 over UART──► BTHUART/BTHCSR/SSW_BTHCSRUART ─► BTHUNIV (CE 6 stack) ─► RFCOMM
   ─► CVTOPCF / CVTOPCFCONNMGR (policy, auto-retry) ─► RAS/PPP (PPP.DLL, CSPAUTORAS) ─► TCP/IP (unit 192.168.1.2*, gw 192.168.1.1)
   ─► HttpWebRequest (Proxy 192.168.1.1) in UConnect.Utility  ─► plugin
(*) RasIp registry bytes C0.A8.01.02 = 192.168.1.2 (doc 19; byte order INF)
```

The reference describes the phone side as RFCOMM + **SLIP** + a minimal TCP engine (REP). The 12.x unit ships `PPP.DLL`/RAS. Which framing
the unit actually negotiates on this link is UNK from strings alone. The reference's phone side works with 13.x (REP). For 12.x the same GUID,
gateway and `/app/properties` conventions suggest the same framing (INF, doc 19).

## 2. HTTP client behaviour (STATIC, Phase AA)

- `BasicPcfConnection..ctor`: `_timeout = 20000` ms, `_readWriteTimeout = 120000` ms. `Connect` sets `Proxy`, `ContentType`, `KeepAlive`,
  `Method` (`GET`), a fixed IE-style `UserAgent`, `Timeout`, `ReadWriteTimeout`; HTTPS uses `x-pcf-ssl` via the phone (doc 19).
- `ImageGetter` reads in 4,096-byte chunks with a 200,000-byte cap (doc 36 §3).
- Host polls `http://192.168.1.1/app/properties?...` (`DiagnosticManager::CallServiceHandler`), and `SubscriptionManager::ConnectToSDPServer`
  also talks to 192.168.1.1. So the link is **shared** with host traffic (STATIC). Poll period not decoded (UNK).
- **No `TcpClient`/`TcpListener`/`UdpClient`/`NetworkStream` reference in any shipped 12.x managed file** (byte grep, Phase AA). A raw
  socket from a plugin is therefore REP (13.x reference) only, not shown on 12.x. `System.Net.Sockets` is part of CF 3.5 `System.dll` (PKG).

## 3. The bandwidth ceiling (STATIC + INF, new in Phase AA)

> **Correction (Phase S0.2, doc 49 §8):** the `460800,N,8,1` / `921600,N,8,1` strings belong to the SiriusXM (SDARS) radio driver, not to
> Bluetooth. The BT transport boots at 115200 and switches to a registry-defined rate that is not in the package. The ceiling below is
> **withdrawn**: the Bluetooth UART rate and PCF throughput are UNKNOWN. Also §1: framing is now shown to be **SLIP** (RASENTRY `RASFP_Slip`).


- The OS image contains `HCI:h4:…` (H4 UART transport) and exactly two serial configuration strings, **`460800,N,8,1`** and **`921600,N,8,1`**
  (STATIC). With 8N1 each byte costs 10 line bits, so the controller link carries at most **46.1 KB/s or 92.2 KB/s** in each direction. Which
  rate is used is UNK. That they configure the BT UART is INF (they could belong to another port).
- **Everything Bluetooth shares that UART**: A2DP music, HFP/SCO (unless SCO goes over PCM, a string `sco over pcm` exists), AVRCP metadata,
  phonebook, and PCF. A2DP SBC at the common 328 kbit/s high-quality setting needs ≈ 45 KB/s including ACL overhead (REP/arithmetic).
  At 460,800 baud music alone saturates the link. At 921,600 roughly 28 KB/s remain for PCF (with an assumed 80 % stack efficiency).
- Public RFCOMM figures (REP): ≈ 65 KB/s OBEX over RFCOMM on a BT 2.1+EDR module; ≈ 136 KB/s L2CAP phone-to-phone. These are on faster
  host links than this unit's UART, so they are upper references only.
- Result (doc 40 table): realistic PCF payload **≈ 25–70 KB/s without music, ≈ 0–28 KB/s with music** (INF, unmeasured).

## 4. Timeouts, reconnection, errors, concurrency

| Topic | Finding | Evidence |
|---|---|---|
| Connect / RW timeout | 20 s / 120 s defaults (settable fields) | STATIC |
| Reconnection | native `CVTOPCFCONNMGR` auto-retry; managed `ConnectionManager.PcfChanged` | STATIC (doc 19) |
| Link loss detection | none faster than the HTTP timeout unless the app sets shorter ones; NavLink uses its own 5 s link-lost rule | STATIC / TEST (NavLink co-sim) |
| Errors | `LastHttpCode`, `LastPcfCode` properties, `x-pcf-code` header | STATIC |
| Concurrency | host + several plugins share one PPP link; `HttpWebRequest` default connection limit per host in CF is 2 (INF from .NET behaviour) | INF |
| Exclusivity | not exclusive (host and plugins use it simultaneously) | STATIC (doc 19) |

## 5. What PCF can carry (assessment)

| Payload | Size | Rate | Verdict |
|---|---|---|---|
| Small structured messages (status, commands) | 0.1–1 KB | ≤ 2 Hz | **Yes**: well within any scenario; shipped plugins already do this |
| Navigation state (NavLink v1) | ≤ 1 KB JSON | 1 Hz | **Yes**: < 1.5 KB/s (doc 20) |
| Touch events (upstream) | 20–200 B each | bursts ≤ 30/s | **Yes for bandwidth**. Latency is the issue: each HTTP request costs at least one round trip (UNK, likely 50–300 ms over BT, INF). Batch moves; send down/up immediately |
| Compressed screenshot, occasional | 6–20 KB JPEG (doc 40 §2, PC-measured) | every few seconds | **Yes**: ≈ 0.2–0.8 s per image at 25–70 KB/s; within the 200 KB `ImageGetter` cap |
| Repeated frame stream, full frames | 8–25 KB per frame | 5–20 fps | **Only ~1–7 fps full-frame without music; ~1–3 fps with music** (doc 40). 10+ fps needs dirty rectangles with small changes, i.e. mostly-static content |

## 6. 12.x vs 13.x for transport

Same RFCOMM GUID, gateway, `/app/properties`, `x-pcf-*`, `lock_superapp` (doc 19, STATIC vs REP). 13.x-only (REP): raw TCP to `:5900` from a
plugin, RFB, the bridge's SLIP/TCP engine. Not known for either: the BT UART rate. Nothing indicates that 13.x has a faster Bluetooth path.

## 7. Alternatives to PCF (assessment only)

- **Wi-Fi**: no `wlan`/`802.11`/`wi-fi` string in the main OS image and no WLAN DLL in `\Windows` (STATIC absence). Unlikely.
- **USB**: the unit is USB host for media (MSC/iPod). The package has `RNDISFN.dll` (RNDIS **function** side, the unit acting as a USB
  *device*, on the `usbfn_jacinto` controller, probably a service/debug port), `KS8851ISA.dll` (an Ethernet controller driver, likely
  development hardware), and host-side `USBSER.DLL`/`AUTOUSBSER.DLL` (USB serial class) and `USBHID.DLL` (STATIC). A phone→unit USB
  network (RNDIS/NCM *host*) is **not** evidenced. A USB-serial path from an Android phone would need the phone to act as a CDC-ACM
  device (needs root or a gadget configuration) and a managed way to open the COM port. Theoretically interesting (USB full/high speed ≫ UART),
  but it is a different, unexplored research branch (UNK, doc 43 Q9).
- **Second Bluetooth profile** (e.g. a custom L2CAP channel): would still share the same UART. No gain beyond protocol overhead.

So PCF over Bluetooth is the **only evidenced** phone↔plugin channel, and its ceiling is set by the H4 UART.
