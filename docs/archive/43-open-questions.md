# 43 — Open questions (ranked)

Ranked by how much the answer changes the plan. "Closes with" names the cheapest test. Device tests are not approved (doc 42).

| # | Question | Why it matters | Current evidence | Closes with |
|---|---|---|---|---|
| Q0 | Does the 12.x host on the owner's unit load a third-party plugin at all? | Everything depends on it | STATIC: open loader; never run; LIVE version unread | doc 33 stages 1–2 (S1) |
| Q1 | Real PCF payload throughput, with and without A2DP music | Decides A vs B vs C | INF 0–72 KB/s from UART strings (doc 37 §3) | S3 `LinkProbe` |
| Q2 | JPEG decode + draw time for 400×240 in a plugin | CPU ceiling for fps | UNK; INF tens of ms (ARM9-class) | S2 `ImageLoopApp` |
| Q3 | Which UART rate does the BT controller run at (460,800 or 921,600)? | Halves or doubles the budget | STATIC: both strings present | S3 result implies it; no static route found *(S0.2: the two strings are the SDARS radio's; the BT rate comes from a registry value not in the package, so no static route; doc 49 §8)* |
| Q4 | Does the phone side need SLIP or PPP framing on the PCF RFCOMM channel? | Phone endpoint design | REP SLIP (13.x bridge); PKG `PPP.DLL`/RAS on 12.x | read 12.x `CVTOPCF*` deeper (static, possible), then S3 *(S0.2: **answered statically — SLIP**, RASENTRY `dwFramingProtocol = RASFP_Slip`, doc 49 §3)* |
| Q5 | Can a 12.x plugin open a raw TCP socket to 192.168.1.1? | Streams vs HTTP pull | REP on 13.x; no 12.x shipped use | S3 variant |
| Q6 | Does the host lock out or suspend third-party plugins while the car moves, or on source changes? | Safety and UX | STATIC: host model reads `GetCarInMotionState` on `WM_CAR_IN_MOTION_CHANGED` and posts an event to its presenter (`SendEvtToPresenterAsync`); what the presenter does to plugins is not traced | trace the presenter's event handler (static) + S1 |
| Q7 | Is the 5" non-nav unit's touch panel present and calibrated as the GUI expects? | Touch forwarding | STATIC driver; owner can confirm by touching any LIVE menu | owner observation (no test needed) |
| Q8 | Does an official Uconnect LIVE phone app currently pair with the unit, and does replacing it break anything wanted? | RFCOMM UUID ownership | UNK | owner: is the LIVE app installed/used? |
| Q9 | Is there a USB path (USB-serial `USBSER.DLL` host class, or RNDIS) usable from a plugin with an Android phone? | Only candidate for > 100 KB/s | STATIC: drivers present; nothing more | further static study (registry, class IDs) only after S3 |
| Q10 | Do nav voice prompts over A2DP interrupt radio audibly? | Option C UX | UNK (doc 19) | parked test with radio on (S4) |
| Q11 | Watchdog behaviour if the HMI thread stalls | Crash risk | STATIC: watchdog registered; action UNK | avoid by design; never test deliberately |
| Q12 | Exact CPU core/clock and RAM | Fine-tuning only | STATIC DRA44x/Jacinto; INF ARM9-class | public TI data on DRA44x (not found yet) |
| Q13 | Is the Android Auto "Headunit Server" / Self Mode still viable on current AA versions? | Option A only | REP: HUR changelog shows repeated breakage/fixes | revisit before S8 |
