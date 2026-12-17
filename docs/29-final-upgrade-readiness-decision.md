# Final phase: 12.00.24.01 upgrade readiness and Go/No-Go (2026-12-17)

> **SUPERSEDED IN PART (Phase Z, 2026-12-17): see [32](32-successful-12.00.24.01-upgrade-report.md).** The owner went ahead on their own decision and the direct 11.02.00.00 → 12.00.24.01 update **completed on this unit** (owner-reported, engineering menu reads 12.00.24.01; Bluetooth re-pair needed; other functions not individually confirmed). The NO-GO below was the correct reading of the evidence **at the time**; its table rows "direct path not documented" and "intermediate version" are now answered *for this one unit* only; "recovery procedure verified" is **still No**. Nothing below is deleted.

**Verdict: NO-GO.** Static, off-device. No contact with the unit, no USB, no update, no install, no third party contacted, nothing posted, no firmware copied into the project, no repository or remote created, NavLink code untouched.

## 0. Decision table

| Question | Finding |
|---|---|
| Package matches my hardware | **Plausible but unverified for your exact unit; strongly supported for the class** (MY2016 Giulietta, 5" non-nav, EURO). Your hardware release 0.0.3.1, TPI 5214, hardware ID and front version are **not mapped** to the package's selectors. |
| Direct 11.02 → 12.00.24.01 path | **Not documented.** One adjacent report: a 2016 Giulietta that read "11.x" went to 12.00.24.01 in Feb 2018 (digits unstated, not shown to be 11.02). |
| Intermediate version required | **None documented for 12.00.24.01.** The only documented intermediate is 13.00.57.05 before 13.00.74.00 (a 13.x rule). Not a basis for any sequence to 12.x. |
| Recovery procedure verified | **No.** No manufacturer procedure, no rollback. Community "retry with another USB stick" recovered several stuck units, but it is anecdotal, unverified for a failure in the bootloader phase, and not shown for 11.02 units. |
| Plugin deployment method established | **No.** An AutoLauncher route exists in the code and in one unreplicated third-party report (13.00.78.01, MiTo). Never exercised on 12.00.24.01 or any unit by this project; no uninstaller; plugin runs in-process with no documented safe-disable. |
| Overall verdict | **NO-GO** |

### In plain language

The package itself is sound and the community record is encouraging: dozens of Giulietta and other 5" owners updated to 12.00.24.01 and most had no trouble. But your question is not "does it usually work", it is "can I permanently lose the radio in my daily car". For that, three things you set as conditions are missing, and nobody can supply them from public sources: (1) proof that **your** hardware/project IDs are accepted, (2) any **documented** recovery if the update stalls or fails in its first (bootloader) phase, and (3) any evidence that the unit-resident 11.02 updater accepts this package. And even if the firmware update succeeds, the thing you actually want, a custom plugin, has **never been installed or run** anywhere by this project, so the upgrade buys an unproven benefit at an unquantified risk. That is a NO-GO under your own rule.

**Missing critical evidence (no new research phase proposed):** (a) the unit's hardware ID / project / front version mapped to the package's `HwIdMap`/`PrjctMap`/`front_cst`; (b) a verified recovery route for an interrupted update on this family; (c) a documented 11.02.00.00 → 12.00.24.01 acceptance. (a) needs on-device reading or a workshop tool; (b) is not public. Both are outside your boundaries.

## 1. Package suitability

Package: `VP2_CO_12.00.24.01.zip`, **375,253,450 bytes**, SHA-256 `7790bfaaf135322dd2821b795f00875fef7fd53b22b1f99d7c3d626acf40664c` (re-verified today: size and hash equal your brief). `Version.txt`: `#CD:12.00.24.01`, `#DATE:2016-11-25`, `#Project: VP2`, `#Steckbrief: VP2-FGA`, `#MediumType: full`, comment "full update for all Fiat (250/263/330/312E/312NG/846/636/637/955/940) variants except APAC (including preloaded apps)" (doc 04 §2, PACKAGE).

### 1.1 New static check today: internal integrity

Using OpenSSL on the extracted working copy (outside the project): `Version.txt` and **all 48 FRG fragments verify** (RSA-1024, PKCS#1 v1.5, SHA-1) against the bundled `SWL_PUBKEY.DER`; `version.p.txt` verifies against `FGA_public_KEY.DER`. In total 163 signed files verify; 3 do not (the two key files' own signatures, `FGA_public_KEY.DER` and `Sprint_Public_Key.DER`, are not signed by any key in the package, so they chain to a root not present, which I cannot check); 121 small files carry no signature (115 of one kind with extension `.16`). **Meaning:** the fragments are intact relative to the signatures shipped with them (strong evidence nothing was modified after signing). It does **not** prove the signing keys are Fiat's or that this is byte-identical to Fiat's server file (no Fiat hash exists; Pissa's posted MD5 `649E3D9B…` does not match this package, doc 15). Authenticity of origin: **plausible, unproven**.

### 1.2 Classification

| Claim | Class | Evidence |
|---|---|---|
| Intended for Fiat-group VP2 5" EU units | **Strongly supported** | PACKAGE: project VP2-FGA, "except APAC", ECE region fragments, `Version.txt` comment. |
| Giulietta, carline **940** | **Strongly supported** (not "confirmed") | PACKAGE lists 940 and ships `front_cst_000E.xml` "FIAT 940 EU" and `EcNrFGA940*`; 940 = Giulietta is REFERENCE (Wikipedia/parts catalogues), not stated by the vendor. Reports of 12.00.24.01 completed: Pissa (Giulietta, 2017), Alfagiumy2016 (**MY2016, 5" no nav**, #89), Roby1.6 (**MY2016 1.6 JTDm 120 CV, 5" no nav**, #114), ghostmarco (2016, #25), Bacicciu89 (**2016**, #116), Pecunia (**MY2016 JTDM2, "5\" Radio VP2 (6Q2)"**, #937, from 6.2.0.0 via 12.0.24.1). Toio68 (my16, #922) already had 12.00.24.01. These are REPORTS by owners; none states TPI or hardware release. |
| **2016 Giulietta** | **Strongly supported** | ≥ 5 independent MY2016 Giulietta reports above (Alfagiumy2016, Roby1.6, ghostmarco, Bacicciu89, Pecunia). |
| **5" non-navigation** | **Strongly supported** | Package handles non-nav with dummy fragments; Alfagiumy2016 and Roby1.6 state "senza Nav". |
| **EURO coverage** | **Strongly supported** (generic) | ECE fragments; APAC excluded. Your "EURO" reading is a coverage label, not a region code mapped to a fragment. |
| **Your TPI 5214 / hardware release 0.0.3.1 / hardware ID** | **Plausible but unverified** | Fragments are selected by `HwIdMap` (…0102/…0103), `PrjctMap`, `front_cst_<n>`, DAB/GPS modules (doc 09 §4); none of your readings maps to these. New (Phase U, #324): hardware release 0.0.3.1 / firmware release 0.0.0.2 are also shown by a **05.01.13.03** unit, so they do not discriminate. A rejection by the unit's updater ("Software non compatibile con il veicolo") is documented for a 2014 Giulietta (#825) and for 06.02.00.00 → 12.00.24.01 (diman64 #907, 2023): variant/baseline gates **do** reject. |
| **Package is identical to what Fiat served** | **Plausible, unproven** | §1.1. |
| Anything saying it is incompatible with your unit | **None found** (so not "Incompatible") | |

### 1.3 VP2_CO versus VP2_334

- The **package metadata contains neither "CO" nor "334"**; both are community filename labels (doc 04 §2). `VP2_CO_…` is the Fiat-server name of this package; the Fiat Forum labels the 12.00.24.01 entry "VP2 CO Nav, VP2 334 and VP2 CO" (REPORT, Phase T).
- **334 is a different project code** (Fiat 500X, "FIAT PROJECT CODE 334", Fiat Klub Polska) with separately named files, e.g. `VP2_334_12.00.24.04` and `VP2_334_12.00.24.01` (Pissa #159, 2018: "quella differenza tra CO e 334 mi lascia un attimo perplesso"). A 334 package is **not** a candidate for a Giulietta and was not examined.
- So "CO" here means the Fiat-brand EMEA medium (carlines incl. 940); that the Giulietta's own updater accepts this medium is shown by several Giulietta owners' installs, **not by any vendor statement**.
- Related side-find: Pecunia (#937) labels a MY2016 Giulietta "5\" Radio VP2 (6Q2)", a REPORT that option **6Q2 = the 5" VP2 radio**, the code the owner's earlier lead (Service News 007.19, doc 16) left undefined. It does not prove your car has 6Q2.

## 2. The update path

| Category | Evidence (all REPORTS from ClubAlfa thread 113860 unless stated) | Counts as proof for 11.02 → 12.00.24.01? |
|---|---|---|
| **Direct 11.02.00.00 → 12.00.24.01** | None. (Thread fully read, doc 26: no post gives 11.02 → 12.x.) | n/a |
| **Other 11.x → 12.00.24.01** | **Bacicciu89**, Giulietta 2016: #113 (2018-02-22 10:26) "premendo la combinazione di tasti, mi dice **11.x**" (LIVE 5.15.1); #116 (2018-02-23 23:36) "Ho fatto l'aggiornamento ed è andato a buon fine"; #117 identifies it as 12.00.24.01. Only that package existed publicly then (13.x from 2018-08-02). Side-effects: LIVE menu vanished until "Ripristino applicazioni"; my:Car/EcoDrive sync broke until later. **Correction to Phase U and Phase T text, which said no 11.x → 12.x report exists: this one does**, with the digits unstated. | **No.** 11.x could be 11.00, 11.01 or 11.02; one case. It is the strongest relevant data point. |
| 11.02 → **13.x** | Sbiellato (late-2016 Giulietta, 11.02.00.00 → "31.0.57.5" [13.00.57.05 inferred], 2022); C.J.Stromboli (11.02, 2020: 13.00.74.00 "incompatibile", then "prima la versione precedente e poi l'ultima"); SeventyFour ("dalla versione 11 alla 13", 2018). 13.00.74.00 directly from 11.02 **refused** in two accounts. | **No.** Different package; shows only that an 11.x unit's updater accepts some medium and that a version gate exists. |
| 06.02 / 06.2 / 06.04 → 12.00.24.01 | Pissa (06.02.00.00, 2017), polve (6.2.0.0), SB_Alfa (06.04.00.00, MiTo nav, 2020). Counter: diman64 (06.02.00.00, 2023) got errors with 12.00.24.01, 13.00.57.05 and 13.00.74.00 (stick/variant not resolved). | **No** (other baseline). |
| 05.01.13.03 → 13.x | S4rr4cino #340 (5.1.13.3 → 13.00.57.05); one 05.01.13.03 → 13.00.80.01 (Phase H). | No. |
| Package metadata | `EcuOrder.txt`: `ALLOW_SELFGRADES`, `CHECK_MEDIUM_VERSION`; no `ALLOW_DOWNGRADES`; no minimum-baseline value; two-phase install (bootloader `401010d` → `RESTART_SYSTEM` → rest). | **No.** Design only; the unit-resident updater and its hardware/project checks are unobserved. |

**Mandatory intermediate:** none documented for 12.00.24.01. Documented only: 13.00.57.05 before 13.00.74.00 (Pissa #566, C.J.Stromboli, Frapetronese #744), and the iFixit statement "older than 12 → 12.00.24.01 first" (community, REPORT). I do not construct any sequence.

**Assessment:** direct acceptance of 12.00.24.01 by your 11.02 unit is **plausible, with one adjacent report, and not established.**

## 3. Recovery and failure

Public evidence reviewed: docs 07/16/17, the full ClubAlfa thread (966 posts), forum reports earlier phases cited (astroph 2018, Kevdo 2018, error-127 loops 2025, one "bricked unit recovered by inserting a stick" 2026).

| Event | What is documented | Class |
|---|---|---|
| Update **rejected** | The updater shows a message and does not start ("Software non compatibile con il veicolo", error codes 85/127/140/220 in various posts); Bacicciu89 (#951): "se ci sono problemi di compatibilità il sistema dà errore e l'installazione neanche inizia". | REPORTED; mostly benign, **no data on which checks run before the first write** |
| Fails/stalls **midway** | Stuck "Aggiornamento in corso" screens: Spam (#431–#459, Giulietta, days, 4 sticks failed, **recovered with a 2 GB stick**), Alfacuoresportivo (#673/#709/#712: three failures, radio would not switch on, **recovered by a different small stick**), matteoraga (MiTo, new formatted stick), geniox (black display, recovered with RADIO+MEDIA+BROWSE+ENTER). Unresolved in-thread: AlfaFox (MiTo, #706–#712, stuck screen, outcome not stated in the posts I read), Lynx71 (Ypsilon frozen on logo, 2024, no outcome; cause not an update). | REPORTED; ≥ 4 recovered, ≥ 2 unknown |
| **Incomplete state / reboots** | Reboots during update are normal (Pissa, SB_Alfa: "6–7 hang-ups", battery disconnected overnight). chazy (#480): battery went flat mid-update; finishing the update after disconnecting the battery worked; the car's other faults were cleared with an OBD reset. | REPORTED |
| **UConnectApp fails to start** | Not reported for a plugin. After updates: LIVE menu missing, fixed by "Ripristino applicazioni" (several posts); `Uconnect LIVE non è in esecuzione` loops (#333, #114). | REPORTED, update-side only |
| **Unresponsive unit** | Cases above recovered by re-inserting a stick (ignition on) after reformatting a small FAT32 stick. | REPORTED |
| **Cannot restart the update** | Unknown. No post in 966 reports a unit that stayed dead because of a USB update (survivorship caveat: users who lost their radio may not post; Lynx71 and AlfaFox are open). | UNKNOWN |
| **Rollback** | None; "una volta aggiornato non si torna indietro" (Felypetto #822, Bacicciu89 #951); chazy's downgrade attempt gave error 127. | REPORTED (conflicting: Pissa #172 "mi pare di sì"; unverified) |
| **Manufacturer recovery** | No public procedure; replacement units reportedly need PROXI alignment with a diagnostic tool (docs/17); a failed update is a workshop/exchange matter. | UNKNOWN/not public |
| **Side effects on vehicle config** | Pecunia (#937, MY2016 Bose Giulietta, 6.2.0.0 → 12 → 13.00.80.01): left front speaker dead; ETM codes **B223B-00 "Configuration wrong"**, U0140-87 (BCM comms missing). No cause established. | REPORTED, one case |

**Honest reading.** The "retry with a different small FAT32 stick" recovery is empirical, repeated and credible for *a stuck stage that still boots into the resident updater*. It is **not** a documented procedure, is not shown for a failure in the bootloader fragment (`401010d`) or after `RESTART_SYSTEM`, and says nothing about 11.02 units. Recovery that does not depend on the unit's own updater is a workshop with specialist tools or a replacement unit (plus coding); that is a workshop route, which your boundaries exclude. **A verified, independently credible recovery method for this exact family does not exist in any source I could reach.**

## 4. What the upgrade would give (separating proven, proposed, simulated)

| Item | Status | Basis |
|---|---|---|
| Plugin loader: `PLUG_*` directories under `\Applications\UConnectApp\PROG`, `*app.dll`, protobuf `PLUG_<name>.bin` | **Proven by static analysis of 12.00.24.01** (PluginEnumerator, LoadAppAssemblyInstance IL; 8/8 factory descriptors re-encoded byte-for-byte). **Not demonstrated by execution.** | docs 04, 06, 17 |
| Custom DLL loading | Code path proven (`Assembly.LoadFrom`, no signature/allow-list found); same process as the host, default AppDomain, watchdog registered. | doc 17 |
| Runtime | CF 3.5, CLR v2.0.50727 (assembly metadata, PE machine 0x01C2 ARM). | doc 04 |
| Phone communication over PCF | **Proposed, partly decoded:** PCF driver/RFCOMM GUID `{2AA1B750-…}` and HTTP-via-`192.168.1.1` proxy used by shipped plugins; the phone-side endpoint is not built and the path is never run. | doc 19 |
| UI framework / dimensions | 400×240 buffers inferred from the reference README (INFERRED for 5"), fonts to FONT_118R, no polygon drawing. | docs 17/19/22 |
| Known deployment mechanism | **Not established** (§5). | |
| Known plugin failure behaviour | Load/`GetTypes`/`Init` exceptions are caught ("The app will not be active"); **later callbacks, hangs, in-process crashes: not covered**; no documented way to remove or disable a bad plugin; no uninstaller (`deinstallByUser = false`). | doc 07 |
| **NavLink** | **Simulated only.** 46 C# + 24 Python tests, a phone simulator and mock-ups are green, but they are **not evidence the head unit can run, display or connect**: CF 3.5 API availability of the core, PCF reachability, `csc` conformance (only Mono `mcs` used), CF JIT on the `constrained.` ToString IL form, the Android endpoint, and battery use are all unverified. | docs 20–23 |
| Plugin ever run on a real unit by this project | **No.** The only third-party working-plugin claim is an unreplicated report on 13.00.78.01 (reference project, MiTo, AGPL). | doc 04/17 |

## 5. Installation route after a successful update (not tested, not recommended)

- **AutoLauncher** (`SSW_AUTOLAUNCHER.DLL/EXE`, a CE stream driver started below the .NET host) exists in 12.00.24.01 with the same trust model as the reference (custom-IV SHA-256 of the *executable*) and 166/166 sampled code/literal words identical. It reads `Autolaunch.txt` from a USB medium and launches only helper executables whose custom digest it accepts ("ALA: Not allowed to launch '%S'!").
- Needed after an update: a USB stick with an `Autolaunch.txt` that runs `CMD.EXE` (12.x digest `d00e2ff5…1adf`; the 13.x digest is rejected) to execute a script copying files into a new `\Applications\UConnectApp\PROG\PLUG_<name>\` folder (as the reference's `install-phone-mirror.cmd` does), then a LIVE restart. The ID must avoid 400100 (NavigatorManager) and 900100 (host constant).
- **Unestablished:** that the production AutoLauncher is enabled and reads the stick on a normal unit; that `\Applications` is writable; what `Autolaunch.txt` requires beyond the digest; how a custom `CMD.EXE`-driven script behaves; whether the 12.x host accepts a descriptor/ID like ours; whether anything removes a stray `PLUG_*` on the next update (`DeleteFolder.exe` in fragment 4010107 runs, but its targets are unknown).
- **Developer mode** (`EnableDevelMode.bin`, `UConnectDevSettingsView` with a USB "Copy files" action, `DebugSettings.ini` etc.): exists; no static caller found; access path unknown. It is not a recovery tool and not a documented install path.
- **Consequence:** the install step is a *second* unrehearsed write to the unit's internal storage, after a firmware update that is itself unverified for your hardware, with no uninstaller and no safe-disable. A plugin fault inside `UConnectApp.exe` could break Uconnect LIVE, and the only known repair is another full update.

## 6. Risk-benefit

| | |
|---|---|
| **Benefit if everything works** | A custom UI app in the LIVE menu on a 5" non-nav radio, possibly fed by a phone over PCF. Value unproven (the phone endpoint, display, audio and navigation behaviour are all untested). Also known costs of the update itself: LIVE/MyCar side-effects, lost settings, possible vehicle-config alerts (#937). |
| **Downside** | Update stalls/failure in an early phase with no verified recovery → possible dead radio in a daily-use car (workshop/replacement + coding). Plugin failure after success → LIVE malfunction with no documented removal. |
| **Probability** | The community record suggests most updates succeed and stalled ones were recovered by retrying with another stick; this is anecdotal, subject to survivorship bias, and **cannot be turned into a number** for your unit. |
| **Critical uncertainty that could permanently disable the unit?** | **Yes** (§3, §2, §1.2). |

## 7. Verdict

**NO-GO.** The criteria are not met: package compatibility with your exact hardware is not established (only the class), the 11.02 → 12.00.24.01 path is undocumented, and no credible recovery exists. The amount of development already done does not enter this decision.

A CONDITIONAL GO is not offered: every condition that would convert it (mapping your hardware IDs, a verified recovery route) requires on-device reading, a workshop tool or a manufacturer document, none of which is available inside your boundaries.

## 8. Recommendation

**Do not update the daily-use unit and do not install anything on it. Keep NavLink as an off-device prototype.** If you later want to test the real thing, do it only on a separate, replaceable VP2 5" unit that you are prepared to lose (your earlier notes called this one a spare; this phase treated it as the daily-use car as instructed), and that decision, with its own risk and recovery assessment, is yours to open.

## Unknowns that remain (explicit)

1. Hardware ID / project / front-version mapping for TPI 5214 and hardware release 0.0.3.1.
2. Whether the unit-resident 11.02 updater accepts 12.00.24.01; the digits of Bacicciu89's "11.x".
3. Behaviour of an interrupted bootloader phase (`401010d` / `RESTART_SYSTEM`).
4. Whether a production 5" unit enables the AutoLauncher and allows writes under `\Applications`; whether an update removes an added `PLUG_*` folder.
5. Anything about the unit's current 5.9.6 plugin host (unchanged since Phase N).
6. Doc `28-*` named in the brief does not exist in this project; nothing was assumed from it.

## Sources

- Local package analysis: docs 04, 06, 07, 09, 10, 14, 15, 16, 17, 19–23, 25, 26; working copy `/home/sleep/research/vp2/dl/x12/` (outside the project; OpenSSL checks run today).
- ClubAlfa thread 113860 (full capture, retrieved 2026-12-17, `/home/sleep/research/vp2/forum/clubalfa_phaseU/`): posts #8, #25, #89, #113–#118, #140, #159, #172, #315, #333, #431–#459, #480–#483, #548–#566, #673, #706–#712, #744, #822, #825, #907, #922, #935–#937, #951 (permalinks via post id; see docs/15 and 26).
- Fiat Forum downloads and Fiat Klub Polska (Phase T).
