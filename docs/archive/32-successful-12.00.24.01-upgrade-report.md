# Phase Z: record of the 11.02.00.00 → 12.00.24.01 upgrade on the owner's Giulietta (2026-12-17)

**What this is.** A record of an event the owner carried out and reported to me. I did not perform it, observe it or receive any log from it. Evidence class for everything under §1–§2: **DEVICE (owner-reported)** — the owner's reading of the unit, not independently verifiable by me. Conclusions are in §3 and are kept apart from the facts.

**Standing statement.** The upgrade was the owner's own decision, taken after docs 29–31 (NO-GO, then "proceed to USB preparation only"). Those documents are kept as written and annotated, not rewritten (§5).

## 1. Observed facts

### 1.1 Vehicle and unit

| Item | Value | Class |
|---|---|---|
| Vehicle | 2016 Alfa Romeo Giulietta | DEVICE |
| Head unit | Continental Uconnect VP2, 5-inch, non-navigation; Bluetooth, FM/AM, CD; **no DAB** | DEVICE |

### 1.2 Before the update (baseline readings)

| Item | Value |
|---|---|
| Baseline firmware | 11.02.00.00 |
| TPI | 5214 |
| Coverage | EURO |
| Hardware release | 0.0.3.1 |
| Firmware release | 0.0.0.2 |
| Uconnect LIVE | 5.9.6 |
| Update Manager | 5.4.1 |

### 1.3 The update

| Step | Observation | Class |
|---|---|---|
| Package | `VP2_CO_12.00.24.01` (archive SHA-256 `7790bfaa…0664c`, 375,253,450 B) | PKG + my verification (docs 29–30) |
| Medium | Dedicated stick prepared on TC1 (the Proxmox host that runs this session), FAT32, label `VP2UPDATE`, one partition, device zeroed beforehand | my action, this session |
| Medium verification | `tools/vp2_media_check.py check-tree --signatures` on the **mounted stick after unmount/remount**: 456/456 files match the manifest by SHA-256, 0 missing, 0 extra, 49 signed items (Version.txt + 48 fragments) verify against the bundled `SWL_PUBKEY.DER`; `fsck.fat` clean | my action, reproducible |
| Start | The update was initiated successfully | DEVICE |
| During | The screen cycled off and on several times and then resumed the same progress display | DEVICE |
| End | The unit reported successful completion and instructed removal of the USB; the USB was removed as instructed | DEVICE |
| After | Ignition cycled normally | DEVICE |

### 1.4 After the update

| Item | Observation | Class |
|---|---|---|
| Engineering menu | Reports baseline **12.00.24.01** | DEVICE |
| Boot | Uconnect boots normally | DEVICE |
| Bluetooth phone | Had to be **paired again** | DEVICE |
| Bluetooth music | Playback works | DEVICE |
| Overall | Owner reports everything currently seems to work normally | DEVICE |

### 1.5 Not individually confirmed (do not read as working or broken)

FM/AM reception, CD playback, USB media playback, steering-wheel controls, Uconnect LIVE (and its version after the update), Bluetooth calls (only music was named), display/language/settings persistence, AF/REG/Diversity settings, and any behaviour in the car in motion. None was reported either way. **No further tests were invented for this record;** if the owner confirms any of them later, add a dated line here.

Also **not reported**: the version numbers of Uconnect LIVE, Update Manager, hardware release and firmware release **after** the update; whether the unit asked for a confirmation before writing (U4 in docs 30/31); how long the update took; whether a manual restart was needed.

## 2. What the observed sequence is consistent with (not directly shown)

- The repeated off/on cycling followed by the same progress screen matches the package's two-phase design (phase 1 boot-chain/PIC/etc. → `RESTART_SYSTEM` → phase 2). This is a reading of the package structure (PKG) against the owner's description; no phase marker was observed by me. **INFERRED.**
- The need to re-pair Bluetooth shows that user data held by the phone module was not preserved (or the pairing records were invalidated). Which mechanism is **UNKNOWN**.

## 3. Conclusions (separate from the facts)

1. **The direct 11.02.00.00 → 12.00.24.01 upgrade was accepted and completed on this unit** (hardware release 0.0.3.1, firmware release 0.0.0.2, TPI 5214, EURO, Giulietta 2016, no DAB), with no intermediate version. This answers the doc 31 questions "11.02.00.00 acceptance" and "required intermediate version", and shows that the resident updater ran the package through to its completion screen, *for this one unit*. The owner's reading of the engineering menu is the sole evidence for the end state.
2. **This is one observation.** It does **not** show that every VP2 hardware variant, every 11.x baseline, every project/carline index, any DAB-equipped unit, or any other market accepts this package. Doc 31's variant-specific unknowns (U9–U12: hardware ID/suffix, project ID, DAB module value, carline index, no-match behaviour) were **not resolved by reading them**; the unit simply passed whatever gates apply. For a DAB-equipped unit, nothing here applies.
3. **Recovery was not needed, so it is still not established.** The "reliable recovery route" row of doc 31 stays *not established*. A successful upgrade says nothing about what would have happened on failure.
4. **Signed-package consistency was not the deciding unknown.** The bundled-key signature check passed and the unit accepted the package; this is consistent with the package being genuine but does not prove provenance (docs 29/30 said the same).
5. **"6Q2" remains unconfirmed.** Acceptance by the unit does not tell me the option code.
6. **Doc 29's NO-GO is superseded as a decision** by the owner's own, informed decision and the observed result; its *risk statements* are historical and are annotated, not deleted (§5).
7. **Plugin work becomes a live question** only in the sense that the host is now the 12.x family (as far as the engineering-menu baseline shows). The Uconnect LIVE version actually installed is **not yet known** (§1.5); the plugin analysis in docs 06/11/17/33 applies to the host that this package installs (5.18.2) only if the unit's preloaded apps were updated with it, which is the expected result of fragment `40101a1` (PKG) but is **unobserved**.

## 4. Updated status of the open items in docs 30/31

| ID / row | Before | Now |
|---|---|---|
| 11.02.00.00 acceptance | suggested, not established | **Observed accepted on this unit** (one unit) |
| Required intermediate version | none documented | **None needed on this unit** |
| Confirmation screen before writing | expected, not guaranteed | **Not reported** (still unknown; owner's wording "update was initiated successfully") |
| U1–U4 (doc 30) | open (owner's acceptance required) | The owner proceeded; the outcome was favourable; U4 (confirmation screen) is still unreported |
| U9–U12 (doc 31) | open | **Moot for this unit** (accepted), **still unknown as values**, not transferable to other units |
| Reliable recovery route | not established | **Still not established** |
| Giulietta 5-inch compatibility | class strong; unit plausible | **Observed working on this unit** (basic functions as reported); other variants unchanged |
| DAB handling | conditional | **Unchanged**; no-DAB unit completed without reported problems |

## 5. How the older documents were treated

Historical assessments are preserved verbatim. Where a statement is overtaken by this event, a dated banner at the top of the document says so: `docs/29`, `docs/30`, `docs/31`, and the matrix row in `docs/14`. The "no document recommends updating" standing rule of earlier HANDOFF versions is kept as history; the update was a decision of the owner, not a recommendation by this project.

## 6. Next step

Plugin installation is a **separate** device action with its own risk and is **not** authorised by this record. See `docs/33-helloapp-device-test-plan.md` for the preparation and its go/no-go criteria.
