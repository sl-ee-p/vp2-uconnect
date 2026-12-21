# Phase W: update media and procedure for VP2_CO_12.00.24.01 (2026-12-17)

> **PHASE Z NOTE (2026-12-17): see [32](32-successful-12.00.24.01-upgrade-report.md).** This checklist was used: stick prepared on TC1 (FAT32, label `VP2UPDATE`, 456/456 hashes and 49 signatures verified on the remounted stick) and the update completed. U1–U4/U9–U12 stay documented as they were; the owner accepted the risk, and U4 (confirmation screen) was **not reported**. The text below is historical.

> **PHASE X CORRECTIONS (2026-12-17): see [31](31-phase-X-final-static-compatibility-audit.md) §4.** Corrected below: (1) DAB/SDARS are *conditional* (zero-record dummy for modules reported as `NOT_AVAILABLE`), only the PIC image is always written; (2) U4 upgraded: a confirmation is **expected** (this medium has no `no_user_input.txt`/`NO_USER_INPUT`) but not guaranteed on the resident 11.02 updater; (3) cancel/abort paths are designed in the 12.x manager but unverified before Start; (4) "fa tutto da solo" (#45) is not evidence of auto-start and "USB 2.0" was unsourced; (5) the three kinds of restart are separated; (6) displayed-version format; (7) settings to note include AF ON / REG AUTO / Diversity OFF; (8) new unresolved items U9–U12.

**Status of this document.** This is a *preparation* document. It does **not** reverse the verdict of [29](29-final-upgrade-readiness-decision.md) (**NO-GO**); nothing here was run on, inserted into or sent to the head unit, no USB stick was written, no package was downloaded, the original archive was not modified, nobody was contacted, NavLink was not touched. Every instruction below is the **owner's action**, labelled with where it comes from. Items I could not source are marked **UNRESOLVED**. I have not invented a recovery procedure.

Target unit (owner readings): 2016 Giulietta, VP2 5" non-nav, Bluetooth, no DAB, CD slot; baseline 11.02.00.00; TPI 5214; EURO; hardware release 0.0.3.1; firmware release 0.0.0.2; Uconnect LIVE 5.9.6; Update Manager 5.4.1; likely option 6Q2 (not confirmed).

Source labels: **PKG** = read in the verified archive (CONFIRMED about the package only); **FIAT-DOC** = Fiat Service News 55.02.15 as attached to ClubAlfa #8 (see §2); **OWNER-REPORT** = forum member report; **INFERRED**; **UNKNOWN**.

## 1. What the 12.00.24.01 package says (Part 1)

Archive: `/home/sleep/research/vp2/dl/pkg_CO_12.00.24.01/VP2_CO_12.00.24.01.zip`, 375,253,450 bytes, SHA-256 `7790bfaaf135322dd2821b795f00875fef7fd53b22b1f99d7c3d626acf40664c` (re-verified today by the new script, §3).

**The package contains no instructions at all.** It has 456 files and 212 folders (529,220,029 bytes unpacked): 167 `.sig`, 117 `.txt`, 115 `.16`, 48 `.FRG` fragments, 3 `.DER` keys, 2 `.xml`, `Dir.inf`, `DONTINDX.MSA`. **There is no PDF, README or human-readable procedure** (searched by extension over the zip listing). The "detailed instructions" members refer to are an external attachment, not part of the zip (see §2). The questions you listed therefore split into what the machine-readable files define and what they do not:

| Topic | What the 12.00.24.01 package defines (PKG) | Not defined by the package |
|---|---|---|
| USB format / capacity | Total payload 529,220,029 bytes (≈ 505 MiB); largest single file 95,583,756 bytes, so no FAT32 4 GiB file-size problem; path lengths are short. | Format, minimum capacity, partition scheme: **not stated**. |
| Directory / file layout | Zip root = medium root, no wrapper folder: `AUTO/<fragment-id>/…` (27 fragment folders), `INFO/` (2 xml), `Version.txt`, `version.txt.sig`, `version.p.txt`(+`.sig`), `Dir.inf`+`dir.inf.sig`, `DONTINDX.MSA`, `SWL_PUBKEY.DER`(+`.der.sig`), `FGA_public_KEY.DER`(+`.SIG`), `Sprint_Public_Key.DER`(+`.SIG`). Every fragment `.FRG` has a 128-byte `.sig` sibling. | Whether the unit requires an *empty* stick: not stated (the tool treats any extra file as a failure, conservatively). |
| Update detection | The package declares itself an "SWL medium": `Version.txt` (+ RSA-1024 signature, verified today) and `Dir.inf`. The manager shipped *inside* this package logs "Device is a SWL medium", "Validation failed, wrong checksum / wrong signature / wrong version". | How the **unit's resident 11.02 updater** detects it: **UNKNOWN** (the strings are from the 12.x manager that the update itself installs). |
| Version acceptance | `EcuOrder.txt`: `ALLOW_SELFGRADES`, `CHECK_MEDIUM_VERSION`, **no `ALLOW_DOWNGRADES`**; `Version.txt`: `#CD:12.00.24.01`, `#MediumType: full`, `#SysIntVersion:2.0.0.0`. The 12.x manager logs "Installed medium version %x.%x.%x.%x / Proposed medium version …" and classifies the result "valid upgrade / selfgrade / downgrade / invalid patch downgrade". | The **minimum accepted installed version**: no field exists. Whether the resident 11.02 manager accepts this medium: **UNKNOWN** (no 11.02 → 12.00.24.01 report; one "11.x" → 12.00.24.01 report, doc 29 §2). |
| Hardware / project gates | Fragments are chosen by `HwIdMap.txt` (hardware IDs `000100010102`, `…0103`, `000100040102`, `…0103` → `MMP_MID`) and `PrjctMap.txt` (82 project IDs → `VP2`), plus per-fragment variants (PIC, DAB, GPS, nav/dummy). The 12.x manager also logs "Bootloader and Kernel are incompatible!". | Your hardware ID / project ID / front version: **not mapped** (UNRESOLVED, doc 29 §1.2). |
| Power requirements | None stated. | **Not stated**; see §2 for the Fiat document (ignition RUN/MAR) and reports. |
| Progress screens, duration | `Version.txt` carries no UI text. (The progress UI belongs to the resident manager; the 12.x manager shipped here has `PowerDown/PowerUp` strings and a "recovery screen" state in the media detector, meaning unknown.) | Screens/duration: **not stated**; see §2/§4. |
| Completion / restart | **Install order (PKG, `EcuOrder.txt` + `INFO/userCfg_MID.xml` names):** (1) `ALLOW_SELFGRADES`, `CHECK_MEDIUM_VERSION`; **phase 1:** `4010104` EBOOT → `4010101` bootloader (backup fragment) → `4010110` PIC firmware → `4010541` SDARS firmware → `4010439` DAB firmware → `401010d` secure bootloader; then `RESTART_SYSTEM`; **phase 2:** `4011101` GPS → `4010109` DSP → `4010117` DSP data → `4010102` NK/XIP application → `4010107` TFAT1 → `4010132` diagnostic server → `4010134` HMI resources → `4010108`/`401010a` nav apps/support → `4010141…145` speech → `401013e` → `4010130` → `401010b` TSW → `40101a0` system configuration → `40101a1`/`40101a2` preloaded apps → `4010140` PostSwlExecution (SystemConfiguratorInit); `FINISHED_DOWNLOAD`. | Whether the unit restarts by itself afterwards: not in the package (owner reports differ, §4). |
| Error handling / retry | None in the package. | See §2 (Fiat document, other generation) and §4. |
| Restore Apps | `40101a1` installs the ECE preloaded apps (`PreloadedApps.zip`). | The user-side "Ripristino APPS" step is not in the package (OWNER-REPORT, §4). |

**Why the order matters for risk (INFERRED from PKG):** phase 1 rewrites the boot chain (EBOOT, both bootloader copies, secure bootloader) and the **PIC firmware** (always written; one of two images chosen by the unit's hardware ID) *before* the single `RESTART_SYSTEM`. The DAB and SDARS firmware fragments in this phase are **conditional**: a real DAB image is flashed to a separate module only if the unit reports module ID `403`/`404`/`406`; for `NOT_AVAILABLE` the package supplies a zero-record dummy (276 bytes, `FINISHED_FRAGMENT` only). Your unit has no DAB, so the dummy is expected, but that depends on the module value your unit reports, which is **UNKNOWN** (doc 31 §1). An interruption in phase 1 is the part for which no recovery information exists (doc 29 §3).

## 2. The documents that are used for this update (Parts 1 and 2)

### 2.1 "aggiornamento-vp2.pdf": the instructions attached to ClubAlfa #8

Pissa's post #8 (2017-08-07), which introduced `VP2_CO_12.00.24.01.zip`, says "In allegato trovate anche le istruzioni dettagliate per l'aggiornamento". That attachment is publicly linked (`https://forum.clubalfa.it/attachments/aggiornamento-vp2-pdf.145486/`). I fetched it once (plain GET, HTTP 200, no login, outside the project): `~/research/vp2/docs_fiat/aggiornamento-vp2.pdf`, 413,126 bytes, SHA-256 `a3cc714942d77ad1c5db5463feb47586a6e63ce744d378e352ab3979f4ddd095`, 11 pages, created 2016-06-09 (doPDF).

**It is not a 12.00.24.01 document and not a Giulietta document.** It is Fiat **Service News 55.02.15** for the **Fiat 500L (330) with VP2/VP2-Nav**, updating **to 06.03.01** (download name `VP2_sw_06.03.01.zip`, "circa 500 MB"), printed 2015-09-18. Pissa notes that his own 12.00.24.01 install differed only in that the unit did not restart by itself (he switched it on manually after 5 minutes). So the instructions the community used for 12.00.24.01 are a **different, older generation's** procedure for another car. I use it below only as the **generic VP2 procedure of the same vendor**, tagged FIAT-DOC.

### 2.2 Service News 007.19 (13.00.65.02): could not be read

`https://lab-aftersales.fiat.com/elearn_testreda/250002649.pdf` answered **HTTP 503 "Service Unavailable"** on two plain requests 20 s apart (an outage, not a login; not retried further); the Wayback Machine has no capture of that file (its CDX shows only unrelated `elearn_testreda` images/zips); a web search found no public copy. **So the split "common VP2 procedure vs specific to 13.00.65.02" cannot be made from the primary document.** Consequently nothing from 007.19 appears in this checklist, and no 13.x-specific instruction is presented as a 12.x one. If you can obtain the PDF yourself, put it in `~/research/vp2/docs_fiat/` and I can add a column; the checklist below does not depend on it.

### 2.3 Procedure facts by source

`G` = generic VP2 step that appears in FIAT-DOC 55.02.15; `R12` = reported by owners installing 12.00.24.01 in 2017–early 2018 (ClubAlfa #n); `—` = not found.

| Topic | FIAT-DOC 55.02.15 (06.03.01, 500L) | 12.00.24.01 owner reports | Status for 12.00.24.01 |
|---|---|---|---|
| Check version first | Hold RADIO+MEDIA+BROWSE/ENTER > 5 s (units ≥ 06.00.23) → Engineering Mode → General → "Base line". Check VIN campaigns before programming. | R12: same key combo (#89); on 06.2.0.0 units it did **not** open (#43, #45) | G, matches your already-working reading |
| USB stick | PC with Windows; stick ≥ 2 GB, **FAT32**; a stick used before **must be re-formatted**; put in only the unzipped files; label it. | R12/R13: small sticks (2–8 GB), "slow" FAT32 format works better (#649, #715); big sticks stall (#431–#459, #673); error 140 fixed by another stick (#90–#92) | G + reports |
| Download size | ≈ 500 MB (that package) | ≈ 350 MB zip (#362) / ≈ 500 MB (#227) | this package: 375 MB zip, 529 MB unpacked |
| Power state | Key to **MAR (RUN)**; engine not required; **never** key to PARK/OFF during the procedure. | R12: MAR for the whole time (#54); lights/DRL off and a maintainer/charger (#57, #70); some did it while driving (#66, #68); a flat battery caused a failed run on 13.x (#480) | G + reports; the "engine on or off" question is reported both ways |
| Insertion timing | Wait for the radio's start-up (~20 s), then insert the stick under the climate controls. | R12: insert **after** the radio is on; with the stick already in at power-up "nulla" (#54) | G + report |
| Update detection / confirmation | After a few seconds the audio mutes; for software > 01.09.10 a screen shows **installed** and **new** version; "if the stick's version is later, select **Start**". If it does not start within ≈ 15 s: remove, reformat FAT32, recopy, reinsert, or use another stick. | R12/R13: a confirmation prompt exists on 13.x (#340 "vuoi eseguire l'aggiornamento… sì", #909 "NO"); (#45 "fa tutto da solo" is ambiguous and is **not** evidence of an auto-start) | **Confirmation expected, not guaranteed (Phase X):** the 12.x manager asks for user input unless the medium has `no_user_input.txt` or `NO_USER_INPUT` (this one has neither), but the **resident 11.02** updater and your unit's screen are unobserved; treat **insertion as potentially the point of no return** |
| Progress | A progress bar; several radio shut-downs and internal restarts; some temporary screens. | R12: bar, "3/4 silent reboots" (#89), 26 min (#140), 20–25 (#54), 30–40 (#49, #57, #61), "30 minuti" on screen (#59) | G + reports |
| Duration | 30–40 min | 20–40 min | consistent |
| Do-nots | Do **not** switch off, **not** cut power, **not** remove the stick; key stays on MAR. | same | G |
| Completion (three different restarts: mid-update restarts, the end-of-update restart, and what 12.x owners saw afterwards; do not conflate them) | A final screen (Fig. 12); **only then** remove the stick; the radio then restarts itself several times and is available after ≈ 3–4 min; the key must stay on MAR ("ogni interruzione dell'alimentazione può provocare il danneggiamento irreparabile"). | 12.x: after "remove device" the unit **did not restart by itself**; owners waited 5–10 min and switched it on manually (#8, #25); a black display after the last restart was cured by RADIO+MEDIA+BROWSE/ENTER (#140) | G + reports; the manual power-on is not in the Fiat document |
| Failure screen | If an error screen appears instead of the final one: remove the stick, key **OFF 3 min**, key MAR, reinsert, **repeat**; if it recurs, wipe the stick, unzip again, recopy, repeat from the start of the cycle. | R12/R13: same advice (Pissa #649/#708): reformat, smaller stick, retry | G + reports (**a retry instruction, not a recovery procedure**) |
| After the update | Verify the new "Base line" in Engineering Mode; power-cycle to leave it. | R12: LIVE missing → Settings → **"Ripristino APPS"** (1–2 min, key on MAR) for units with an APPS button (#28, #30, #111, #117); stations and Bluetooth pairings lost, other basic settings kept (#61); LIVE then offers its own updates (#72, #151: 5.18.x → 5.21.0 after OTA) | reports only |

## 3. Offline verification (Part 3)

Script: `tools/vp2_media_check.py` (stdlib Python; run with `python3 -I`; **read-only**: it never writes to the archive or to a directory/stick it inspects, never downloads, never extracts the zip to disk, never touches a device). Manifest: `data/usb-manifest-VP2_CO_12.00.24.01.json` (456 file paths with size, SHA-256 and CRC32; 212 folders; archive identity; required root files). The manifest holds **paths and hashes only**, no proprietary content (the project already held a per-file manifest of the same kind; the new one is identical for all 456 paths).

| Command | Does |
|---|---|
| `build --archive ZIP --out MANIFEST [--compare-old OLD]` | Checks archive size/SHA-256 against the constants, CRC-tests and hashes every entry from inside the zip, checks the 11 required root files, writes the manifest, cross-checks the older manifest. |
| `check-archive --archive ZIP --manifest MANIFEST` | Re-verifies the archive and every entry hash. |
| `check-tree --root DIR --manifest MANIFEST [--signatures]` | For an extracted copy **or a mounted stick (read-only)**: missing files, **extra files/folders** (including Windows/macOS/Android junk: `System Volume Information`, `$RECYCLE.BIN`, `.Trashes`, `._*`, `Thumbs.db`, `desktop.ini`, `DCIM`…), size/hash mismatch, wrapper-folder error, case-collision, FAT32 path/char/size limits, required root files; optional OpenSSL check of `Version.txt` + 48 fragment signatures against `SWL_PUBKEY.DER`. |
| `selftest` | Eight positive/negative cases on a synthetic archive. |

Results today (all on the existing archive; nothing downloaded or modified):

| Check | Result |
|---|---|
| `selftest` | 8/8 (clean tree passes; extra file, modified file, missing file, `System Volume Information`, wrapper folder, `._` file all fail as they should). |
| `build` | Archive 375,253,450 B and SHA-256 `7790bfaa…0664c` match; CRC of all 456 entries OK; 11/11 required root files; identical to the older project manifest (456/456). |
| `check-archive` | 5/5 OK, 456/456 hashes. |
| `check-tree` on the extracted working copy (`/home/sleep/research/vp2/dl/x12`) with `--signatures` | no missing, no extra files/folders, 456/456 hashes, 529,220,029 bytes; **49 signed items verify** (Version.txt + 48 FRG) against `SWL_PUBKEY.DER`. |
| Archive file after the checks | size and SHA-256 unchanged; mtime unchanged (2026-12-16). |

**What this proves and does not.** It proves the archive is the file recorded in this project, internally intact and signature-consistent, and gives you an objective pass/fail for *a prepared stick*. It does **not** prove the file is what Fiat distributed (no Fiat hash exists; Pissa's posted MD5 does not match), and it cannot check anything about the head unit.

### 3.1 Intended USB contents

Volume root, FAT32, **empty before copying**; copy the **contents** of the zip, preserving folder structure (no wrapper folder):

```
/AUTO/            27 fragment folders (4010101 … 4011101) + EcuOrder.txt(+.sig) + CRC.16
/INFO/            scripts_MID.xml, userCfg_MID.xml
/Dir.inf  /dir.inf.sig  /DONTINDX.MSA
/Version.txt  /version.txt.sig  /version.p.txt  /version.p.txt.sig
/SWL_PUBKEY.DER  /SWL_PUBKEY.der.sig   /FGA_public_KEY.DER(.SIG)   /Sprint_Public_Key.DER(.SIG)
```
Totals to match: 456 files, 212 folders, 529,220,029 bytes. Check the stick with `check-tree` **after** ejecting and re-mounting it (the script only reads; mount read-only where your OS allows, on Windows point `--root` at the stick's drive letter). Any "extra", "missing" or "modified" line is a stop. The script was exercised on Linux only.

## 4. Checklist (Part 4)

### Unresolved critical conditions (none can be closed off-device)

| # | Condition | Why it matters | State |
|---|---|---|---|
| U1 | Your hardware ID / project ID / front version vs `HwIdMap`, `PrjctMap`, `front_cst` | A mismatch means a wrong PIC/boot image or a refusal; phase 1 rewrites the boot chain | **UNRESOLVED** (needs on-device identifiers or a workshop tool) |
| U2 | Any documented recovery after an interrupted or failed update | Daily-use car; "permanent loss is unacceptable" | **UNRESOLVED**; none exists in public sources (doc 29 §3) |
| U3 | 11.02.00.00 → 12.00.24.01 accepted by the resident updater | Only an adjacent "11.x" report | **UNRESOLVED** |
| U4 | Whether a version screen/Start button precedes any write on your unit | If absent, **inserting the stick starts the update** | **Confirmation expected from the medium's flags (Phase X), not verified on the resident 11.02 updater** |
| U5 | No 12.00.24.01 procedure exists; the document used is 06.03.01/500L; 007.19 unreadable | Steps are generic, not validated for this package | **UNRESOLVED** |
| U6 | Authenticity vs Fiat's server file | Internally signed, origin unproven | open (accepted risk) |
| U7 | Option 6Q2 | One owner (#937) labels a MY2016 Bose Giulietta "5\" Radio VP2 (6Q2)", which fits yours but does not confirm your car | open (informational) |
| U8 | Benefit: custom plugins are unproven on any unit | The update's purpose is unverified | open |
| U9 | Your hardware ID (plain and suffix-qualified) and project ID vs `HwIdMap`/`PrjctMap` (4 + 248 hardware IDs, 82 project IDs) | Selects PIC image, nav/dummy, diag, region content | **UNRESOLVED** (doc 31 §2) |
| U10 | Whether your unit reports the DAB module as `NOT_AVAILABLE` | Decides dummy vs a real DAB flash | **UNRESOLVED** (doc 31 §1.2) |
| U11 | Your carline index vs `#Carlines:0;1;2;3;8;9;10;11;12;19;20` (940 is named only in prose) | The manager checks it | **UNRESOLVED** |
| U12 | What the updater does when an ID matches nothing ("no valid match found", "frg not supported") | Skip, mark unsupported, or abort | **UNRESOLVED** (not traced) |

### A. Before preparing the USB

1. Write down, in your own words, that you are overriding the **NO-GO** of doc 29 and accepting U1–U4 (this checklist does not do that for you).
2. Photograph or write the current Engineering Mode "General" screen (baseline, TPI, hardware release, firmware release, flash loader, LIVE/Update Manager versions). Compare each with the values at the top of this document; **if any differs, stop and re-assess** (§4 table).
3. Check the VIN for open campaigns/service actions via an official channel *only if you choose*; FIAT-DOC says to do so before programming.
4. Note down radio presets, Bluetooth pairings and settings (including **AF ON, REG AUTO, Diversity OFF**): stations and pairings are reported lost and base settings kept (#61), but the update reinitialises the system configuration (`SystemConfiguratorInit`), so re-check everything afterwards.
5. Choose a **small, new or freshly zeroed stick, 2–8 GB** (FIAT-DOC ≥ 2 GB FAT32; reports: large sticks stall, though one 13.x owner reports success with a 32 GB USB 3 stick, #340). Not a stick holding music.
6. Format it **FAT32 with the "quick format" box unticked** (reports #649, #715; FIAT-DOC: re-format every reused stick).
7. Extract the original zip **straight to the stick root** with a tool that preserves names; no wrapper folder.
8. Eject; re-mount **read-only**; run `python3 -I tools/vp2_media_check.py check-tree --root <mount> --manifest data/usb-manifest-VP2_CO_12.00.24.01.json --signatures`. Required: `0 FAIL`. Do not proceed with any warning you do not understand.
9. Re-run `check-archive` on the original zip; the hash must still be `7790bfaa…0664c`.
10. Label the stick (model, VP2, 12.00.24.01) and keep a second identical, verified stick for a retry (reports: a different stick fixed several stalls).

### B. Before beginning an update

1. Battery: connect a charger/maintainer rated for the car's battery (reports #57; a flat battery ended a run, #480). Do not rely on the alternator alone; both "engine on" and "engine off with charger" are reported; FIAT-DOC says the engine is not required.
2. Switch off daytime running lights and the automatic-lights sensor (reports #57, #70); the key will stay on MAR throughout.
3. No other task in the car; no phone/USB device connected except the stick; passengers aware the radio and its audio will be off for 30–40 minutes.
4. Allow **at least 60 minutes** undisturbed; do not start when you may need the car.
5. Ignition to MAR; **wait for the radio to finish its start-up (≈ 20 s)** before inserting the stick (FIAT-DOC; #54).
6. Have the owner's reading from A2 at hand to compare against the screen.

### C. Conditions that must be met before pressing Start (or before insertion, if no Start screen appears; U4)

| Observation on the screen | Expected | If different |
|---|---|---|
| Installed version | **11.02.00.00** | **STOP: do not press Start.** Record exactly what the screen shows and re-assess. Whether removing the stick from a pre-Start screen is safe is **not documented**; the only documented prohibition is removal *during* the update. The 12.x manager has a designed cancel path ("User cancelled the installation") and a designed pre-write abort ("…we have not updated any images… remove the CD and we will reboot to the original software"); whether your screen offers Cancel is unknown (the Fiat document shows only Start), so decline/cancel on the screen if offered rather than pulling the stick. Everything in docs 25–29 assumed 11.02.00.00. |
| Proposed (media) version | **12.00.24.01** (`#CD` in `Version.txt`); the screen may show it in a shortened format (the Fiat example shows three groups, "06.00.41"), and a shortened display of the same number is not a mismatch | **STOP** if it is a different number: wrong or corrupted stick; re-run `check-tree` on it; do not press Start. |
| Proposed ≤ installed, or any "downgrade/not allowed/incompatible" message | not expected (11.02 < 12.00) | **STOP**; the unit is refusing the medium. Do not try other versions on the strength of forum rules (the only documented intermediate, 13.00.57.05 before 13.00.74.00, is a 13.x rule). |
| No version screen, update starts straight away | not expected (Phase X: a confirmation is expected for this medium; U4) | Do **not** remove the stick or turn the key off once a progress bar or restarts begin (FIAT-DOC). The decision to insert the stick is therefore the decision to proceed. |
| Nothing happens within ≈ 15 s | possible stick/format problem | FIAT-DOC: remove, reformat FAT32, recopy, verify, reinsert, or use the second stick. This is a **retry**, not a recovery. |
| Error screen at the end instead of the completion screen | not expected | FIAT-DOC retry: remove stick, key OFF 3 min, key MAR, reinsert, repeat; if it recurs, rewrite the stick from the verified archive and repeat. **No claim is made that this restores a damaged unit.** |
| Blank/black display after the final restart | seen in #140 | Reported fix: hold RADIO+MEDIA+BROWSE/ENTER; wait 5–10 min before assuming failure (#8, #25). Anecdotal. |
| After success | Engineering Mode → General: baseline **12.00.24.01** | If different, stop and re-assess. LIVE may need Settings → "Ripristino APPS" (reported). |

**Do not** press Start unless every row's "Expected" holds, the stick passed `check-tree` with 0 FAIL, the battery plan is in place, and U1–U4 are accepted by you in writing. **There is no verified recovery procedure for this unit family** and none is offered here.

## 5. Direct answers

- **What is ready:** a verified archive record; an offline manifest (456 files, 212 folders, 529,220,029 bytes); a read-only verifier with self-tests that checks an extracted copy or a mounted stick for missing/extra/modified/junk files and signatures; the fragment install order; the intended USB layout; and a three-stage checklist with a response for every version mismatch.
- **What remains uncertain:** U1–U5 and U9–U12 above. In particular: whether your hardware is accepted, whether the resident 11.02 updater accepts 12.00.24.01, whether a Start screen precedes the write, and what happens if the boot-chain phase is interrupted.
- **Do the package-specific instructions support proceeding?** **No.** The 12.00.24.01 package contains no instructions; the PDF the community used is Service News 55.02.15 for the 500L, updating to 06.03.01; Service News 007.19 (13.00.65.02) was unreachable (HTTP 503) and is not for this version in any case. The procedure above is a *generic VP2 procedure plus owner reports*, which is consistent but **not validated for 12.00.24.01 on your unit**. The doc 29 verdict stands: **NO-GO** unless you consciously accept U1–U4.

## Sources and artefacts

- Package and checks: archive above; working copy outside the project; `tools/vp2_media_check.py`; `data/usb-manifest-VP2_CO_12.00.24.01.json`.
- Fiat Service News 55.02.15 (500L, 06.03.01): ClubAlfa attachment 145486 (`aggiornamento-vp2.pdf`, SHA-256 above), copy in `~/research/vp2/docs_fiat/` (outside the project, not for redistribution).
- Service News 007.19: URL unavailable (HTTP 503 ×2; no archive copy).
- ClubAlfa thread 113860 posts #8, #25, #28, #30, #43–#46, #49, #53–#61, #66, #68, #70, #72, #89–#92, #111, #117, #140, #151, #337, #362, #431–#459, #480, #649, #673, #715, #937 (full capture `…/clubalfa_phaseU/`).
- Docs 04, 07, 09, 14, 15, 17, 25, 26, 29; HANDOFF.
