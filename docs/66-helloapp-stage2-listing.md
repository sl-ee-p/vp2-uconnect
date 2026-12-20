# 66 — HelloApp stage 2: read-only listing stick (prepared and written)

2026-12-20. This follows the stage 1 PASS (doc 65).
- Same stick (`VP2PROBE`, TC1 `/dev/sdb`), wiped and rewritten.
- One launcher line, in the form verified in stage 1: `d00e2ff5…|1|\Hard Disk\AutoLaunch\CMD.EXE|/C "\Hard Disk\AutoLaunch\list.cmd"`.
- `list.cmd` contains only `ECHO` and `dir`. **Every output goes to the stick; nothing is written to, deleted from or changed on the
  unit.**

| Output on the stick | Command |
|---|---|
| `L0_START.TXT` | marker: script started |
| `L1_ROOT.TXT` | `dir "\"` (unit root, free space) |
| `L2_APPS.TXT` | `dir "\Applications"` |
| `L3_UCAPP.TXT` | `dir "\Applications\UConnectApp"` |
| `L4_PROG.TXT` | `dir "\Applications\UConnectApp\PROG"` (`PLUG_*` folders) |
| `L5_PROG_S.TXT` | `dir /s` of the same (sizes, file list) |
| `L6_STICK.TXT` | `dir "\Hard Disk"` |
| `L9_DONE.TXT` | marker: script finished |

Hashes:
- `Autolaunch.txt` `23fe1eee…ac31`
- `list.cmd` `257ef91f…484d`
- `CMD.EXE` `c1469764…3155`

The stick holds no `Auto/` folder.

Purpose: doc 33 gate G3. Does `PROG` exist as in the package, which `PLUG_*` folders are present, is there free space, and does `dir`
output reach the stick.

Car steps: as in stage 1 (insert during normal operation, ≈ 2 min, remove; pull it at once if anything unexpected appears).

## Result (2026-12-20; the first read on TC1 failed with USB error -71, the re-seated stick read fine): script ran (L0 + L9), **G3 NOT met**

- Unit root `\`: `APPLICATIONS`, `CVTO`, `NATIVEINSTALLATIONFILES`, `OVERTHEAIRAPPS`, `preloadedApps`, `SSW`, `WINDOWS`, `RESFIAT`, `SWL_keys`,
  `NAV`, `MediaCache`, `Program Files`, `My Documents`, `Temp`, `Documents and Settings`, `SpeechSrc`, `Network`, `Hard Disk`.
  **86,786,048 bytes free.**
- `\Applications`: `SOUNDS`, `Startup`, and the empty `AppsRegSave_1.reg`, `AppsLUM.reg`, `AppMgrSettings.reg` (12/17/26 22:08, the
  update day).
- **`\Applications\UConnectApp`: File not found. `…\PROG`: File not found.**
- `\Hard Disk`: `AutoLaunch` only, 4.0 GB free.
- No `COUNT` file this time: it is created only when a line uses `%COUNT%` (INFERRED).

Raw outputs: [`assets/helloapp-s2/`](assets/helloapp-s2/).

**Consequence:**
- The install target of doc 33 (`\Applications\UConnectApp\PROG\PLUG_HelloApp`, taken from the reference and our package reading) does
  **not exist on this unit**. Stage 3 as designed is **NO-GO**.
- Where the LIVE host (UConnectApp) actually lives is UNKNOWN. Candidates: `\preloadedApps`, `\OVERTHEAIRAPPS`,
  `\NATIVEINSTALLATIONFILES`.
- Next: a stage 2b read-only listing of those trees (plus `\Program Files`, `\CVTO`), then compare with the package's CAB layout.

## Stage 2b stick (written 2026-12-20)

- Same launcher line and stick.
- `list.cmd` = `ECHO` + `dir /s` of `\preloadedApps`, `\OVERTHEAIRAPPS`, `\NATIVEINSTALLATIONFILES`, `\Program Files`, `\CVTO`,
  `\Applications\Startup`, `\SSW`, `\RESFIAT` → `M1…M8.TXT`, with markers `M0_START` / `M9_DONE`.
- Read-only; outputs go to the stick only; no `Auto/` folder.
