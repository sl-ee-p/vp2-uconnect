# Phase U: web archives, the full ClubAlfa thread, outreach and dealer route (2026-12-17)

> **CORRECTION (final phase, 2026-12-17): see [29](29-final-upgrade-readiness-decision.md) §2.** Statements in this and earlier docs that *no* 11.x → 12.x report exists are superseded: Bacicciu89 (Giulietta 2016, thread 113860 #113/#116/#117, 2018-02-22/23) read "11.x" and installed 12.00.24.01 successfully. The "11.x" digits are unstated, so there is still **no documented 11.02.00.00 → 12.00.24.01 update**. The 12.00.24.01 package's fragments and `Version.txt` also verify against its bundled `SWL_PUBKEY.DER` (internal integrity, not origin).


**Result in one paragraph.** No authentic or potentially authentic 11.02.00.00 package was found, and nothing recoverable exists in the public archives: the Wayback Machine holds only 23 captures of Fiat's download host, every one a 404 page or `robots.txt`. The whole ClubAlfa thread 113860 (all 97 pages, 966 posts) contains no 11.x filename, URL, size, checksum or retained stick. It does add two more 11.x Giulietta owners and a second independent report of the "13.00.57.05 first" gate, and it shows that hardware release `0.0.3.1` / firmware release `0.0.0.2` also appear on a **05.01.13.03** unit, so those two labels do not identify 11.02. The single most promising next step is a public question to ClubAlfa (draft in [27](27-clubalfa-outreach-draft.md), not posted). Nothing here changes what is known about plugins on 11.02: **UNKNOWN**. No update of the installed unit is recommended.

Labels as in [14](14-phase-H-11x-discovery.md) §0. **FACT** = read by me in the original page or index. **REPORT** = forum user claim. **INFERENCE/HYPOTHESIS** = mine, marked.

Discrepancy found: the brief names `docs/24-phase-S1-audit.md`, **which does not exist** in this project (docs jump from 23 to 25). Nothing was invented to fill it; its subject (an S1 audit) is not covered here.

Repo note: a git repository already exists (created on the owner's earlier explicit instruction); this phase created no repository and no remote.

## Part A: web archive investigation

Access: ordinary public requests to `web.archive.org`/`archive.org` (plain User-Agent, ≥ 6 s apart, no personal data in headers). The Internet Archive answered "Temporarily Offline" for some queries (third CDX query and the availability API timed out at 5 s); the two index queries that succeeded are described below. Not bypassed, not retried aggressively.

### A.1 CDX index of the Fiat download host (FACT)

Query: domain match `download.witexedi.aftersales.fiat.com` (output complete at 23 rows, below the 50-row limit). **Every capture is an HTTP 404 page, a `warc/revisit` or `robots.txt`; none is a file, listing or index.**

| Captured URL (path) | Dates | Status |
|---|---|---|
| `/` | 2016-04-15, 2016-05-17, 2018-01-20, 2018-02-21, 2018-03-25, 2018-04-26, 2018-04-28 | 404 (245–371 B) |
| `/VP` | 2018-01-20, 2018-02-21, 2018-03-25, 2018-04-26, 2018-04-28 | 404 |
| `/MY/MY14` | 2016-04-15, 2016-05-17 | 404 |
| `/vp/vp2/06.00.41.00/vp2_sw.zip` | **2016-03-06** | 404 (419 B) |
| `/robots.txt` | 2016-03-06 … 2019-02-26 (5 variants) | 404 / revisit |
| `/mwg-internal/…/progress?` | 2018-03-18, 2018-04-18 | 404 (a web-gateway artefact, not Fiat content) |

Reading (INFERENCE, marked): the 404 bodies are 250–400 bytes, so **no file bytes were ever stored**. The captures show that someone (a crawler or a user's "save page now") requested those paths, nothing more. Two things are worth keeping:

1. **Two naming schemes existed on the host**: a path `/vp/vp2/<version>/vp2_sw.zip` (here `06.00.41.00`, captured 2016-03-06, the only 2016 capture of a package-style path; HYPOTHESIS that this was an older layout and that `06.00.41.00` was a real VP2 version) and the 2017–2018 scheme `/VP/VP2_CO_<version>.zip` (forum links, `VP2_CO_12.00.24.01.zip`, `VP2_CO_13.00.57.05.zip`). Pissa (#159, 2018-06-10) says that knowing a filename one could "substitute it in the first-page link", i.e. the host served files by guessable names. That, and the 404 captures, are the only evidence for a path convention; **no 11.x name is known**, so a name cannot be guessed responsibly, and the host is gone (Phase T: no DNS).
2. `/MY/MY14` (2016) suggests a model-year directory tree existed besides `/VP`; HYPOTHESIS only.

`aftersales.fiat.com` (domain): captures of `/elearn` pages are **HTTP 302 redirects to a login**, plus unrelated 404s (2003–2026). FACT: the eLearn/aftersales site is access-controlled; I did not follow or probe any of it. (One ClubAlfa post, #392, 2019, quotes an eLearn URL with an `aTicket` session token; I did not open it: it is someone's login ticket.)

### A.2 Other archive checks

| Check | Result |
|---|---|
| Availability API for `…/VP/VP2_CO_12.00.24.01.zip` and `…/VP2_CO_11.02.00.00.zip` | Timed out (IA degraded); not retried. The CDX domain index above already shows no `.zip` capture of any package name, including 12.00.24.01. |
| Web search (Phase T and this phase) for `witexedi`, `vp2_sw.zip`, `11.02.00.00`, `VP2_CO_11.02` | Nothing; only forums quoting the host. |
| Fiat Forum / Fiat Klub Polska / iFixit / AlfaOwner (Phase T) | Nothing older than 12.00.24.01 (AlfaOwner paywalled, not read). |

**Verdict A: no candidate, no recoverable historical download.** A candidate was never present for authenticity checks; no SHA-256, no capture of file bytes, nothing downloaded.

Not done in A (honest gaps): Wayback captures of third-party mirrors (Mega/Drive folders) cannot be archived and were not searched; Common Crawl, archive.today and national web archives were not queried; a full-text search of the Wayback for the strings "11.02.00.00"/"VP2_CO_11" is not offered by the public CDX API. The IA outage means the CDX result for sibling hosts (`*.aftersales.fiat.com`) is limited to the domain query that did succeed.

## Part B: the whole of ClubAlfa thread 113860 (FACT unless marked)

Method: sequential public GETs of `…/threads/u-connect-5-aggiornamento-software-firmware.113860/page-N`, N = 1…97, 7 s apart, honest plain UA, no cookies, no login; one 301 to the canonical URL followed; stop rules for any non-200/challenge (none triggered): **97 pages, all HTTP 200, 966 posts** (#1 2017-01 … #966 2026-08-02, thread now much longer than the 734 posts of 2020). Raw pages and parse outside the project: `/home/sleep/research/vp2/forum/clubalfa_phaseU/` (+ SHA-256 manifest, `all_posts.json`). Plus thread 133528 (same title, 3 pages, 23 posts, 2022-01 … 2023-10) and three forum GET searches (`"11.00"`, `"11.01"`, `"11.02"`). In total ≈ 105 requests. Nothing downloaded, no attachment or Drive link opened.

Searched in all 966 posts: filenames (`VP2_`, `.zip`), URLs (Drive, Mega, Fiat host, other file hosts), hex hashes (32/40/64), sizes, "originale/backup/conservato/tengo ancora", baseline strings, and every post by the four named members.

### B.1 11.x reports in the thread (all REPORTS; ORIGINAL posts read by me)

| Post | Author | Date | What the post says | Note |
|---|---|---|---|---|
| #374 (post 1587020) | **Strale** (Giulietta, "2016 … in garanzia") | 2019-01-21 | "il mio Firmware è la versione 11.00.ecc." (sic). LIVE icon vanished after a reset; asks whether to update to 13. | **NEW.** Version incomplete ("11.00.ecc"). A warranty-era 2016 Giulietta with an 11.x baseline. No reply says what he did. |
| #549 (post 1717648) | **C.J.Stromboli** (Giulietta) | 2020-02-24 | "Può essere perché ho il 11.02.0000?" after "software incompatibile" (#548) with 13.00.74.00 | **NEW.** Typo-ish "11.02.0000" = reading as 11.02.00.00 is my INFERENCE. |
| #565 (post 1717847), #566 | C.J.Stromboli, Pissa | 2020-02-25 | "Ok risolto… Prima ho installato la versione precedente e poi l'ultima." Pissa: "forse l'aggiornamento alla 13.00.57.05 è un passaggio necessario prima di passare alla 13.00.74.00" | **A second independent 11.02 owner** reaching the gate. What "la versione precedente" was is **not stated by him**; Pissa's reading is 13.00.57.05 (REPORT of an interpretation). |
| #817 (1928510) | saiojitsu | 2022-08-08 | 11.02.00.00 on a used Giulietta 1600 120 cv | known (Phase L) |
| #821 (1928541), #837, #839 | Sbiellato | 2022-08-08/14 | "Base Line 11.02.00.00"; 13.00.74.00 "non partiva per incompatibilità file", then "31.0.57.5" loaded (20–25 min); factory ("c'era già su, l'auto è di fine 2016") | known (Phases L/M) |
| #846 (1939451) | saiojitsu | 2022-09-27 | "io sono rimasto alla 13.00.74.00" | known; path unstated |
| #276 (1533252) | **Bacicciu89** | 2018-08-27 | recalls door-lock automation "fin dalla prima versione che avevo installata (11 mi pare)" | **NEW**, vague memory ("I think"), a Giulietta owner very active in the thread. |
| #113 (post 1458807) | **Bacicciu89** (Giulietta 2016) | 2018-02-22 | Pre-update: in "informazioni generali" the version is **5.15.1**; the key-combination screen (procedure in the instructions file attached to the thread) "mi dice 11.x". Also says the system once offered an update via OTA. | **NEW, important.** A 2016 Giulietta with an **11.x baseline** whose Uconnect LIVE reads **5.15.1**, i.e. higher than the owner's 5.9.6 on the same baseline family (see B.2b). Exact 11.x digits not given. |
| #315 (post 1549233) | **SeventyFour** (Giulietta, "uConnect 5\" + DAB") | 2018-10-09 | "Ho aggiornato dalla versione 11 alla 13 senza problemi… Non ha nemmeno perso le stazioni radio memorizzate." | **NEW.** A direct 11 → 13 success report (a 13.x package existed from 2018-08-02; 13.00.57.05 is my INFERENCE). Digits of the "11" not given; no variant details. |
| #334 | alexdibo | 2018-11-10 | had "la primissima versione che avevo in dotazione con la macchina (quella che causava i riavvii della radio)" | **NEW**, version unstated; shows factory units exist that rebooted. |
| #17, #324, #340 | bonmario, manuellos, S4rr4cino | 2017–2018 | baselines **05.01.13.03** / 5.1.13.3 | not 11.02 |
| #46/#84, #509, #907, #735 | polve, Syndr0m3, diman64, SB_Alfa | 2017–2023 | 06.2.0.0 / 06.02.00.00 / 06.04.00.00 | not 11.02 |
| #841 | bonmario | 2022-09-24 | 2014 Giulietta, never updated by him, shows **13.00.78.02** after a dealer repair | consistent with dealers updating units (REPORT) |

Baselines named in the thread (Giulietta unless noted): 05.01.13.03 / 5.1.13.3 (≥ 3 accounts), 06.x (several accounts, not all Giulietta), 11.x (**7 accounts across the two threads**: realdamiano [thread 111112], Strale, C.J.Stromboli, saiojitsu, Sbiellato, plus Bacicciu89 #113 and SeventyFour #315 whose version text is only "11.x"/"11"), 12.00.24.01 and 13.x (installed). This supports that 11.x was a **factory baseline for the 2016–2017 Giulietta**, consistent with the owner's reading (REPORT).

### B.2 Useful new facts about variant labels (FACT, from #324)

manuellos (Giulietta 5", 2018-10-28) reads the hidden menu (radio + browse) as **Base line 05.01.13.03, Hardware release 0.0.3.1, Firmware release 0.0.0.2**, i.e. the **same hardware and firmware release labels as the owner's unit, with a different baseline**. Consequence (INFERENCE, supported): `0.0.3.1`/`0.0.0.2` are not baseline-specific; they do not on their own identify an 11.02 package, and they do not conflict with the 05.01 → 11.02 → 12/13 lineage sharing the same hardware. This also removes "hardware release 0.0.3.1" as a discriminator between 11.02 and 12.x/13.x Giulietta units. (TPI 5214 and the "Update Manager 5.4.1"/"LIVE 5.9.6" strings are not stated by any poster.)

### B.2b The Uconnect LIVE app version is not tied to the baseline (REPORTS, ORIGINAL posts)

- #113 Bacicciu89 (2018-02-22): baseline **11.x**, LIVE **5.15.1**.
- #651 Mattia9393 (2020-03-07, Giulietta 2018, 5" no nav): "ieri si è aggiornata la versione con un aggiornamento di 5mb ed ora ho questa versione (5.21.0)"; #657 Alfacuoresportivo: 5.21.0 "non è il sw dell'apparecchio", i.e. it is the LIVE/app version, not the baseline.
- #178 Bacicciu89 (2018-08-04): "Via ota si possono aggiornare i moduli che compongono una determinata versione di Uconnect, ma la versione di Uconnect teoricamente la aggiornano in assistenza… attraverso l'utilizzo di questi file." Related: #333/#114 (the unit repeatedly asks to update Uconnect LIVE), #606 (0.2/0.4 MB OTAs for MyCar).
- Fact on the package side: 12.00.24.01 ships LIVE **5.18.2**; a unit reporting **5.21.0** therefore received an app **newer than the medium's** over the air (INFERENCE from two REPORTS).

Consequences (INFERENCE, marked): (1) "5.9.6" is a property of the owner's unit, **not necessarily the app that a factory 11.02 medium contained**; the factory app could be older than, equal to or different from 5.9.6 (other 11.x units were at 5.15.1 in 2018). (2) A pristine 11.02 medium would therefore describe the *baseline's* app, not necessarily what the unit now runs; any analysis of such a medium would answer the owner's host question only if its app version were 5.9.x. (3) Fiat's LIVE service delivers app modules to units over the phone link without a USB firmware update. That is a vendor mechanism for vendor-signed modules (signing is UNKNOWN for these OTA modules); **it is not evidence that third-party plugins can be deployed**, and it adds no deployment route for NavLink. (4) The owner's old 5.9.6 suggests the unit has not received those OTA modules (LIVE services were discontinued in 2023, Phase T searches), so it is unlikely to be updated further by OTA.

### B.3 What the thread says about the original media (the questions asked)

| Question | Answer |
|---|---|
| Original firmware filenames for 11.x | **None.** Only `VP2_CO_12.00.24.01.zip`, `VP2_CO_13.00.57.05.zip`, `VP2_CO_13.00.74.00.zip`, `VP2_CO_13.00.78.01.zip`, `VP2_CO_13.00.80.01.zip`, and `VP2_334_12.00.24.01/.04` (Pissa #159, 500X) occur. |
| Download URLs | Fiat host links for 12.00.24.01 (#8, 2017-08-07) and 13.00.57.05 (#167, 2018-08-02), both later dead (#170); several Google Drive IDs (#170, #536, #689, #880) for 12/13.x; no 11.x. Another thread (133528): Drive links to 13.00.80.01 and an "Update doc" (Otullev, 2023). |
| USB stick contents or labels | The only description: a stick is FAT32, the zip extracted to the root (#340, #738), 2–8 GB preferred; **a guide was inside the package folder** (Bacicciu89 #823). No file list of any package was ever posted. |
| Sizes / checksums | #170: CRC32 `5676BE8A`, MD5 `649E3D9B…`, SHA-1 `946027EA…` for a 13.x file (already known not to match the analysed 12.x package); #362: "≈ 350 MB" for 12.00.24.01; #227 "≈ 500 MB" for 13.x. **No 11.x size/hash.** |
| Update procedures and start/target versions | Many, all for 12.x/13.x. 11.02 → 13.00.57.05 (Sbiellato; C.J.Stromboli via "previous version"), 11.02 → 13.00.74.00 **refused** (both). **No 11.x → 12.00.24.01** report anywhere in 966 posts; 11.x → 13: Sbiellato, C.J.Stromboli, SeventyFour (the thread is now read in full; my scan matched `11.0x`, `11.x`, `versione 11`, `la 11`, but a post phrasing it some other way could have been missed). Other units: 05.01.13.03 → 13.00.57.05 (S4rr4cino), 06.02/06.04/06.2 → 12.00.24.01 (Pissa, polve, SB_Alfa), 06.02.00.00 refused 12.00.24.01, 13.x (diman64 #907, 2023-08-31). |
| Anyone retaining the original media | **No.** Nobody states they kept an old stick (the instructions file "attached to the discussion", #113/#238/#317, is the Fiat update procedure, not firmware). Related: #171–#172 (2018): a user asks how to back up before updating; Pissa answers only that "the zip of the old software" is on the link he posted and that a downgrade is unverified; **#822 (Felypetto): "Non si può tornare indietro una volta aggiornato firmware"**; #652 (Alfacuoresportivo) reinstalled 12.00.24.01 after a failed 13.x attempt ("ripristinata la versione precedente"). Reports conflict on downgrading; none concerns 11.x. |

### B.4 Leads closed or added

- "Versione 17.0…" with a MEGA archive (#911–#914, 2023-09): refers to the **6.5" unit** (thread 112304); two members warn it must not be used on the 5". **Closed: not relevant to the VP2 5".**
- Fiat's own update PDF (quoted in thread 133528 #21, 2023-10-08) points users to `download.witexedi.aftersales.fiat.com`, confirming that the host was the official distribution point (REPORT; the PDF itself not read: `UpdateDocumentationVP2.pdf`). The PDF is documentation, not firmware; reading it remains an open option.
- Alessandrosx (#843, 2022-09) says he checked "sul sito di FCA" and the latest version shown was 13.00.78.02: some official FCA page listed the current baseline (REPORT; page not identified).
- Members who held or may have held 11.x: **Sbiellato, saiojitsu, C.J.Stromboli, Strale, Bacicciu89, SeventyFour, alexdibo, realdamiano**. None has said they kept media.

### B.5 Cautions (observation vs conclusion)

- A reported completed update proves a stick worked, not which exact package it was: Sbiellato's "31.0.57.5" and C.J.Stromboli's "versione precedente" are unspecific; the 13.00.57.05 reading is Pissa's/mine, not theirs.
- Nothing connects these reports to the owner's exact variant: non-nav, LIVE, TPI 5214 are not stated in any 11.x post.
- The thread's package library (post #689) is Pissa's; the Fiat Forum mirror begins at 12.00.24.01. The thread and both mirrors agree that **the public library begins at 12.00.24.01**.

## Part C: outreach draft

See [27](27-clubalfa-outreach-draft.md): Italian text, English translation, suggested title, handling notes. **Not posted, no account, no private message, nobody contacted.** Suggested recipients if the owner chooses to mention anyone: Bacicciu89, SeventyFour, C.J.Stromboli, Sbiellato, saiojitsu, Strale, alexdibo.

## Part D: dealer / authorised-service route (public evidence only; nobody contacted, no VIN used)

| Item | Finding | Class |
|---|---|---|
| How dealers obtain radio software (US) | FCA US TSBs (NHTSA, 2016–2025) instruct dealers: DealerCONNECT › Service › Uconnect Command Center › Uconnect › More Information › Dealer software downloads; blank USB (4–32 GB); some updates need two sticks; access limited to authorised dealers ("check security access / have the Service Manager download it"); VIN search in the Service Library confirms applicability. | FACT about the **US** (public NHTSA documents) |
| Europe (Fiat/Alfa) | Public evidence: ClubAlfa/Fiat Forum posts quote the Fiat aftersales server `download.witexedi.aftersales.fiat.com` and Fiat's PDF telling workshops to download a zip from it (REPORT); the host was publicly reachable in 2017–2018 for named files and is now gone. `aftersales.fiat.com/elearn` is login-gated (Wayback captures redirect to login). A forum member says the FCA updates are published as official campaigns in E-Learn (#392, an eLearn campaign page). | REPORT + FACT (archive) |
| Appropriate role | **Aftersales / technical assistance ("Assistenza tecnica", workshop foreman or "responsabile officina") at an authorised Alfa Romeo service point, escalating to the brand's technical help line (in Italy, Alfa Romeo "Servizio Clienti" / technical support).** For Giulietta the technical line is also the one that sees "Service News". Not a salesperson. | INFERENCE |
| Information they would need | Model/year (Giulietta 2016, "Uconnect 5" senza navigatore"), displayed baseline "11.02.00.00", hardware release 0.0.3.1, firmware release 0.0.0.2, TPI 5214, LIVE 5.9.6, coverage EURO. **A VIN is normally asked for, but the owner may give it only if they choose; this research never uses or stores it.** | INFERENCE |
| Is a "historical package identification" request realistic? | **Low odds, unproven.** Public evidence shows dealers fetch *current* releases; no public evidence that a workshop keeps or can export historical media for a baseline. A dealer can plausibly say (a) the current target for the VIN (the owner-relayed Service News 007.19 lead says 13.00.65.02, unverified, docs/16) and (b) possibly the **package name**; handing over old media or a package outside the workshop tool is unlikely and would be a terms-of-service matter. Asking for the *name* and *date* of the baseline's package is the smallest, safest ask. | INFERENCE |
| Officially documented support for this route | **None found** for historical-media identification. Evidence is limited to the US dealer process above and the forum reports of the Fiat host. | gap |
| Risk | A request that reveals the owner wants old media for a custom project may simply be refused; it also shifts the unit's service record. Any dealer visit that leads to "updating" is outside this project's rules. | note |

## Part E: conclusions

1. **Authentic or potentially authentic 11.02.00.00 package?** **No.** Not even an unverified candidate.
2. **Recoverable historical download?** **No.** The Wayback index for the Fiat host contains 23 404/robots captures; no file bytes; the host has no DNS; Fiat Forum/Drive/Mega libraries begin at 12.00.24.01; the AlfaOwner thread is paywalled and was left alone.
3. **Did a Giulietta owner provide a useful new lead?** **Partly.** New: four more 11.x owners (Strale 11.00, C.J.Stromboli 11.02, Bacicciu89 "11.x", SeventyFour "11"), a direct 11 → 13 report, a second independent report of the 13.00.57.05-before-74.00 gate from an 11.02 unit, a vague "11 mi pare" memory from Bacicciu89, the fact that hardware/firmware release labels are shared with 05.01.13.03 units, and the fact that the LIVE app version (5.15.1, 5.21.0) varies independently of the baseline (B.2b). **None says they kept the original stick or archive, and none gives a filename, size or hash.** SeventyFour, C.J.Stromboli and Bacicciu89 are the best people to ask (SeventyFour's "11 → 13" and Bacicciu89's "11.x" are the two new owners who have not been asked anything).
4. **Realistic next step to obtain the original firmware?** The most promising single step is a **public question on ClubAlfa** ([27](27-clubalfa-outreach-draft.md)), because that is where the only known 11.02 owners are and no archive route remains. Odds are modest: an update stick is usually reformatted. Dealer identification of the package *name* is a weaker second option.
5. **Evidence required to establish that a candidate matches the owner's VP2 variant:** (a) a medium whose `Version.txt` shows `#CD:11.02.00.00` (or the same string in its fragment list); (b) `EcuOrder.txt` / hardware/project maps listing the unit's hardware ID and a project/carline compatible with 940/191 and non-navigation; (c) provenance: original Fiat filename, size and an independent copy from a second holder (matching bytes); (d) fragment contents showing `UConnectApp` 5.9.x and `UpdateManager` 5.4.x consistent with the owner's readings; (e) ideally a second 11.02 Giulietta unit reading the same TPI/hardware release. Without (a)+(d), nothing would be "an 11.02 package".
6. **Does any of this change whether custom plugins can run on 11.02?** **No.** The plugin-host question for 11.02/5.9.6 stays **UNKNOWN** (Phase N matrix unchanged). Phase U adds only identity-level and version-level information (labels shared with 05.01 units, more 11.x owners, a second gate report, LIVE app versions 5.15.1/5.21.0 reported on other units and an OTA module channel), none about the loader, descriptor format, contract or deployment path. 12.x facts remain 12.x facts.

## Sources (all public; dates are capture/post dates)

- Wayback CDX: `https://web.archive.org/cdx/search/cdx?url=download.witexedi.aftersales.fiat.com&matchType=domain` and `…url=aftersales.fiat.com&matchType=domain` (2026-12-17).
- ClubAlfa thread 113860, pages 1–97 (retrieved 2026-12-17; permalinks by post id above); thread 133528 pages 1–3; forum searches `"11.00"`, `"11.01"`, `"11.02"`.
- Fiat Forum downloads (Phase T): https://www.fiatforum.com/downloads/categories/uconnect-5.68/ ; Fiat Klub Polska thread (Phase T).
- NHTSA TSBs (examples): https://static.nhtsa.gov/odi/tsbs/2020/MC-10177540-9999.pdf, https://static.nhtsa.gov/odi/tsbs/2024/MC-11010779-0001.pdf (US dealer process).
- Project: docs 14, 15, 16, 25; Phase N/O/P in HANDOFF.

## Safety record

No contact with the head unit; no USB, CAN, flashing, install or execution; no third-party contact; nothing posted; no firmware or archive downloaded; no login, paywall or access control bypassed (AlfaOwner not read; eLearn not touched); IA outage respected; no proprietary file in the project; no repo or remote created; NavLink code untouched. The only artefacts outside the project are public HTML pages and a parse of them (`/home/sleep/research/vp2/forum/clubalfa_phaseU/`, ≈ 19 MB, third-party content, not for redistribution).
