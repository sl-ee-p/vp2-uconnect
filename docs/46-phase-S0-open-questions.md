# 46 — Phase S0: open questions

Ranked for the phone side. The project-wide list stays in doc 43 (Q0 "does a custom plugin load" is still first overall). Nothing here
authorises device or car testing.

| # | Question | Why it matters | Next step (off-device first) |
|---|---|---|---|
| Q1 | SLIP or PPP framing on the PCF RFCOMM channel, and what the unit's `CVTOPCF*` expects at link start | Blocks the real `PcfTransport` | Static study of the 12.x `CVTOPCF.dll`/`CVTOPCFCONNMGR.dll` and RAS registry strings (doc 37 §1); compare with the 13.x bridge's description (REP). Only then a loopback framing test against a PC RFCOMM client *(S0.2: **SLIP**, unit = RFCOMM client, optional DCC `CLIENT`/`CLIENTSERVER`; doc 49 §2–3)* |
| Q2 | What must the phone answer for the host's own `/app/properties?...` and subscription calls so the unit keeps PCF up without the official app | The owner never used the LIVE app, so no official phone app will be present | IL study of `DiagnosticManager::CallServiceHandler`, `SubscriptionManager` (static) *(S0.2: contract decoded — XML `results/status` 0 + key/value items, 15 s timeout, 60 s poll; doc 49 §5)* |
| Q3 | Lane guidance: add an optional `lane` field within v1 (allowed by doc 20 §11) or wait for v2? | OsmAnd and the Navigation SDK provide lanes; v1 ignores unknown fields, so it is additive | Draft the field and the 400×240 lane strip; implement in C#, Python and Kotlin together, with corpus files, only after a decision |
| Q4 | Can the real phone keep the engine alive in the background (Doze, OEM kill, LineageOS behaviour)? *(S0.1: without a foreground service Android 16 froze and then killed the app on OsmAnd's synchronous callback; a `specialUse` foreground service fixed it: no kill in 40 min of navigation on LineageOS, longest uninterrupted background run 21 min (ended by a reinstall). Doze/screen-off and HyperOS still open — doc 47 §5)* | Reliability once PCF exists | Foreground service `connectedDevice` + CompanionDeviceManager presence (doc 39); test on the owner's phone (not the car) |
| Q5 | OsmAnd binding details: permission/intent to bind, update rate, reroute and arrival signalling, licence of the API module *(**answered in S0.1, doc 47**: no Android permission; OsmAnd-side enable (5.4) or group dialog (5.5); callback ≈ 0.5/s; OFFR = reroute; arrival inferred from `leftDistance`; GPLv3)* | First real nav source | Read `IOsmAndAidlCallback`, the API demo and the licence; bind on the phone with OsmAnd's route simulation (no car) |
| Q6 | Does the CE imaging decoder accept abbreviated JPEG streams (shared Huffman/quant tables), which would remove ≈ 600 B per region? | Makes small dirty regions cheaper | Unanswerable off-device; part of the S2 decode test (doc 42) |
| Q7 | Does q30 remain legible on the real 5" panel (PSNR ≈ 30 dB for NavLink-style frames)? | Picks the quality setting | Visual check during S5 (doc 42), owner's eyes |
| Q8 | Audibility of OsmAnd voice prompts over A2DP while FM is the active source | Option C UX | Parked test in S4 (doc 43 Q10) |
| Q9 | Real phone's JPEG encoder sizes and timings | Small difference expected (emulator ≈ Pillow ± 2 %) | Press "Measure JPEG of preview" on the owner's phone |
| Q10 | Should the companion proxy anything for the factory LIVE apps? | The owner does not use them, so probably not | Decide when Q2 is answered |
