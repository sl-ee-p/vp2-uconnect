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
