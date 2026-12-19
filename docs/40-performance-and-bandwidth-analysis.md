# 40 — Performance and bandwidth analysis

Engineering estimates for 400×240 projection at 5/10/15/20 fps. Tool: `tools/frame_budget.py` (own code; tests `tools/tests/test_frame_budget.py`,
6/6 pass). **Nothing here was measured on a head unit or over the car's Bluetooth.** Image sizes were measured on a PC with Pillow 13.0 on
our own images. Link figures are assumptions derived from the STATIC UART evidence (doc 37 §3). Legend: doc 34 §0.

> **Correction (Phase S0.2):** the UART ceiling used in this document (46/92 KB/s from `460800/921600,N,8,1`) rests on strings that belong to
> the SDARS radio driver (doc 49 §8). The Bluetooth UART rate is UNKNOWN; treat every Bluetooth throughput figure below as unsupported until measured (S3).

## 1. Raw numbers

- 400×240 = 96,000 px. Uncompressed RGB565 = **192,000 B** per frame; at 10 fps = 1.9 MB/s, i.e. 20–70× the link. Compression is mandatory.
- The 200,000-byte `ImageGetter` cap (doc 36) is above any compressed frame, so it is not a constraint.

## 2. Compressed frame sizes (measured on PC, own images, `frame_budget.py measure`)

| Frame (400×240) | JPEG q30 | JPEG q50 | JPEG q70 | PNG |
|---|---:|---:|---:|---:|
| Flat UI (tiles + text, synthetic) | 3.1 KB | 3.8 KB | 4.5 KB | 2.4 KB |
| Map-like vector drawing (synthetic, route + labels) | 5.4 KB | 7.3 KB | 10.0 KB | 7.6 KB |
| NavLink mock-up, day (`01_normal_en_day`) | 6.3 KB | 7.9 KB | 9.8 KB | 16.1 KB |
| NavLink mock-up, night | 6.6 KB | 8.3 KB | 10.2 KB | 14.8 KB |
| Photo-like noise (worst case, synthetic) | 11.0 KB | 19.0 KB | 28.7 KB | 235 KB |

Real Android Auto map frames (textured roads, POIs, anti-aliased text) are expected between "map-like" and "photo-like": **≈ 8–20 KB at q50**
(INF). The analysis uses 5, 10, 15, 25 KB.

## 3. Link scenarios (assumptions, doc 37 §3)

| Scenario | Raw UART | Usable PCF payload (80 % stack efficiency, minus A2DP ≈ 45 KB/s) |
|---|---:|---:|
| 921,600 baud, no audio stream | 92.2 KB/s | **≈ 72 KB/s** |
| 921,600 baud, A2DP music playing | 92.2 KB/s | **≈ 28 KB/s** |
| 460,800 baud, no audio stream | 46.1 KB/s | **≈ 36 KB/s** |
| 460,800 baud, A2DP music playing | 46.1 KB/s | **≈ 0** (music alone fills it) |

Plus host traffic (`/app/properties` polls) and 8 % IP/TCP/HTTP framing overhead per frame (assumed). Sensitivities: a lower SBC bitpool
(e.g. 237 kbit/s) frees ≈ 12 KB/s; a less efficient CE RFCOMM stack (60 %) removes ≈ 18 KB/s at 921,600 baud.

## 4. Demand vs fps (full frames, incl. 8 % overhead)

| Frame size | 5 fps | 10 fps | 15 fps | 20 fps |
|---|---:|---:|---:|---:|
| 5 KB | 27 KB/s | 54 | 81 | 108 |
| 10 KB | 54 KB/s | 108 | 162 | 216 |
| 15 KB | 81 KB/s | 162 | 243 | 324 |
| 25 KB | 135 KB/s | 270 | 405 | 540 |

## 5. Achievable fps (max, ignoring decode time)

dirty = share of each frame actually re-sent (dirty rectangles).

