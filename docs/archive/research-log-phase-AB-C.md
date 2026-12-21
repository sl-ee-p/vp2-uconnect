# VP2 research log (cumulative)

Format: [C]=confirmed by me from a primary artifact I read, [R]=reported by a source I read but did not verify, [H]=hypothesis, [U]=unknown.

## 2026-12-16 — Phase B, Tasks 1-4

### Sources read (local copies: ./speedwarn, moppeer_README.md, forum/)
- BurimBasic/UConnectSpeedWarn (created 2026-12-05, 0 stars, 6 commits, C++03 + Python, MIT)
- moppeeer/enhance-uconnect-5 (created 2026-10-08, last push 2026-10-19, 0 stars, AGPL-3.0, 3 commits)
- Fiat Forum thread 455993 (pages 1-9, 2017-2025), thread 480654

### Findings
1. [C] UConnectSpeedWarn contains no head-unit code, no WinCE build, no VP2 communication. Only a desktop-testable NMEA/camera engine with synthetic data. Its docs say "No installable head-unit binary yet".
2. [C] Its VP2 docs target a Fiat 500X (334), not a Giulietta; its firmware analysis (package hash, hardware tuples 0x0D301640, GPS branches) is the author's own and I have not reproduced it.
3. [C] moppeeer/enhance-uconnect-5 is the only VP2-relevant development project found. It contains: C# .NET CF plugin source (apps/headunit-wince), USB AutoLauncher tooling (usb-autolaunch), FRG/XIP reconstruction scripts (firmware/tools), and analysis docs. Targets VP2 CO 13.00.78.01 (Alfa MiTo).
4. [R] That repo claims: Windows CE; ~600 MHz-class CPU (owner-reported); 400x240 logical display; factory `SSW_AUTOLAUNCHER` reads `\Hard Disk\AutoLaunch\Autolaunch.txt` from USB; custom-IV SHA-256 digest of the executable only; plugin dirs `PLUG_*` loaded by Uconnect LIVE via Assembly.LoadFrom without plugin-level signature check; installer copies into `\Applications\UConnectApp\PROG\`. VALIDATION.md says end-to-end vehicle behaviour "Not retested" in the publication pass.
5. [R] Forum (LordMetro, 2018): fragment layout incl. 4010104 EBoot, 401010d Secure Bootloader, 4010102 Application image (XIP), 4010107 TFAT1, 4010132 Diagnostic Server; fragments are signature-signed; "modified WinCE".
6. [R] Forum 2018-11-16: "There is a diagnostic server on the uConnect unit but I am unsure as of how to access it or what it even does". Nothing further found. Purpose, interface and accessibility remain [U].
7. [R] Forum 2023-03 (Ron123456789): Giulietta upgraded 05.01.13.03 -> 13.00.80.01 (CO series) with Alfa logos intact. Unverified; not tied to Giulietta project code 191.
8. [R] Forum 2020 (enzippo): hardware-map strings for 7" VP2R7 (512MB/1GB RAM, eMMC) — different variant, do not transfer to the 5" unit.
9. [U] CPU part number, RAM size, bootloader details for this unit. "ARM" is only supported indirectly (CF JIT claim; PE machine table in verify_reconstruction.py).
10. [C] Not found: PD/NoPD (Vp2_PD / Vp2_NoPD) explanations anywhere; no public package-format spec.
11. Could not reach download.witexedi.aftersales.fiat.com from this environment (no connection). fcc.report is behind a Cloudflare challenge. GitHub API rate limit hit; resume after reset.

### Not done
- No firmware downloaded, no binaries analysed, nothing executed.

## 2026-12-16 — Phase C, repository audit (clone: repo/eu5 @ 7131388, shallow, read-only; nothing built or run except the repo's pure-Python digest tool on b"abc", which matched its own test vector)
- [C] Repo publishes no Continental binaries and no loader source. Plugin-loader description (PluginEnumerator/PresenterController) is the author's summary in firmware/analysis/spotify_headunit_feasibility.md:29-60; the decompiled sources are local to the author (work/...), not published.
- [C] firmware/analysis/ssw_autolauncher_pointers.txt contains ARM-mode instruction words (e.g. e92d4ff0 STMFD) for SSW_AUTOLAUNCHER.DLL of 13.00.78.01 -> 32-bit ARM code (second-hand, via the author's dump).
- [C] build.ps1:69-80 hard-codes GAC_*_V3_5_0_0 CF assemblies + Continental.GUI/Configuration/ConfigurationLibrary/VehicleBus + UConnect.Utility 5.21.0.24663; compiler csc v2.0.50727 with /nostdlib.
- [C] install-phone-mirror.cmd: only md/copy into \Applications\UConnectApp\PROG\PLUG_PhoneMirrorApp; no backup, no uninstall, no checks for pre-existing plugin DLLs beyond 'if not exist' on directories (copy overwrites its own files).
- [R] Forum 4524816: Fiat service doc: "Base line" in Engineering Mode > General = software version. Forum 4705759: another unit (Lancia Ypsilon) baseline 10.01.03.00, hardware release 0.0.3.1, firmware release 0.0.0.2 (identical to the Giulietta's HW/FW release fields -> those fields do not discriminate).
- [U] Everything about 11.02.00.00 internals.

## 2026-12-16 — Phase D (static analysis of VP2_CO_12.00.24.01)
See docs/04-firmware-12.00.24.01-analysis.md for details. Short log:
- Fiat server host did not resolve; fiatforum download needs login; used the public Google Drive folder from forum post 4348916. One file downloaded: 375,253,450 B, SHA-256 7790bfaa…0664c.
- 48 FRG parsed with the reference repo's frg_extract.py, 0 errors; 48/48 Version.txt fragment sizes match; 3 RSA-1024 public keys; every file has a 128-byte .sig.
- Launcher present in 12.x; custom IV present; 166/166 sampled code words identical to the 13.x pointer file; file hashes differ; CMD/PS/WAVPLAY differ (custom digests d00e2ff5…, 5592b7c8…, adb70b97…).
- UConnectApp 5.18.2.21993 (13.x: 5.21.0.24663); UpdateManager appVersion 05041 = owner's 5.4.1.
- Plugin loader strings/IL confirmed (DiscoverInstalledPlugins, LoadAppAssemblyInstance with per-stage catch). Plugin ID 400100 = NavigatorManager.
- PlugIn: 12 abstract members, all overridden by PhoneMirror. Widget/Button/GraphicsContext members present (DrawString too).
- ssw_DiagServer.dll = AUTOSAR UDS-over-CAN server (stream driver); not a development interface.
- No removal/recovery route found. Mistake caught and corrected in docs: FRG count is 48 (33 with data), not 96.

## 2026-12-16 — Phase E (variant verification, host version, Hello World, build environment)
- Carlines: package names 636=Doblò, 637=Ducato, 955=MiTo; 940 only as "FIAT 940 EU" (front_cst_000E) + EcNrFGA940*; Wikipedia: Giulietta = Type 940. No vendor doc names the Giulietta for this package. ClubAlfa blocked scripted access (HTTP 403): not read, not bypassed.
- Host: FilterDiscoveredPlugins (ID catalogue filter) has no call sites in 12.x; CataloguePlugins IDs incl. 300400/300600; 900100 is a host constant; always-available path for network flag False; DevSettings view + EnableDevelMode.bin present, access path unknown.
- Update Manager 5.4.1 (= owner's version) carries UConnect.Utility 5.4.1.28415 built on CF 3.5/Continental.GUI 1.0.0.0, but with no PlugIn contract (90 types vs 178).
- 8/8 factory descriptors reproduced byte-for-byte by the encoder; HelloApp descriptor/icons generated (ID 990100).
- Hand-made typed-signature check found one real error (font enum is Continental.GUI.ContiFontTypes.Fonts, nested) — fixed. Docs corrected: mscorlib 2.0.0.0 reference in EcoDriveApp comes via Ionic.Zip.CF.
- No compiler on the host (csc/mcs/mono/dotnet/wine absent). apt dry-run for mono-mcs: 22 packages, 7.3 MB. Nothing installed.
- Firmware package re-hashed after the work: SHA-256 unchanged (7790bfaa…0664c). Firmware stayed outside the project.
