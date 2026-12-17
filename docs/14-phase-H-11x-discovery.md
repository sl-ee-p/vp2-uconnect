# Phase H: public-source discovery for the 11.02 / Uconnect LIVE 5.9.6 host (2026-12-17)

> **PHASE M RECONCILIATION (2026-12-17, later): see [15](15-clubalfa-post-transcriptions.md) §9.** Four things stay separate: (a) *reported baseline*: Sbiellato wrote "Base Line 11.02.00.00" (thread 113860 #821, 2022-08-08, post-1928541); asked whether the manufacturer had installed "la 11", he answered "c'era già su, l'auto è di fine 2016" (#839, 2022-08-14, post-1929747), so "factory-installed" rests on his reply to that question; (b) *literal target-version text*: in #837 (2022-08-14 22:57, post-1929736) he typed "31.0.57.5"; "13.00.57.05" does not appear in any of his posts that I retrieved (his other posts were seen only as search snippets); reading it as `13.00.57.05` is **my INFERENCE** (suspected digit transposition), not his statement; (c) *saiojitsu* reported 11.02.00.00 (#817, 2022-08-08, post-1928510) and later "io sono rimasto alla 13.00.74.00" (#846, 2022-09-27, post-1939451); that is **not** a documented or confirmed direct update from 11.02, and no update path is given; (d) **no 11.02.00.00 → 12.00.24.01 (or other 12.x) report was retrieved. This is qualified by what was actually searched:** one exact-phrase forum search (`"11.02.00.00"`, 5 posts forum-wide), two member searches, and thread 113860 pages ≈ 82–85; **five planned searches were not run** (`"11.02"`, `"11.01"`, `"10."`, `"06.02.00.00"`, `"12.00.24.01"`) and ≈ 86 of 97 thread pages are unread, so this is absence within a limited search, not proof that no such report exists. Sbiellato's account says the update *began* loading (20–25 min) and radio/BT/USB/AUX checks followed; completion is inferred. His report that a direct 13.00.74.00 "non partiva per incompatibilità file" is one user's account, **not** a verified rule or universal upgrade sequence. The reported Giulietta is **not confirmed** to match the owner's unit (non-navigation, Uconnect LIVE, hardware release 0.0.3.1, TPI 5214 are all unstated). Firmware-update compatibility is a separate question from plugin-host compatibility: Phase L says nothing about the 5.9.6 plugin loader, runtime or API. Full texts: [15](15-clubalfa-post-transcriptions.md) §9. Statements below that "no upgrade sequence from 11.02.00.00 … is established" (§8 row 17, §8.4 row "11.02 → 12.00.24.01 transition") remain true **for 12.00.24.01**; §8.4 now carries a Phase M row for the 13.x reports. Everything below is preserved as written in its phase.

> **PHASE K UPDATE (2026-12-17, later): the ClubAlfa posts were retrieved from the original pages; see [15](15-clubalfa-post-transcriptions.md).** Rows 12–16 in §8 below are no longer merely owner-relayed: they are now **ORIGINAL** (retrieved by me), with corrections. Key results: (1) the installer in thread 113860 #8/#10 is the user **Pissa**, whose own posts give **`06.02.00.00`** (2017-02-23, and in context 2017-05-20) before installing 12.00.24.01 on 2017-08-07, **not 11.02.00.00**; (2) the 11.02.00.00 report (thread 111112 #1) is by **realdamiano**, a **different person**, who reported nothing further; (3) so the §8 row 17 chronology "11.02 → 12.00.24.01" is **a chronology of different units, not a documented upgrade**; (4) the §9 "posts still needed" list is **answered** in doc 15 (the decisive posts were Pissa's own MY14-thread posts, which §9 did not name). The owner's relay was accurate on dates and content; the engine detail "1.6 JTDm-2 120 CV" is from realdamiano's own intro post (thread 111110), not the thread-B postbit.

> **CORRECTION (Phase I, 2026-12-17, later the same day): the Phase H conclusion "no credible 11.x / 11.02 evidence exists" was wrong as a statement about the public record.** It was true only of what my scripted tools could reach: ClubAlfa returns HTTP 403 to scripted access (re-confirmed in Phase I), so those threads were invisible to me. The owner then read two ClubAlfa threads in a browser and found **REPORTED 11.02.00.00 evidence for a Giulietta 5-inch non-navigation unit and Giulietta reports of 12.00.24.01** (see **§8**). The statements below that "no 10.x/11.x baseline was found", "your reading is the first 11.x I could find" (§2 row 2), "No credible 11.x" (§4 "none found" regarding a *package* remains true) and the §7 hint that ClubAlfa was the likeliest place are kept as originally written; read them together with §8. What remains true: **no 11.x *package/artifact* is publicly available** that I know of.

Scope: discovery and assessment only. **Nothing was downloaded** (web pages read only), nothing installed, no device contact. Labels: CONFIRMED (primary artifact or direct reading), REPORTED (forum/maintainer/third-party claim), INFERRED, UNKNOWN.
Labels are kept distinct throughout: **baseline** `11.02.00.00` (platform release number), **Uconnect LIVE / UConnectApp** `5.9.6` (application), **Update Manager** `5.4.1` (a separate application), **`UConnect.Utility`** (a library shipped *inside each application*).

## 0. Evidence labels and source classes (Phase J; canonical legend, also summarised in HANDOFF and doc 09 §6)

Every fact in this project carries (a) a **label** and (b) a **source class**. Rows 1–11 and §§1–7 predate the source-class tags; their classes are listed here.

| Source class | What it is | Label used | Where in this note |
|---|---|---|---|
| **DEVICE** — user-observed head-unit information | The owner's engineering-menu readings of the unit: baseline 11.02.00.00, Uconnect LIVE 5.9.6, Update Manager 5.4.1, TPI 5214, coverage EURO, hardware release 0.0.3.1, firmware release 0.0.0.2, flash loader 11.2.0.0 | **CONFIRMED (owner reading)**: a reading, not independently checked by me | §5, §8.4 |
| **RELAYED** — forum reports relayed by the user | ClubAlfa threads 111112 and 113860, read by the owner in a browser; **my scripted fetches got HTTP 403** | **REPORTED (owner-relayed)**: not verified by me; no verbatim text held | rows 12–16, §8 |
| **READ** — pages I accessed myself | Fiat Forum captures (stored locally, 12 pages), iFixit guide, GitHub repo/issues, Fiat Forum threads 525237/512458/526887, Wikipedia, TomTom pages | **REPORTED** (forum/maintainer/third party) or **REFERENCE** (encyclopedic/catalogue) | rows 1–10 |
| **PACKAGE** — directly inspected firmware-package evidence | The 12.00.24.01 package (SHA-256 `7790bfaa…0664c`), static analysis only | **CONFIRMED**, but only about the *package*, never about the unit | §1, §8.3, row 11 |
| Reasoning | — | **INFERRED** (supported, not established) / **UNKNOWN** (no evidence) | throughout |

Version labels stay distinct: **baseline** `11.02.00.00` (platform medium version) ≠ **Uconnect LIVE / UConnectApp** `5.9.6` ≠ **Update Manager** `5.4.1` ≠ **`UConnect.Utility`** (per-application library) ≠ **SWL manager** (`SSW_SWLMANAGER.DLL`, the OS-level installer). Version strings are written in the forum's own form: `11.02.00.00`, `12.00.24.01`, `05.01.13.03`, `08.05.08.00` (flysurfer2) and `8.5.8.0` (yavanya92) are two different reports, `09.00.48.00`.

## 1. Which component is the 5.4.1 `UConnect.Utility`? (answered from local evidence)

**CONFIRMED (12.00.24.01 package, CAB `UpdateManager.CAB`, `_setup.xml`):** `AppName "SDKApp UpdateManager"`, `InstallDir \Applications\UpdateManager\PROG`. In that directory sit `UpdateManager.exe 5.4.1.28425`, `UpdateManager.ver`, `protobuf-net.dll 2.0.0.668`, language resource folders **and its own private copy `UConnect.Utility.dll 5.4.1.28415`**.
The 5.18.2 host (`\Applications\UConnectApp\PROG`) carries a **different, separate** copy, `UConnect.Utility 5.18.2.21993`, next to `UConnectApp.exe 5.18.2.22014`.

Consequences:
- The 5.4.1 assembly is **Update Manager's private copy**, not a shared library and not "an older version of the plugin host's library". It says **nothing** about the `UConnect.Utility` that the unit's Uconnect LIVE 5.9.6 uses. The Phase E wording "that older shared library has no plugin contract" ([10](10-host-version-compatibility.md) §2.2) was misleading and is corrected there. The absence of `PlugIn` in it is expected (Update Manager is not a plugin host), so it is **not** evidence that plugins were absent in the 5.4–5.9 era.
- **INFERRED (pattern, two data points):** each app's `UConnect.Utility` carries the app's own major.minor.patch (app `5.18.2.22014` ↔ library `5.18.2.21993`; Update Manager `5.4.1.28425` ↔ library `5.4.1.28415`). If that holds, the unit's Uconnect LIVE 5.9.6 would ship a `UConnect.Utility 5.9.6.x`. Then a plugin pinning `UConnect.Utility 5.18.2.21993` **would not match the host's library version** (UNKNOWN how CF binds that; see [12](12-build-environment.md) §9). This raises the version-pin risk from "possible" to "likely unless CF tolerates it".
- What Update Manager 5.4.1 *does* support: **INFERRED (moderate)** that the platform at baseline 11.02 offers CF 3.5 and `Continental.GUI` (those libraries are in the OS fragment's GAC, not in the Update Manager folder, and Update Manager references them), *if* the unit's Update Manager is the same build as the one in the 12.x package (version-equal only).

## 2. Evidence found (all public pages were only read)

| # | Source (URL, date) | What it actually establishes | Class |
|---|---|---|---|
| 1 | Fiat Forum thread "Uconnect 5" firmware update", https://www.fiatforum.com/threads/uconnect-5-firmware-update-13-00-80-01.455993/ — captured locally (12 pages, posts 2017-12 to 2025-09) | The only public firmware library: post 4348916, LordMetro, **2018-07-30**: mirror starts at **12.00.24.01** (then 12.00.24.04, 13.00.57.05); "I do not have the 01.XX, 04.XX, 06.XX firmwares… the Fiat server… taken them down". **No 10.x or 11.x package is mentioned anywhere in the thread.** Same post: "Co Variants include the 500L, 500, Mito, Giulietta, Ypsilon, Doblò and Ducato" (an interpretation by the poster, not vendor documentation). | REPORTED |
| 2 | same thread, baselines reported by users: **05.01.13.03** on a Giulietta (Ron123456789, 2023-03-03, post 4673150); **08.05.08.00** on a 2015 500X (flysurfer2, 2023-03-03); **09.00.48.00** on a 2016 500L, "FIAT 330 VP2 ECE w/o RVC SW: 09.00.48.00 HW: F.EU.D8.V28" (alclot, 2021-08-24; peter806 earlier) | Pre-12 baselines exist in the field and the numbering runs …05.01, 08.05, 09.00… so **11.02.00.00 is a plausible intermediate** (INFERRED). **No report of any 10.x or 11.x baseline was found** — the owner's 11.02.00.00 is, in the public record I could reach, a first. *[Phase J: SUPERSEDED. ClubAlfa was 403 to my tools; the owner has since relayed a REPORTED 11.02.00.00 on another Giulietta 5" non-nav unit (2017-01-31), see §8.]* | REPORTED / INFERRED |
| 3 | Same post 4673150 (Giulietta, 2023-03-03): "updated from 05.01.13.03 all the way up to 13.00.80.01 on my alfa Romeo Giulietta… Alfa logos still there" | One Giulietta owner reports a full-update chain to 13.00.80.01 succeeding. Single anecdote; project code and nav/non-nav not stated. | REPORTED |
| 4 | iFixit guide "How to Upgrade the Fiat 500 Uconnect 5-Inch Firmware", https://www.ifixit.com/Guide/How+to+Upgrade+the+Fiat+500+Uconnect+5-Inch+Firmware/141498 , author "Tom" (community, not iFixit staff), last updated **2022-07-17** | Verbatim: "If you get a not compatible error… upgrade to 12.00.24.01 followed by 13.00.57.05 before finally upgrading to 13.00.74.00"; "Any verion older than 12.xx.xx.x uplifting to 12.00.24.1 should get you there"; "for the UK and Europe UCONNECT 5” only". Mentions no 8.x–11.x number, no carline, no Giulietta. | REPORTED (third party) |
| 5 | Fiat Forum "Fiat 500x Uconnect 5" Head unit update", https://www.fiatforum.com/threads/fiat-500x-uconnect-5-head-unit-update.525237/ (2026-08-04…10-08) | 2016 500X (Type 334) on **8.5.8.0** asks whether to jump to 13.00.65.02 or go via 12.00.x; **no answer** (pointer to thread #1); the OP decided not to update. | REPORTED |
| 6 | Fiat Forum "5" uconnect app missing after update to 13.00.65.02", https://www.fiatforum.com/threads/5-uconnect-app-missing-after-update-to-13-00-65-02.512458 (Buko, 2024-11-04; 0 replies) | A 500X lost the "Uconnect" entry in the Apps menu after 13.00.65.02. One report, no cause, no version numbers for the LIVE app. Shows only that the LIVE entry is firmware-managed. | REPORTED |
| 7 | Fiat Forum post 4719035 (kutija, 2023-12-19) 2018 Doblò: "Update manager 9.1.0 is installed but it doesn´t work, i can not start Uconnect Live… Error code P001" | **Update Manager 9.1.0 exists on a later unit**, so Update Manager versions differ by platform generation; also a data point that the owner's `5.4.1` is an older-generation label. Not a Giulietta. | REPORTED |
| 8 | Reference repo https://github.com/moppeeer/enhance-uconnect-5 (README, issues; commits 3, latest **2026-10-19** `71313886…`, AGPL-3.0) | Tested only on "the maintainer's Alfa Romeo MiTo with the inspected VP2 13.00.78.01"; "other vehicles and firmware variants are untested". Only issue (#1, boyje, 2026-11-26) asks about **newer** firmware "e.g. 23.00.69"; no failure reports, no version below 13.00.78.01 mentioned. (The README fetch was partly summarised by the tool; the local clone, read in earlier phases, agrees.) | REPORTED (maintainer) |
| 9 | TomTom pages https://www.tomtom.com/en_gb/in-dash-navigation/uconnect-radio-nav ; 2016 MiTo Uconnect 5" Radio LIVE manual (aroc-uk.com PDF index) | Existence of "Uconnect 5" Radio LIVE" in 2016 with LIVE services; **"11.815" there is a TomTom *navigation-software* version, unrelated to the VP2 baseline `11.02`** (do not confuse). No Giulietta, no 5.9.6. | REFERENCE |
| 10 | Forum thread https://www.fiatforum.com/threads/working-on-co_vp2.480654/ (2020-05…2022-01, captured locally) | A poster cites a ClubAlfa thread (https://forum.clubalfa.it/threads/uconnect-5-aggiornamento-software-firmware.113860/, "734 posts, 74 pages" on 2020-05-24) as the Italian counterpart of the firmware thread; also a Giulietta 2014 stuck-boot report. | REPORTED |
| 11 | The 12.00.24.01 package (own static analysis; `Version.txt`, `EcuOrder.txt`) | `#CD:12.00.24.01`, `#DATE:2016-11-25`, `#MediumType: full`, carlines list includes `940`; `EcuOrder.txt` has `ALLOW_SELFGRADES`, `CHECK_MEDIUM_VERSION` with **no minimum-baseline value visible**. Nothing in it names a required prior baseline. | CONFIRMED |

Searches that returned nothing relevant (public web search, 2026-12-17): "11.02.00.00", "Uconnect LIVE 5.9.6", "VP2 11.0x/10.0x" packages, Giulietta VP2 baseline lists. **No public page contains the strings "5.9.6" or "11.02.00.00" in a Uconnect context** (as far as the search tool could reach). The Fiat aftersales server was unreachable in Phase E and the ClubAlfa pages are behind a Cloudflare challenge: the locally stored `forum/clubalfa/*.html` are challenge pages ("Just a moment…"), **not** thread content. I did not bypass the block.

## 3. Carline 940 evidence (strongest first)

1. **CONFIRMED (package, primary):** `VP2_CO_12.00.24.01` lists carline `940` in its declared set and ships 940-specific resources (`front_cst_000E.xml` "FIAT 940 EU"; `EcNrFGA940*`); built to handle non-nav units. See [09](09-vehicle-variant-verification.md).
2. **REPORTED:** one Giulietta owner updated from 05.01.13.03 to 13.00.80.01 (Fiat Forum post 4673150, 2023-03-03).
3. **REPORTED:** the library's curator labels the "CO" variants as including the Giulietta (post 4348916, 2018-07-30). Interpretation, not vendor documentation.
4. Nothing links **11.02** or **5.9.6** to any package, and nothing public documents the 11.x series at all.

## 4. Candidate 11.x package

**None found.** No 11.x (or 10.x) package, mirror, listing, or description is publicly visible in the sources reachable. So there is **no download to request** on this front. The only reachable ≤ 11.x-adjacent artifact would be the already-known Fiat `UpdateDocumentationVP2.pdf` (documentation, not firmware; still **not approved**).

## 5. Comparison table: 12.x / 5.18.2 (reference) vs the unit (11.02 / 5.9.6)

| Item | 12.00.24.01 (5.18.2) | Unit 11.02 / 5.9.6 | Status of the unit |
|---|---|---|---|
| App named "Uconnect LIVE" at 5.9.6 present | n/a (5.18.2) | present (owner reading of the engineering menu) | **CONFIRMED (owner reading only)** |
| Plugin loader presence + discovery (`PLUG_*`, `*app.dll`) | CONFIRMED (`PluginEnumerator`) | no source | **UNKNOWN** |
| Descriptor format (protobuf `PLUG_*.bin`, keys 0–12, 101/102) | CONFIRMED (8/8 byte-for-byte) | no source | **UNKNOWN** |
| Plugin base class / contract (`PlugIn`, 12 abstract members, `CommunicationEventArgs`) | CONFIRMED | no source; the 5.4.1 assembly is Update Manager's, not evidence | **UNKNOWN** |
| `UConnect.Utility` version/types | 5.18.2.21993 (178 types incl. `PlugIn`) | INFERRED `5.9.6.x` (version-pattern of two apps); contents unknown | **INFERRED (version), UNKNOWN (contents)** |
| .NET Compact Framework | 3.5 (`mscorlib 3.5.0.0`, runtime v2.0.50727) | via Update Manager 5.4.1 references, if its build equals the package's | **INFERRED (moderate)** |
| Assembly binding / version policy | no host version check found; **plugins pin the exact host-library version** (CONFIRMED 8/8 factory plugins) | whether CF accepts a pin that differs from the loaded 5.9.x library | **UNKNOWN** |
| Plugin ID handling | catalogue filter built but never called (CONFIRMED static) | | **UNKNOWN** |
| AutoLauncher (`SSW_AUTOLAUNCHER`, `Autolaunch.txt`, custom-digest helper EXEs) | present, helper digests differ from 13.x (CONFIRMED) | | **UNKNOWN** (no report either way) |
| Lifecycle / exception handling (load, `GetTypes`, `Init` wrapped; "The app will not be active") | CONFIRMED for load/Init only | | **UNKNOWN** |
| Writable `\Applications\UConnectApp\PROG`; removal/recovery | install via signed CAB (12.x); no supported removal | | **UNKNOWN** |
| Update-package acceptance of an 11.02 baseline | `ALLOW_SELFGRADES`, `CHECK_MEDIUM_VERSION` (no value) | forum: older-than-12 units "should" go to 12.00.24.01 first (iFixit, REPORTED); one Giulietta did 05.01.13.03 → 13.00.80.01 (REPORTED); *Phase M: another Giulietta reported 11.02.00.00 → a 13.x medium (literal "31.0.57.5"; reading 13.00.57.05 INFERRED), none for 12.x* | **REPORTED, not verified** |

Nothing in the right-hand column is filled from the 12.x behaviour.

## 6. What this changes

- The Phase E inference "no plugin contract in 5.4.1 ⇒ unknown when it appeared" stands, but for a different reason: the assembly is **not part of the plugin host**; the 5.9.6 host's library is simply unseen.
- Version-pin risk raised (§1). A plugin intended for the unit would have to be built against the unit's **own** `UConnect.Utility`, which does not exist in the project.
- A full update to 12.00.24.01 would install the 5.18.2 host **only if the unit accepted the package, which is UNKNOWN** (§8.3). That is **outside the rules** (no flashing without a separate explicit decision; docs 00/07). Recorded as a fact about options, not a recommendation: evidence that the unit would accept the package is REPORTED/indirect only; recovery is undocumented ([07](07-risk-and-recovery.md)).
- **Windows `csc` (optional task):** no Windows compiler, Wine or dotnet is present in this environment (checked in Phases E/F); a C# 2.0 cross-build is **not practical here** without installing something, which this phase forbids. Unchanged.

## 7. Next most valuable investigation *(Phase H text; carried out by the owner in Phase I, results in §8; exact remaining posts in §9)*

**The Italian ClubAlfa thread** `forum.clubalfa.it/threads/uconnect-5-aggiornamento-software-firmware.113860/` (cited 2020-05-24 as 734 posts / 74 pages; Italian Alfa owners, so the Giulietta's own baselines are likeliest to appear there). It is Cloudflare-protected against scripted access; it can only be read by the owner in a normal browser, searching it for `11.02`, `11.01`, `10.`, `5.9`, "baseline" and Giulietta posts, and pasting the relevant posts (exact text + post dates) into the session. Needs no download and no device contact. Second: Fiat's `UpdateDocumentationVP2.pdf` (a download; needs separate approval).

## 8. Phase I: owner-supplied ClubAlfa evidence and the 11.x → 12.x transition (2026-12-17)

### 8.1 Provenance and verification status (read first)

Both ClubAlfa threads were found and read **by the owner in a browser** and relayed to me. **I could not re-read them:** scripted fetches of all of `…/problema-bluetooth-uconnect-5.111112/`, `…/u-connect-5-aggiornamento-software-firmware.113860/`, `/page-2` and `/page-21` returned a plain **HTTP 403 Forbidden** (no challenge page; nothing retrieved; no retry, no workaround). So the rows below are **REPORTED, owner-relayed, not independently verified by me**, and carry only what the owner stated (no quotes beyond that). Exact post text should be pasted into the project when the owner is able to (§8.5).

### 8.2 Evidence table (new rows; the Phase H rows in §2 stand, but see the correction banner)

| # | Source (owner-relayed) | What it establishes | Class |
|---|---|---|---|
| 12 | https://forum.clubalfa.it/threads/problema-bluetooth-uconnect-5.111112/ , opening post #1, **2017-01-31**. Author profile: Alfa Giulietta 1.6 JTDm-2 120 CV. Text describes a Uconnect **5-inch, no navigation** and reports software **"11.02.00.00"** | **A Giulietta 5-inch non-nav unit reporting baseline 11.02.00.00 in January 2017** — the same baseline string as the owner's unit, on the same vehicle/unit class, 2 months after the 12.00.24.01 build date (2016-11-25). The topic is a Bluetooth problem (a thread about a defect, no update claimed). | **REPORTED** |
| 13 | https://forum.clubalfa.it/threads/u-connect-5-aggiornamento-software-firmware.113860/ , opening discussion **2017-05-23** | Thread exists from May 2017 as the Italian firmware-update thread. | **REPORTED** |
| 14 | same thread, post **#4, 2017-07-14**: availability of **12.00.24.01** reported | 12.00.24.01 was in circulation among Italian users by July 2017. | **REPORTED** |
| 15 | same thread, posts **#8–#10, 2017-08-07/08**: installation by a **Giulietta owner**, who asserts compatibility with the Giulietta | A Giulietta owner reports installing 12.00.24.01 and says it works on the Giulietta. Starting baseline of that unit: **not established** by what was relayed. *[Phase K: the installer, Pissa, had stated 06.02.00.00.]* | **REPORTED** (now ORIGINAL) |
| 16 | same thread, **page 21**: further Giulietta reports of 12.x and 13.x use | Giulietta use of 12.x and 13.x reported more than once; dates and details not relayed. | **REPORTED** |
| 17 | (reasoning over 12–16) 11.02.00.00 (Jan 2017) → 12.00.24.01 available (Jul 2017) → installed on a Giulietta (Aug 2017) | **A chronological progression only.** No upgrade sequence from 11.02.00.00 to 12.00.24.01 on any identified unit is established: the opening-post author of the Bluetooth thread is not stated to be the owner who installed 12.00.24.01, and the starting baseline of the August installer is unknown. | **INFERRED** |

Together with Phase H row 3 (a Giulietta owner updating 05.01.13.03 → 13.00.80.01, REPORTED) the public record now contains **three Giulietta-related baseline/update data points** (05.01.13.03; 11.02.00.00; 12.00.24.01 installed), none of them verified first-hand by me. *[Phase K/L: the ClubAlfa data points are now ORIGINAL posts I retrieved, still forum reports; the installer's start was 06.02.00.00; Phase L added Giulietta 11.02.00.00 → 13.x reports, §8.4.]*

### 8.3 What the 12.00.24.01 package's own update metadata says about upgrading from an 11.x baseline

Inspected (read-only, no execution): `Version.txt`, `version.p.txt`, `AUTO/EcuOrder.txt`, `Dir.inf`, `INFO/scripts_MID.xml`, `INFO/userCfg_MID.xml`, all 90 per-fragment `DlScript.txt`, `HwIdMap.txt`/`PrjctMap.txt` of every fragment, and the **strings** (ASCII + UTF-16) of `SSW_SWLMANAGER.DLL` (sha256 `a8edb11a13fc4795…`, 452,096 B, PE32 **ARM**, Windows CE 6.00) and `SSW_SWLMEDIADETECTOR.DLL` (`7e461ba377e49155…`). Strings were read, not disassembled (ARM code; no disassembler here), so **only what strings support is stated**.

**CONFIRMED (in the package):**
- `Version.txt` (sha256 `4c578492…`): `#CD:12.00.24.01`, `#DATE:2016-11-25`, `#Project: VP2`, `#Steckbrief: VP2-FGA`, `#MediumType: full`, `#Carlines: 0;1;2;3;8;9;10;11;12;19;20` (comment names 940), **`#SysIntVersion: 2.0.0.0`**, 42 fragment lines all `FragmentVersion 0x12002401`. `version.p.txt` differs from it **only** by one appended line `#SigHash: A7C16EFB04D11335FC2EA7D68D34382A494E188F`; both are signed (`version.txt.sig`, `version.p.txt.sig`). There is **no "minimum baseline", "from version" or "compatible with" field** in either.
- `EcuOrder.txt` (sha256 `2467ecb0…`) lists, in order: `ALLOW_SELFGRADES`, `CHECK_MEDIUM_VERSION`, fragments 4010104, 4010101, 4010110, 4010541, 4010439, **401010d** (named "UDLR and BOOTLOADER" in `userCfg_MID.xml`), **`RESTART_SYSTEM`**, then 4011101, 4010109, 4010117, 4010102, 4010107, 4010132, 4010134, 4010108, 401010a, 4010141–45, 401013e, 4010130, 401010b, 40101a0–a2, 4010140, `FINISHED_DOWNLOAD`. It does **not** list **`ALLOW_DOWNGRADES`**, though the manager knows that command.
- The per-fragment `DlScript.txt` files contain only `BOOTMODE_SWL`, `INSTALL_FRAGMENT <id> <size> <path>` and `FINISHED_ECU` (90 each/68): **no version logic in the scripts.** `scripts_MID.xml` / `userCfg_MID.xml` are generator inputs (fragment lists, no gating terms found).
- `SSW_SWLMANAGER.DLL` strings show the gates the installer implements (this is the **12.x manager**; the unit's own 11.02 manager is unseen): 
  - **Medium-version decision:** "Decide installation on medium version", "Installed medium version is %x.%x.%x.%x" vs "Proposed medium version is %x.%x.%x.%x", `dlsCompareMediumVersions`, `dlsMediumVersionInstallationDecision`, and the outcomes "valid upgrade", "Gleich Grade" (equal), "Downgrade", "SWL: Invalid downgrade attempt", "dlsInstallationDecision - downgrade allowed" (only when `ALLOW_DOWNGRADES`), "selfgrade" (only when `ALLOW_SELFGRADES`), plus "patch" variants.
  - **Per-fragment version check:** `dlsValidateVersions` ("Installed Fragment Version" vs "Proposed", "seems like this fragment does now currently exist"), `dlsCompareFragVersions`.
  - **Hardware gate:** `dlshReadHwVersion`, with the `HwIdMap.txt` entries (4 hardware IDs `0001000x0102/0103`, many `HwId-<suffix>` variants for NAV/SDARS/DIAG).
  - **Project/carline gate:** `PrjctMap.txt` (project IDs → `VP2`), "couldn't read carline id", `#Carlines`.
  - **Version-file validation:** `dlsValidateVersionFile`, "Version.txt not valid", signature of `version.txt`/`version.p.txt`, `dlcrValidateProductiveVersionFile`.
  - **Signature/key gate:** `dlcrValidateAndCopyPubKeyFromMediumToFlash` (public key on the medium is validated against an internal key and copied to flash); detector: "Validation failed, wrong signature / wrong checksum / wrong version", "Header Version check failed", "Header validity check failed".
  - **Platform-compatibility gates:** "**Bootloader and Kernel are incompatible!**", shared-memory (SHM) version checks ("Incompatible SHM version: found %d, wanted %d", conversion routines), "Download Structure Version - %d, expected %d", and `#SysIntVersion` stored into the version register (`dlsFindSysIntVersionString`, `ERG_MMP1_SWL_VERSION_INFO`).
  - Loader-level: `dlloReadLoaderSwVers`/`HwVers`, `dlloVersionHandling - Image needs to be updated / Skipping installation` (the flash loader, owner's "11.2.0.0", is version-checked).

**What can be inferred about an 11.x → 12.00.24.01 upgrade (INFERRED, from the 12.x manager's design; it assumes the 11.02 unit's resident manager behaves alike):**
1. The medium-level gate is a numeric comparison of the installed medium version (very likely the "baseline" the engineering menu shows, e.g. `11.02.00.00`; INFERRED because the formats match, `%x.%x.%x.%x`) against the proposed `12.00.24.01`. `12.00.24.01 > 11.02.00.00`, and `ALLOW_DOWNGRADES` is absent, so this package is designed to **install over an older baseline and to refuse to go back** (consistent with the forum's "no downgrades"; REPORTED). **This describes the 12.x manager's design. It is not a claim that an 11.02 unit accepts 12.00.24.01; the unit's own resident manager has not been seen.**
2. Per-fragment comparison happens as well; a fragment absent on the unit is handled ("does not currently exist"), so a missing/new fragment is not obviously fatal.
3. The update is **two-phase with a reboot in the middle** (`401010d` bootloader/loader before `RESTART_SYSTEM`, the rest afterwards). An interruption after the first phase leaves a mixed state; recovery behaviour is not documented ([07](07-risk-and-recovery.md)).

**What this does NOT show (explicitly):** the absence of a "minimum baseline" field in `EcuOrder.txt`/`Version.txt` does **not** prove that 11.02 can be upgraded; it only shows no *such declarative* gate exists in those files. **Compatibility gates that remain UNKNOWN:**
- The unit-resident **11.02 manager's** own logic (the 12.x manager's strings are not evidence for what the 11.02 one does when it reads a 12.x medium; the *installed* manager performs the check first).
- Mapping of the unit's **hardware ID** ("hardware release 0.0.3.1" is not a `HwIdMap` entry), **project ID** (`PrjctMap`), **front version** (`front_cst_<n>`) and **carline** to this package.
- The **`SysIntVersion` / "Download Structure Version" / SHM version** relation between 11.02 and 12.00.24.01 (whether 11.02's value is accepted).
- **Bootloader/kernel compatibility** between the installed 11.02 loader (owner: flash loader 11.2.0.0) and the new 401010d image.
- **Signature/key** acceptance: the package signatures verify only against the unit's internal key; the package's authenticity vs Fiat's original is unproven.
- Any **"patch"** semantics, and whether an intermediate version (e.g. 12.00.x or 13.00.x first, as the iFixit guide suggests after a "not compatible" error) is needed.
Reports (owner-relayed) that Giulietta owners installed 12.00.24.01 are the only direct hint, and they do not state the starting baseline.

### 8.4 Evidence-gap table: the unit (11.02 / 5.9.6) vs the 12.00.24.01 reference

| Aspect | Unit (11.02 / 5.9.6) | 12.00.24.01 reference | Class for the unit |
|---|---|---|---|
| Baseline and firmware version | 11.02.00.00, firmware release 0.0.0.2, flash loader 11.2.0.0 (owner readings); 11.02.00.00 also reported on another Giulietta 5" non-nav unit, 2017-01-31 | `#CD:12.00.24.01`, 2016-11-25, fragments 0x12002401 | **CONFIRMED** (owner reading) + **REPORTED** (ClubAlfa, owner-relayed) |
| Giulietta / carline 940 applicability | 940 listed in the package, 940 resources, non-nav dummy fragments; Giulietta owners report installing 12.00.24.01 (Aug 2017) and 12.x/13.x use (p.21); starting baselines not given | package declares 940 (CONFIRMED in file) | package side **CONFIRMED**; owner reports **REPORTED**; *this unit's* acceptance **UNKNOWN** (hw/project/front IDs unmapped) |
| 11.02 → 12.00.24.01 transition | chronology 11.02 (Jan 2017) → 12.00.24.01 (Jul–Aug 2017); **no report of this transition retrieved** (Phase K: installer was 06.02.00.00; Phase L: none found) | package designed as upgrade (version compare; no `ALLOW_DOWNGRADES`) | progression **INFERRED** (chronology of different units); acceptance **plausible, unreported, unverified**; installed-manager gates **UNKNOWN** |
| *(Phase M)* 11.02.00.00 → 13.x reports | Sbiellato: "Base Line 11.02.00.00" (#821, 2022-08-08) → update to "31.0.57.5" (#837, 2022-08-14; reading 13.00.57.05 **INFERRED**), post-checks OK (#839); direct 13.00.74.00 not started, "incompatibilità file" (#837). saiojitsu: 11.02.00.00 (#817) → "rimasto alla 13.00.74.00" (#846), path unstated | media version gates exist on at least some units (one user's account; not a verified or universal sequence) | **REPORTED** (ORIGINAL posts, other units; variant match to the owner's unit not confirmed: non-nav/LIVE/hardware release/TPI unstated) |
| *(Phase M)* Plugin-host relevance of the above | none: firmware-media acceptance only | | **UNKNOWN** for every host item above; Phase L adds nothing |
| Plugin host version (Uconnect LIVE) | 5.9.6 (owner reading) | 5.18.2.22014 | version label **CONFIRMED (reading)**; plugin host presence/contract **UNKNOWN** |
| `UConnect.Utility` version | likely 5.9.6.x (pattern across two apps) | 5.18.2.21993 (plugins pin it) | **INFERRED** (version), **UNKNOWN** (contents) |
| .NET Compact Framework | 3.5 if the unit's Update Manager 5.4.1 equals the package's | 3.5.0.0, v2.0.50727 | **INFERRED** (moderate) |
| Plugin loader and descriptor (`PLUG_*`, `*app.dll`, protobuf `.bin`) | no source | present, 8/8 descriptors reproduced | **UNKNOWN** |
| AutoLauncher (`Autolaunch.txt`, custom-digest EXEs) | no source | present; helper digests differ from 13.x | **UNKNOWN** |
| Recovery / rollback | no source; downgrade refused by 12.x design; resident manager unknown | two-phase update, no documented removal/rollback; one forum user (REPORTED) had a blank unit recover on inserting the update stick | **UNKNOWN** (partial **REPORTED**) |

Nothing here assumes the 11.02 system has the 12.x architecture.

### 8.5 Next evidence to seek (single most valuable source) *[Phase I text, SUPERSEDED: carried out in Phases K/L; the current next-evidence list is in the last bullet block below and is identical in [13](13-next-steps.md) "Phase M status" and HANDOFF "Next action"]*

**The text of the two ClubAlfa threads, pasted in by the owner (they are readable in a browser, not by script):** specifically from thread 113860 posts #1, #4, #8–#10 and the page-21 Giulietta posts, plus the opening post and replies of thread 111112, copied verbatim with post numbers, dates and any version strings. What it can close: (a) the **starting baseline** of the Giulietta who installed 12.00.24.01 in Aug 2017 (is it 11.02.00.00?) — the one missing link for the 11.02 → 12.00.24.01 transition; (b) what **Uconnect LIVE / apps** looked like on the unit before/after (the only public hint about the 5.9.6 → 5.18.2 change); (c) **where the 2017 package came from** and whether links/names to **earlier (11.x) media** were posted. No download is involved. If (c) reveals an 11.x package, it will be reported with provenance and **no download will be made without explicit approval**.

## 9. Forum posts still needed to establish the August 2017 installer's starting baseline (Phase J)

> **Phase K: answered**, and not as hoped. See [15](15-clubalfa-post-transcriptions.md) §3.2 and §7: the installer's stated version was 06.02.00.00. The list below is kept as the Phase J record.

Goal: find out which baseline the Giulietta owner who installed 12.00.24.01 in August 2017 started from (thread 113860, posts #8–#10, 2017-08-07/08), and whether that is 11.02.00.00. All items are **owner-read, copy verbatim** (Italian as written), with **post number, exact date/time and username**. None needs a download.

| Pri. | Thread / post | Date | Why it is needed | Extract |
|---|---|---|---|---|
| **1** | 113860 **#8** | 2017-08-07 | The installer's own report | username; version **before** the update (any "prima avevo…", "versione attuale", a screenshot caption); car (year, "5 pollici", with/without nav); where the file came from; any error; result; Bluetooth/LIVE outcome |
| **1** | 113860 **#9, #10** | 2017-08-07/08 | Follow-ups; basis of the compatibility assertion | who wrote each; any start/end versions; whether the compatibility claim rests on the installer's own unit |
| **1** | **Every other post by the installer's username** in 113860 (all pages, incl. before #8 and page 21) and in 111112 | any | A baseline is often stated earlier or later than the install post | each post's number/date and any version, hardware or "Uconnect LIVE" string |
| **1** | 111112 **#1** | 2017-01-31 | Source of the 11.02.00.00 report | **username**; exact wording of the version line; whether a second screen (hardware release, TPI, Uconnect LIVE) is given; replies that suggest updating |
| 2 | 111112, all posts by that author, and their posts in 113860 | any | Test whether the 111112 author **is** the installer (would close the 11.02 → 12.00.24.01 link) | usernames compared; any post saying they updated and the resulting version |
| 2 | 113860 **#5–#7** | 2017-07-14 → 2017-08-07 | Questions and answers between the 12.00.24.01 announcement and the install; may ask or state prior versions | username, text, versions |
| 2 | 113860 **#4** | 2017-07-14 | Who announced 12.00.24.01, from which source, and whether older (11.x) media or versions were mentioned | username; link text (do **not** open links); any "versione precedente" |
| 3 | 113860 **#1–#3** | 2017-05-23 → | Which versions were circulating before 12.00.24.01 | version list, source |
| 3 | 113860 **page 21** Giulietta posts | dates as shown | Further Giulietta reports of 12.x/13.x; starting baselines; LIVE-app behaviour afterwards | username, date, start/end versions, "Uconnect LIVE" notes |

**Decisive outcome (Phase J wording; Phase M: not met for 12.x):** a post in which the installer (or another identifiable Giulietta owner) states **11.02.00.00 immediately before installing 12.00.24.01 and a successful result**. *Phase L found the nearest equivalent for a 13.x medium (Sbiellato), which does not satisfy this outcome.* That would upgrade the 11.02 → 12.00.24.01 link from INFERRED to **REPORTED** for that unit (still not CONFIRMED, and still not evidence about the unit's own acceptance, hardware ID or recovery).

No firmware, PDF or other artifact is to be downloaded to answer this; any link found is to be reported as text only.

## 10. Current next evidence (Phase M.1; same list as [13](13-next-steps.md) "Phase M status" and HANDOFF "Next action")

All off-device, public-source only, each needing a fresh go-ahead; none recommends or implies an update, install, USB probe or flash.
1. The five unrun forum searches: `"11.02"`, `"11.01"`, `"10."`, `"06.02.00.00"`, `"12.00.24.01"` (≈ 2 requests each; `"10."` may not be indexed). Until run, the absence of an 11.02 → 12.x report is **absence within a limited search**.
2. Optionally a bounded read of thread 113860 pages ≈ 4–16, 19–20, 22–25 (≈ 20 requests). A whole-thread pass is not worth it.
3. The owner may search ClubAlfa in a browser. Optional: `UpdateDocumentationVP2.pdf` (documentation only), Windows `csc` cross-build.
4. The plugin-host question (5.9.6 loader, `UConnect.Utility`, AutoLauncher, storage, recovery) is **not answerable from forum posts** and stays UNKNOWN; firmware-update acceptance is a separate question.
