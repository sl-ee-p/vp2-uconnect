# Phase O: manufacturer-supported firmware path for custom-software readiness (2026-12-17)

> **Result: NOT YET.** Service News 007.19 could **not** be obtained (it is not public in anything I could reach), so its applicability, target and procedure are **unverified**. Nothing here recommends an update. The standing rule is unchanged: no update, install, USB probe or flash without a separately approved risk and recovery assessment and a fresh owner decision.

Source classes as in [14](14-phase-H-11x-discovery.md) §0, plus **OFFICIAL** (FCA/Stellantis document read by me; **none obtained this phase**), **OWNER LEAD** (your description of Service News 007.19; unverified by me), **SECONDARY** (community post quoting something else), **ORIGINAL** (community post I read on its own page).

Method and limits: 7 web searches (public search engine); 2 requests to cinquecentisti.com (**403 Cloudflare challenge, not bypassed, nothing retrieved**); ClubAlfa public GET searches (`"13.00.65.02"`, `"service news" uconnect`) and 6 post pages. The two redirect look-ups per search were sent back-to-back (not 5 s apart); the other requests were ≥ 6 s apart. No download, no PDF, no firmware, no person contacted, no device contact. Captures (third-party; outside the project): `/home/sleep/research/vp2/forum/phaseO/` + hash manifest. Fiat Forum 455993 posts below were read from my earlier local capture (`forum/t455993.txt`).

## 1. Applicability

### 1.1 Service News 007.19 (OWNER LEAD only)
- Not found by any public search (queries on the number, title, "13.00.65.02", "6Q2"/"6Q3", Giulietta/191). No official FCA/Stellantis page or document was reachable. So I **cannot** record its exact applicability, software target, procedure, prerequisites, warnings or final checks, and I have **not** read it. What you describe (dealer reprogramming: tool identification, vehicle scan report, software acquisition, update, final checks; Giulietta (191) with options 6Q2/6Q3; target 13.00.65.02) is **OWNER LEAD, unverified**.
- **Closest public trace (SECONDARY, not shown to be from 007.19):** ClubAlfa thread 113860, **Pissa, 2019-03-16 22:37, post-1608649**, after alessandrosx (post-1608295, 2019-03-15) said he had found "l'ultima versione del SW 13.00.65.02": "Ha ragione l'amico alessandrosx. Il changelog sarebbe questo: … *Aggiornando il software alla versione 13.00.65.02 o successiva, risulteranno risolti i seguenti lamentati:* volume non funzionante/audio assente; avviso acustico sensori di parcheggio resta attivo dopo key-off; iPhone iOS 10 impossibile terminare le chiamate; sporadica disconnessione iPhone via USB; funzione DAB non selezionabile / mancato funzionamento DAB; lentezza del sistema di navigazione; disallineamento km di autonomia; blocco sporadico schermo nero; blocco sul disclaimer dopo key-on; sporadico reboot; messaggi 'Impianto audio non disponibile' / 'Park Assist non disponibile'; malfunzionamento/blocco radio; riconoscimento vocale con file WMA (carattere turco 'İ'). **L'aggiornamento con la nuova release 13.00.65.02 comprende anche gli aggiornamenti precedenti.** Il problema è trovare qualcuno che riesca a scaricare lo zip… il link diretto al witexedi FCA non funziona più." (EN, mine: the 13.00.65.02-or-later update fixes the listed complaints; it includes the previous updates; the direct Fiat witexedi link no longer works.)
  Reading (**INFERRED**, not stated): this looks like the "various faults" list of a service notice. The source document, its number, date and model list are **not named** in the post. A same-thread reply two posts earlier, sattogol (post-1608391, 2019-03-16 07:27): "non esiste questa versione: dove l'hai letta?!", shows the version was not widely known that day.
