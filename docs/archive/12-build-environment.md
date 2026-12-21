# Build environment (Phase E, Task 4; Mono build results added in Phase F, §8)

> **Phase F update (2026-12-17):** §§1–7 are the Phase E record and are kept unchanged (they describe the situation *before* Mono was installed). The Mono install and the first compile are in **§8**. A Mono compile is not a Microsoft `csc` build; see §8.5.

## 1. Result

**No C# compiler is available in the analysis environment, so no compilation was attempted.** There is therefore no build command output, no compiler diagnostics and no binary hash.
Nothing here is evidence for or against API compatibility; the only API evidence is the hand-made signature check in [11](11-hello-world-design.md) §5.
Nothing was installed (the owner's instruction), and the only commands run were availability checks and a package-manager **dry run**.

Inventory (Debian 13 "trixie", x86_64, user `sleep`, 2026-12-16):

| Tool | Present? |
|---|---|
| `csc` (.NET Framework 2.0/3.5 compiler) | no |
| `mcs` / `mono` / `monodis` / `ilasm` | no |
| `dotnet` / `msbuild` / `xbuild` | no |
| `wine` | no |
| Python 3 (stdlib only), Node | yes (not C# toolchains) |
| Free disk | ≈ 4.8 GB on `/` (97 % used) |

## 2. Exact compiler and framework requirements

The reference project builds its plugin with (`apps/headunit-wince/build.ps1:21,88-97`, read, not run):

```
%WINDIR%\Microsoft.NET\Framework\v2.0.50727\csc.exe /noconfig /nostdlib+ /target:library /optimize+ /out:X.dll /reference:<each reference> <sources>
```

- **Compiler:** the .NET Framework **2.0** C# compiler (`v2.0.50727`, C# 2.0 language level). It ships inside the ".NET Framework 3.5 (includes 2.0 and 3.0)" Windows feature.
  The Hello source uses only C# 2.0 constructs (no lambdas, `var`, LINQ, auto-properties, `Action<>`).
- **Reference assemblies:** *only* the Compact Framework / Continental assemblies extracted from firmware (`/nostdlib+` forbids the desktop `mscorlib`): the eight files listed in [11](11-hello-world-design.md) §4.
- **Output metadata:** the plugin should carry runtime version `v2.0.50727` (every 12.x assembly does) and reference `mscorlib 3.5.0.0` (taken from the CE `mscorlib` reference).
- **No SDK is required:** no Visual Studio, no Compact Framework SDK, no Windows Mobile SDK, no emulator. The CF "reference" assemblies are the device's own files.

Command (Windows, PowerShell; paths are placeholders for a **local, private** folder holding the extracted references; **not executed**):

```
$r = 'C:\vp2refs'
& "$env:WINDIR\Microsoft.NET\Framework\v2.0.50727\csc.exe" /noconfig /nostdlib+ /target:library /optimize+ /out:HelloApp.dll `
  /reference:$r\GAC_MSCORLIB_V3_5_0_0_CNEUTRAL_1.DLL /reference:$r\GAC_SYSTEM_V3_5_0_0_CNEUTRAL_1.DLL `
  /reference:$r\GAC_SYSTEM.DRAWING_V3_5_0_0_CNEUTRAL_1.DLL /reference:$r\GAC_SYSTEM.WINDOWS.FORMS_V3_5_0_0_CNEUTRAL_1.DLL `
  /reference:$r\GAC_MICROSOFT.WINDOWSCE.FORMS_V3_5_0_0_CNEUTRAL_1.DLL /reference:$r\GAC_CONTINENTAL.CONFIGURATIONLIBRARY_V1_0_0_0_CNEUTRAL_1.DLL `
  /reference:$r\GAC_CONTINENTAL.GUI_V1_0_0_0_CNEUTRAL_1.DLL /reference:$r\UConnect.Utility.dll src\HelloApp\HelloApp.cs
```

## 3. Is a Windows machine the simplest route?

**Yes.** It is the compiler and runtime the reference project uses, produces the expected `v2.0.50727` metadata, and needs no installation beyond enabling the ".NET Framework 3.5" Windows feature
(Windows 10/11 downloads it through Windows Update). The extracted 12.x reference files (≈ 4.4 MB for the eight assemblies) must be copied to that PC; they are proprietary and stay out of any repository.
This container cannot run Windows binaries (no Wine).

## 4. Is Mono a viable alternative?

**Possibly, but unverified.** Facts established without installing:

- Debian 13 offers `mono-mcs` 6.12.0.199 (`apt-cache policy`). A **dry run** (`apt-get -s install mono-mcs`, `--print-uris`) lists **22 new packages, ≈ 7.3 MB to download** (`mono-runtime`, `mono-mcs`, `libmono-corlib4.5-cil`, `libmono-system*4.0-cil`, `mono-4.0-gac`, `binfmt-support`, `cli-common`, `ca-certificates-mono`, …); free disk is 4.8 GB.
- The 12.x assemblies are IL-only (`file`: "Intel i386 Mono/.Net assembly"), so a Mono compiler can read their metadata.

Possible limitations (hypotheses to test, none observed here):

1. **Different compiler.** `mcs` is not `csc`; a clean `mcs` build does not prove `csc 2.0` accepts the code, and diagnostics differ.
2. **Output metadata version.** `mcs` may emit a different runtime version string in the metadata header (e.g. `v4.0.30319` instead of `v2.0.50727`). A CF 3.5 host expects 2.0-era metadata. Check with `tools/clr_meta.py` (it prints the runtime string). Because both strings are 10 bytes, the string could be patched in the *new* plugin DLL only — never in firmware files.
3. **`/nostdlib` with a Compact Framework `mscorlib`.** `mcs` may look for helper types (e.g. `System.Runtime.CompilerServices` attributes) that the CE `mscorlib` lacks; the Hello source uses none intentionally.
4. **Reference resolution.** Referenced assemblies themselves reference things not supplied (e.g. `P2PMessageQueue`, `Continental.Audio`); a compiler normally complains only if an unsupplied type is needed (CS0012-style errors). If it complains, add the single named assembly.
5. **Codegen differences** (closures, string concatenation helpers) are irrelevant to this source but would matter for larger plugins.
6. Mono cannot execute the result (ARM CF assemblies depend on Continental/CE assemblies).

## 5. Minimum software installation

| Route | What to install | Size/effort |
|---|---|---|
| **A. Windows PC (recommended)** | Enable ".NET Framework 3.5" (nothing else); copy references + `HelloApp.cs` | no download of tools beyond a Windows feature |
| B. This Debian container | `apt install mono-mcs` (22 packages, ≈ 7.3 MB download; needs owner approval, `sudo`) | small; result needs the §4 checks and does not replace a `csc` build |

Neither was done. **Approval requested before any installation** ([13](13-next-steps.md)).

## 6. What was verified without a compiler

- All 8 factory descriptors are reproduced byte-for-byte by the descriptor encoder; the generated `PLUG_HelloApp.bin` decodes to the intended 14 fields.
- Icons are valid 8-bit RGBA PNGs with the factory sizes (50×50, 50×50, 101×101).
- Every API call and base-class member used by `HelloApp.cs` exists in the 12.x metadata with matching typed parameters ([11](11-hello-world-design.md) §5).
- One real defect was found and fixed this way: the font enum is `Continental.GUI.ContiFontTypes.Fonts` (nested), not a global `Fonts`.

## 7. After a successful compile (procedure for later)

1. Record the exact command, compiler version, full output (warnings included) and the SHA-256 of `HelloApp.dll`.
2. `python3 -I tools/clr_meta.py HelloApp.dll`: expect assembly `HelloApp 0.1.0.0`, runtime `v2.0.50727`, and references only to `mscorlib 3.5.0.0`, `System`, `System.Drawing`, `System.Windows.Forms`, `Microsoft.WindowsCE.Forms`, `Continental.GUI`, `UConnect.Utility 5.18.2.21993` (+ `Continental.ConfigurationLibrary` if the compiler emitted it).
3. Compare the generated descriptor structure with the factory ones (`tools/decode_desc.py`).
4. If compilation **fails**, record the exact diagnostic and attribute it by cause (missing reference, language level, tool difference, real API mismatch) — a diagnostic naming a missing assembly is not an API incompatibility.
5. Any result still says nothing about whether the 5.9.6 host loads the plugin.

## 8. Phase F: Mono build, off-device (2026-12-17)

Scope: build and static inspection only. Nothing was connected to, installed on or run against the head unit; nothing from the firmware was executed (Mono cannot run these CF assemblies anyway).

### 8.1 Installation (owner-approved)

- Command: `apt-get install -y --no-install-recommends mono-mcs`, run as the `claude` user over `ssh claude@127.0.0.1` (`sleep` has no passwordless sudo). Dry run beforehand: **22 new, 0 upgraded, 0 removed** (≈ 7.3 MB), unchanged from Phase E.
- Compiler: `/usr/bin/mcs` — **Mono C# compiler 6.12.0.199**; runtime `/usr/bin/mono` — Mono JIT 6.12.0.199 (tarball 2025-04-03). Debian 13.8, package version `6.12.0.199+dfsg-6`.
- Installed packages (versions all `6.12.0.199+dfsg-6` unless noted): `mono-mcs`, `mono-runtime`, `mono-runtime-sgen`, `mono-runtime-common`, `mono-gac`, `mono-4.0-gac`, `libmono-corlib4.5-cil`, `libmono-corlib4.5-dll`, `libmono-system4.0-cil`, `libmono-system-core4.0-cil`,
  `libmono-system-numerics4.0-cil`, `libmono-system-xml4.0-cil`, `libmono-system-security4.0-cil`, `libmono-system-configuration4.0-cil`, `libmono-security4.0-cil`, `libmono-i18n4.0-cil`, `libmono-i18n-west4.0-cil`, `libmono-microsoft-csharp4.0-cil`, `libmono-btls-interface4.0-cil`,
  `ca-certificates-mono`, plus `binfmt-support 2.2.2-7` and `cli-common 0.10+nmu2`. No other system component was changed.

### 8.2 References (outside the project: scratch `…/scratchpad/vp2build/refs/`)

Copied from the extracted 12.00.24.01 trees (package SHA-256 re-verified `7790bfaa…0664c` before the work). **All eight SHA-256 prefixes and sizes equal those recorded in [11](11-hello-world-design.md) §4.**

| File | Bytes | SHA-256 prefix |
|---|---:|---|
| `GAC_MSCORLIB_V3_5_0_0_CNEUTRAL_1.DLL` | 938,160 | `f7a34c45` |
| `GAC_SYSTEM_V3_5_0_0_CNEUTRAL_1.DLL` | 526,504 | `08d89956` |
| `GAC_SYSTEM.DRAWING_V3_5_0_0_CNEUTRAL_1.DLL` | 60,960 | `530273fb` |
| `GAC_SYSTEM.WINDOWS.FORMS_V3_5_0_0_CNEUTRAL_1.DLL` | 280,112 | `c8cb3baf` |
| `GAC_MICROSOFT.WINDOWSCE.FORMS_V3_5_0_0_CNEUTRAL_1.DLL` | 34,360 | `7ac3a624` |
| `GAC_CONTINENTAL.CONFIGURATIONLIBRARY_V1_0_0_0_CNEUTRAL_1.DLL` | 15,360 | `170e2d41` |
| `GAC_CONTINENTAL.GUI_V1_0_0_0_CNEUTRAL_1.DLL` | 2,273,280 | `495515ed` |
| `UConnect.Utility.dll` (5.18.2.21993) | 247,296 | `895acf51` |

### 8.3 Pre-compile resolution checks (metadata, `tools/api_dump.py`, `clr_meta.py`)

| Question | Result |
|---|---|
| `PlugIn` | class `UConnect.Utility.PlugIn.PlugIn` (abstract). Namespace and class share a name; `using UConnect.Utility.PlugIn;` imports the class and it resolves (confirmed by both `mcs` runs; `csc` not run). |
| `MsgEventArgs` | **top-level** type `UConnect.Utility.PlugIn.MsgEventArgs`, **not** nested in `PlugIn` (earlier docs 06/10/11 wrote "`PlugIn.MsgEventArgs`", which was loose wording; the source's unqualified use is correct via the `using`). |
| `ContiFontTypes.Fonts` | nested public enum in `Continental.GUI.ContiFontTypes`. The compiled DLL's TypeRef for `Fonts` has resolution scope = TypeRef `ContiFontTypes` (CONFIRMED in output). `Continental.GUI.Resources.Fonts` is a *different*, abstract class. **Source and doc 11 were consistent; no change needed.** |
| `ButtonStyles` | `Continental.GUI.Widgets.ButtonStyles` (enum); `Button`, `Widget` are in the same namespace; `GraphicsContext` and `ContiFontTypes` in `Continental.GUI`; `ImageResource` in `Continental.GUI.Resources`. All covered by the source's `using`s. |
| Is `Continental.ConfigurationLibrary` required? | **Not by `mcs`.** A build without it (variant B) compiled cleanly. It is referenced only because `PlugIn` has a protected field of type `Continental.Configuration.IUserSettings` (defined there). It was **kept** in the reference set (not removed to "make it work"; variant B was a separate diagnostic build, not used). The compiled DLL has no reference to it. Whether `csc` demands it is UNKNOWN. |
| Negative control | Omitting `System.Drawing` fails with `error CS0234` — references are enforced, so the clean result is not an artefact of lenient resolution. |

### 8.4 The build

Working directory: `/tmp/claude-1000/-home-sleep/6cbedfd9-7225-5531-b79a-26b132f694fc/scratchpad/vp2build` (outside the project), references in `refs/`.

```
mcs -noconfig -nostdlib+ -target:library -optimize+ -out:out/run1/HelloApp.dll \
  -reference:refs/GAC_MSCORLIB_V3_5_0_0_CNEUTRAL_1.DLL -reference:refs/GAC_SYSTEM_V3_5_0_0_CNEUTRAL_1.DLL \
  -reference:refs/GAC_SYSTEM.DRAWING_V3_5_0_0_CNEUTRAL_1.DLL -reference:refs/GAC_SYSTEM.WINDOWS.FORMS_V3_5_0_0_CNEUTRAL_1.DLL \
  -reference:refs/GAC_MICROSOFT.WINDOWSCE.FORMS_V3_5_0_0_CNEUTRAL_1.DLL -reference:refs/GAC_CONTINENTAL.CONFIGURATIONLIBRARY_V1_0_0_0_CNEUTRAL_1.DLL \
  -reference:refs/GAC_CONTINENTAL.GUI_V1_0_0_0_CNEUTRAL_1.DLL -reference:refs/UConnect.Utility.dll \
  /home/sleep/projects/vp2-uconnect/src/HelloApp/HelloApp.cs
```

(also wrapped as `tools/build_hello_mcs.sh REFS_DIR OUT_DIR`.) Flags mirror the reference `build.ps1` (`/noconfig /nostdlib+ /target:library /optimize+`); `mcs` takes `-` instead of `/`.

- **Source modifications: none** (`HelloApp.cs` SHA-256 still `1d30e767…5038`).
- **Output: empty (exit 0): no warnings, no errors.** Also clean with `-warn:4 -warnaserror`.
- **`HelloApp.dll`: 6,144 bytes, SHA-256 `17aeba95f42c66fb5cd1b059afa09e3a67c9d98115bf33c1de2a54f9469b47af`.** Three clean builds (two manual, one via the script) are byte-identical, i.e. the build is deterministic.
- The assembly name comes from the output file name (an earlier trial named `A_full.dll` produced assembly name `A_full`); the DLL must be named `HelloApp.dll` (also required by the `*app.dll` discovery pattern).
- The DLL stays in the scratch directory; it is **not** copied into the project (own code, but it embeds references to proprietary assemblies' type names; policy: no binaries in the project).

### 8.5 Static inspection of `HelloApp.dll` (`tools/clr_meta.py`, `api_dump.py`, `pe_info.py`)

| Item | Result |
|---|---|
| File type | PE32 i386 managed DLL, subsystem 3, 3 sections (`.text .rsrc .reloc`), import `mscoree.dll!_CorDllMain` (same as `file`: "Mono/.Net assembly") |
| Identity | `HelloApp`, version `0.1.0.0` |
| **CLR runtime string** | **`v2.0.50727`** — identical to every 12.x assembly. **No difference from the reference build; nothing patched.** (Phase E hypothesis that `mcs` might write `v4.0.30319` was **not** borne out; with a CF `mscorlib` reference `mcs` emits the 2.0 string.) |
| Assembly references (6) | `Continental.GUI 1.0.0.0`, `UConnect.Utility 5.18.2.21993`, `System 3.5.0.0`, `mscorlib 3.5.0.0`, `System.Drawing 3.5.0.0`, `System.Windows.Forms 3.5.0.0`. No `Microsoft.WindowsCE.Forms` (no member of it is used), no `Continental.ConfigurationLibrary`, no `System.Core`, **no 4.x framework reference**. |
| Public/visible types | `HelloApp.HelloPlugin` (public sealed, `extends UConnect.Utility.PlugIn.PlugIn`, public ctor, all 12 abstract members implemented + `Init/Start/Stop/ReInit/Dispose`, static `OnLoadInfo`); `HelloApp.HelloWidget` (internal sealed, `extends Continental.GUI.Widgets.Widget`) |
| P/Invoke | **none** (ImplMap table 0 rows; ModuleRef 0) |
| Resources / extra files / generics | none |
| Member references | 41, all to the intended assemblies (GUI, UConnect.Utility, System.Drawing, System.Windows.Forms, System, mscorlib). Only attribute: `AssemblyTitleAttribute`. No `DebuggableAttribute`, `CompilationRelaxations`, `RuntimeCompatibility` etc. emitted. |
| Strings | `HelloApp.HelloPlugin`, `Tap`, `Close`, `Hello from a custom plugin`, `Taps: ` — matches the descriptor's class name (key 7). |
| **Inlined constants** | Enum values and constants (`CommunicationCode.Forward/Back`, `Fonts.FONT_24R/26R`, `ButtonStyles.FixedHeight44WithShadow`, `Color`-argument ints) are **compiled in as numbers**. They are correct for 12.x; **if the 5.9.6 host numbers these enums differently the plugin would silently misbehave** (new unknown, UNKNOWN). Not checked numerically in this phase. |

### 8.6 Mono build vs. Microsoft `csc` build

- **CONFIRMED:** the source compiles with `mcs 6.12` against the 12.x CF references with 0 warnings, at `-warn:4`, and nothing in the output requires a 4.x framework.
- **NOT proven by this build — C# 2.0 conformance:** `mcs` 6.x also accepts newer syntax, so its success does not show the source is C# 2.0. By reading, the source has no lambdas, `var`, auto-properties, LINQ or generics, and the DLL has no generic-parameter rows, no `System.Core` reference and no compiler-generated closure types (INFERRED C# 2.0-clean; only `csc` v2.0.50727 verifies it).
- **Differences that remain (not tested):** `csc 2.0` could (a) demand `Continental.Configuration`/`ConfigurationLibrary` or other assemblies for base-class chains (CS0012) where `mcs` did not; (b) differ in overload resolution/accessibility diagnostics; (c) emit different IL, PE header values (`mcs` sets OS version 4.0, timestamp 0), additional attributes (`csc` normally adds `CompilationRelaxations`/`RuntimeCompatibility` using `mscorlib` types, which exist in CF 3.5 but whose presence was not checked) and a different MVID/layout. None of these was observed to matter; none can be excluded.
- **Not verifiable here:** whether CF 3.5 on the unit accepts the PE header produced by `mcs` (machine `0x14c` i386 IL-only, CLR header 8200/72 as for other managed DLLs; same machine type as the 12.x assemblies per `file`), i.e. structural similarity only.
- A **Windows build is therefore still recommended** as a cross-check before any device decision, but a clean Mono build removes the main "does it compile at all" unknown.

### 8.7 What a faithful `csc` build would change

Nothing in the source; use the §2 command with the reference folder. Differences from `build.ps1`: that script passes ten references and the real `csc` v2.0.50727; our command passes the eight in [11](11-hello-world-design.md) §4. If `csc` reports CS0012 for a specific assembly, add exactly that one.

### 8.8 Limits of this result

A clean compile proves only that `HelloApp.cs` builds against the 12.x assemblies with Mono's compiler. It does **not** prove the plugin loads or runs on 12.x, nor on the Giulietta's 11.02 / Uconnect LIVE 5.9.6 host, nor on Windows CE at all.

## 9. Phase G: static validation of `HelloApp.dll` (2026-12-17; off-device, nothing run)

Subject: `HelloApp.dll` (Mono `mcs` 6.12.0.199), 6,144 B, SHA-256 `17aeba95f42c66fb5cd1b059afa09e3a67c9d98115bf33c1de2a54f9469b47af`. Tools: `tools/il_constants.py` (new: Constant-table reader + minimal IL disassembler, 0 undecoded opcodes on this DLL and on all 45,354 method bodies of the 77 managed 12.x assemblies), `clr_meta.py`, `api_dump.py`, a header comparison script (scratch).

### 9.1 Inlined constants: 12.x value vs value emitted in the DLL

12.x value = Constant-table entry of the enum field in the 12.x assembly (`UConnect.Utility 5.18.2.21993`, `Continental.GUI 1.0.0.0`). DLL value = literal pushed at the call site in the IL (disassembly in the scratch `il_dump.txt`; call sites listed).

| Constant | 12.x assembly value | Compiled DLL value (IL site) | Result |
|---|---:|---|---|
| `CommunicationCode.Forward` | 0 | `ldc.i4.0` = 6th arg of `CommunicationEventArgs::.ctor` (7-arg) in `HelloPlugin::Start` @IL_0016 | MATCH |
| `CommunicationCode.Back` | 1 | `ldc.i4.1` = 2nd arg of the 3-arg ctor in `HelloPlugin::CloseToMenu` @IL_0008 | MATCH |
| `ContiFontTypes.Fonts.FONT_26R` | 8 | `ldc.i4.8` before `Color::get_White` in the 1st `GraphicsContext::DrawString` @IL_0031 | MATCH |
| `ContiFontTypes.Fonts.FONT_24R` | 7 | `ldc.i4.7` in the 2nd `DrawString` @IL_0071 | MATCH |
| `ButtonStyles.FixedHeight44WithShadow` | 2 | `ldc.i4.2` before `Button::set_ButtonStyle`, twice (`HelloWidget::.ctor` @IL_0054, @IL_00d1) | MATCH |

Other literals in `HelloApp.cs` (checked in the same dump; none are enum members from host assemblies):
- `Start()` 7-arg ctor: `AppCode` (property call), **`1`** (`WhereinApp`, plain int, semantics unverified), `null`, `null`, **`0`** (`AppLevel`, plain int, semantics unverified), `Forward`=0, `null`. `HardBackIsManagedByApp = true` (`ldc.i4.1`).
- Layout ints (400×240, 150×50, (30,160), (220,160), (0,0), colours (24,24,48) and (255,140,0), float rectangles) are plain numbers, not host constants.
- No other enum or `const` from a referenced assembly is used (`Color.White/Black` are property calls, not inlined).

Conclusion: **all five inlined host enum values equal the 12.x values (CONFIRMED, two independent readings of the binaries).** The values are still only 12.x facts; their equality on 5.9.6 is UNKNOWN (§9.5).

### 9.2 Structure of the DLL

| Item | Result |
|---|---|
| PE | PE32, machine `0x14c` (i386), IL-only (`COMIMAGE_FLAGS_ILONLY` = 0x1), subsystem 3, linker 8.0, image base 0x400000, section/file alignment 0x2000/0x200, OS/subsystem version 4.0, DLL characteristics 0x8540, stack reserve/commit 1 MiB/4 KiB, sections `.text .rsrc .reloc`, no entry point (CLR entry token 0), no strong-name signature |
| CLR | metadata version string `v2.0.50727` |
| Assembly | `HelloApp` 0.1.0.0; 6 references (`Continental.GUI 1.0.0.0`, `UConnect.Utility 5.18.2.21993`, `System`/`mscorlib`/`System.Drawing`/`System.Windows.Forms` 3.5.0.0) |
| Types | `HelloApp.HelloPlugin` (public sealed, `: UConnect.Utility.PlugIn.PlugIn`, public ctor, 12 abstract members implemented as public virtual / `OnMsgReceived` protected, + `Init/Start/Stop/ReInit/Dispose`, static `OnLoadInfo`, 3 private helpers, 2 private fields); `HelloApp.HelloWidget` (internal sealed, `: Continental.GUI.Widgets.Widget`; ctor, `TapClicked`, protected override `OnWidgetPaint`) |
| Static vs instance | only `OnLoadInfo` is static; everything else instance |
| P/Invoke, ModuleRef, resources, generics, nested types | none |
| Native imports | only `mscoree.dll!_CorDllMain` (the standard managed-DLL stub; same in factory DLLs) |
| Attributes | `AssemblyTitle` only |

Nothing found that is inappropriate for a CF plugin by inspection: no 4.x references, no `System.Core`, no generics, no P/Invoke, no resources, no unusual PE values. This is a *static* observation; the CF runtime was not exercised.

### 9.3 Comparison with the ten factory DLLs in `PLUG_*` (12.x)

(`DeezerApp, EcoDriveApp, FbCheckInApp, MyCarApp, NavigatorManager, ReutersApp, TuneInApp, TwitterApp` + `Continental.EcoDriveService`, `PcfAuthCS`; factory timestamps 2014–2016.)

| Aspect | Factory | HelloApp | Remark |
|---|---|---|---|
| Machine, characteristics, linker, image base, alignments, OS/subsystem version, DLL characteristics, stack, runtime string, sections | identical in all 10 | identical | no PE-level difference |
| CLR flags | 0x1 (9), 0x9 strong-named (1, `Continental.EcoDriveService`) | 0x1 | plugins are not signed |
| Entry point | none | none | same |
| `UConnect.Utility` reference | **every plugin pins `5.18.2.21993`** | pins `5.18.2.21993` | same pattern, see §9.5 |
| `mscorlib` reference | 3.5.0.0 (one also 2.0.0.0) | 3.5.0.0 | same |
| Reference breadth | 1–18 assemblies (`System.Core`, `Continental.Configuration`, `Continental.AppManagement`, `Speech`, …) | 6 | smaller; nothing extra |
| Assembly attributes | `Debuggable` (all), plus Title/Description/Company/Product/Copyright/Trademark/Configuration, `ComVisible`, `Guid` | `AssemblyTitle` only | **differences**: no `Debuggable` (factory = Debug builds), no Guid/ComVisible; none is read by the host code examined (INFERRED: host uses `Assembly.LoadFrom`, no attribute reads were found) |
| Timestamp | real (2016-05-19 for the plugins) | 0 | `mcs` writes 0; cosmetic, UNKNOWN whether anything reads it |
| Resources | 0–69 managed resources | 0 | fine (no localisation) |
| P/Invoke | 0 (3 in `Continental.EcoDriveService`, a non-plugin helper) | 0 | |
| Plugin class | public, `: PlugIn` (`DeezerApp.DeezerPlugin`, …) | public **sealed** | cosmetic |
| Descriptor key 7 | `DeezerApp.DeezerPlugin` etc. equals the real type | `HelloApp.HelloPlugin` = real type | consistent |
| Overrides | factory plugins also override `OnApplicationCommunication`, `DiagnosticProcedure`, `AbortDiagnosticProcedure`, `StartReason`, `AppStarted` | not overridden (calls the base `OnApplicationCommunication`) | optional virtuals; whether skipping them matters at runtime is UNKNOWN |
| **Compiler idiom: `int.ToString()`** | 157 sites of `call System.Int32::ToString` across the 7 plugins; **0** of `constrained. Int32` + `callvirt Object::ToString` | `taps.ToString()` compiles to `ldflda; constrained. System.Int32; callvirt System.Object::ToString` (`HelloWidget::OnWidgetPaint` @IL_005c–IL_0067) | **the one concrete difference introduced by Mono.** The `constrained.` prefix itself is not foreign to the platform: it occurs 363 times across the 12.x managed assemblies (e.g. 17× in `DeezerApp`, 43× in `UConnectApp.exe` including `constrained. System.DateTime`, 16× in the 5.4.1 `UConnect.Utility`, 3× in the 5.4.1 `UpdateManager`). Whether the unit's CF JIT accepts it for `Int32` is nevertheless UNKNOWN. A Microsoft `csc` build would emit the direct `call`. I did **not** change the source. |

Nothing else unusual. Static similarity is **not** a claim of runtime compatibility.

### 9.4 Build script re-verification

`tools/build_hello_mcs.sh REFS OUT` into a fresh, previously non-existent directory: exit 0, no output, `HelloApp.dll` 6,144 B, SHA-256 `17aeba95…47af` (unchanged), byte-identical (`cmp`) to the Phase F build. Source SHA-256 before and after `1d30e767…5038`. No `.dll/.exe/.cab/.zip/.amf/.frg` anywhere under the project folder; the package SHA-256 `7790bfaa…0664c` unchanged; `PLUG_HelloApp.bin` unchanged (`e7940cd5…`). A stray `tools/__pycache__` created by my own imports was deleted. The hash did not change, so no explanation is needed; determinism holds for this compiler and these inputs (`mcs` writes timestamp 0, which is why).

### 9.5 Windows `csc` build: would it materially improve confidence?

It would add **modest** confidence about the *toolchain* and **none** about the *host*. A Microsoft `csc` v2.0.50727 build could establish:
1. **C# 2.0 conformance** (csc 2.0 rejects any newer syntax; `mcs` 6.x accepts it).
2. **Reference-set sufficiency for the real compiler** (CS0012 diagnostics, e.g. whether `Continental.ConfigurationLibrary`/`Configuration` is demanded).
3. **The same IL idioms as the factory plugins** (it would emit `call Int32::ToString` instead of `constrained.`; plus likely `CompilationRelaxations`/`RuntimeCompatibility` attributes), removing the one Mono-specific divergence found here.
4. A structural diff `csc` vs `mcs` output, showing how much the toolchain matters.

It cannot establish: that CF 3.5 loads or runs the DLL, that the 5.9.6 host accepts the plugin, or anything about the unit. **Not a blocker**, and not available now (no Windows PC); the project stays at "compiles with Mono, unverified with csc".

### 9.6 Residual uncertainty (compile/binary level)

- `csc` not run (C# 2.0 conformance, CS0012, IL idioms).
- CF 3.5 JIT acceptance of `constrained. Int32` UNKNOWN (platform assemblies do use `constrained.`, `DateTime`/generics, at 5.18.2 and in 5.4.1-era assemblies; not for `Int32`).
- Only `AssemblyTitle` and no `Debuggable` attribute: no evidence that it matters.
- The structural comparison used 12.x factory plugins only; no 5.9.6 plugin binary exists in the project.
