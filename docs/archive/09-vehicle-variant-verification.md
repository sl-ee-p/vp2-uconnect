# Vehicle-variant verification (Phase E, Task 1)

> **Phase M reconciliation (2026-12-17).** Four things stay separate: (a) *reported baseline*: Sbiellato wrote "Base Line 11.02.00.00" (thread 113860 #821, 2022-08-08, post-1928541); asked whether the manufacturer had installed "la 11", he answered "c'era già su, l'auto è di fine 2016" (#839, 2022-08-14, post-1929747), so "factory-installed" rests on his reply to that question; (b) *literal target-version text*: in #837 (2022-08-14 22:57, post-1929736) he typed "31.0.57.5"; "13.00.57.05" does not appear in any of his posts that I retrieved (his other posts were seen only as search snippets); reading it as `13.00.57.05` is **my INFERENCE** (suspected digit transposition), not his statement; (c) *saiojitsu* reported 11.02.00.00 (#817, 2022-08-08, post-1928510) and later "io sono rimasto alla 13.00.74.00" (#846, 2022-09-27, post-1939451); that is **not** a documented or confirmed direct update from 11.02, and no update path is given; (d) **no 11.02.00.00 → 12.00.24.01 (or other 12.x) report was retrieved. This is qualified by what was actually searched:** one exact-phrase forum search (`"11.02.00.00"`, 5 posts forum-wide), two member searches, and thread 113860 pages ≈ 82–85; **five planned searches were not run** (`"11.02"`, `"11.01"`, `"10."`, `"06.02.00.00"`, `"12.00.24.01"`) and ≈ 86 of 97 thread pages are unread, so this is absence within a limited search, not proof that no such report exists. Sbiellato's account says the update *began* loading (20–25 min) and radio/BT/USB/AUX checks followed; completion is inferred. His report that a direct 13.00.74.00 "non partiva per incompatibilità file" is one user's account, **not** a verified rule or universal upgrade sequence. The reported Giulietta is **not confirmed** to match the owner's unit (non-navigation, Uconnect LIVE, hardware release 0.0.3.1, TPI 5214 are all unstated). Firmware-update compatibility is a separate question from plugin-host compatibility: Phase L says nothing about the 5.9.6 plugin loader, runtime or API. Full texts: [15](15-clubalfa-post-transcriptions.md) §9. For this document: the §3 rows "Owner's current software 11.02.00.00 → 12.00.24.01" and "Same baseline on another Giulietta" are **qualified, not changed in substance**: one more Giulietta (Sbiellato, 5", late 2016, same baseline) is reported to have accepted a 13.x medium; the variant match to the owner's unit is still unproven and no vendor document names it.

> **Phase K update (2026-12-17).** The ClubAlfa threads were later retrieved from the **original pages** ([15](15-clubalfa-post-transcriptions.md)); the "owner-relayed" rows below are now ORIGINAL (retrieved by me), and the ledger in §6 should be read accordingly: ClubAlfa threads 111112 and 113860 are **accessed by me** (ORIGINAL, plus an ARCHIVED 2021-05-11 copy of thread 113860 page 1). The §3 row "12.00.24.01 installed on a Giulietta" now has a known starting version for the one identified installer: **06.02.00.00, not 11.02.00.00**; the 11.02.00.00 report is by a different person.

> **Phase J reconciliation (2026-12-17).** This note was written in Phase E, before the ClubAlfa threads were relayed by the owner. Its statements that ClubAlfa was "not read" mean: **I could not read it** (HTTP 403 to scripted access, then and again in Phase I; not bypassed). They do **not** mean the threads are unknown to the project. Since Phase I the project holds **owner-relayed** reports from ClubAlfa threads 111112 and 113860 (11.02.00.00 on a Giulietta 5-inch non-navigation unit, 2017-01-31; 12.00.24.01 reported, then installed by a Giulietta owner, 2017-07/08). Those are **REPORTED (owner-relayed), not verified by me**. The ledger of what I accessed myself versus what was relayed is in **§6**; the evidence is in [14](14-phase-H-11x-discovery.md) §8. Phase E text below is preserved.

Question: is `VP2_CO_12.00.24.01` demonstrably relevant to a 2016 Alfa Romeo Giulietta with a 5-inch, non-navigation VP2?
Evidence classes: **PRIMARY** = in the package itself (vendor-authored); **REFERENCE** = an encyclopedic or catalogue source;
**FORUM** = community claim; **INFERRED** = my reasoning. "Compatible" is never claimed from shared hardware alone.

## 1. What the carline numbers mean

The package comment (PRIMARY, `Version.txt`) is: *"USB SWL Medium for VP2 - full update for all Fiat (250/263/330/312E/312NG/846/636/637/955/940) variants except APAC (including preloaded apps)"*, and `#Carlines: 0;1;2;3;8;9;10;11;12;19;20` (internal indices, not names).

The package also contains front-panel and audio configuration files written by Continental, whose comments name some carlines
(PRIMARY: `40101a0/…/FrontVersionMappings/front_cst_*.xml`; audio: `…/SSW/SYSCFGCONFIG/EcNrFGA<n>*.xml`).

| Carline | Name given **inside the package** | External identification | Confidence |
|---|---|---|---|
| 250 | "Fiat 250 EU FGA Layout 11" / "NAV Layout 12" (no name) | Ducato (Type 250); a Citroën Relay owner reports a "Fiat 250 VP2" radio ([post](https://www.fiatforum.com/threads/uconnect-5-firmware-update-13-00-80-01.455993/page-2)) | FORUM/INFERRED |
| 263 | "VP2 Fiat 263 EU" (no name) | Fiat Doblò II — Wikipedia: [second generation (263)](https://en.wikipedia.org/wiki/Fiat_Doblò) | REFERENCE |
| 330 | "FIAT 330 EU w/o NAV / NAV EU" (no name) | Fiat 500L (forum + web: design code 330) | FORUM/REFERENCE |
| 312E / 312NG | "Fiat 312 ECE/APAC", "312 ECE NAV", "312 NAFTA" (no name) | Fiat 500 (2007) — parts catalogues list 312 for the 500/500C | weak REFERENCE |
| 846 | "VP2 Fiat 846 ECE/ROW/APAC", "846 ECE/ROW NAV" (no name) | Lancia Ypsilon — Wikipedia: [Type 846](https://en.wikipedia.org/wiki/Lancia_Ypsilon) | REFERENCE |
| 636 | **"VP2 FIAT 636 Doblo"**, "636 NAFTA" | Doblò (named by Continental in the package) | PRIMARY |
| 637 | **"VP2 FIAT 637 Ducato"** | Ducato (named by Continental) | PRIMARY |
| 955 | **"FIAT 955 EU FGA Layout 8 (Mito)"**, "955 EU NAV … (Mito Nav)" | Alfa Romeo MiTo (named by Continental); Wikipedia: [MiTo model code 955](https://en.wikipedia.org/wiki/Alfa_Romeo_MiTo) | PRIMARY + REFERENCE |
| **940** | **"FIAT 940 EU"** (`front_cst_000E.xml`, no name) | Alfa Romeo Giulietta — Wikipedia: [Giulietta "(Type 940)"](https://en.wikipedia.org/wiki/Alfa_Romeo_Giulietta_(2010)); parts catalogues agree | PRIMARY for existence, REFERENCE for the name |

Answer 2: **940 is the Giulietta's type code** (REFERENCE), and the package carries 940-specific resources (below). The package never writes the word "Giulietta".

Not on the package's carline comment but present in the shared system-config fragment: 331, 334, 365, 520, 3101 and Chrysler lines. Fragment
`40101a0` is shared across packages, so its presence does not make those vehicles supported by this package.

## 2. Is the package documented for the Giulietta?

- **No vendor documentation** was found that names the Giulietta for this package: the Fiat server (`download.witexedi.aftersales.fiat.com`) did not resolve, and
  the forum download requires a login. Fiat's `UpdateDocumentationVP2.pdf` (same Drive folder) was not downloaded (outside the approval).
- PRIMARY: the package lists carline 940 in its supported set and contains 940 resources.
- FORUM: the thread author reads the comment as *"This CO version is for 500, 500L, Mito, Giulietta, Ypsilon, Doblò and Ducato"* ([post 4348900](https://www.fiatforum.com/threads/uconnect-5-firmware-update-13-00-80-01.455993/)); this is an interpretation of the comment above, not independent evidence.
- FORUM: one Giulietta owner updated **05.01.13.03 → 13.00.80.01** and says the Alfa logos stayed ([post 4673150](https://www.fiatforum.com/threads/uconnect-5-firmware-update-13-00-80-01.455993/page-7)). That is a different (later) package from the same CO family, one report, project code not stated.
- FORUM (secondary, **not verified**): a web search *summary* (search-tool output, not a page I read) of ClubAlfa threads says 12.00.24.04 is 500X-specific and that 12.00.24.01 was the latest for the Giulietta at the time. ClubAlfa returned HTTP 403 to scripted access, so **I could not read those threads myself** and did not try to bypass the block. *(Phase J: the owner later read two ClubAlfa threads in a browser and relayed their content; see §6 and [14](14-phase-H-11x-discovery.md) §8. This summary line is unchanged and is not the source of those later reports.)*
- The owner's own Giulietta project code (191) is unrelated to the carline numbers above; no mapping between them was found.

## 3. Evidence for "2016 Giulietta, 5-inch, non-navigation"

| Aspect | Evidence | Class |
|---|---|---|
| 5-inch VP2 platform | package project "VP2", `MMP_MID` hardware map; the 12.x package is the 5-inch family (the 7-inch VP2R7 uses separate hardware strings) | PRIMARY/FORUM |
| Carline 940 supported | comment + `EcNrFGA940CfgCstFile.xml`/`…MapFile.xml` + `front_cst_000E.xml` | PRIMARY |
| Non-navigation | The navigation fragments `4010108` (apps) and `401010a` (support code) install `VP2_NAV` only for `HwId` `000100010102`/`…0103` and install **`VP2_NAV_DUMMY`** for a long list of `HwId-<suffix>` entries (e.g. `…0102-05280e00`). Likewise GPS (`NOT_AVAILABLE` → `DUMMY_HW`), DAB and SDARS have dummy variants. So the package is built to be applied to units without navigation. | PRIMARY |
| Which entry the owner's unit would match | Unknown: the engineering-menu "hardware release 0.0.3.1" has not been mapped to a `HwIdMap` entry, and the hardware-variant string was not provided in this phase | UNKNOWN |
| Model year 2016 | Nothing year-specific in the package (build date 2016-11-25). A Giulietta MY2016 predates the package build, which is consistent but not evidence | INFERRED |
| Owner's current software 11.02.00.00 → 12.00.24.01 | Same numbering scheme (PRIMARY: fragment versions `0x12002401`); forum users needed stepwise upgrades (REPORTED, Fiat Forum and iFixit pages I read). Whether *this unit's* resident updater accepts 12.00.24.01 is **UNKNOWN** | REPORTED / UNKNOWN |
| Same baseline on another Giulietta 5" non-nav unit *(added Phase J)* | ClubAlfa thread 111112 #1, 2017-01-31: Giulietta 1.6 JTDm-2 120 CV, Uconnect 5-inch without navigation, reports 11.02.00.00. *[Phase K: originally owner-relayed; now retrieved from the original page by me (realdamiano, a MY16 Super 1.6 JTDm-2 120 CV).]* A forum user's report, not a firmware artifact. | REPORTED (now ORIGINAL post) |
| 12.00.24.01 installed on a Giulietta *(added Phase J)* | ClubAlfa thread 113860: announced #4 (2017-07-14); installed by a Giulietta owner, #8–#10 (2017-08-07/08); more Giulietta 12.x/13.x use on page 21. *[Phase K: originally owner-relayed; now ORIGINAL. The installer (Pissa) stated 06.02.00.00 beforehand, not 11.02.00.00.]* | REPORTED (now ORIGINAL posts) |

Answer 4: there is **no direct evidence** that this package is intended for, or would be accepted by, this exact unit *(Phase J: still true; the owner-relayed Giulietta reports are indirect: they concern other units. Phase K: the installer's baseline was 06.02.00.00, not 11.02.00.00. Phase M: a same-baseline Giulietta, Sbiellato, is reported to have updated to a 13.x medium (literal "31.0.57.5", reading 13.00.57.05 INFERRED), which does not concern 12.00.24.01 and does not confirm this unit's hardware/variant match)*. There is consistent circumstantial evidence that the 940 carline and non-nav (dummy-fragment) configurations are inside its design scope.

## 4. Variant-specific components that could make the package unsuitable for the unit

Selected by hardware ID / project ID / HW module at update time (PRIMARY; shows *what* could mismatch, not that anything does):

| Fragment | Selector | Variants in the package | Risk if the unit differs |
|---|---|---|---|
| 4010102 (XIP application), 4010107, 4010109 | `HwIdMap`: 000100010102/…0103/000100040102/…0103 → `MMP_MID` | one image per set | unit hardware ID outside this set → the unit's updater would refuse (REPORTED behaviour) |
| 4010110 (PIC firmware) | same hardware IDs | `MMP_MID` for hardware IDs ending …0102; **`MMP_MID_PIC_78K` for those ending …0103** (the 13.x package adds a `_FP` variant) | wrong microcontroller image for the hardware revision |
| 4010108 / 401010a (navigation) | hardware ID + suffix | `VP2_NAV` vs `VP2_NAV_DUMMY` | wrong nav/dummy choice |
| 4011101 (GPS firmware) | module string | `SiRF-StarIII`, `SiRF-StarV`, `NOT_AVAILABLE` | module mismatch |
| 4010439 (DAB firmware) | DAB module | `403`, `404`, `406`, `NOT_AVAILABLE` | module mismatch |
| 4010541 / 4010130 (SDARS) | module | `X65H2`, `X65HA`, dummy | n/a for EU units |
| 40101a0 (system config) | `front_cst_<n>` chosen by the unit's front version | 940 → `front_cst_000E.xml` ("FIAT 940 EU") | wrong front-key map if the unit reports another front version |
| 4010132 (Diagnostic Server) | project | `MMP_MID_DIAG_FGA` and `MMP_MID_DIAG_CHR` | brand mismatch |
| 4010134 (HMI resources, ROW) / 4010141–145 / 401013e (speech) | region/language | ECE vs NAFTA vs APAC | region mismatch (package excludes APAC) |
| 40101a1 / 40101a2 (preloaded apps) | region | ECE vs NAFTA | region mismatch |

None of these matter for **static analysis** of the application host, which is how the package is being used. They would matter for any flash decision, which is out of scope and not recommended.

## 5. Direct answers

1. **Vehicles for each carline:** table §1 — only 636 (Doblò), 637 (Ducato) and 955 (MiTo) are named by the package; the others are identified from external references.
2. **Is 940 the Giulietta?** Yes (REFERENCE, Wikipedia "Type 940"); the package itself only says "FIAT 940 EU".
3. **Documented for the Giulietta, or a family?** Family level only: carline 940 is in the declared set, but no vendor document naming the Giulietta was obtainable.
4. **Evidence for a 2016 5" non-nav Giulietta:** circumstantial (§3), now supplemented by REPORTED owner-relayed ClubAlfa posts about other Giulietta 5" units; the unit's own hardware ID/front version are not mapped, and acceptance of 12.00.24.01 by this unit is UNKNOWN.
5. **Variant-specific components:** yes (§4); none can be matched to the unit without its hardware/front identifiers.

Relevance to this project: the package is *demonstrably in the Giulietta's firmware family* (carline 940 listed) but not *demonstrably the Giulietta's own software*. Its use here is as the nearest observable host/plugin generation, with the version gap treated separately in [10](10-host-version-compatibility.md).

## 6. Source-access ledger (Phase J: what I accessed myself vs what the user relayed)

| Source | Accessed by me? | How it enters this note | Class / label |
|---|---|---|---|
| `VP2_CO_12.00.24.01.zip` (SHA-256 `7790bfaa…0664c`) | Yes: static analysis of the extracted files | §§1, 3, 4 (PRIMARY) | PACKAGE / CONFIRMED (about the package only) |
| Fiat Forum thread 455993 (12 pages, stored locally) and Fiat Forum thread 480654 | Yes (scripted capture, Phase C/D) | §2 FORUM bullets | READ / REPORTED |
| Wikipedia (Type 940, 846, 955, Doblò) | Yes | §1 | READ / REFERENCE |
| ClubAlfa thread 111112 (Bluetooth; post #1, 2017-01-31) | **Phase I: no** (HTTP 403 to scripted fetches). **Phase K: yes** (original page) | §3 rows added in Phase J | *was* RELAYED; **now ORIGINAL** ([15](15-clubalfa-post-transcriptions.md)) |
| ClubAlfa thread 113860 (firmware; #4, #8–#10, page 21) | **Phase I: no** (HTTP 403; Phase E captures were bot-challenge pages). **Phase K/L: yes**, pages 1, 2, 3, 17, 18, 21, 69 and ≈ 82–85 read (ORIGINAL); ≈ 86 of 97 pages unread | §2/§3 | *was* RELAYED; **now ORIGINAL** for the posts read ([15](15-clubalfa-post-transcriptions.md)) |
| A web-search *summary* about ClubAlfa (Phase E) | Tool output only | §2 secondary bullet | not a page read; unverified |
| Engineering-menu readings (baseline 11.02.00.00 etc.) | No (owner-observed on the unit) | throughout | DEVICE / CONFIRMED (owner reading) |

Posts still needed to establish the August 2017 installer's starting baseline: [14](14-phase-H-11x-discovery.md) §9 *(Phase K: answered, 06.02.00.00; kept as a historical list)*.
