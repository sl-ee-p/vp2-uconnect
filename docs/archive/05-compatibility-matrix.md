# Compatibility matrix

Environments compared:

- **Giulietta** — the owner's unit, baseline **11.02.00.00**, Uconnect LIVE 5.9.6, Update Manager 5.4.1.
- **12.x** — community package **12.00.24.01** (static analysis, this project).
- **13.x** — reference project's firmware **13.00.78.01** (author's published analysis; I did not have its binaries).

Classes: **CONFIRMED MATCH**, **CONFIRMED DIFFERENCE**, **INFERRED**, **UNKNOWN**.
Nothing about the Giulietta is marked confirmed unless it comes directly from that unit's own reading. The only such readings are the
owner's engineering-menu values; there is no 11.x firmware or binary in this project.

## A. Identity and versions

| Component | Giulietta 11.02 | 12.x | 13.x | Class |
|---|---|---|---|---|
| Software version number | 11.02.00.00 (owner) | 12.00.24.01 (`Version.txt`) | 13.00.78.01 (repo) | CONFIRMED DIFFERENCE between all three |
| Uconnect LIVE / UConnectApp | 5.9.6 (owner) | 5.18.2.21993 (assembly, `.amf` 05182) | 5.21.0.24663 (repo) | CONFIRMED DIFFERENCE (12.x vs 13.x); Giulietta older than 12.x: INFERRED (version numbers of the same app, mapping unverified) |
| Update Manager | 5.4.1 (owner) | `appVersion 05041` = 5.4.1 | not published | Giulietta = 12.x value: INFERRED (strong; numeric match, convention shown by UConnectApp) |
| Package declares carline 940/955 | n/a | yes (comment + `EcNrFGA940/955` files) | n/a | CONFIRMED that 12.x names these carlines; that 940 = Giulietta is INFERRED. **Does not establish unit compatibility.** |
| Hardware ID acceptance | "hardware release 0.0.3.1" | `HwIdMap` 000100010102/03, 000100040102/03 | author notes 0001…0103/0003 | UNKNOWN whether these map to the owner's reading |

## B. AutoLauncher (USB command runner)

| Component | Giulietta 11.02 | 12.x | 13.x | Class |
|---|---|---|---|---|
| `SSW_AUTOLAUNCHER.DLL/EXE` exist | UNKNOWN | present | present | 12.x/13.x CONFIRMED; Giulietta UNKNOWN |
| Launcher file identical | UNKNOWN | sha256 `855c79e7…` | `97729afb…` | CONFIRMED DIFFERENCE (files), code sampled identical (166/166 words): INFERRED same behaviour |
| Custom-IV digest algorithm | UNKNOWN | same 8 IV words present, FIPS IV absent | same | CONFIRMED MATCH (12.x vs 13.x) |
| `Autolaunch.txt` path/strings/`%COUNT%` | UNKNOWN | present | present | CONFIRMED MATCH (strings) |
| Line format `digest|wait|exe|args` and parser | UNKNOWN | same parser code words (sampled) | documented | INFERRED MATCH (12.x vs 13.x) |
| Launcher is a CE stream driver separate from UConnectApp | UNKNOWN | exports `ALA_*` | same | CONFIRMED (12.x) |
| `CMD.EXE` | UNKNOWN | 70,656 B, custom digest `d00e2ff5…` | custom digest `8e075651…` | **CONFIRMED DIFFERENCE** |
| `PS.EXE`, `WAVPLAY.EXE` | UNKNOWN | custom `5592b7c8…`, `adb70b97…` | `62a3ecba…`, `c39083f6…` | **CONFIRMED DIFFERENCE** |
| A 13.x `Autolaunch.txt` works unchanged | UNKNOWN | **No** — digest mismatch (INFERRED from the differing digests and the digest-gate strings) | yes (author) | CONFIRMED DIFFERENCE in digests |
| Update detector (`/Auto/EcuOrder.txt`) is separate | UNKNOWN | present, separate DLL | same | CONFIRMED MATCH (12.x vs 13.x) |

## C. Uconnect LIVE and plugin architecture

