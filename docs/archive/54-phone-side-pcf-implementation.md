# 54 — Phone-side PCF implementation (Phase S0.3, offline)

Phase S0.3 (2026-12-19). This is the Kotlin phone end of the 12.00.24.01 PCF link described in doc 49, built and tested entirely off the car.
**Nothing here touched the car, the VP2, Bluetooth or a head-unit plugin.** Compatibility with the real unit is **not claimed**: it
can only be established on the physical unit, and that needs a separate approval. Labels as in doc 49 (CONFIRMED / INF / REP-13 / ASSUMED / UNK).

## 1. Modules

| Layer | Code | Notes |
|---|---|---|
| Byte link | `pcf/…/Link.kt`: `ByteLink`, `LinkAcceptor`, `PipeLink` (in-memory, with faults), `PipeAcceptor`, `TcpLinkAcceptor` (dev bridge, 127.0.0.1 only), `PcfLinkService` (thread) | The RFCOMM seam; no Bluetooth implementation |
| DCC + SLIP | `Pcf.kt` (`PcfLinkSession`), `Slip.kt` | doc 53 §2 |
| IPv4/ICMP/TCP | `Ip.kt`, `Tcp.kt` | doc 53 §4–5 |
| HTTP/1.1 | `Http.kt` | keep-alive, pipelining, bounds |
| PCF contract | `Pcf.kt`: `PcfConfig`, `Target`, `PcfRouter` | §3–4 below |
| Unit side (tests/dev only) | `VirtualVp2.kt` | DCC client, SLIP, TCP client, proxy-form GETs, host poll |
| NavLink glue | `navlink/…/Transport.kt`: `PcfTransport`, `PcfUnitChannel`; `Engine.kt` modes `PCF`, `PCF_BRIDGE` | NavLink protocol, endpoint and client unchanged |

The `:pcf` module does not depend on `:navlink`. NavLink plugs in through `PcfRouteHandler`, and only `/navlink/…` requests reach it, already in origin form.
Transport, PCF HTTP handling and navigation logic stay in separate modules and packages.

## 2. Addressing and link lifecycle

- Phone 192.168.1.1, unit 192.168.1.2, HTTP on port 80 (CONFIRMED addresses; port 80 is INF from `WebProxy("192.168.1.1")`).
  Datagrams to any other destination are counted (`wrongDst`) and dropped. Nothing is forwarded.
- Each accepted link gets a fresh `PcfLinkSession` (DCC state, SLIP decoder, TCP table, HTTP connections). When the link drops, all of that is
  discarded silently. **NavLink state survives redials** because it lives in the endpoint: the same `sid` continues and no re-hello happens.
  If a new link arrives while one is active, the new one replaces it (the unit redialled).
- SLIP has no keepalive (doc 49 §4). The phone never times out an idle link, and it never closes idle keep-alive connections. The table
  limit is 16 connections; extra SYNs get RST.
- Companion restart: the process ends, so the link drops, the unit redials, a new `sid` is issued, the unit's next state poll gets 410, and it hellos again (tested).

## 3. DCC "CLIENT" / "CLIENTSERVER"

Evidence is unchanged since doc 49 §3. The handshake code is present in `UNIMODEM.DLL` (CONFIRMED). Whether it runs on the PCF port is UNK, and the
13.x reference works without answering it (REP-13). Implementation: `DccMode.ANSWER_BEFORE_FRAMING` (default) answers each exact
`dccRequest` seen before the first SLIP `END` with `dccResponse` and removes that text from the SLIP decoder. `DccMode.OFF` never answers.
Both strings are configurable (defaults are the UNIMODEM ones). After the first `END`, the phone never sends text. The virtual VP2 models the
client (3 tries, CONFIRMED default `DCCRetries`; 3 s per try, ASSUMED). **Not verified against the unit.**

## 4. HTTP contract