| Link | Frame | full | dirty 50 % | 25 % | 10 % | one frame transfer |
|---|---|---:|---:|---:|---:|---:|
| 921,600, no music (72 KB/s) | 10 KB | 6.7 | 13.3 | 26.7 | 66.7 | 150 ms |
| | 15 KB | 4.4 | 8.9 | 17.8 | 44.4 | 225 ms |
| 921,600, music (28 KB/s) | 10 KB | 2.6 | 5.2 | 10.3 | 25.9 | 386 ms |
| | 15 KB | 1.7 | 3.5 | 6.9 | 17.3 | 579 ms |
| 460,800, no music (36 KB/s) | 10 KB | 3.3 | 6.7 | 13.3 | 33.3 | 300 ms |
| | 15 KB | 2.2 | 4.4 | 8.9 | 22.2 | 450 ms |
| 460,800, music | any | ≈ 0 | | | | |

Reading: **5 fps of a moving map needs ≥ 50–75 KB/s**, which only the best scenario reaches, and only with no music playing.
10–20 fps of full-motion content is out of reach on any scenario. High fps is possible only when ≤ 10–25 % of the screen changes (menus, a
static map with a moving arrow, now-playing screens).

## 6. Unit-side CPU (INF, unmeasured)

Per frame: HTTP/TCP receive (managed) + JPEG decode (software, CE Imaging or `Bitmap`) + `DrawImage` + GUI compose + flip on an ARM9-class core
(INF, doc 34 §2). For a 400×240 baseline JPEG on a ~300 MHz ARM9, a software decode in the range of **tens of ms** is a reasonable
order-of-magnitude expectation (INF). Managed overhead and copies may double it. So CPU likely supports **≈ 5–15 fps** of decode-and-draw, i.e.
the **link is the first bottleneck**, CPU the second. This must be measured (doc 36 §8). Decoding while the host also runs audio/HMI work may
make the LIVE UI sluggish.

## 7. Latency budget (one frame, 921,600 baud, no music, 10 KB frame)

| Stage | Estimate | Basis |
|---|---:|---|
| AA render → ImageReader → scale → JPEG (phone) | 15–40 ms | INF (modern phone) |
| Request/response turnaround (pull model) | 30–150 ms | UNK BT/PPP RTT, INF |
| Transfer | ≈ 150 ms | §5 |
| Decode + draw on VP2 | 30–100 ms | INF |
| **Glass-to-glass** | **≈ 0.25–0.45 s** (≈ 0.5–0.8 s with music) | sum |

**Touch round trip** (finger → event over PCF → phone/AA reacts → next frame shows it): one upstream message (≈ RTT) plus one frame latency
→ **≈ 0.4–1.0 s**. Scrolling and dragging feel broken at this latency. Taps on large buttons are usable. Audio latency is unaffected
(A2DP path, unchanged).

## 8. Reconnection

The PCF link drops on BT loss and the native manager retries (doc 37 §4). A frame client must treat any 5 s silence as link-lost (NavLink
rule) and show a "phone disconnected" state. Re-establishing RFCOMM + PPP/SLIP + first full frame ≈ several seconds (UNK).

## 9. Bottlenecks, ranked

1. **Bluetooth H4 UART (≤ 92 KB/s, shared with A2DP)**: hard physical ceiling (STATIC + arithmetic).
2. **Content entropy**: moving maps defeat dirty-rectangle savings (INF).
3. **Unit CPU for decode/draw in managed code** (INF, unmeasured).
4. **Request/response latency** of HTTP pull; mitigated by a persistent TCP stream (raw socket: REP 13.x only).
5. Phone side: negligible.

## 10. Verdict

PCF **is sufficient** for structured navigation (C) and for occasional images or small-change UIs (B1). It is **not sufficient** for fluid
Android Auto projection. Expect **≈ 1–5 fps** for a map, and ≈ 1–2 fps while music streams. No other evidenced transport exists (doc 37 §7). The
one unexplored option with more bandwidth is a USB-serial path (doc 43 Q9). The first measurement to make on a device is the **real PCF
throughput with and without music** (doc 42 stage S3).
