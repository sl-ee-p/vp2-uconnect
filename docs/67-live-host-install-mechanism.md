# 67 — Why Uconnect LIVE is not installed, and how the unit installs apps (static, 12.x)

2026-12-20. Off-car only.
- Sources: `preloaded12/UConnectApp.amf` (the same file the unit holds in `\preloadedApps`, doc 66), and the strings of
  `CVTOAPPMANAGERDRV.DLL` (12.x, fragment 4010107, 449,024 B).
- Labels: CONFIRMED = read in the files; INFERRED = my reading of names and log strings.

## The manifest (`UConnectApp.amf`, CONFIRMED)

| Key | Value | Note |
|---|---|---|
| appName / appLabel | `UConnectApp` / "Uconnect LIVE" | |
| appVersion | `05182` | **5.18.2**, the host version the references and our HelloApp assume |
| autoInstall | `install` | meant to be installed without the user asking |
| installByUser / deinstallByUser | — / `false` | no user uninstall |
| autoStart / startableByUser / stoppableByUser | `true` / `true` / `false` | |
| requiredFirmware | `8.0.44.1` | compared with the unit's value by `isFirmwareValid(req, cur)` |
| requiredManufacturer / Brand / Carline / Country | `FGA` / `*` / `*` / `*` | |
| requiredRAM / Flash / MIPS | 19000 / 10000 / 19 | |
| hashkeyOfCAB / Icon / SCIcon / SCDisabledIcon | SHA-1 values | checked against the files |
| `.amf.sig` | 128 B | RSA signature of the manifest |

## The app manager (`CVTOAPPMANAGERDRV.DLL`, CONFIRMED strings, INFERRED flow)

Three install sources:

1. **PLA, pre-loaded apps** (`\preloadedApps\*.cab`). These steps are gated:
   - an embedded-registry flag `ERG_VP2_PRELOADED_APPS` (`PLALoader: is/set/resetEmbeddedRegistryFlag`);
   - `requestPLAPrepareAction: PLA installation initialized. Waiting for confirm from HMI.`, i.e. **a confirmation on the screen**;
   - `apps already installed on system. Skipping PLA!`;
   - the environment check (`checkEnvironment: firmware not valid`, `isFirmwareValid: req=%S, cur=%S`);
   - an install-category gate (`SkipCat0Installation`, `INSTALL_CAT0`);
   - a **diagnostic routine**, `dam_diag_appsInstallation_start: Starting pre-loading! / Starting restoring!` with result codes
     (passed / no apps / incorrect config). It looks like the routine a workshop diagnostic tool runs after flashing.
2. **USB** (`\Hard Disk\Applications\*.cab`, `performUsbScanningEvent: USB scan for install`). Checked items:
   - the manifest RSA signature (`USBScan::Auth:checkPubkey`, `wrong app signature`);
   - the icon and CAB hashes from the `.amf` (`file hash does not match hash in amf file`);
   - a "development system" mode skips the icon signature and hash checks.
3. **OTA** (`\overTheAirApps\*.cab`; empty on the unit).

After install: registry keys under `HKLM\Applications`, files in `\Applications\<name>\PROG\`, optional reboot
(`Reboot required from new installed application`). Failures are reported to the HMI (`notifyHMIAboutNoninstallableApps`,
`updateAppsButtonVisibility: Installation Not Successful`).

## Why it is not installed on this unit (INFERRED, ranked)

1. The **PLA step never ran or was never confirmed**. Either `ERG_VP2_PRELOADED_APPS` was not set after the owner's own 12.00.24.01
   update (a workshop would run the "pre-loading" diagnostic routine), or the on-screen confirmation never appeared or was dismissed.
2. **The firmware check fails** (`requiredFirmware 8.0.44.1` vs the unit's value). The unit's 12.x firmware string is unknown.
3. A `SkipCat0Installation` setting.

None of these can be decided off-car.

## Options (each needs your decision; none taken)

| Option | What | Writes to the unit | Risk |
|---|---|---|---|
| A | Owner looks through the unit's **normal menus** for an "Uconnect LIVE" / "Apps" entry or an install prompt, and notes any message | only what the unit itself does if the owner confirms an install | low; it is the designed user path |
| B | **Official USB install**: a stick with the **genuine, signed** `UConnectApp.CAB/.amf/.amf.sig/.png` (byte-identical to the unit's own `\preloadedApps`) in `\Applications\`. The app manager checks the signature and hashes and asks on screen | yes: the unit installs its own LIVE host (≈ 10 MB flash, registry keys); `deinstallByUser = false` | medium: an install the unit is designed to do with its own signed files; no user uninstall, recovery UNKNOWN (G7 accepted) |
| C | Workshop "pre-loading" diagnostic routine | yes | needs dealer tools; not ours |

**Not proposed:** extracting the CAB by hand, setting registry or embedded flags, or "development system" mode. All of those bypass the
app manager's checks.

**Recommendation:** A first (zero tooling). If nothing appears there, B. Both put the unit in the state a LIVE-activated car is in, and
only then would `\Applications\UConnectApp\PROG` exist for a HelloApp stage 3.
