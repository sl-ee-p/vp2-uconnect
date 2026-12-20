# S1 first-contact test log (template, docs/60)

Copy to `docs/assets/s1/run-<date>/log.md` for a run. Times in UTC from the dev box (`date -u +%T`), phone clock checked at T0.
One line per event. Never write "PCF seen" unless the evidence column names an accept/SDP record for UUID 2AA1B750.

## Header

| Field | Value |
|---|---|
| Date / operator | |
| Approval reference (owner's message) | |
| Stage run (A only / A+B) | |
| Car: ignition state, engine on/off, parked where | |
| Head unit firmware shown (should be 12.00.24.01) | |
| Main phone: where, Bluetooth off? (owner confirms) | |
| Test phone APK version / SHA-256 | |
| Companion mode at start | |
| btsnoop enabled (Y/N, mode) | |
| adb reachable in car (Y/N, how) | |
| Car paired-device list BEFORE (names, count; owner reads it) | |

## Events

| UTC | Actor | Action / observation | Evidence (file:line, photo #) | HFP | A2DP | PCF listener | PCF accept |
|---|---|---|---|---|---|---|---|
| | | T0 snapshot taken | T0-pre-phone.txt | – | – | off | – |
| | | | | | | | |

States: HFP/A2DP = `disc` / `conn` / `audio`; PCF listener = `off` / `listening` / `stopped`; PCF accept = `–` / `#n from <addr>`.

## Normal-function checks (owner, on the head unit, no menus beyond normal use)

| Check | Before | After stage A | After stage B | After cleanup |
|---|---|---|---|---|
| FM radio plays | | | | |
| CD plays (if a disc is available) | | | | |
| Main phone BT audio + call (only at cleanup, main phone back on) | | | | |
| Test phone: HFP call audio (dial voicemail / a known number) | n/a | | | n/a |
| Test phone: A2DP music | n/a | | | n/a |
| Any popup / error text on the unit (photo) | | | | |
| Unit restart / freeze / reboot | | | | |

## Stop record

| Stop trigger (if any) | UTC | What was done | Result |
|---|---|---|---|
