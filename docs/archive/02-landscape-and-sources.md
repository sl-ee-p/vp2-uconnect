# Landscape and sources

Checked 2026-12-16. Labels: CONFIRMED / REPORTED / INFERRED / UNKNOWN (see README).

## GitHub

| Project | What it is | Relevance |
|---|---|---|
| [BurimBasic/UConnectSpeedWarn](https://github.com/BurimBasic/UConnectSpeedWarn) | Created 2026-12-05, 6 commits, 0 stars, no releases. Desktop-testable C++03 NMEA parser + speed-camera engine on synthetic data. README: "No installable head-unit binary yet." Targets a Fiat 500X. | **CONFIRMED**: no head-unit code, no WinCE build, no communication with a head unit. It cites the project below. Its firmware notes are the author's own, unreproduced. |
| [moppeeer/enhance-uconnect-5](https://github.com/moppeeer/enhance-uconnect-5) | Created 2026-10-08, last push 2026-10-19, 3 commits, 0 stars, AGPL-3.0. Android bridge, WinCE plugin ("Phone Mirror"), USB AutoLauncher tooling, FRG extraction scripts, Ghidra analysis notes. Developed on an Alfa MiTo, VP2 CO 13.00.78.01. | **The only VP2-specific development project found.** See [03](03-enhance-uconnect-5-audit.md). Its end-to-end behaviour is the author's report; its own validation file says vehicle behaviour was "Not retested" in the publication pass. |
| Others returned by GitHub search (Home Assistant add-ons, `uconnect-emulator`, `AW-I/UConnectTools`, `rhb_europe_unlock`…) | Cloud APIs, or the 8.4" Uconnect (different platform) | Not relevant. Not VP2. |

Not found: custom VP2 firmware, an SDK, or any other VP2 plugin project.

## Forum evidence (Fiat Forum thread 455993 and others)

Thread: <https://www.fiatforum.com/threads/uconnect-5-firmware-update-13-00-80-01.455993/>

| Claim | Source | Status |
|---|---|---|
| Fragment layout of VP2 packages (4010104 EBoot, 401010d Secure Bootloader, 4010102 Application image XIP, 4010107 TFAT1, 4010132 Diagnostic Server, 40101a1 Preloaded apps…) | post 4340886 (LordMetro, 2018-06-09) | REPORTED; **CONFIRMED** against the 12.00.24.01 package ([04](04-firmware-12.00.24.01-analysis.md)) |
| Runs "a modified WinCE" | posts 4341565, 4364869 | REPORTED; WinCE **CONFIRMED** for the 12.x package by binary analysis |
| Fragments are signed, so modified partitions will not flash | posts 4369870 (quoted reply), 4492172 | REPORTED; **CONFIRMED** that every file has a 128-byte `.sig` |
| "There is a diagnostic server on the uConnect unit but I am unsure as of how to access it or what it even does" | post 4364869 (2018-11-16) | REPORTED. Only evidence for the Diagnostic Server is the fragment label plus this remark |
| "There is NO WAY to DOWNGRADE" | post 4309568 (2017-12-23) | REPORTED, unverified |
| Some units needed stepping 12.00.24.01 → 13.00.57.05 before 13.00.74.00 | posts 4584706, 4598749 | REPORTED |
| A Giulietta went 05.01.13.03 → 13.00.80.01 directly, Alfa logos intact | post 4673150 (2023-03-03) | REPORTED, single user, not tied to project 191 |
| Engineering-menu entry: RADIO+MEDIA+BROWSE/ENTER (SW ≥ 06.00.23) | post 4524816 | REPORTED |
| Update packages are checked against the unit's HW variant | post 4524816 | REPORTED; package contains `HwIdMap.txt` / `PrjctMap.txt` |
| 12.00.24.01 resource page, "For VP2 CO Nav, VP2 334 and VP2 CO models" | <https://www.fiatforum.com/downloads/uconnect-firmware-12-00-24-01.458/> | CONFIRMED (page read; download requires login) |

Not found anywhere: an explanation of `Vp2_PD` / `Vp2_NoPD`, a CPU part number, a public package-format
specification, a documented plugin SDK, or any recovery procedure for a bad third-party app.

## Package sources

- Original Fiat server named in the forum: `http://download.witexedi.aftersales.fiat.com/VP/VP2_CO_12.00.24.01.zip`.
  **The host did not resolve from the analysis environment on 2026-12-16.**
- Fiat Forum downloads: login required.
- Community mirror used: public Google Drive folder from post 4348916 (see [04](04-firmware-12.00.24.01-analysis.md)).
- Also visible but **not** downloaded: `UpdateDocumentationVP2.pdf` (in the same Drive folder) — Fiat's update
  documentation. It is not firmware; it would need the owner's go-ahead because it was outside the approved download.
