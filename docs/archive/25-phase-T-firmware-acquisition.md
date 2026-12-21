# Phase T: acquiring the original VP2 11.02.00.00 firmware (2026-12-17)

**Conclusion: (3) No usable package found.** No 11.02.00.00 (or any 10.x/11.x) VP2 package exists in any public source I could reach. No download was made and no static analysis of 11.02 was possible. Nothing from 12.x or 13.x is substituted for 11.02, and nothing here recommends updating the installed unit.

Scope: off-device, public pages only, no login/CAPTCHA/paywall bypass, no download managers, no mirrors of dubious origin. Labels as in [docs/14](14-phase-H-11x-discovery.md) §0 (CONFIRMED / REPORTED / INFERRED / UNKNOWN).

Target unit (owner readings, CONFIRMED (owner reading)): 2016 Giulietta, Continental VP2 5" non-nav; baseline 11.02.00.00, TPI 5214, EURO, hardware release 0.0.3.1, firmware release 0.0.0.2, Uconnect LIVE 5.9.6, Update Manager 5.4.1.

Note: the project memory called this unit a *spare*; this phase's brief says it is the installed daily-use car unit. Treated as the stricter case (permanent loss unacceptable). No device contact either way.

## 1. Sources searched and results

| # | Source / query | Result |
|---|---|---|
| 1 | Web search `"11.02.00.00" Uconnect VP2 firmware download` | No source for 11.02.00.00. Hits: iFixit guide, Fiat Forum thread 455993, NHTSA dealer bulletins (dealer-only DealerCONNECT route). |
| 2 | `VP2_CO_11.02.00.00 zip` | Nothing relevant (census/3GPP listings only). |
| 3 | `download.witexedi.aftersales.fiat.com VP2 Uconnect 5" firmware` | Only forum threads quoting the host; no live page. |
| 4 | `Uconnect 5" Giulietta firmware "11.02" VP2 aggiornamento versione baseline` | Nothing for 11.02. Repeats 05.01.13.03 → 13.00.80.01 Giulietta anecdote (known). |
| 5 | `"Uconnect LIVE" "5.9.6" UConnectApp Continental VP2` | No page contains 5.9.6 in this context (Apple/Mopar manuals, NHTSA TSBs, VP2RFP FCC manual with no version info). |
| 6 | Extended search: 10.x/11.x archives/mirrors | Versions found start at 12.00.24.01 and end at 13.00.80.01. |
| 7 | Fiat Forum downloads, categories `uconnect-5.68` and `uconnect.67`, entry 12.00.24.04 | 7 firmware entries, **oldest 12.00.24.01** (listed "VP2 CO Nav, VP2 334 and VP2 CO"); also 12.00.24.04, 13.00.57.05, .65.02, .74.00, .78.01, .80.01, plus "Uconnect update documentation" (How-to). The 12.00.24.04 entry (357.9 MB, 32-hex hash, algorithm unlabelled) shows **"No permission to download"** to guests; not attempted further. |
| 8 | Fiat Klub Polska thread (2018-08-23, frox) | Only 13.00.57.05 (build 2018-06-12); Fiat link `download.witexedi.aftersales.fiat.com/VP/VP2_CO_13.00.57.05.zip` plus two Google Drive IDs. States the CO medium covers 250/263/330/312E/312NG/846/636/637/955/**940** except APAC; says the Fiat link did not work from Polish IPs. No 11.x. |
| 9 | AlfaOwner thread 1184091 | **Paywalled** (307 to a pay-per-crawl gateway, HTTP 402). Not read, not bypassed. |
| 10 | Fiat host `download.witexedi.aftersales.fiat.com` (DNS only + 3 HEAD requests, plain UA) | **Does not resolve** (parent `aftersales.fiat.com` and `fiat.com` do). The historical host is gone. A guessed `VP/VP2_CO_11.02.00.00.zip` therefore could not be tested; it would have been a guess in any case. |
| 11 | Earlier phases (H, K, L, M, N, O) | ClubAlfa threads 111112 and 113860, forum-wide search for `"11.02.00.00"` (5 posts), Fiat Forum thread 455993 (12 pages), Fiat Forum `working-on-co_vp2`, GitHub reference repo, iFixit, Service News 007.19 hunt (not public). **No 11.x package in any of them.** See docs 14, 15, 16. |

Exact terms used this phase and before: `11.02.00.00`, `"11.02"`, `VP2_CO_11.02.00.00`, `5.9.6`, `Uconnect LIVE 5.9.6`, `UConnectApp`, `witexedi`, `VP2_CO`, `VP2 334`, `05.01.13.03`, `06.02.00.00`, `08.05.08.00`, `09.00.48.00`, `13.00.57.05`, `Base Line`, `baseline Giulietta 5"`.

Alternate identifiers worth keeping for anyone searching: package name pattern `VP2_CO_<NN.NN.NN.NN>.zip` (CO = the EMEA family; 334 = 500X); host path `/VP/`; internal tags `#CD:`, `#MediumType: full`, `#DATE:` in `Version.txt`; flash-loader `11.2.0.0` and "SSW SWL medium" wording; Fiat project code **191** (Giulietta, per the community, vs `940` in the package's carline list).

## 2. Dead or inaccessible URLs

| URL | State |
|---|---|
| `http://download.witexedi.aftersales.fiat.com/…` (any path) | Host does not resolve (this phase). Forum reports: dead by 2018-08-02 (docs/15), "may not work from Polish IPs" (2018). |
| Google Drive IDs `1biuMqvkKnyxK_FqXzJphs8eJdXSyHM1n` (CO) and `1__UKHsb8RKPXT9SXfZEbtAbFe-EO9O-E` (334) from the Fiat Klub Polska post | Both are **13.00.57.05**, not 11.02. Not fetched. IDs are as relayed by a subagent from a truncated page and are approximate. |
| Fiat Forum download entries | Gated for guests; the oldest is 12.00.24.01 anyway. |
| `https://www.alfaowner.com/threads/uconnect-5-firmware-update.1184091/` | Paywalled (HTTP 402); not read. |
| ClubAlfa attachments / Drive links in thread 113860 | Not downloaded (earlier phases); content is 12.x/13.x. |
| Service News 007.19 | Not public (docs/16). |

## 3. Credible leads (none is a package)

1. **Fiat/Alfa dealer channel**, the only holder of historical media (NHTSA TSBs name DealerCONNECT › Uconnect Command Center › Dealer software downloads for the US; the European equivalent is the Fiat aftersales/Witexedi tooling). Needs an owner decision and a workshop contact; I made none.
2. **ClubAlfa members**: Sbiellato (2022-08-08, 11.02.00.00 → reported 13.x), saiojitsu (11.02.00.00, ended on 13.00.74.00), realdamiano (thread 111112, 11.02.00.00 on 2017-01-31). They are *users of* 11.02 units, and an update moves away from 11.02; any of them could in principle still hold the pre-update USB stick or a copy of the old medium. **No such file has been reported.** A polite public question (owner's decision, forum account needed) is the only route.
3. **Wayback/web archives of the Fiat host or Drive folder**: not tried this phase (tooling limited to the search tool and public fetches). An 11.x file in a Wayback capture would be unusual because large zips are rarely archived.
4. A **different artefact** than the whole medium could suffice for the host question: the Uconnect LIVE 5.9.x `UConnectApp` CAB or just `UConnect.Utility.dll 5.9.x`. No public source known.

## 4. Applicability evidence (VP2_CO / EMEA / Giulietta non-nav)

Nothing connects any 11.02 package to the unit because no 11.02 package was seen. Related evidence, all about *other* versions:

- 12.00.24.01 declares carline `940` and ships 940 front-key/audio config and non-nav fragments (docs/09): **CONFIRMED about the package**, family-level only.
- Community labels 12.00.24.01/13.x "CO" as covering 500, 500L, MiTo, **Giulietta**, Ypsilon, Doblò, Ducato (Fiat Klub Polska, Fiat Forum) and excludes APAC: **REPORTED**.
- The owner's baseline 11.02.00.00 is **CONFIRMED (owner reading)** and corroborated by three ClubAlfa users on Giulietta 5" units (REPORTED); the lineage 11.x → 12.x → 13.x of the *same* product family is INFERRED from the version numbering.
- Whether an 11.02 medium is "VP2_CO" by name is UNKNOWN. Pre-12 media may have used different naming (older generation codes like "VP2 ECE" appear on a 500L, docs/14 row 2).

## 5. Provenance and confidence assessment

| Question | Answer | Confidence |
|---|---|---|
| Was an authentic 11.02.00.00 package found? | **No** | High (search breadth: ≥ 6 web queries this phase plus earlier phases; absence is not proof of non-existence) |
| Was any candidate found? | **No candidate**, not even an unverified one | High |
| Is the Fiat original host recoverable? | Not by me; DNS gone | High |
| Is any pre-12 medium publicly mirrored? | No evidence; every public library starts at 12.00.24.01 (Feb 2023 mirror by LordMetro; the 2018 curator said 04.x/06.x/05.01.13.03 were taken down) | Medium-high |
| Authenticity of existing 12.00.24.01 copy | Unproven vs Fiat's original (no Fiat hash published; Pissa's posted MD5s do not match it, docs/15) | n/a to 11.02 |

The 12.00.24.01 copy, the Fiat Forum hash `c5a447b6…` for 12.00.24.04 and the Pissa hashes all show that **no official hash list exists** for this family, so any future 11.02 candidate could only be assessed by structure (`Version.txt` `#CD:`/`#DATE`, `EcuOrder.txt`, fragment list, signature artefacts), not against a vendor hash.

## 6. Static analysis

**Not performed: no 11.02 package exists locally** (a full inventory is in HANDOFF/Phase N). The questions you listed (UConnectApp, `UConnect.Utility`/`Continental.GUI` versions, CF/CLR, loader and descriptor format, plugin directory, AutoLauncher, developer mode, USB deployment, filesystem layout) remain **UNKNOWN for 11.02/5.9.6**. What is known is 12.x-only and is *not* evidence about 5.9.6.

## 7. Comparison against the analysed 12.00.24.01 (what exists vs what is unknown for 11.02)

| Item | 12.00.24.01 (CONFIRMED about the package) | 11.02 / 5.9.6 |
|---|---|---|
| Medium identity | `#CD:12.00.24.01`, 2016-11-25, full, carline 940 listed | UNKNOWN |
| OS / CPU | Windows CE ARM (PE machine 0x01C2) | INFERRED same family |
| .NET | CF 3.5, runtime v2.0.50727, `mscorlib 3.5.0.0` | Update Manager 5.4.1 *suggests* CF 3.5 if the unit's copy matches (INFERRED, moderate) |
| Uconnect LIVE / `UConnect.Utility` | 5.18.2.22014 / 5.18.2.21993 (178 types, `PlugIn`) | LIVE 5.9.6 (owner); library version INFERRED 5.9.6.x; contents UNKNOWN |
| Plugin discovery | `PluginEnumerator`: `PLUG_*` directories, `PLUG_<name>.bin` protobuf descriptor + DLL; no signature/ID allow-list applied | UNKNOWN |
| Factory plugins | Deezer, EcoDrive, Facebook, MyCar, NavigatorManager, Reuters, TuneIn, Twitter (ID 400100 taken, 900100 host constant) | UNKNOWN (set may differ) |
| Plugins pin host library | exact `UConnect.Utility 5.18.2.21993` | UNKNOWN whether CF binds across a different version |
| AutoLauncher | `SSW_AUTOLAUNCHER.DLL/EXE`, `Autolaunch.txt` script parsing, custom-digest helper EXEs; digests differ from 13.x | UNKNOWN whether present/active, and what digest it expects |
| Developer mode | `\Applications\EnableDevelMode.bin` checked by `File.Exists`; no static caller found | UNKNOWN |
| Update mechanism | `SSW_SWLMANAGER.DLL`, `ALLOW_SELFGRADES`, `CHECK_MEDIUM_VERSION`, two-phase update, signed CABs | Unit-resident 11.02 manager UNKNOWN |
| Filesystem for plugins | `\Applications\UConnectApp\PROG`; writability and removal route UNKNOWN even on 12.x | UNKNOWN |

## 8. Answer to the primary question

*Can custom NavLink functionality be loaded on the existing 11.02 firmware without updating the head unit?*

**Not answerable from static evidence; nothing found supports "yes".**
- CONFIRMED: the 12.00.24.01 host has an open plugin loader (static).
- NOT shown: that 11.02/5.9.6 has the same loader, descriptor format, plugin contract or binding behaviour; that any deployment path (USB AutoLauncher, update medium, file write) exists, is enabled, or is safe on that firmware.
- A deployment mechanism existing in 12.x does not make an equivalent safe on 11.02. Every route that would test this (USB, storage write, engineering menu, update) touches the unit and remains **closed**.
- Off-device, the question can only be closed by obtaining an 11.02 artefact (see §3) or by direct evidence from someone who has run a custom plugin on a 5.9.x unit (none known).

## 9. What evidence would identify the correct package

- Any file tree from an 11.02 unit: `\Applications\UConnectApp\PROG` listing and versions, the `UConnect.Utility` assembly version, `\Applications` contents, `PLUG_*` presence.
- The 11.02 medium's `Version.txt`, `EcuOrder.txt` and `*.fra`/CAB list (or just their names and sizes).
- A forum member's USB-stick directory listing from before the 2022 updates.
- Dealer/Fiat service documentation naming the 11.x medium for projects 191/940 and the 5" non-nav hardware ID.
- The hardware ID/front version behind "hardware release 0.0.3.1" and TPI 5214 (the project could not map them to `HwIdMap`/`PrjctMap`).

## 10. Safety record

No contact with the head unit; no USB, CAN, flashing, install or execution; no proprietary file copied into the project; no 12.x/13.x file downloaded or opened this phase; no login or paywall bypassed (AlfaOwner 402 and the Fiat Forum download gate left alone). Network use: web searches, public page reads, and DNS/HEAD checks of the Fiat host (3 HEAD requests, none reached a server). One attempt to send the owner's email in a User-Agent header was blocked by the harness and redone with a plain UA; nothing personal was sent externally.

Repository note: a git repository was created on the owner's explicit instruction after the Phase T brief said not to (the later instruction wins); commit `973b931`.

## 11. Final conclusion

**3. No usable package found.** No candidate, verified or otherwise, for the 11.02.00.00 medium. The decision to pursue a dealer, community or archive route belongs to the owner. The project goal on the existing firmware stays **unproven**; the standing recommendation for the unit is unchanged: no update, no probe, no install.
