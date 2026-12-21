# Rules and scope

Set by the project owner. They apply to every phase unless explicitly lifted in writing.

## Standing constraints (from the project brief)

- Spare, disposable head unit; do not open the enclosure; no soldering; no external debug hardware.
- No interference with vehicle safety systems. **No CAN bus manipulation.**
- **No firmware flashing** without a separate, explicit decision.
- Prefer USB-based investigation, public firmware, documentation and software analysis.
- Do not assume USB provides filesystem or debug access.
- Distinguish facts, hypotheses and unknowns. Do not confuse missing documentation with impossibility,
  and do not confuse firmware *signing* with *encryption*.
- No remote GitHub repository for this project for now.

## Phase D rules (static analysis of 12.00.24.01)

1. Do not flash, install or execute any firmware, executable, script, installer or extracted component.
2. Do not connect the package to the head unit or modify its internal storage.
3. Do not attempt to bypass firmware signing or authentication.
4. Do not download unrelated firmware packages.
5. Do not assume the package is compatible with the Giulietta, or that a "CO" package suits this vehicle variant.
6. Do not proceed to device testing; stop after static analysis and report.
7. Do not redistribute proprietary firmware files.

## Phase C rules (still binding)

No firmware downloads beyond the one approved package, no installation on the head unit, no changes to internal
storage, no experimental commands on the device, no compatibility assumptions.

## How these rules were applied in Phase D

- Exactly one package was downloaded (VP2_CO_12.00.24.01.zip). The "CO NAV", "334" and 13.x packages were not.
- Nothing from the package was executed. Analysis used byte-level parsers (Python stdlib), `unzip`, `7z` (CAB data
  extraction) and the open-source FRG parser from the audited repository, after reading its source.
- The Fiat Forum's own download button requires login; it was not used. The package came from a public Google Drive
  link that the forum thread author posted (see [04](04-firmware-12.00.24.01-analysis.md)).
- No signature verification or bypass was attempted. Signing key sizes were read; signatures were not checked.

## Phase E rules (2026-12-16)

- No connection to the head unit; no flashing, installation or device testing; do not modify the downloaded package (its SHA-256 was re-checked after the work: unchanged).
- Do not install Mono, .NET, SDKs or other software without asking the owner first (nothing was installed; `apt` was used only for dry-run queries).
- No CAN, UDS, PROXI coding or Diagnostic Server functionality; the Hello World must not use sockets, Bluetooth, Android communication, P/Invoke, telemetry or any firmware modification.
- Do not start the Hello World from the PhoneMirror plugin; do not reuse plugin ID 400100.
- Keep firmware and extracted proprietary assemblies out of the project folder; publish nothing proprietary.