| Component | Giulietta 11.02 | 12.x | 13.x | Class |
|---|---|---|---|---|
| App installs to `\Applications\UConnectApp\PROG\` | UNKNOWN (an app called Uconnect LIVE 5.9.6 exists) | `_setup.xml` InstallDir | repo installer path | CONFIRMED MATCH (12.x vs 13.x); Giulietta INFERRED plausible |
| `PLUG_*` dirs + `.bin` descriptor + `*app.dll`/`*manager.dll` | UNKNOWN | `DiscoverInstalledPlugins` | author's summary | CONFIRMED (12.x); 13.x REPORTED; MATCH between them |
| Load = `Assembly.LoadFrom` → `GetType` → `CreateInstance` → `Init` | UNKNOWN | `LoadAppAssemblyInstance` | author's summary | CONFIRMED MATCH (12.x vs 13.x summary) |
| No plugin signature/strong-name check | UNKNOWN | none in the load method's calls | author: none | INFERRED (heuristic, both) |
| Descriptor key set (0–4, 6–12, 101, 102) | UNKNOWN | same keys in 8 real descriptors | `build.ps1` | CONFIRMED MATCH |
| Plugin ID 400100 free | UNKNOWN | **taken by NavigatorManager** | author uses it | CONFIRMED DIFFERENCE/RISK |
| Network flag (key 2) `False` allowed | UNKNOWN | EcoDrive, NavigatorManager use `False` | repo uses `True` | CONFIRMED (12.x) |
| Plugin class has static `OnLoadInfo()` | UNKNOWN | e.g. `DeezerApp.DeezerPlugin` | `PhoneMirrorPlugin` | CONFIRMED MATCH |

## D. Framework and assemblies

| Component | Giulietta 11.02 | 12.x | 13.x | Class |
|---|---|---|---|---|
| .NET CF 3.5 (`mscorlib 3.5.0.0`, runtime v2.0.50727) | UNKNOWN | present | present (`build.ps1`) | CONFIRMED MATCH (12.x/13.x) |
| A CF 2.0 `mscorlib` reference coexists with 3.5 | UNKNOWN | `EcoDriveApp` references both `mscorlib 3.5.0.0` and `2.0.0.0` (the latter via the third-party `Ionic.Zip.CF 1.9.1.9000`) | — | CONFIRMED (12.x); says nothing about plugins compiled solely against 2.0 |
| The 10 GAC references of `build.ps1` exist | UNKNOWN | all 10 present (names, v3.5.0.0 / v1.0.0.0) | required | CONFIRMED (12.x filenames); binary identity vs 13.x UNKNOWN |
| `UConnect.Utility` | UNKNOWN | 5.18.2.21993 | 5.21.0.24663 | CONFIRMED DIFFERENCE |
| `Continental.GUI` 1.0.0.0 | UNKNOWN | 2,273,280 B | not hashed in repo | UNKNOWN identity vs 13.x |
| `SDKVEHICLEACCESS.DLL` exports `NativeReadDirectCanSignal` | UNKNOWN | present (also `NativeSendSignal`, never to be used) | used by repo | CONFIRMED MATCH (name) |
| `Continental.VehicleEnvironment.VehicleSignal.RegisterSignal` | UNKNOWN | in `Continental.VehicleBus` | used by repo | CONFIRMED MATCH (name) |
| CAN network type for telemetry (`NetIdFgaClassB`) | UNKNOWN | n/a | MiTo | UNKNOWN for Giulietta; telemetry not needed for Hello World |

## E. Plugin API used by PhoneMirror (see [06](06-plugin-api-comparison.md))

| Member group | Class |
|---|---|
| `PlugIn` abstract members (12) all overridden by PhoneMirror | CONFIRMED (name level) on 12.x |
| `Widget`, `Button`, `ButtonStyles.FixedHeight44WithShadow`, `GraphicsContext` members used | CONFIRMED (name + parameter count) on 12.x; exact parameter types NOT checked → INFERRED identical |
| `CommunicationEventArgs` 7-arg and 3-arg constructors, `CommunicationCode.Forward/Back` | CONFIRMED (arity) on 12.x |
| Anything missing or changed in 12.x vs PhoneMirror | **None found** |
| Same API at 5.9.6 (Giulietta) | UNKNOWN |

## F. Filesystem and recovery

| Component | Giulietta 11.02 | 12.x | 13.x | Class |
|---|---|---|---|---|
| Internal storage writable for `\Applications\UConnectApp\PROG` | UNKNOWN | The signed CAB installs there | author proved a CMD copy there | UNKNOWN for Giulietta; 13.x REPORTED |
| Any supported way to remove third-party plugins | UNKNOWN | none found | none documented | UNKNOWN / not found |
| Update re-installs UConnectApp CAB | UNKNOWN | yes (`LOAD_ECU_BLOCK … PreloadedApps.zip`) | yes | CONFIRMED (12.x) — does it delete extra plugin folders: UNKNOWN |

## Summary

- **No confirmed incompatibility** of the plugin source with the 12.x APIs; **no confirmed compatibility** with the Giulietta.
- Concrete differences that would break a naive port: the helper digests (`CMD.EXE` etc.), the `UConnect.Utility` version, plugin ID 400100.
- The Giulietta's 5.9.6 / baseline 11.02 sits below everything examined. Every Giulietta cell remains UNKNOWN except the owner's own readings and one
  numeric match (Update Manager 5.4.1).