- **Fault-specific or general?** The changelog above is a **fault list** with a "or later" clause: consistent with a fault-specific service solution that is also a cumulative release. Whether 007.19 itself says so is **UNKNOWN**. 
- **Related or superseding Giulietta notices:** none found. Fiat Forum 4524816 (LordMetro, 2020-03-23) quotes a cinquecentisti.com post (#1643434; page Cloudflare-blocked to me) as mapping releases: *"13.00.77.00 for 500 Abarth, Fiat 500, Giulietta, Ypsilon and Ducato; 13.00.65.02 for 500L, MiTo and Doblò"*, and that *"13.00.77.00 at the end simply solves problems regarding the Russian language, so those with 13.00.65.02 are at place anyway"* (SECONDARY). **This conflicts with your lead** (Giulietta ↔ 13.00.65.02). Not reconciled: different documents, nav vs non-nav, or a community error are all possible. Also ClubAlfa sattogol, post-1654280, 2019-08-03: 65.02 downloadable "per alcuni modelli di auto … ma non per le nostre giulietta" (ORIGINAL; the Giulietta package was not obtainable then), and alessandrosx, post-2149037, 2024-12-28: the official Stellantis site's latest for the "uconnect 5" nav" goes no further than 13.00.65.02 (ORIGINAL claim, unverified; he does not give the page).
- **Does it say anything about 11.02.00.00?** Unknown: I have not read it. The changelog trace above says nothing about a baseline, and the "includes the previous updates" clause is not a statement that 11.02 can be updated directly.

### 1.2 Option codes 6Q2 / 6Q3
- **Not established.** No public source I found defines 6Q2/6Q3 (searches returned nothing). I will not guess a meaning, and per your rule not infer it from screen size or engineering-menu readings.
- **What could establish it (generic, unverified here):** the vehicle's build/option record keyed by VIN (a dealer parts/catalogue system or manufacturer records), and the "vehicle scan report" the notice itself reportedly requires. Original order or build documents may list option codes. Only an authorised workshop or the manufacturer can confirm which applies.
- **940 vs 191:** the package declares carline **940** (Version.txt comment; `front_cst_000E.xml` "FIAT 940 EU"; PACKAGE-confirmed) and 940 is the Giulietta's type code (REFERENCE, Wikipedia "Type 940"). **191** is the Giulietta's Fiat project code per a community post and is what you give. No document maps 191 ↔ the package's carline index; doc 09 §1 already recorded that. Package `#Carlines` are internal indices, not 940/191.
- **Non-nav / nav / DAB:** the 12.x package handles non-nav units with dummy navigation fragments (PACKAGE). Whether your unit is DAB or non-DAB is **not recorded in the project**. The changelog trace lists DAB faults; its options split is unknown. LordMetro (SECONDARY) says the installer checks the unit's hardware variant against the package list automatically. Your hardware release 0.0.3.1 is **not mapped** to any HwIdMap entry.

## 2. Upgrade-path evidence (manufacturer first, community clearly labelled)

| Path | Manufacturer evidence | Community evidence | Class |
|---|---|---|---|
| 11.02.00.00 → 12.00.24.01 | none (service note not read). Package design: version compare, no `ALLOW_DOWNGRADES` (PACKAGE) | no report (limited searches; five unrun). 06.02.00.00 → 12.00.24.01 on a Giulietta succeeded (Pissa, 2017-08-07) | **plausible, unreported** |
| 11.02.00.00 → 13.00.57.05 | none | Sbiellato: baseline 11.02.00.00 (#821, 2022-08-08), typed target "31.0.57.5" (#837, 2022-08-14; reading 13.00.57.05 **inferred**), checks OK (#839) | **REPORTED, one account; target inferred** |
| 11.02.00.00 → 13.00.65.02 | none (lead only) | no report; no VP2_CO package for Giulietta circulated (Pissa's 2020-03-14 library, #689, lists 12.00.24.01, 13.00.57.05, 13.00.74.00 only; sattogol 2019-08-03). A file named `VP2_CO_13.00.65.02.zip` is **linked** on a Fiat host in Fiat Forum 4486920 (LordMetro, 2019-06-27; "requires WiTech login", "No online source for 500L") | **no evidence of acceptance** |
| 11.02.00.00 → 13.00.74.00 | none | Sbiellato: direct 74.00 "non partiva per incompatibilità file" (#837). Community rule "74 requires 13.00.57.05" (Fiat Forum 4524816 quoting cinquecentisti; "released on ePer 22/02/2019", SECONDARY). saiojitsu: 11.02.00.00 → "rimasto alla 13.00.74.00" (#846), path undocumented | **direct refused (one account); rule is community** |
| Required intermediates | none found | "12.00.24.01 → 13.00.57.05 → 13.00.74.00" and "increments needed on some cars" (LordMetro, SECONDARY; iFixit: "older than 12.xx → 12.00.24.01") | **community sequence, not a manufacturer procedure** |

Release dating from the secondary posts is not consistent: 57.05 "on ePer 2018-07-26", 74.00 "on ePer 2019-02-22", yet 65.02 is announced in March–June 2019 and mapped to other models. The numbers are therefore **not** a single linear chain (**INFERRED**; the cinquecentisti mapping is unverified).

## 3. Custom-software readiness (confirmed vs inferred)

| Item | 12.00.24.01 | 13.00.57.05 / 65.02 / 74.00 | 13.00.78.01 (not a stepping stone in the sources) |
|---|---|---|---|
| Plugin loader, descriptor, API contract | **CONFIRMED static** (this project) | no package analysed; **INFERRED** same (API arity stable 5.18.2 → 5.21.0, doc 10 §2) | third-party plugin reported working (MiTo), not replicated here; `UConnect.Utility 5.21.0.24663` |
| Runtime | CF 3.5, v2.0.50727 (CONFIRMED) | INFERRED same | reported |
| Required assemblies / pins | `UConnect.Utility 5.18.2.21993` (Hello World matches exactly) | UNKNOWN host build | 5.21.0.24663 (pin differs) |
| AutoLauncher | present in 12.x (CONFIRMED) | not analysed; digests differ from 13.x (doc 03/14) | documented by the reference project (REPORTED) |
| Known plugin examples | factory plugins (analysed) | none | one third-party plugin (REPORTED, unreplicated) |
| Newer = better? | No. 12.00.24.01 is the **only** host I can analyse and build against. Newer 13.x hosts are less verified here. | | |

**Target that best supports the custom-software goal (for what the project can verify):** **12.00.24.01**, because host, loader, descriptor, API, assemblies and AutoLauncher are all read from the actual package and Hello World was built against exactly those references. The strongest *external* working-plugin evidence is for 13.00.78.01, but it is one third party's claim and no stepping-stone chain to it is documented. Neither is shown to be accepted by the 11.02 unit, and an update changes the plugin host that the unit has today (unknown) into one of these.

## 4. Recovery and update risk (no official information found)
- **Official:** none found. No FCA/Stellantis statement on failed or interrupted updates, rollback, restoring the original firmware, loss of settings/paired phones/apps, battery support, or dealer-equipment-only recovery was reachable. The package itself (PACKAGE): two-phase update (bootloader fragment, restart, rest), upgrade-only compare, no downgrade flag; recovery behaviour of the unit-resident installer is **UNKNOWN**.
- **Community (ORIGINAL/SECONDARY, Fiat Forum 455993):** update stuck on the "Software update" screen for hours, unit unrecoverable by battery reset (astroph, 4333626, 2018-04-27, 2014 500L); unit that reads the stick but shows nothing, replacement advised (Kevdo, 4364837/4364869, 2018-11-16); update/"error 127" loops (QuerryMa, 4812735, 2025-05-06); unit "bricked" then "working perfectly" after reinserting an update stick (DucatoRollerTeam, 4892976, 2026-08-31; earlier doc 14 note of one blank unit recovering by update stick). So a stick update has been **reported** both to fail unrecoverably and to repair a non-booting unit; **no recovery procedure is documented**, so I do not describe a normal USB update as recoverable.
- **Dealer-equipment dependence (REPORTED):** a replacement unit without PROXI alignment loses steering-wheel controls and the correct splash screen (Powellj3, 4482853, 2019-05-28); this concerns unit replacement, not the update itself. LordMetro (4486920) says dealers download radio updates from the recall section of wiTECH.
- **Settings/apps:** after a full update, the LIVE app set needed "Ripristino APPS" on some units (doc 15 §7). Effect on paired phones, presets or added `PLUG_*`: **UNKNOWN**.
- **Rollback:** community says none (Felypetto #822 and alessandrosx #835 in ClubAlfa thread 113860, 2022; all community claims); the package design has no downgrade flag. The original firmware cannot be assumed restorable.
- **Battery:** community advice is to keep ignition/engine on (LordMetro, quoted in Fiat Forum 4364800, 2018-11-16; QuerryMa 4813446, 2025-05-10, ran the engine). No official figure found.

## 5. Decision matrix

| Candidate | Giulietta applicability | Exact hardware/option applicability | Acceptance from 11.02 | Sequence | Plugin-host evidence | Recovery evidence | Confidence / risks |
|---|---|---|---|---|---|---|---|
| **12.00.24.01** | package lists carline 940; Giulietta installs reported (Pissa, ghostmarco, 2017) | not mapped to 6Q2/6Q3, DAB, hw 0.0.3.1 | **unreported** | direct (community: older than 12 goes here first) | **best: fully analysed host 5.18.2** | none official; community mixed | low-moderate; one-way |
| **13.00.57.05** | Sbiellato (Giulietta late 2016) | unknown | **one report** (target text "31.0.57.5") | 11.02 → 57.05 (one account) | not analysed; inferred | as above | low; target reading inferred |
| **13.00.65.02** | **conflicting**: your lead says Giulietta; community mapping says 500L/MiTo/Doblò | unknown; 6Q2/6Q3 unverified | **none** | unknown | not analysed | as above | **low**; package for Giulietta not shown to exist publicly |
| **13.00.74.00** | Giulietta users report it | unknown | direct refused (one account); via 57.05 per community | needs 57.05 per community | not analysed | post-update display stuck in reverse on a Boxer (vinnyware, Fiat Forum 4525421, 2020-03-27; asks about rollback) | low-moderate |
| 13.00.78.01 / 80.01 | Giulietta 2014 on 78.02 via workshop (bonmario #841) | unknown | none | after 74.00 per community | reference plugin reported on 78.01 | as above | low |

## 6. What only official records or an authorised workshop can supply
1. The full Service News 007.19 text and any later notice for VIN-specific Giulietta radios.
2. Your VIN's option list (6Q2 / 6Q3 or others) and radio part number; nav/DAB configuration.
3. The hardware variant ID that the installer matches (not your hw release 0.0.3.1 reading).
4. Whether the manufacturer-supported route for your unit is workshop reprogramming only, which release it installs today, and what it does with a 11.02.00.00 baseline.
5. The manufacturer's recovery/rollback procedure and battery-support requirement.
(No contact has been or will be made without your decision.)

## 7. Recommendation: **NOT YET**
- Applicability to your radio is unestablished (notice unread; 6Q2/6Q3 unknown; community mapping contradicts the lead).
- No manufacturer-documented sequence from 11.02.00.00; community reports are single accounts.
- No official recovery information; community reports include unrecoverable failures; no rollback.
- The update would replace the unknown 5.9.6 host rather than answer questions about it; it is one-way.
- The 11.02 → 12.x gap (five forum searches unrun) is still open.
- **Next evidence (all off-device, each needing a decision):** obtain Service News 007.19 and the option record through an authorised workshop or official channels (you or a person you choose), or run the five unrun forum searches.
