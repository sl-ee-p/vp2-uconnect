# 42 — Development roadmap: HelloApp → projection

Each stage lists its off-device work (allowed now) and its **device test (written, NOT approved, NOT run)**. Every device test needs a
separate, explicit owner decision under doc 33's gates G1–G8 (recovery is still not established, doc 29). HelloApp and NavLink are unchanged
by Phase AA. Changing them is a separate task.

## Stage map

```
S0 off-device groundwork ─► S1 HelloApp loads ─► S2 local image loop ─► S3 PCF link + throughput ─► S4 NavLink on car (option C) ✔ first useful
                                                                                       └─► S5 image pull (B1) ─► S6 touch upstream ─► S7 frame stream ─► S8 AA experiment (A)
```

| Stage | Goal | Off-device work (now) | Device test (needs approval) | Exit criterion |
|---|---|---|---|---|
| **S0** | Foundations | PCF endpoint design on paper: settle SLIP vs PPP from the 13.x bridge description and 12.x strings; extend the Python simulator with a frame route + token-bucket link (28/36/72 KB/s); C# `FrameClient` core (portable, Mono-tested) with latest-wins + 5 s link-lost; `csc` cross-build (doc 12) | — | Mono tests green; simulator shows UX at budget rates |
| **S1** | A custom plugin loads on 12.x | (exists) HelloApp | doc 33 stage 1 (stick-only AutoLauncher probe), then stage 2 (install HelloApp). Owner reads LIVE version first (G1) | tile visible, opens, Back works, reboot clean, removable |
| **S2** | Decode + draw speed | `ImageLoopApp`: plays 30 pre-made 400×240 JPEGs from its own folder, shows fps/decode ms on screen | install, run 60 s parked, photo of the counter | measured decode ms and fps (closes doc 43 Q2) |
| **S3** | PCF reachability + throughput | phone app v0: RFCOMM server + framing + `/app/properties` + `/probe/{n}KB`; plugin `LinkProbe` downloads 1/10/50 KB and reports KB/s, with and without music | parked, engine running, 2 minutes | measured KB/s (closes Q1, Q3). **Decision point for A/B** |
| **S4** | **Smallest useful PoC: NavLink** | NavLink Continental UI adapter (doc 13 S4); Android OsmAnd source (doc 23) | parked replay of a recorded route, then a short drive with a passenger watching | turn arrow + distance update ≤ 2 s behind the phone, no LIVE UI lag |
| **S5** | Glanceable pictures (B1) | `/frame/v1/latest?since=seq` → 204 or 400×240 JPEG (ETag=seq); phone renders mini-map or now-playing card at 0.2–1 fps | parked | images refresh at the planned rate with music on |
| **S6** | Touch upstream | `POST /input/v1` (`{t:"down"/"move"/"up", x, y, seq}`; moves coalesced to ≤ 10/s); phone maps to its own UI | parked: tap targets, measure tap→visible latency | p50 latency measured; no stuck touches |
| **S7** | Frame stream | persistent stream (raw TCP if S3 shows sockets work, else long-poll), dirty-rect tiles (16×16-aligned JPEG tiles), rate governor reading measured KB/s | parked | stable fps at the S3 budget for 10 min, memory flat |
| **S8** | AA experiment (optional) | phone side adopts the HUR off-screen approach in a **separate AGPL module** (doc 38 §6); unit side reuses S7 | parked only | subjective: usable or not. Never a daily-driving UI without a fresh decision |

## Smallest useful proof of concept

**S1 + S3 + S4**: HelloApp loads; the phone endpoint answers over PCF; NavLink shows turn-by-turn from OsmAnd on the Giulietta screen. It
proves every shared foundation (plugin host, PCF endpoint, worker thread, HMI updates) with ≤ 1 KB/s, and S3's throughput measurement
decides whether S5–S8 are worth doing.

## Off-device work that can start without any decision

1. S0 items (simulator frame route + link shaping, `FrameClient` core + tests).
2. `ImageLoopApp` and `LinkProbe` sources compiled with `mcs` against 12.x references (not installed).
3. Android companion v0 skeleton with the RFCOMM server tested against a PC Bluetooth adapter (needs the owner's phone only for debug installs).
