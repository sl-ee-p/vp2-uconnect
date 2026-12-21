# Phase X: final static compatibility audit before USB preparation (2026-12-17)

> **PHASE Z NOTE (2026-12-17): see [32](32-successful-12.00.24.01-upgrade-report.md).** The "11.02.00.00 acceptance" and "required intermediate version" rows are now **observed** (accepted, none needed) on the owner's unit, one unit only. "Reliable recovery route" remains **not established** (it was never needed). U9–U12 values stay unknown. Conclusion text below is kept as written.

**Scope and boundaries.** Static, off-device analysis of the already-verified package (`/home/sleep/research/vp2/dl/pkg_CO_12.00.24.01/`, extracted copy `…/dl/x12/`, fragment extractions `…/dl/frg12/`). Nothing was copied to a USB stick, inserted, probed or run; no contact with the car, the unit, forums, dealers or workshops; no download; the archive and the existing manifest are untouched (re-checked at the end); NavLink and HelloApp untouched; no repository created. One dev dependency, `capstone`, was installed into a throwaway virtualenv outside the project (`/tmp/capvenv`, pre-approved dev tooling) to try tracing branches in the shipped updater; the attempt is described in §5.

Evidence labels: **PKG** (read in the package; CONFIRMED about the package only), **MGR-12x** (strings/structure of the update-manager binaries that *this package installs*; they describe the 12.x manager, **not** the unit's resident 11.02 manager that runs first), **REPORT** (owner post, ClubAlfa thread 113860), **INFERRED**, **UNKNOWN**.

**The key caveat for everything below.** The update is started by the unit's **resident** (11.02-era) manager. The 12.x manager files sit inside fragment `4010107`, which is written in phase 2. So the `HwIdMap`/`PrjctMap`/`DlScript`/`EcuOrder` files are PKG facts, but *how the resident manager interprets them* is only evidenced indirectly (same TreeBuilder format family, owner reports).

## 1. DAB and module selection

### 1.1 How the package selects what to write (PKG)

Each `INSTALL_FRAGMENT` is chosen by one or more keys read from the unit; a `HwIdMap.txt` maps the unit's reported ID to a variant folder, a `PrjctMap.txt` inside that folder maps the unit's project ID to a project folder, and that folder's `DlScript.txt` names the `.FRG` to install. The manager's paths confirm it (`%s/%s/%s/HwIdMap.txt`, `%s/%s/%s/%s/PrjctMap.txt`, `%s/%s/%s/%s/%s/CONFIG/DlScript.txt`; log lines "dlsResolveHwMapping – valid match found / no valid match found / try old style HW mapping", "dlsResolveProjMapping – …", "frg supported / frg not supported").

| Fragment (order) | Selector key | Variants in the package | What writes to the unit |
|---|---|---|---|
| `4010104` EBOOT, `4010101` bootloader (backup), `401010d` secure bootloader | hardware ID (4 plain IDs) + project ID (82) | one image set (`MMP_MID`) | **always written** (phase 1) |
| `4010110` **PIC firmware** | hardware ID: `…0102` → `MMP_MID`, `…0103` → `MMP_MID_PIC_78K` (same size, 259,340 B) | **two real images, no dummy** | **always written** (phase 1); which one follows the unit's own hardware ID |
| `4010439` **DAB firmware** | **module ID**: `403`, `404`, `406` → `DAB_HW403/404/406`; `NOT_AVAILABLE` → `DUMMY_HW`; project map `* VP2` | 3 real images (6,829,916 B each) + dummy (276 B) | real image: `LOAD_ECU_BLOCK MLD1: 2 /SWL/dab_<n>.fli` (a flash of the separate DAB module); **dummy: zero records, script is only `FINISHED_FRAGMENT`** |
| `4010541` SDARS firmware, `4010130` SDARS DB | module ID (`x02-00-00`, `x01-00-01`, `NOT_AVAILABLE`) / hardware ID + 248 suffixes (50 SDARS, 198 dummy) | real vs dummy | dummy for non-SDARS units |
| `4011101` GPS firmware | module string `SiRF-StarIII`, `SiRF-StarV`, `NOT_AVAILABLE` | real vs dummy | dummy for `NOT_AVAILABLE` |
| `4010108`, `401010a` navigation | hardware ID **plus suffix**: 4 plain IDs → `VP2_NAV`; 248 suffix-qualified IDs → 120 `VP2_NAV`, 132 `VP2_NAV_DUMMY` | real nav (36.4 MB + 95.6 MB) vs dummy (276 B) | dummy for listed non-nav variants |
| `4010132` diagnostic server | same 248 suffixes → 214 `MMP_MID_DIAG_FGA`, 34 `…_CHR` | brand | FGA for Fiat-group |
| `401013e` speech common, `4010141` speech (ECE has `iti` = Italian), `40101a1` ECE apps, `40101a2` NAFTA apps | project ID: suffix `01`, `06`, `07`, `ff` → ECE (47 IDs); `02` → NAFTA (18); suffix `05` IDs are in the main map but not the region map | ECE content vs NAFTA/dummy | ECE content for ECE project IDs |
| `40101a0` system configuration, `4010140` PostSwlExecution (SystemConfiguratorInit) | project/front version (`front_cst_<n>`, 940 → `000E` "FIAT 940 EU") | one set | **always run**; re-initialises the unit's configuration (stations/BT lost, base settings kept per #61) |

### 1.2 Answer for DAB

**Conditionally selected, not always written, and not "skipped" either.** For a unit without DAB the package provides a *dummy* DAB fragment (276 bytes, zero records, `FINISHED_FRAGMENT` only), which writes nothing to a module and records the fragment as done; the three real images are installed only when the unit reports a DAB module ID `403`, `404` or `406`. The package contains the logic as data, not as a rule that "no DAB hardware ⇒ skipped".

What **cannot** be classified from static evidence:
1. Whether your unit reports the literal `NOT_AVAILABLE` for the DAB module (the key is a string in `HwIdMap`, same convention as SDARS/GPS) rather than some other value or an error.
2. What the manager does if the reported value matches none of the four keys ("no valid match found in mapping file", "frg not supported"): fragment skipped, fragment marked unsupported, or update aborted. Branch not traced (§5).
3. Whether the resident 11.02 manager uses the same keys.

Supporting REPORTs (not proof): Bacicciu89 (2016 Giulietta, 5", **"Il mio non è dab"**, #211) went "11.x" → 12.00.24.01 → 13.x with no module problem reported; Tony_x (#860) also states he has no DAB; many Giulietta "Radio CD 5' senza Nav" units completed 12.00.24.01 (#89). **Classification: conditionally selected; the no-DAB outcome is expected to be the dummy but is not statically provable for your unit.** I do not claim the DAB module is skipped because the car lacks DAB.

## 2. Vehicle and hardware compatibility

| Item | What the package shows | What reports show | Class |
|---|---|---|---|
| **Giulietta, type 940 / carline 191** | Names **940** in the `Version.txt` comment, in `front_cst_000E.xml` ("FIAT 940 EU", the only 940 front file; no separate 940 NAV) and in `EcNrFGA940*` (echo/noise-reduction audio parameters). The words "Giulietta" and "191" appear nowhere in any text/XML/manifest file. | Several MY2016 Giulietta 5" units completed it (Alfagiumy2016, Roby1.6, ghostmarco, Bacicciu89, Pecunia) | **Strongly supported at family level; the 940 ↔ carline-index mapping is NOT in the package** (the gate uses numeric indices `0;1;2;3;8;9;10;11;12;19;20`; the 10 names in the comment and 11 indices are not paired anywhere) → exact index **UNKNOWN** |
| **Option 6Q2** | Not present anywhere in the package (options are vehicle coding, not update metadata). | One owner (Pecunia #937) labels a MY2016 Bose Giulietta "5\" Radio VP2 (6Q2)". Your radio fits "5\" radio, no DAB, no nav, CD" but 6Q2/6Q3 definitions are unconfirmed | **Plausible, NOT confirmed** (no direct evidence; do not assume) |
| **TPI 5214** | The word TPI does not occur in the package (searched `x12` and `frg12`). Not a selector. | none | **UNKNOWN / not mappable** |
| **EURO coverage** | ECE content is selected by the *project ID suffix* (`01/06/07/ff`), not by a "coverage" string; Italian speech is in the ECE speech fragment. | Many Italian EU units installed it | **Plausible** (a Giulietta EU unit has an ECE project ID); your actual project ID is unknown |
| **Hardware release 0.0.3.1 / firmware release 0.0.0.2** | Not selectors. Selectors are the hardware ID (plain `0001000x010y` + 248 suffixes) and project ID (82). | The same two labels appear on a **05.01.13.03** unit (#324) | **No discriminating power;** relation to the hardware ID **UNKNOWN** |
| **Package project/medium** | `#Project: VP2`, `#Steckbrief: VP2-FGA`, `#MediumType: full`, "except APAC", `SysIntVersion 2.0.0.0`; Update Manager inside the package is **5.4.1** (`appVersion 05041`), the same as yours | — | **Confirmed match of platform family** (VP2/FGA); **plausible** that the platform generation matches (INFERRED from the shared Update Manager version) |
| **Non-nav (5")** | Chosen by a **suffix-qualified hardware ID** among 248 (132 → dummy nav); plain IDs fall back to real nav | Non-nav units installed it | **Plausible**; your suffix **UNKNOWN** |
| **Unit-resident IDs** (hardware ID, suffix, project ID, front version, carline index, module IDs) | all of the above selectors | Not displayed in the readings you gave | **UNKNOWN, not obtainable statically** |

Confirmed matches (about the package/family): VP2 platform, FGA medium, Update Manager 5.4.1 identity, ECE/Italian content existence, 940 front/audio configuration existence. Plausible: Giulietta 5" non-nav EU variant, ECE project ID, 6Q2, DAB dummy. Unknown: every unit-side ID.

## 3. Update acceptance from 11.02.00.00

| Gate | Package/updater evidence | For your unit |
|---|---|---|
| **Minimum accepted source version** | **No field exists** in `Version.txt`, `EcuOrder.txt`, any `DlScript`, `HwIdMap` or `PrjctMap`. The only "minimum" values are app-level: `UConnectApp.amf requiredFirmware = 8.0.44.1`, `UpdateManager.amf = 8.00.31.0`, `EMEA_Config.amf = 8.0.0.0`; these govern the *app install* and are presumably met by the OS written in the same run (INFERRED). Your Update Manager 5.4.1 matches the package's, so your platform already satisfies that class of requirement (INFERRED). | **No minimum baseline defined; none of this establishes 11.02 acceptance** |
| **Version comparison** | MGR-12x (flag-to-state mapping INFERRED from the order of the strings): states `UPDATE`, `GLEICHGRADE` (selfgrade; `GLEICHGRADE -> UPDATE` with `ALLOW_SELFGRADES`), `DOWNGRADE` ("SWL: Invalid downgrade attempt"; `DOWNGRADE -> UPDATE` with `ALLOW_DOWNGRADES`), `INVALID_PATCH`; fragment-level "valid patch update / invalid patch / patch selfgrade / invalid patch downgrade". Medium version from `#CD` (`12.00.24.01`, fragments `0x12002401`) vs "Installed medium version". `CHECK_MEDIUM_VERSION` is set. | Numerically 12.00.24.01 > 11.02.00.00, so an **UPDATE** classification is expected (INFERRED; the comparison code was not traced) |
| **Selfgrade/downgrade** | `ALLOW_SELFGRADES` present, **no `ALLOW_DOWNGRADES`** | Not relevant for 11.02 → 12.x unless the unit's recorded medium version is ≥ 12 |
| **Hardware / project checks** | `HwIdMap` (4 plain + 248 suffixed IDs), `PrjctMap` (82 IDs, no wildcard on the main fragments) | Unit values **UNKNOWN**; match failure behaviour **UNKNOWN** |
| **Medium checks** | `#Steckbrief: VP2-FGA` must be supported ("Steckbrief not supported" error exists); `#MediumType: full`; `#CRC16:10d8` compared with `ERG_MMP1_SWL_MEDIA_CSUM`; RSA-1024/SHA-1 signatures on `Version.txt` (verified) and fragments ("wrong checksum / wrong signature / wrong version" log lines); `#SysIntVersion:2.0.0.0` stored into `ERG_MMP1_SWL_VERSION_INFO` | Signatures verify against the bundled key (Phase W: 49/49); whether the unit trusts that key: **UNKNOWN** |
| **Carline gate** | `#Carlines:0;1;2;3;8;9;10;11;12;19;20`. The manager reads "current carline", logs "Carline match found / Allowed / Not allowed", and "All carlines allowed (*)" / "No carline info found, allow all" if the list is absent | Your carline index must be in the list; **index UNKNOWN**; 940 is named only in prose |
| **Bootloader/kernel compatibility** | "Compatible SHM change detected (RAM rel/SW rel)", "ERROR: Incompatible SHM version: found %d, wanted %d", "Bootloader and Kernel are incompatible!". Phase 1 writes a new bootloader, phase 2 the new kernel (NK/XIP), so the check is designed around that sequence | Values on 11.02: **UNKNOWN** |
| **Intermediate version** | Nothing in the package. The only documented intermediate is **13.00.57.05 before 13.00.74.00** (a 13.x rule, REPORT) | **None known for 12.00.24.01** |

**Evidence that the resident 11.02 updater would accept this package.**
- **For (REPORTS, moderate):** Bacicciu89, 2016 Giulietta, 5", non-DAB, baseline "11.x" on 2018-02-22, completed 12.00.24.01 on 2018-02-23 (#113 → #116/#117; only that package was public then). Three 11.02-class units (Sbiellato, C.J.Stromboli, SeventyFour) reached 13.x (a different package of the same TreeBuilder family). A 2016-11 production car shipping 11.02 means 11.02 coexisted with the 12.00.24.01 build date (2016-11-25).
- **Against / limits:** no report states 11.02.00.00 → 12.00.24.01; Bacicciu89's digits are unstated; two units refused packages (06.02.00.00 → 12.00.24.01 error, #907; "Software non compatibile con il veicolo", #825); 11.02 refused 13.00.74.00 directly (two accounts), so version-sensitive gates exist and are not understood.
- **Verdict:** the evidence **suggests** acceptance (a close analogue succeeded) but does **not establish** it for 11.02.00.00. The 12.x manager's rules do not tell what the 11.02 resident manager accepts.

## 4. Review of the Phase W checklist (doc 30)

| # | Item | Finding | Action |
|---|---|---|---|
| 1 | **DAB wording** (doc 30 §1 "Why the order matters") said phase 1 rewrites "the PIC/DAB/SDARS microcontroller images" | **Unsupported as stated.** DAB and SDARS are conditional with a zero-record dummy; only the PIC image is always written. | Corrected (§1.2 here) |
| 2 | **Insertion itself may initiate an update?** | MGR-12x: a user-input step exists (`dluiDecideUserInputRequired`, "SWL WAITING FOR USER INPUT", "user accepted / cancelled the update"); it is skipped if the medium holds a `no_user_input.txt` file or uses the `NO_USER_INPUT` command in `EcuOrder` (and possibly via a unit-side registry value `UserInputConfig`; the string exists, its semantics were not traced). **This package has neither the file nor the command**, so a confirmation is expected unless a unit-side setting disables it. The prompt is raised from the "source available" handler (`dluiInformHMI`); the "close all apps" call sits with the "user accepted" message (string-table adjacency; execution order not traced). Owner reports: #340 (13.x) "esce un messaggio che ti dice se vuoi eseguire l'aggiornamento… sì"; #909 answering "NO" prevented the update. FIAT-DOC: Start screen for units > 01.09.10. | Upgrade U4 from "no evidence" to **"confirmation expected, not guaranteed"** (resident updater behaviour unverified) |
| 3 | **Confirmation screen guaranteed?** | **No.** Strong for the 12.x manager, consistent with 13.x reports and the Fiat document, but the resident 11.02 manager and the unit's UI are unobserved. | Keep "treat insertion as potentially the point of no return" |
| 4 | **Can the USB be removed before Start?** | MGR-12x contains a designed cancel path ("User cancelled the installation") and a designed pre-write abort ("An error has occurred but we have not updated any images… remove the CD and we will reboot to the original software"). No procedure document describes removal at the pre-Start screen; FIAT-DOC's only prohibition is during the update. | State: **a cancel/abort path is designed; its availability on 11.02 and on that screen is unverified; the safest documented action is to decline/cancel on the screen rather than pull the stick** (wording corrected) |
| 5 | **Restart behaviour** | Three different restarts were conflated. (i) mid-update restarts (`RESTART_SYSTEM` plus internal restarts, reported 3–4 silent reboots); (ii) end-of-update: FIAT-DOC says remove the stick when the completion screen shows and the radio restarts itself in 3–4 min with the key on MAR; (iii) 12.x owners (#8, #25) saw **no automatic restart** and switched it on after 5–10 min. (iii) is owner experience, not an instruction. | Separated in doc 30 §2.3 and C-table |
| 6 | **Owner reports treated as official instructions?** | Mostly labelled correctly. Two slips: "#45 'fa tutto da solo'" was used as evidence of auto-start (ambiguous; probably about the unattended 30 minutes, since the same sentence follows with "i file e la procedura sono disponibili"); and "USB 2.0" for the stick (not in any source; one 13.x owner used a 32 GB USB 3 stick successfully, #340). | Both corrected |
| 7 | **Displayed version format** | FIAT-DOC's example shows three-group versions ("06.00.41" / "06.00.48"); the screen may not print `12.00.24.01` exactly. | C-table now says a *shortened display of the same number* is not a mismatch; a different number is |
| 8 | **Settings to note before** | The owner's AF ON / REG AUTO / Diversity OFF are tuner settings; reports say stations and BT pairings are lost, other basic settings kept (#61), but the update runs `SystemConfiguratorInit` and reinitialises configuration. | Added to A4 |
| 9 | **New unresolved conditions** | hardware-ID/suffix and project-ID membership; DAB module ID → `NOT_AVAILABLE`; carline index; behaviour on "no valid match". | Added as U9–U12 |

## 5. What could and could not be traced in the updater

I disassembled the shipped `SSW_SWLMANAGER.DLL` (Thumb, 452 KB) to follow the branch after "frg not supported" and the failure path of `dlsResolveHwMapping`/`dlsResolveProjMapping`. The compiler reaches the message strings through a register-based literal pool, so no direct reference to those messages could be recovered by static cross-reference (`tools/swl_xref.py` is provided but returned no references for these strings; it is untested on a positive case). **The consequence of a failed HW/project/carline match (skip, mark unsupported, or abort) is therefore UNKNOWN**, and it is the same code family that would have to be assumed for the resident updater anyway. I stopped there; deeper reverse engineering would be a new research phase.

## 6. Recovery: what the static design shows (without calling it dependable)

Design indicators in the 12.x manager (MGR-12x; the resident manager's equivalents are unobserved):
- Every `DlScript` begins `BOOTMODE_SWL`; the manager stores the boot mode (`dlpChangeBootmode`, shared memory/boot args), so an interrupted update is expected to restart in software-load mode.
- The media detector has a **recovery screen** path: in software-load boot mode with no medium it waits and, on timeout, "show recovery screen"; a persistent error counter (`DP_ERROR_RETRY_COUNT`) exists.
- Bootloader writes use two images with validity checks ("Both images are valid, decide on dwFlushCounter", "Image 0x%X not valid, we will flash it now", "Back up UDLR image for security aspects", `dliSecureWriteBootloaderImages`/`…FrgImages` for Image 1 and Image 2).
- A pre-write abort path exists ("have not updated any images… reboot to the original software").
- Owner experience: ≥ 4 stuck units recovered by re-inserting a different small stick (doc 29 §3).

**Assessment:** these **suggest** an interruptible, retry-capable design and match the reported stick-based recoveries, but they are inferences from the post-update manager, not a documented or verified procedure; nothing covers a failure in the first bootloader fragments on an 11.02 unit; dealer/workshop recovery is not public. **No reliable recovery route is established.**

## 7. Decision table

| Question | Finding | Evidence strength |
|---|---|---|
| Giulietta 5-inch compatibility | Family and class strongly supported (940 prose and config in package; ≥ 5 MY2016 Giulietta 5" installs; one non-DAB 11.x → 12.00.24.01 analogue). Your exact hardware/project/carline IDs **not mapped**. | Class: strong (reports + package). Your unit: **plausible, unverified** |
| Likely 6Q2 configuration | Not in the package; one owner pairs MY2016 Giulietta "5\" Radio VP2" with 6Q2; your features fit but definition unconfirmed | **Plausible, not confirmed** (weak) |
| DAB module handling | **Conditional**: real DAB flash only for module IDs 403/404/406; `NOT_AVAILABLE` → zero-record dummy. Not "always written", not "skipped". Your unit's reported value and the no-match branch **unknown** | Package logic: **strong (data)**; outcome for your unit: **unknown** |
| 11.02.00.00 acceptance | Not established; a close analogue (non-DAB 2016 Giulietta, "11.x" → 12.00.24.01) and three 11.02 → 13.x successes **suggest** it; no minimum-source field exists | **Suggestive (moderate), not established** |
| Required intermediate version | None documented for 12.00.24.01; only the 13.x rule exists | **No evidence of one (moderate)** |
| Confirmation screen before writing | Expected: the user-input step applies to this medium (no `no_user_input.txt`, no `NO_USER_INPUT`; a unit-side override setting is not excluded); consistent with the Fiat document and 13.x reports. Resident 11.02 behaviour unverified | **Suggestive (moderate-strong for 12.x manager), not guaranteed for your unit** |
| Reliable recovery route | None documented or verified; design hints (SWL boot mode, recovery screen, dual bootloader images) and ≥ 4 stick recoveries | **Not established; suggestive only** |

## 8. Conclusion

**Proceed to USB preparation only.**

The static evidence is sufficient to *prepare* the stick (it is a harmless, reversible, offline step and the verifier proves it correct). It is **not** sufficient to support a separately considered update decision: the unit-side selectors (hardware ID and suffix, project ID, carline index, DAB module value) are unmapped, the consequence of a non-match is unknown, acceptance by the resident 11.02 updater is suggested but not established, and no reliable recovery route exists. Preparing the USB is not permission to insert it, and the NO-GO of [29](29-final-upgrade-readiness-decision.md) stands for any update of the daily-use unit.

## Artefacts

- `docs/30-…` corrected where listed in §4; `docs/14` matrix row added; `HANDOFF.md` updated.
- `tools/swl_xref.py` (static cross-reference helper; needs `capstone`; read-only).
- Re-checks at the end of this phase: archive size/SHA-256 `7790bfaa…0664c`, `data/usb-manifest-VP2_CO_12.00.24.01.json` and the older manifest unmodified.
