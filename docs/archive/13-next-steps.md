# Final answers and next steps (Phase E, 2026-12-16; later phases below, newest first)

> **Reading guide (Phase M.1):** the **current** next-action list is the newest phase section below (Phase S as of 2026-12-17; it supersedes the "Phase M status" list it previously pointed to) (identical in [14](14-phase-H-11x-discovery.md) §10 and HANDOFF "Next action"). Older "next step", "approvals requested" and "ranked options" lists in the phase sections below are **historical**; where one was completed (e.g. Phase F compile) or superseded, it is marked.

> **Standing rule (Phase J):** no document in this project recommends updating the unit, installing a plugin, probing it over USB or flashing it. Every device-touching option below is listed **for completeness only**, is **closed**, and may be considered only after a **separately approved risk and recovery assessment** (see [07](07-risk-and-recovery.md), whose recovery questions are still UNKNOWN) *and* a fresh explicit decision from the owner. Nothing here implies that an 11.02 unit accepts 12.00.24.01.

## Phase S status (2026-12-17, NavLink v1 spec and off-device prototype; nothing touched the unit)

- Done: **R0** NavLink v1 frozen ([20](20-navlink-v1-spec.md)); **R1** portable C# core + Python phone simulator + co-simulation of the real client under 12 fault scenarios, 46 C# + 24 Python tests green ([21](21-navlink-prototype.md)); **R2** 400×240 mock-ups, 12 states × EN/IT × day/night, 0 text overflows ([22](22-navigation-ui-design.md)); **R3** Android endpoint design ([23](23-android-endpoint-design.md)): no general API for another app's guidance; OsmAnd AIDL recommended as first source, notification listener as experimental second, Google Navigation SDK only for a self-built nav app.
- Protocol change found by simulation: duplicates never refresh freshness; phone must re-sample at least once per second (doc 20 §6).
- **Next actions (off-device, each needs a go-ahead):** (S1) review/approve the spec and the mock-ups (icon refinements listed in doc 22 §6); (S2) Android prototype of the *NavLink part only* (source adapter + store + HTTP on a plain socket, tested with the existing C# harness over Wi-Fi/adb, no car); (S3) SLIP/TCP loopback design and tests on the PC; (S4) Continental UI adapter source (draw-list replay on `GraphicsContext`) compiled with `mcs` only. Earlier optional items unchanged.
- Still closed: loading a plugin, opening the PCF link, Bluetooth pairing/testing with the car, audio, installation, update.

## Phase R status (2026-12-17, phone-to-VP2 navigation transport; static only)

- Done: PCF traced in the 12.x package ([19](19-phase-R-phone-navigation-transport.md)); NavLink v1 designed; **GO for off-device prototype (R0–R2)**, **NOT YET** for anything touching the unit.
- **Next actions (all off-device, each needs a go-ahead):** (R0) freeze the NavLink v1 spec and maneuver/icon table; (R1) phone-side simulator + portable state-machine tests on Mono; (R2) 400×240 layout mock-ups; (R3) review of the phone-side PCF endpoint design (no copying of the AGPL reference). The earlier optional items (five forum searches, `csc` build, Service News 007.19) are unchanged.
- Still closed: loading a plugin, opening the PCF link, audio, installation, update.

## Phase Q pointer (2026-12-17)

Feature feasibility: [18](18-phase-Q-feature-feasibility.md). Staged design only; all device stages closed; **NOT YET**.

## Phase P pointer (2026-12-17)

12.x target evaluation: [17](17-phase-P-12x-target-evaluation.md). Capable host, unestablished unit compatibility, no documented path, no recovery route: **NOT YET**.

## Phase O pointer (2026-12-17)

Manufacturer-path research: [16](16-phase-O-firmware-path.md). **NOT YET**: Service News 007.19 unread (owner lead), 6Q2/6Q3 undefined, no official recovery information; nothing recommends an update.

## Phase M status (2026-12-17, documentation reconciliation only; no retrieval, nothing downloaded, no device contact)

- Done: Phase L findings reconciled into docs 09, 10, 13, 14, 15 and HANDOFF (banners/addenda; Phase E–K text preserved).
- **Resolved by Phase L (ORIGINAL posts, thread 113860, retrieved 2026-12-17):** a **reported** 11.02.00.00 baseline on a late-2016 Giulietta (Sbiellato #821/#839) followed by a **reported** update (loading began, 20–25 min; radio/BT/USB/AUX checks afterwards, #837/#839; completion inferred) whose target he typed as "31.0.57.5" (#837, 2022-08-14; the reading 13.00.57.05 is **my INFERENCE**; it is not in any of his posts I retrieved); saiojitsu 11.02.00.00 (#817) → "rimasto alla 13.00.74.00" (#846), path unstated; one reported refusal of 13.00.74.00 ("incompatibilità file", #837).
- **Still not found:** any 11.02.00.00 → 12.00.24.01 (or any 12.x) report, **within the searches actually run** (one exact-phrase search `"11.02.00.00"`, two member searches, ≈ 4 thread pages; five planned searches not run; ≈ 86 of 97 pages unread). Assessment: acceptance is **plausible, unreported, unverified** (docs/15 §9.4; [14](14-phase-H-11x-discovery.md) §8.4).
- **Unchanged and unknown:** whether the owner's unit matches Sbiellato's (non-nav, LIVE, hardware release 0.0.3.1, TPI 5214 unstated); the unit-resident updater's gates; all plugin-host questions (5.9.6 loader, `UConnect.Utility`, AutoLauncher, storage, recovery). Firmware-update acceptance and plugin-host compatibility are **separate** questions.
- **Next evidence, in order of cost, all off-device and public-only:** (1) the five unrun forum searches `"11.02"`, `"11.01"`, `"10."`, `"06.02.00.00"`, `"12.00.24.01"` (≈ 2 requests each); (2) optionally a bounded read of thread 113860 pages ≈ 4–16, 19–20, 22–25 (≈ 20 requests); (3) the owner may search ClubAlfa in a browser. Each needs a fresh go-ahead. Nothing here recommends an update, install, probe or flash.

## Phase K status (2026-12-17, public retrieval of ClubAlfa posts; nothing downloaded)

- Done: both ClubAlfa threads retrieved from the **original pages** by ordinary HTTP GET (no challenge, nothing bypassed); Wayback snapshot (2021-05-11) of thread 113860 p.1 cross-checked; texts, translations, timeline and ledger in [15](15-clubalfa-post-transcriptions.md).
- **Result on the missing link:** the installer (A #8/#10, **Pissa**) had **06.02.00.00** (2017-02-23; context 2017-05-20), **not** 11.02.00.00; the 11.02.00.00 reporter (**realdamiano**, B #1) is a different person with no later report. **No documented 11.02 → 12.00.24.01 upgrade exists in the retrieved record** *(Phase M: still true for 12.x; an 11.02.00.00 → 13.x report was found in Phase L)*. The progression stated in Phase I is chronology only.
- New REPORTED facts: Fiat aftersales host `download.witexedi.aftersales.fiat.com` as the stated origin of the 2017 file (links dead by 2018-08-02; no hash of that file was posted; my package's identity with Fiat's original stays UNPROVEN); "Ripristino APPS" needed after the update on APPS-button units.
- *[Phase M: partly answered by Phase L for 13.x only: Sbiellato states 11.02.00.00 before an update (see Phase M status above); still none for 12.x.]* Remaining gap and next evidence (Phase K wording): any Giulietta (ideally MY16, 5" no nav) post stating **11.02.00.00 immediately before an update**: thread 113860 pages not yet read (4–16, 19–20, 22–68, 70–97) hold ≈ 900 posts; a full-text pass is a larger request load (≈ 90 further requests) and needs an explicit decision. Cheaper: the owner searches the forum for "11.02" in a browser.
- Unchanged: no download (incl. the Drive links in the posts), no device contact/install/flash; the standing rule at the top of this file applies. Nothing here recommends attempting an update.

## Phase I status (2026-12-17, evidence incorporation + update-metadata inspection; nothing downloaded)

- Done: owner-relayed ClubAlfa evidence recorded as **REPORTED** (11.02.00.00 on a Giulietta 5" non-nav, 2017-01-31; 12.00.24.01 on Giulietta, 2017-07/08; p.21) and the Phase H "no 11.x evidence" conclusion **corrected** ([14](14-phase-H-11x-discovery.md) §8, banner). Scripted fetches of the ClubAlfa pages still return HTTP 403 (no workaround attempted), so the relay is not independently verified.
- Done: 12.x update metadata inspected ([14](14-phase-H-11x-discovery.md) §8.3): version-compare design, no `ALLOW_DOWNGRADES`, two-phase update with `RESTART_SYSTEM`, hardware/project/carline/signature/SHM/bootloader gates; **absence of a minimum-baseline field does not prove 11.02 compatibility**; the unit-resident 11.02 manager is the unseen gate.
- **Next evidence (single most valuable):** owner pastes the verbatim text (post numbers, dates, version strings) of ClubAlfa 113860 posts #1, #4, #8–#10, page 21, and 111112 #1 + replies. It could establish the starting baseline of the Aug 2017 Giulietta installer, any LIVE-app observations before/after, and the source of the 2017 package (possible links to older media). No download needed. Any package found is reported first; no download without explicit approval.
- Exact posts still needed for the installer's starting baseline: [14](14-phase-H-11x-discovery.md) §9.
- Not approved/performed (unchanged): any download (incl. `UpdateDocumentationVP2.pdf`), any device contact/USB probe/install/run, any flash.

## Phase H status (2026-12-17, discovery only; nothing downloaded)

- Done: public-source discovery for 11.02 / 5.9.6 (web pages read only); the 5.4.1 `UConnect.Utility` identified as Update Manager's private copy; comparison table of 12.x vs unit; carline 940 evidence ranked. Details: [14](14-phase-H-11x-discovery.md); [10](10-host-version-compatibility.md) §6.
- Result **[the "11.02 evidence" part SUPERSEDED by Phase I: ClubAlfa was 403 to my tools; 11.02.00.00 on a Giulietta is REPORTED, owner-relayed]**: **no credible 11.x / 11.02 evidence exists in the public sources my scripted tools could reach**; no 11.x package found, so **no download to request**. Strongest 940 evidence is still the 12.00.24.01 package itself (CONFIRMED) plus one Giulietta owner's report of 05.01.13.03 → 13.00.80.01 (REPORTED).
- Optional Windows `csc` work: not practical here (no Windows compiler; nothing installed or added).
- **[Phase H wording; carried out by the owner in Phase I]** Most valuable next step (owner-assisted, no download, no device): read the ClubAlfa thread `https://forum.clubalfa.it/threads/uconnect-5-aggiornamento-software-firmware.113860/` in a browser (Cloudflare blocks scripted access; not bypassed) and paste any posts mentioning `11.02`, `11.01`, `10.`, `5.9`, "baseline" or Giulietta. Second: approve (or not) the `UpdateDocumentationVP2.pdf` download (documentation only).
- Unchanged and still closed: any device contact, USB probe, install, run or flash. A full update to 12.00.24.01 would install the 5.18.2 host only if the unit accepted the package (UNKNOWN), and it is a flash decision outside current rules; it is not recommended.

## Phase G status (2026-12-17, static validation only)

- Done: enum constants verified against 12.x metadata (all five MATCH); DLL structure inspected and compared with the ten factory `PLUG_*` DLLs; build script re-run in a clean directory (hash unchanged); Windows `csc` value assessed; 5.9.6 vulnerabilities tabulated ([11](11-hello-world-design.md) §5c; [12](12-build-environment.md) §9).
- New finding: Mono emits `constrained. Int32` + `callvirt Object::ToString` for `taps.ToString()`; `csc` (factory code) emits `call Int32::ToString`. Source not changed. Options for the owner: leave as is until a `csc` build exists, or decide whether to change `taps.ToString()` (e.g. build the text differently) so that `mcs` produces the factory idiom. Not done.
- Not approved/performed (unchanged): PDF, firmware downloads, any device contact/install/run.
- Suggested next safest milestone: **evidence for the 5.9.6 host** without touching the unit — e.g. the owner's engineering-menu screens beyond the readings already given, or locating any ≤ 11.x package description (item 3 below); and/or a Windows `csc` build when a PC is available. Anything that touches the unit remains a separate explicit decision.

## Phase F status (2026-12-17)

- Approved and done: Mono `mcs` installed; HelloApp compiled off-device (clean); DLL inspected. Details and hashes in [12](12-build-environment.md) §8.
- Still **not** approved/performed: PDF download, further firmware downloads, any device contact, install, flash or run.
- Option 1 of the table below is **done with Mono** (weaker than `csc`). Remaining decisions: a `csc` cross-check on Windows; the PDF; whether to go further than static work at all.
- Suggested next safe milestone (no device): **(a)** Windows `csc` build to confirm 2.0-level conformance and diff the DLL structure against the Mono one; **(b)** compare the compiled-in enum constants with the 12.x enum values (small script); **(c)** then decide, explicitly, whether to leave off-device work. The device-facing steps (5–7) stay closed.


## Phase E final questions

1. **Is the 12.x package demonstrably relevant to the Giulietta?** Only at **family level**. It lists carline **940** (the Giulietta's type code) and ships 940-specific
   front-panel and audio configuration, and it is built to handle non-navigation units (dummy navigation/GPS fragments). No vendor document naming the Giulietta could be obtained, and the unit's own
   hardware ID/front version are not mapped to the package. It is "in the Giulietta's firmware family", not "proven to be the Giulietta's software". ([09](09-vehicle-variant-verification.md))
2. **What can we infer about the 5.9.6 plugin host?** Little. Update Manager 5.4.1 (identical version to the unit's) shows a platform with CF 3.5 and the Continental GUI libraries (INFERRED, moderate), and the
   5.18.2 manifest only requires firmware ≥ 8.0.44.1. But the 5.4.1 `UConnect.Utility` contains **no** plugin contract, so there is no evidence about 5.9.6's plugin loading, descriptor, catalogue filtering or API. ([10](10-host-version-compatibility.md))
3. **Can the minimal plugin compile against the 12.x assemblies?** **Not tested — no C# compiler is installed and nothing may be installed without approval.** A hand-made signature check of every call against typed 12.x metadata found no mismatch and
   caught one real error (font enum). Compile status: UNKNOWN. ([11](11-hello-world-design.md), [12](12-build-environment.md))
4. **What remains unknown about the 11.02 unit?** Its Uconnect LIVE 5.9.6 plugin contract and loader; whether an AutoLauncher exists and what its `CMD.EXE` digest is; whether internal storage is writable; whether a catalogue ID filter is active;
   its hardware ID/front version; whether `\Applications\EnableDevelMode.bin` or the developer settings view exist and how they are reached; what the resident `DeleteFolder.exe` removes; any recovery route.
5. **Next safest step:** an **off-device compile** (Windows PC with .NET 3.5 enabled, or Mono installed here with the owner's approval), then record the diagnostics. No device contact.

## Approvals requested (nothing done)

- ~~Install `mono-mcs` in this container?~~ **Approved and done in Phase F.** A Windows `csc` cross-check is still open.
- May I download Fiat's `UpdateDocumentationVP2.pdf` (documentation only) from the same Drive folder?

## Ranked options (all need an explicit go-ahead; ranking is by information gain, **not** a recommendation to act)

Rows 1–4 are off-device. **Rows 5–7 touch the unit and stay closed** until a separate risk and recovery assessment is approved and the owner decides explicitly; this table does not recommend them.

| # | Action | Touches the unit? | Gives |
|---|---|---|---|
| 1 | Compile HelloApp against the 12.x references (PC or Mono), then inspect the DLL with `tools/clr_meta.py` *(Mono build and static inspection done in Phases F–G; a Windows `csc` build is still open)* | no | compiler-verified API compatibility with 12.x; real diagnostics |
| 2 | Read `UpdateDocumentationVP2.pdf` | no | version chain, procedures, possibly hardware notes |
| 3 | Search for an ≤ 11.x package/description | no | direct evidence about the unit's generation (none known to be public; Phase L found forum *reports* of 11.02.00.00 → 13.x, not a package) |
| 4 | More static work on 12.x: where the developer settings view is reached, `DeleteFolder.exe` references, log paths | no | recovery and access questions |
| 5 | USB probe: `CMD.EXE` writes a marker file to the **stick only** (needs the unit's own `CMD.EXE` digest; unknown) | USB insert only | whether an AutoLauncher exists there |
| 6 | Internal-storage write probe | **writes storage** | whether the plugin directory is writable |
| 7 | Install Hello World | **writes storage; no documented undo** | the actual goal |

Items 5–7 are outside current rules and each needs a fresh decision; see [07](07-risk-and-recovery.md).

## Open questions

- Is an ≤ 11.x package or description obtainable (the Drive folder starts at 12.00.24.01; 04.x/06.x/05.01.13.03 are reported taken down)?
- Do "hardware release 0.0.3.1" and TPI 5214 map to `HwIdMap`/`PrjctMap` entries or to a `front_cst_<n>` file?
- Does a 5.9.6 host apply the plugin catalogue filter (`FilterDiscoveredPlugins`, uncalled in 12.x)?
- What do `WhereinApp`/`AppLevel` mean in the `Forward` handoff (copied from the factory pattern)?
- The SMB "SWL_SHARE" network software-load path in `SSW_SWLMEDIADETECTOR.DLL` is out of scope unless requested.
