# 64 — S1 Stage B2: first PCF contact after an ignition cycle (results)

2026-12-20. Owner procedure:
1. Observe started on the test phone (13:34:48.7 UTC, 0.4.2, never writes);
2. phone Bluetooth off, head unit off;
3. both back on and reconnected by the owner.

I only watched, then stopped Observe when the owner said so. **The phone sent 0 bytes to the unit** (`bytesOut=0` on both links).

## Result: the VP2 connects to the PCF service and starts IP over SLIP

| UTC | Event |
|---|---|
| 13:35:20 | phone ↔ car connected (HFP/A2DP) after the owner's off/on |
| 13:35:28.683 | car → phone: SDP ServiceSearchAttributeRequest for UUID 2AA1B750 (snoop #434), now answered with our record (channel 8) |
| **13:35:28.812** | **ACCEPT #1** from the car's address (RFCOMM, encrypted, PCF UUID) |
| 13:35:29.945 | RX 53 B: one SLIP frame (see below) |
| 13:35:32.893 | RX 53 B: the same packet again, IP id 1 (TCP SYN retransmission after ≈ 3 s) |
| 13:35:38.817 | phone closes link #1 (10 s hold), bytesIn 106, bytesOut 0 |
| 13:35:39.525 | car → phone: SDP search for the PCF UUID again (snoop #653) |
| **13:35:39.641** | **ACCEPT #2**: the car redials 0.8 s after the close |
| 13:35:49.646 | phone closes link #2 (10 s hold), **0 bytes received** |
| 13:36:54.4 | Observe stopped (owner); listener closed; nothing advertised |

Frame #1 (SLIP-decoded):

```
c0 | 45 00 0030 0000 4000 80 06 7711 c0a80102 c0a80164 | c003 c351 005ff500 00000000 70 02 8000 08a1 0000 | 020403c6 0101 0402 | c0
IPv4 len 48, DF, TTL 128, TCP, 192.168.1.2 -> 192.168.1.100
TCP 49155 -> 50001, SYN, seq 6288640, win 32768, MSS 966, NOP NOP SACK-permitted
```

## What this establishes (VERIFIED on the unit, 12.00.24.01)

- After an ignition cycle, the first HFP connection makes the unit look the PCF UUID up over SDP. **When the record exists, it
  opens the RFCOMM link about 0.13 s later.**
- **No DCC exchange:** the first bytes are a SLIP END (`c0`) and an IP packet. No `CLIENT` string was sent, and the phone did not need to
  answer anything first. **SLIP framing confirmed** (doc 49's static conclusion).
- The unit's link address is **192.168.1.2**. Its first action is a **TCP connect to 192.168.1.100, port 50001**. Docs 49/53/54 assumed the
  phone would be **192.168.1.1:80** (the HTTP host). That is **contradicted for the first connection**. Port 50001 and the .100 address
  need to be found in the firmware: the PCF/connection-manager config or a CVTOPCF service port. It may be a control channel before
  any HTTP.
- TCP behaviour: SYN retransmit after ≈ 3 s, MSS 966 (fits a ~1000 B RFCOMM MTU), window 32768, SACK permitted, TTL 128 (CE).
- **Silent peer:** the unit retried the SYN once, then on link #2 sent nothing in 10 s. Two redials, each preceded by a fresh SDP
  lookup, 0.8 s after the phone's close.
- **Session caching (doc 63):** consistent. The same-session reconnect in Stage B made no search; an ignition cycle did.

## Not observed / unknown

- What the unit does after the SYN is answered: what it sends on 50001, and whether HTTP to 192.168.1.1 follows.
- Whether the unit keeps redialling after the observer stops listening. Not watched after 13:36:54.
- Head-unit display reaction (popups, errors): **owner to report**.

## State

- Test phone: paired/connected to the car; Simulator; Observe stopped; no PCF record; btsnoop on.
- Pi soft-blocked; main phone and head-unit settings not touched by me.
- Raw logs: `~/research/vp2/s1c/` (outside git; VIN redacted in committed files).

## Next (needs a decision)

1. Off-car: find `192.168.1.100` / `50001` (0xC351) in the 12.x PCF binaries and configuration. This is static only.
2. Off-car: adjust the phone PCF stack's addressing and listener per that finding, and extend `pcf_sim` to reproduce the observed SYN.
3. Only then, a separately approved answering test.

## Addendum: what 192.168.1.100 is (static, 12.x, same day)

- `SSW_SWLMEDIADETECTOR.DLL` ("SMD", MediaDetector service, `Services\SMD`) reads `ServerAddress` (default string `192.168.1.100`) and
  `ServerPort` from the registry. It then:
  - connects with `socket()`/`connect()` ("SMD: %s:%u");
  - asks an "SWLInfoServer" for a hostname and share name;
  - mounts an **SMB share** (`WNetAddConnection3`, `\\%S\%S`, user string `Continental_1`, `SWL_SHARE`) as `NETWORK/%s` media;
  - retries ("%d retries left") and gives up ("No SWLInfoServer found, giving up").
- `SSW_LTTOOL.EXE` (Log & Trace) uses the same default address for its Ethernet trace sink (`\Documents and Settings\LogAndTrace`,
  crash-dump copy).
- Port 50001 is not a literal in either file (INFERRED: the registry `ServerPort` value).
- **Conclusion (INFERRED, strong):** the SYN seen on the PCF link is the unit's network software-loading/media detector looking for a
  service server, **not** the PCF/LIVE HTTP host.
- **Rule from now on: the phone must never answer anything addressed to 192.168.1.100 / port 50001.** Answering could make the unit
  mount a network share as update media (the flashing path excluded since doc 00).
- Whether the LIVE host then uses 192.168.1.1:80, after SMD gives up, is the open question for any answering test.
