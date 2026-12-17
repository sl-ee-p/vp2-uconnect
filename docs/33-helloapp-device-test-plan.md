# HelloApp first device test: preparation and go/no-go (Phase Z, 2026-12-17)

**Static and off-device only. Nothing here was installed, executed or inserted.** HelloApp was rebuilt on the PC (no device contact) to confirm the build is reproducible. No stick was prepared. No AutoLauncher entry was written or run. This is a plan with criteria, not an instruction to start.

Evidence labels as in doc 14 §0, plus **DEVICE (owner-reported)** (doc 32) and **REF-13x** (the reference project's report about its own 13.00.78.01 unit, unreplicated by me).

## 0. Bottom line

| Question | Answer |
|---|---|
| Is the first plugin test ready to proceed? | **No, not as a plugin install.** The artifacts are ready and the mechanism is understood on paper, but five gates in §9 are open, and the first of them (what Uconnect LIVE version the unit now runs) is a one-minute owner reading that has not been made. |
| What is the smallest next step? | **Stage 1 only** (§4): a stick-only AutoLauncher *probe* that writes a marker file to the stick and nothing to the unit. It needs the owner's decision, a *separate* new stick, and the unit's own 12.x `CMD.EXE`. It proves or disproves the launcher on this unit before any write to internal storage. |
| Is a reliable uninstall or recovery method established? | **No.** A removal script is plausible with the same mechanism (§8), but it is untested, and nothing documents recovery from a plugin that breaks Uconnect LIVE. Stated plainly: **if HelloApp misbehaves, there is no proven way to return the unit to its present state.** |
| Is the firmware-update USB procedure also the plugin procedure? | **No.** Different detector, different trust model, different evidence (§1). |

## 1. Two separate USB mechanisms

| | Firmware update (just done, doc 32) | Plugin install (this plan) |
|---|---|---|
| Detector | `SSW_SWLMEDIADETECTOR.DLL`, looks for `/Auto/EcuOrder.txt` | `SSW_AUTOLAUNCHER.DLL` (stream driver `ALA_*`), looks for `\Hard Disk\AutoLaunch\Autolaunch.txt` (also `\Storage Card\…`) |
| Trust | RSA-1024/SHA-1 signatures per fragment, verified against the bundled key | **Digest of the launched executable only**, custom-IV SHA-256; script and payload files unauthenticated |
| Evidence on *this* unit | Worked (doc 32) | **None.** Never observed on any 12.x unit |
| Evidence elsewhere | PKG + owner reports | REF-13x (one author, 13.00.78.01); static presence on 12.x (PKG) |

The AutoLauncher exists in 12.00.24.01 (PKG, doc 04 §5: DLL exports, UTF-16 strings `AutoLaunch`, `Autolaunch.txt`, `Hard Disk`, `Storage Card`, `COUNT`; **166 of 166** code/literal words of the reference's pointer list read identically at the same addresses; all 8 custom IV words present, FIPS IV absent). So the mechanism is *very probably the same*, but whether it is enabled and running on the unit is **UNKNOWN**.

## 2. What has to be on the unit (PKG for 12.x; same layout as the reference plugin)

Target directory (INFERRED from loader strings and the factory layout): `\Applications\UConnectApp\PROG\PLUG_HelloApp\`

| File | Size | SHA-256 | Source |
|---|---:|---|---|
| `HelloApp.dll` | 6,144 | `17aeba95f42c66fb5cd1b059afa09e3a67c9d98115bf33c1de2a54f9469b47af` | `src/HelloApp/HelloApp.cs` built by `tools/build_hello_mcs.sh` (**re-run in Phase Z, same hash**), output kept outside the project |
| `PLUG_HelloApp.bin` | 220 | `e7940cd52049252e7bb2eb3f49576f66c7ea29d358343e5826a6170b314eb835` | `build/PLUG_HelloApp/` |
| `ICONS\Hello.png` | | `c49159ea841b0183dfb1a625a17a75c7a3851d2460328c908a62e6e6cec75f09` | `build/PLUG_HelloApp/ICONS/` |
| `ICONS\Hello_Disabled.png` | | `40601a2e5a6e468307f82bc8f4c6ceb06b6748791eefe4bd70eed2135a2cf757` | same |
| `ICONS\Hello_MainImageDisabled.png` | | `09a402d366af423f39e5c6908e9871f36d8049e5812d0ab0045fb356c8bdc207` | same |

**Descriptor** (decoded from the built file): name `Hello`, **ID 990100**, network flag `False`, icons key 3/4, type `APP`, class `HelloApp.HelloPlugin` (key 7, must match the type exactly), order letter `F`, RGB 255/140/0, main image key 12, pronunciations key 101/102. Keys 0, 1, 2, 6 are the minimum seen in factory files; which keys the host *requires* is not proven (the full set is used, as in the factory plugins).

**Assemblies.** `HelloApp.dll` references only: `mscorlib`/`System`/`System.Drawing`/`System.Windows.Forms` 3.5.0.0, `Continental.GUI`, `UConnect.Utility` **5.18.2.21993** (exact build the host ships in 12.x). It must **not** be accompanied by its own copies of any of those: the host's copies are used. No shared plugin DLL needs to be added (the factory plugins' shared DLLs live in `PROG`). The 12.x loader finds one `*app.dll` (or `*manager.dll`) per `PLUG_*` directory; `HelloApp.dll` matches `*app.dll`.

**Not needed:** `System.Core`, `Continental.Configuration`, `Continental.VehicleBus`, `SDKVehicleAccess`, sockets, threads, P/Invoke (doc 11).

## 3. Build preparation (done off-device, to be repeated before any stick is made)

1. `tools/build_hello_mcs.sh REFS OUT` with the 8 references from the *package* (kept in `~/research/vp2/phaseZ/refs/`, outside the project). Phase Z result: **DLL SHA-256 `17aeba95…47af`, identical to Phase F/G**; source and project tree unchanged.
2. Only an `mcs` (Mono) build exists. A Microsoft `csc` build is **not** available and the one known divergence stays open: `taps.ToString()` compiles to `constrained. Int32` + `callvirt` (factory plugins use `call`). Whether the .NET CF 3.5 JIT accepts it is UNKNOWN. The first time that method body is JIT-compiled is when the tile is **tapped** (`TapClicked`), not at load. This is why §6 separates "tile visible" from "tile tapped".
3. Before staging, check the five hashes above against the files to be copied. (A dedicated stick checker for plugin media does not exist yet; `tools/vp2_media_check.py` is for the firmware package. Writing one is a small off-device task listed in §9, G4.)

## 4. Installation procedure and evidence (stage-gated, each stage needs its own owner decision)

Every stage uses a **new, separate stick (FAT32, no firmware files, no `Auto\` folder)**. **Never reuse `VP2UPDATE`**: it holds `/Auto/EcuOrder.txt` and `ALLOW_SELFGRADES` is present in the package, so re-inserting it could start a firmware update again.

The launcher line format (REF-13x doc + PKG static): `<digest>|<wait 0/1>|<exe path>|<arguments>`, ASCII + CRLF, file `AutoLaunch\Autolaunch.txt` on the volume root. The digest is the custom-IV SHA-256 of the **executable that the line launches**. The comparison is made against the digest of the file on the stick, so it is self-consistent; there is no allow-list in the descriptions I read, **but that is reference-project analysis, not something I verified in the 12.x DLL beyond the pointer match.**

| Stage | Purpose | What goes on the stick | Writes to the unit? |
|---|---|---|---|
| **1 Probe** | Does the launcher run at all, what is the USB volume called, does the `CMD.EXE` argument form work | `AutoLaunch\Autolaunch.txt` (one line), `AutoLaunch\CMD.EXE` (**copied from the 12.x package; private stick only, never the project**; custom digest **`d00e2ff5…f1adf`**, recomputed in Phase Z from the extracted file), `AutoLaunch\probe.cmd` that only runs `echo … > "\Hard Disk\AutoLaunch\probe-result.txt"` | **No** (marker on the stick only) |
| **2 Listing** | Read-only look at the unit: does `\Applications\UConnectApp\PROG` exist as in the package, which `PLUG_*` folders, free space | same launcher; script runs `dir /s "\Applications\UConnectApp\PROG" > "\Hard Disk\AutoLaunch\listing.txt"` and `dir` of the volume | **No** |
| **3 Install** | Create `PLUG_HelloApp` and copy the five files | stage 1 launcher + `PLUG_HelloApp\` payload + `install.cmd` modelled on the reference (`md`, `copy`, `if errorlevel`, `if not exist`, log on the stick) | **Yes**, internal flash |
| **4 Verify** | Power-cycle, check the tile (§6) | nothing inserted | n/a |
| **5 Removal** | Prepared *before* stage 3 (§8) | separate stick | Yes |

Evidence that `CMD.EXE` (12.x) has what `install.cmd` needs (PKG, read-only string scan in Phase Z): `copy`, `mkdir`/`md` (help text "md path"), `del` (`/F /S /Q /P`), `rmdir`/`rd` (`/S /Q`), `ren`, `type`, `dir` (`/S /B`), `echo` (redirection `>`), `goto`, `errorlevel`, `exist`, `not`, `IF`. **Not seen:** the `/C` switch the reference uses (`CMD.EXE /C "script"`): absent from the 12.x string table, so whether the unit's `CMD.EXE` accepts it, or needs `CMD.EXE \path\script.cmd`, is **UNKNOWN**. Stage 1 exists to answer exactly that, using the *same argument form* as the later install line.

Unknowns about the mechanism itself, none resolvable off-device:

- Whether the AutoLauncher service is started at all on this unit's image, and whether it still runs when the stick is inserted during/after normal Uconnect LIVE operation (REF-13x says the stick is processed on attach while the unit runs).
- Whether the USB volume is named `Hard Disk` here (REF-13x; strings present in the 12.x DLL, so it is the expected name).
- Whether `\Applications\UConnectApp\PROG` is writable at runtime (the reference writes there on 13.x; risk R6 in doc 07).
- Whether `CMD.EXE` can run from the stick path (it is a normal PE; the reference does this).
- Whether anything from the earlier 11.02 image (the unit-resident updater, old folders) remains and conflicts.

## 5. Pre-installation checks (owner, in the car; none of these needs a stick)

| # | Check | Why |
|---|---|---|
| P1 | Read **Uconnect LIVE** and **Update Manager** versions in the engineering menu | The plugin was built for host `UConnect.Utility 5.18.2.21993`. If LIVE still reads 5.9.6 the preloaded apps were not updated and **everything in docs 06/11/17 stops applying** |
| P2 | Confirm which items of doc 32 §1.5 the owner is willing to treat as working: FM/AM, CD, USB audio, steering controls, LIVE | A baseline before a second change; otherwise a later fault is not attributable |
| P3 | Confirm the unit has been used normally (several ignition cycles) with no unexplained restart | The plugin test must start from a stable baseline |
| P4 | Photograph the Uconnect LIVE menu (current tiles) | Needed to tell a new tile from existing ones |
| P5 | Decide who can reach the car again if the unit fails to boot (daily car) | Recovery has no proven route (§8) |

## 6. Expected success behaviour and failure indicators

Observed only by looking at the unit; HelloApp itself writes no log.

| Sign | Meaning |
|---|---|
| Stage 1: `probe-result.txt` appears on the stick | Launcher works; argument form works; `Hard Disk` volume name confirmed. **First positive signal.** |
| Stage 2: `listing.txt` shows the factory `PLUG_*` folders | The path assumption is right; free space is visible |
| Stage 3: install log on the stick says "completed" (and not "FAILED") | The copy and the existence checks passed. **Says nothing about the tile** |
| After full restart: tile **"Hello"** in the Uconnect LIVE menu (order letter F, orange) | Plugin discovered, assembly loaded, `Init` ran without a caught exception |
| Unit boots normally, all baseline functions still as in P2 | No destabilisation at load |
| Tap tile → black/dark-blue 400×240 screen, "Hello from a custom plugin", "Taps: 0"; **Tap** increments, **Close** returns to the menu; hard Back returns | Widget, paint, fonts, JIT, host hand-off (`Forward`/`Back`) work |

| Failure indicator | Probable meaning (all INFERRED) |
|---|---|
| Probe: nothing on the stick | Launcher not running, digest/line wrong, `/C` form wrong, or wrong volume name |
| Install log says FAILED or has no "completed" line | Internal path not writable/missing, or a file missing on the stick |
| No tile after restart | Not discovered (folder/`.bin`/class mismatch), `LoadFrom`/`GetTypes`/`Init` threw (host catches these: "The app will not be active"), or ID/subscription filtering. Cannot be distinguished without host logs |
| Tile present but tapping closes/restarts Uconnect LIVE or reboots the unit | Exception in `Start`/paint outside the host's catch blocks, JIT rejection of the `constrained.` IL, or watchdog. **Most serious** |
| Uconnect LIVE missing/stuck at start, or unit restarts repeatedly after install | Plugin broke the host load path (the host loads in-process, doc 17 row 6) |

## 7. Avoiding destabilisation of UConnectApp

What limits the exposure (PKG/INFERRED): HelloApp opens no sockets, threads, files or P/Invoke; `Init` does nothing beyond `base.Init()`; no vehicle or phone API is touched; the descriptor flag `False` means it activates without a subscription. Host-side `try/catch` around `LoadFrom`, `GetTypes`, `Init` and the loading phase exists.

What is **not** covered by the evidence:

- **`InitOnHMIThread()` calls `EnsureWidget()`**, which constructs the widget (two `Button`s, `Controls.Add`, colours) **at home-screen update time, i.e. during normal boot, not on tap.** Exceptions there are not shown to be caught (doc 07 row "Plugin failure isolation"). A no-op there, with the widget created in `Start()`, would remove the only widget code that runs at boot. **I have not changed the source** (the tested hash `17aeba95…` stays) — recommended as an owner decision before stage 3, with a rebuild and a new hash recorded.
- Exceptions on later callbacks (`ManageHardBack`, `UpdateLanguage`, paint) and the watchdog reaction (host registers one; reaction UNKNOWN).
- Memory/CPU limits (`requiredRAM`/`MIPS` are for the whole host; RAM size unidentified).
- The `constrained.` JIT question (§3).

Staged observation limits the blast radius: after stage 3 the owner first lets the unit **boot and run with the tile shown but untapped** (this tests discovery/load/`InitOnHMIThread`), and taps only after that is stable.

## 8. Removal and recovery: what exists and what does not

| Question | Answer |
|---|---|
| Supported uninstall | **None.** `UConnectApp.amf` has `deinstallByUser = false`; the plugin folder is outside the signed CAB |
| Stick-based removal | **Plausible, untested.** `CMD.EXE` (12.x) has `del /F`, `rd /S /Q`. Prepare a removal stick **before** stage 3 (same launcher, `remove.cmd`) |
| Order that fits the loader | **First delete (or rename) `PLUG_HelloApp.bin`**, restart: discovery reads `*.bin` descriptors, so with no descriptor the host should not load it (INFERRED; also the `.bin` is read, not held open). **Then** delete the DLL and folder. Deleting a loaded `HelloApp.dll` may fail while the assembly is mapped (`LoadFrom` holds the file) — INFERRED |
| Does the launcher still work if Uconnect LIVE is broken? | **Plausible** (it is a separate CE stream driver started below `UConnectApp`; doc 07), **unverified**. If the unit does not boot far enough, no stick helps |
| Does a firmware re-install remove an added `PLUG_*` folder? | **UNKNOWN.** Fragment `4010107` runs resident `DeleteFolder.exe` (target unknown) and `40101a1` re-installs the CAB; nothing shows an extra folder is removed. Re-flashing is also a firmware operation, outside this plan and **not recommended as a recovery plan** |
| Developer facilities | `EnableDevelMode.bin`, `UConnectDevSettingsView` ("Copy files" to USB, subscription selector) exist in the 12.x host; **how to reach them is unknown**; not a recovery tool |
| Host logs | A `\hard disk\uconnectlogs` path string exists in `UConnect.Utility`; whether logs are written, to where, and how to read them is **UNKNOWN**. No usable device-side diagnostic is established |

**Plainly: no reliable uninstall or recovery is established.** A failure that leaves the unit booting is probably fixable by the removal stick; a failure that prevents boot has no documented route.

## 9. Go / no-go criteria for stage 3 (the actual install)

All must be true. Any false means **NO-GO**.

| ID | Criterion | State now |
|---|---|---|
| G1 | Uconnect LIVE reads 5.18.2 (host matches the references) | **Not read** |
| G2 | Stage 1 probe succeeded with the exact argument form planned for install | **Not done** |
| G3 | Stage 2 listing shows the expected `PROG` layout and room | **Not done** |
| G4 | Plugin stick prepared on a new separate stick, checked against the five hashes by a script, no `Auto\` folder, no firmware files, nothing in the project tree | **Script not written, stick not made** |
| G5 | Removal stick prepared and reviewed (delete `.bin` first) | **Not made** |
| G6 | Owner's written decision on `InitOnHMIThread` (keep tested hash vs. no-op variant with a new hash) | **Open** |
| G7 | Owner states in writing that they accept that **no verified recovery** exists for a plugin that breaks Uconnect LIVE or boot, on a daily car | **Not given** |
| G8 | Baseline P1–P5 recorded | **Not done** |

Stage 1 itself needs only: the owner's decision, a new stick, G1 first, and acceptance that it executes the firmware's own `CMD.EXE` from a stick (low risk by design: stick-only writes, but it is the first time any AutoLauncher has run on this unit).

## 10. Remaining uncertainty (short list)

1. Uconnect LIVE version now installed (P1). 2. Whether the AutoLauncher runs on this unit and what the volume name is. 3. `/C` handling in the 12.x `CMD.EXE`. 4. Whether `PROG` is writable at runtime. 5. Boot-time behaviour of `InitOnHMIThread`. 6. JIT acceptance of the `mcs` IL. 7. Any host diagnostic. 8. Whether a removal stick works when the host is unhealthy. 9. Whether a later firmware reinstall would remove the folder.
