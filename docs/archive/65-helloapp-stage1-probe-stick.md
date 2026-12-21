# 65 — HelloApp stage 1: AutoLauncher probe stick (prepared)

2026-12-20. Owner decision:
- "I approve, I understand the risk and I want to proceed. Flash the usb stick."
- The Uconnect LIVE version reading (doc 33 G1) is waived by the owner ("doesn't matter").
- The `VP2UPDATE` stick may be reused.

**Recorded as written acceptance of G7** (no verified recovery for a plugin that breaks the unit). It applies when stage 3 is reached.
The stages still run in order: this is **stage 1 only**.

## What the stick does

- It is the doc 33 stage 1 probe. **Every write goes to the stick; nothing reads or writes the unit's storage.**
- The probe answers:
  - does the AutoLauncher run on this unit at all;
  - is the USB volume `\Hard Disk`;
  - which `CMD.EXE` argument form works.
- The argument form matters for the install line. The 12.x `CMD.EXE` has no `/C` string (doc 33 §4).

`\AutoLaunch\Autolaunch.txt` (ASCII, CRLF, three lines, wait = 1):

| Line | Arguments to `\Hard Disk\AutoLaunch\CMD.EXE` | Success marker on the stick |
|---|---|---|
| 1 | `/C ECHO P1_INLINE_SLASH_C_%COUNT% > "\Hard Disk\AutoLaunch\P1_%COUNT%.TXT"` | `P1_0001.TXT` (inline `/C`) |
| 2 | `"\Hard Disk\AutoLaunch\probe2.cmd"` | `P2.TXT` (script, no `/C`) |
| 3 | `/C "\Hard Disk\AutoLaunch\probe3.cmd"` | `P3.TXT` (script via `/C`) |

The launcher also keeps a `COUNT` file at the stick root (reference behaviour). Its appearance alone shows that the launcher read the
file.

| File | Size | SHA-256 |
|---|---|---|
| `AutoLaunch/CMD.EXE` (from the 12.x package, fragment 4010107; **not in the repo**) | 70,656 | `c1469764…3155` (= doc 04) |
| `AutoLaunch/Autolaunch.txt` | 442 | `7298b4c4…c8e` |
| `AutoLaunch/probe2.cmd` | 60 | `e397d98a…f158` |
| `AutoLaunch/probe3.cmd` | 62 | `f6a31af9…670e` |

The launcher digest of `CMD.EXE` is computed by `tools/s2/autolaunch.py`, my own implementation. It is SHA-256 core-tested against
`hashlib` and reproduces the published 12.x value `d00e2ff5…1adf`.

## Writing the stick

- `tools/s2/write_probe_stick.sh /dev/sdX ~/vp2-stick/stick-probe [--yes]` on TC1.
- It refuses non-USB devices and anything ≥ 256 GB, and lists the stick's current contents before writing (dry run by default).
- It wipes the whole device, so **the old `Auto/EcuOrder.txt` cannot survive**.
- It creates one FAT32 partition labelled `VP2PROBE`, copies the four files, verifies every hash and checks that no `Auto/` folder
  exists.
- The staged tree is in `~/research/vp2/stick-probe/` (dev) and `~/vp2-stick/stick-probe/` (TC1), both outside git.

## In the car (owner)

1. Unit on and idle (radio or Bluetooth audio is fine). Insert the stick. Wait 60 s. Note anything on the screen; take a photo if a
   message appears.
2. Remove the stick and bring it back. I read the marker files.
3. **Stop rule:** if the unit shows an update screen or anything unexpected, remove the stick at once. The stick has no `Auto/` folder,
   so the update detector has nothing to act on.

## Expected results

| Seen on the stick | Meaning |
|---|---|
| nothing new | the launcher did not run (service absent/disabled, volume name differs, or the digest gate failed) → stage 3 as designed is impossible |
| `COUNT` only | the launcher read the file, but `CMD.EXE` did not run or could not write |
| P1 and/or P2/P3 | the launcher works; the present markers give the argument form for the install line |

## Written (2026-12-20, ~14:57 local)

- TC1 `/dev/sdb`, a 3.7 GB "USB Flash Disk".
- Previous content: the 12.00.24.01 update media (`AUTO/`, `Dir.inf`, keys, `Version.txt`), shown in the dry run, then wiped
  (owner-approved). The package remains in `~/research/vp2/dl/` if the update stick is ever needed again.
- Now: one FAT32 partition `VP2PROBE` holding only `AutoLaunch/` with the 4 files. All hashes were re-verified on a read-only mount and
  there is no `Auto/` folder. The stick is unmounted and safe to remove.

## Result (2026-12-20, owner in the car; stick read back on TC1, read-only mount): **PASS**

Owner: inserting the stick opened the media screen with "nessun file multimediale trovato" (no media files found). The stick stayed in
for ≈ 2 min. Nothing else was reported.

| File on the stick after | Content | Meaning |
|---|---|---|
| `AutoLaunch/COUNT` (4 B, `00 00 00 00`) | binary counter 0 | the launcher read `Autolaunch.txt`. The counter lives **in `AutoLaunch\`**, not at the volume root as the reference says |
| `AutoLaunch/P1_0000.TXT` | `P1_INLINE_SLASH_C_0000\r\n` | line 1 ran: `CMD.EXE /C <inline command>` works; `%COUNT%` = `0000` on the first attach |
| *(no `P2.TXT`)* | — | line 2 failed: `CMD.EXE "<script>"` without `/C` does **not** run the script |
| `AutoLaunch/P3.TXT` | `P3_SCRIPT_WITH_SLASH_C\r\n` | line 3 ran: `CMD.EXE /C "<script>"` works |

The original 4 files are unchanged (hashes re-checked). Copies of the 3 result files: [`assets/helloapp-s1/`](../assets/helloapp-s1/).

**VERIFIED on the unit (12.00.24.01):**
- the AutoLauncher service is active and processes a stick inserted during normal operation;
- the USB volume is `\Hard Disk`;
- the custom digest gate accepts `d00e2ff5…` for the unit's own `CMD.EXE`;
- `/C` is supported, although absent from the string table;
- the install line form is `…|1|\Hard Disk\AutoLaunch\CMD.EXE|/C "\Hard Disk\<path>\install.cmd"`;
- the media player's "no files" screen coexists with the launcher.

Doc 33 gates:
- G2 (probe with the planned argument form): **met**.
- G1: waived by the owner.
- G7: accepted by the owner.
- Still open: G3 (stage 2 listing), G4 (plugin stick), G5 (removal stick), G6 (InitOnHMIThread), G8 (baseline).
