# Tools

The ones used most: `car_key_on.py` (the next session in the car), `make_release.py` (the public USB sticks), `build_media_app.py` and `build_drive_app.py` (the apps), `vp2app.py` (installs them on the development car), `vp2shot.py` and `vp2stick.py`
(tests on the radio with a phone as the USB stick, [docs/56](../docs/56-remote-control.md)), `record_drive.sh` and `car_signals.py` (recording the car's signals, [docs/66](../docs/66-car-signals.md)).

## Analysis scripts

Read-only helper scripts written for this project (Python 3 standard library only). They parse bytes; **they never execute firmware**.
Run each with `python3 -I` (isolated mode) from a directory that contains no untrusted files, passing paths as arguments; point them at
firmware that lives outside this folder.

| Script | Purpose |
|---|---|
| `pe_info.py FILE…` | PE header summary: machine type, subsystem, exports, imports (by name or ordinal) |
| `clr_meta.py FILE…` | Minimal ECMA-335 metadata reader (assembly identity, assembly references, types, methods). Used by the scripts below |
| `api_dump.py ASSEMBLY TYPE…` | List a managed type's methods (visibility, virtual, abstract) and fields |
| `sig_counts.py ASSEMBLY TYPE METHOD…` | Parameter counts of named methods |
| `il_strings.py ASSEMBLY REGEX…` | Which methods load which `#US` strings (heuristic IL scan); lists their called members |
| `il_callers.py METHODNAME ASSEMBLY…` | Which methods call a given method name (heuristic) |
| `cab_tree.py CAB_DIR OUT_DIR` | Rebuild a WinCE CAB's install tree from `_setup.xml` (copy only) |
| `decode_desc.py FILE…` | Decode a plugin `PLUG_*.bin` protobuf descriptor |
| `sigdecode.py ASSEMBLY TYPE [METHOD…]` | Typed method signatures (return/parameter types, assembly of each type) — used for the hand-made API check |
| `il_method.py ASSEMBLY METHOD…` | Ordered string literals and called members of a method (heuristic IL scan) |
| `il_constants.py enums ASM TYPE…` / `il ASM [TYPE::METHOD]` | Phase G: numeric values of enum members from the Constant table (nested names as `Outer/Inner`); minimal read-only IL disassembler with resolved call targets and `ldc.*` literals |
| `xf_parse.py HTML OUT.json` | Phase K: parse a saved public XenForo thread page into posts (author, post id/number, date, vehicle badge, text, quotes, links); stdlib only; reads local files, never contacts the forum |
| `xf_search_parse.py HTML` | Phase L: list the result rows (URL, title, author, snippet) of a saved public XenForo search-results page; reads local files only |
| `build_hello_mcs.sh REFS_DIR OUT_DIR` | Compile `HelloApp.cs` with Mono `mcs` against the 8 extracted 12.x references; `OUTNAME=Hello2App.dll` sets the output name (refs and output stay outside the project) |
| `vp2plug.py` | M1 plugin pipeline: `build`, `install [--write]`, `remove FOLDER [--write]`, `logs [--write]`, `write TREE`, `readback [--minutes N]`, `report LOCAL` (outcome of a stick already pulled, e.g. by `vp2stick.py pull`), `status`; `plugin.json` `assets` copies extra PNGs into `ICONS\\` (optionally `flatten`ed onto a colour); compiles `src/PluginKit/SafePlugin.cs` + plugin sources, generates versioned `PLUG_<Name>_v<M>_<m>_<p>` stick trees, updates `data/unit-plugins.json` on confirmed readback |
| `vp2stick.py` | Phone-as-USB-stick (VERIFIED on the unit 2026-12-24: enumeration + read-only `logs` stick): `build SRC`, `attach`, `detach`, `status`, `pull OUT`, `cycle SRC` over WiFi adb on a rooted phone (configfs `mass_storage`, FAT32 image, media byte 0xf8, adb-only config restored on `detach`) |
| `s2/autolaunch.py` | AutoLauncher digest + stick-tree builders: `probe`, `listing`, `install`/`install2`/`install3` (proven 0.2), `logs`, `remove` (0.1 only), `remove-hello2` (`PLUG_Hello2` + 0.1 leftovers, offline-tested only); plus generic M1 generators `plugin_install_cmd`, `plugin_remove_cmd`, `plugin_remove_multi_cmd`, `plugin_logs_cmd`, `script_tree` ([docs/02](../docs/02-plugin-guide.md) §6) |
| `png_flatten.py` | Flattens 8-bit RGBA PNGs onto a solid colour (standard library only): the unit draws plugin PNGs without alpha. Tests: `tests/test_png_flatten.py` |
| `tests/test_vp2plug.py` | Unit tests for `vp2plug.py` (descriptor byte identity, naming/validation, script safety invariants, `remove-hello2`, `apply_pending`, optional `mcs` build) |
| `s2/write_probe_stick.sh DEV TREE [--yes]` | Run on TC1: wipe a USB stick, FAT32 `VP2PROBE`, copy a tree, verify every file by hash |
| `make_hello_assets.py OUT_DIR` / `--selftest DIR` | Generate the Hello descriptor + icons; re-encode factory descriptors byte-for-byte as a format test |
| `vp2_platform_audit.py <xip\|resfile\|hive\|hmi> FILE…` | Read-only offline parser for WinCE multi-XIP `ROMHDR` regions (`image_0019.bin`, `image_000b.bin`, `image_000a.bin`), `RESFIAT/resource.file` 5-section headers & 24 font metrics, decompressed WinCE 6.0 `MIKE` (`FSREGHIVE`) binary registry hives (`.hv`), and `HS_VP2HMI.DLL` screen/event inventories (stdlib only; tested in `tools/tests/test_vp2_platform_audit.py`) |
| `wince_xip_extract.py <list\|extract> IMAGE [OUTDIR]` | Lists the files of a WinCE 6.0 multi-XIP image and decompresses them (page table + LZX with the E8 call translation undone). Writes only outside the project; output is firmware-derived, never commit it. Feeds `vp2_platform_audit.py hive` (docs/43) |

Notes and limits:
- The IL scanners are heuristic (byte patterns for `ldstr`/`call`); treat results as pointers, not proof.
- `clr_meta.py` supports the tables found in these CF 3.5 assemblies; it is not a general-purpose reader.
- Some scripts expect the reference project's helpers in `~/research/vp2/scripts/`.

## Reproducing the 12.00.24.01 analysis (read-only)

1. Verify the archive hash: `7790bfaaf135322dd2821b795f00875fef7fd53b22b1f99d7c3d626acf40664c  VP2_CO_12.00.24.01.zip`.
2. `unzip` into a new empty directory (nothing is run).
3. Parse fragments with the reference project's `firmware/tools/frg_extract.py` (read it first; it only parses and writes under its output directory).
4. Binaries of interest are under `<frg>/4010107/MMP_MID/VP2/PROG/4010107/data/NAND Flash/WINDOWS/`.
5. `<frg>/40101a1/…/SWL/PreloadedApps.zip` → `UConnectApp.CAB` → `7z x` into a new directory → `cab_tree.py`.

The package itself is proprietary and is not stored in this project; `data/package-manifest-VP2_CO_12.00.24.01.json` lists every file's size and SHA-256.

- `vp2_media_check.py` (Phase W): read-only verifier for the VP2_CO_12.00.24.01 archive, an extracted tree or a mounted USB stick against `data/usb-manifest-VP2_CO_12.00.24.01.json`; run `python3 -I … selftest` first.
- `swl_xref.py` (Phase X): Thumb string cross-reference/disassembly helper for the updater DLLs; needs `capstone` (use a throwaway venv); returned no references for the message strings it was tried on, so it is of limited use.
- `navlink_probe.py` (Phase S0.1): polls a live NavLink v1 endpoint (e.g. the phone through `adb forward tcp:18765 tcp:8765`) like a unit, validates every body with `navlink/sim/navlink_sim/validate.py`, re-handshakes on 410 and prints sessions, sequence checks, max `age` and status/manoeuvre histograms (`--jsonl` keeps every reply). Read-only GETs; stdlib only.
- `pcf_sim.py` (Phase S0.2): offline PCF link simulator: virtual VP2 and phone ends over an in-memory RFCOMM stand-in (optional DCC `CLIENT`/`CLIENTSERVER`, RFC 1055 SLIP, IPv4/TCP subset, HTTP in proxy form, `/app/properties`, `/navlink/*` routed to the unchanged Python NavLink phone), fault injection (loss, corruption, silence, cut/redial, phone restart). Virtual clock, stdlib only, no sockets or Bluetooth. `python3 tools/pcf_sim.py --seconds 20`; tests in `tools/tests/test_pcf_sim.py`. Every layer is labelled CONFIRMED / REP-13 / ASSUMED (doc 49 §9).
- `frame_budget.py` (Phase AA): `table` prints the 400×240 frame bandwidth/fps budget against the assumed Bluetooth link scenarios (stdlib); `measure OUT_DIR [IMG…]` encodes own synthetic/mock-up frames as JPEG/PNG and prints sizes (needs Pillow, use a throwaway venv). Tests: `python3 -m unittest discover -s tools/tests`.
- `s1/` (S1-PREP, doc 60): read-only helpers for the first car contact. `phone_snapshot.sh <serial> <out> <label>` (bonds, HFP/A2DP, companion prefs/FGS, keyguard, snoop setting), `phone_capture.sh <serial> <out>` (live logcat, UTC, never clears buffers), `grep_evidence.sh <logcat>` (HFP/A2DP vs SDP/RFCOMM/PCF lines), `pi_snapshot.sh <out> <label>` (rfkill + BlueZ pairings; never unblocks). None of them pairs, advertises or starts anything.
- `s1/pi_observe_rehearsal.py` (S1-PREP-2, doc 61): Pi-side bench client for the phone's observe-only PCF listener: `ADDR sdp` (is the PCF record advertised?), `ADDR link --n N --hold S` (connect, send marked DCC/SLIP/HTTP-looking bytes, record every byte the phone returns and when it closes; JSON). Bench only, never near a car.
- `s1/snoop_find_uuid.py <btsnoop_hci.log>` (S1 Stage A, doc 62): lists every HCI record containing the PCF UUID bytes with direction, time and neighbouring records (hex). Stdlib; run with `python3 -I`.
- `vp2shot.py svc STEP...`: builds `src/SvcProbe/Svc.exe` (references `Continental.Broadcast/Media/Audio` from `~/research/vp2/phaseZ/refs/`) and runs read-only factory radio/media/audio reads on the unit (`audio`, `radio`, `lists`, `media:TYPE`, `wait:MS`); writes only `SVC_LOG.TXT`. Plan: docs/57. Not yet run on the unit.
- `vp2shot.py car STEP...`: builds `src/CarProbe/Car.exe` (references `Continental.VehicleBus`) and reads car signals, read-only (`net`, `read:N,N`, `rec:S:MS:N,N`, `wait:MS`), docs/65. Names, scaling and evaluation: `car_signals.py list|show DIR`. Tests: `tests/test_car_probe.py`.
- `vp2shot.py demo SECONDS`: VP2Drive, the driving data screen, from the stick with a simulated drive (docs/65 D6b); nothing is installed and the car is not asked; `--events` for the engine's pop-ups (docs/70 §6). `build_drive_app.py` builds the app. Tests: `tests/test_drive_app.py`.
- `vp2shot.py nav SECONDS [--it]`: builds `src/NavProbe/NavProbe.exe` (`navlink/core` + CF sockets) and runs the NavLink client on the unit against the phone over PCF; writes only `NAV_LOG.TXT`. Off-car: `mcs -r:System.dll src/NavProbe/NavProbe.cs src/Common/Watchdog.cs navlink/core/*.cs`, then `mono NavProbe.exe OUT 25 en 127.0.0.1:PORT` against `navlink_sim.server`. VERIFIED on the car 2026-12-24.
- `vp2shot.py net STEP...`: builds `src/NetProbe/Net.exe` (CF sockets, references the CF `System.dll`) and runs HTTP GETs from the unit to the phone at 192.168.1.1:80 over PCF (`ips`, `get:PATH`, `bench:N`, `wait:MS`); writes only `NET_LOG.TXT` on the stick. VERIFIED 2026-12-24 (154 KB/s).
- `vp2shot.py`: screenshot through the phone-stick: builds `src/ScreenShot/Shot.exe` (read-only GDI capture), stick tree, cycle, pull, PNG. VERIFIED that it runs on the unit (2026-12-24); first capture all black.
- `bmp2png.py`: 24-bit BMP → PNG, stdlib only.