| Topic | Behaviour | Basis |
|---|---|---|
| Request target | absolute-form `http(s)://host[:port]/path?q` is normalised to origin form (RFC 9112 §3.2); origin-form is accepted too. Local = host 192.168.1.1 and port 80 (absent or explicit). Userinfo, fragments, `*`, authority-form and other schemes → 400 | CONFIRMED proxy use (doc 49 §5); absolute form INF |
| `/app/properties` | XML `<results><status>0</status><message></message><data><items><item><key/><value/></item>…`: one item per requested key, in request order, blanks kept. Value = configured value, otherwise the requested value is echoed. `gps=1` → only `gps` = `NO_GPS`. `Content-Type: application/xml`, status 200 | XML shape and keys CONFIRMED (`ParseServiceHandlerInfo`); values ASSUMED (`network_type` 6, dates `0`, `environment` PROD, …) |
| `x-pcf-code` | **Absent by default.** New static check this phase: `CheckServiceHandler` calls `String.IsNullOrEmpty` on it before comparing, so absence is fine. An ACL error is raised for `302/303/304` on HTTP 200, and for HTTP `403` + `909` / `302/303/304` on failure. `PcfConfig` **refuses** those codes and refusal status 403 | IL of `ConnectionManager::CheckServiceHandler` (CONFIRMED) |
| `x-pcf-ssl: true` | Counted. A local target ignores it. Remote targets are refused anyway (no upstream TLS) | CONFIRMED header |
| Other hosts (upstream) | `502` by default, **no** `x-pcf-code` (the meaning of a value is UNK; configurable). The connection and link stay up | Scope decision. `tools/pcf_sim.py` changed to match (S0.2 sent an ASSUMED `500`) |
| `/navlink/…` | handed to the unchanged `NavLinkEndpoint`; `Cache-Control: no-store` | doc 20 |
| Other local paths | 404; non-GET → 405 `Allow: GET` | |
| Malformed | 400 (bad line/header/target, obs-fold, conflicting Content-Length), 413 (> 64 KB body), 414 (> 2048 target), 431 (> 8 KB head), 501 (Transfer-Encoding), 505 (HTTP/2+). The connection closes; the link stays | |
| Keep-alive | HTTP/1.1 default keep-alive, `Connection: close` honoured, pipelined requests answered in order, backpressure at 64 KB unacknowledged | |

## 5. Android integration (VP2 Companion 0.3.0)

- New **debug-build-only** mode chips: **"PCF · virtual VP2 (dev)"** (in-process pipe; the reference client runs as the unit through the full
  SLIP/TCP/HTTP stack; the host's `/app/properties` poll is emulated) and **"PCF · TCP bridge (dev)"** (listens on 127.0.0.1:8766 for
  `tools/pcf_sim.py --connect` through `adb forward tcp:8766 tcp:8766`). Simulator and loopback HTTP modes are unchanged.
- The fault toggles also work in PCF mode: link down = RFCOMM drop, then a redial 2 s after it is cleared; blackhole; corrupt = damaged bytes,
  recovered by checksums and retransmission; replay is ignored under TCP.
- New status row "PCF link" / "Collegamento PCF" (EN/IT strings) and PCF counters in the `VP2S` debug log. Debug extras: `--es transport pcf|pcfbridge`.
- No new permissions. No Bluetooth code.

## 6. Where Bluetooth would go (not done, needs approval)

A `LinkAcceptor` wrapping `listenUsingRfcommWithServiceRecord("PCF", 2AA1B750-4346-420E-80CF-8F38CE1AD163)`, plus `BLUETOOTH_CONNECT`
and a `connectedDevice` foreground service. Nothing else in the stack would change.

## 7. Unresolved protocol questions (carried to doc 52/43)

1. Does DCC run on the PCF port (B1)? Both modes are implemented.
2. CE TCP MSS, window, timers, and whether the unit sends ICMP or other traffic (B2). The stack is written to tolerate these.
3. The host's reaction to `network_type` 6, to the neutral values, and to refused upstream calls (B5/B6).
4. Exact absolute-form request line from CF 3.5 `HttpWebRequest` (B7). Both forms are handled.
5. RFCOMM server feasibility on Android while HFP is connected (B8), the BT UART rate, and real throughput (B3).
6. Whether property values must look "real" (tokens, dates) for the host to stay quiet.
