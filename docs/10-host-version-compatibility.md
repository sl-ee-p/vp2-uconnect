# Host version compatibility: Uconnect LIVE 5.9.6 (the unit) vs 5.18.2 (12.00.24.01) (Phase E, Task 2)

> **Phase M reconciliation (2026-12-17).** Four things stay separate: (a) *reported baseline*: Sbiellato wrote "Base Line 11.02.00.00" (thread 113860 #821, 2022-08-08, post-1928541); asked whether the manufacturer had installed "la 11", he answered "c'era già su, l'auto è di fine 2016" (#839, 2022-08-14, post-1929747), so "factory-installed" rests on his reply to that question; (b) *literal target-version text*: in #837 (2022-08-14 22:57, post-1929736) he typed "31.0.57.5"; "13.00.57.05" does not appear in any of his posts that I retrieved (his other posts were seen only as search snippets); reading it as `13.00.57.05` is **my INFERENCE** (suspected digit transposition), not his statement; (c) *saiojitsu* reported 11.02.00.00 (#817, 2022-08-08, post-1928510) and later "io sono rimasto alla 13.00.74.00" (#846, 2022-09-27, post-1939451); that is **not** a documented or confirmed direct update from 11.02, and no update path is given; (d) **no 11.02.00.00 → 12.00.24.01 (or other 12.x) report was retrieved. This is qualified by what was actually searched:** one exact-phrase forum search (`"11.02.00.00"`, 5 posts forum-wide), two member searches, and thread 113860 pages ≈ 82–85; **five planned searches were not run** (`"11.02"`, `"11.01"`, `"10."`, `"06.02.00.00"`, `"12.00.24.01"`) and ≈ 86 of 97 thread pages are unread, so this is absence within a limited search, not proof that no such report exists. Sbiellato's account says the update *began* loading (20–25 min) and radio/BT/USB/AUX checks followed; completion is inferred. His report that a direct 13.00.74.00 "non partiva per incompatibilità file" is one user's account, **not** a verified rule or universal upgrade sequence. The reported Giulietta is **not confirmed** to match the owner's unit (non-navigation, Uconnect LIVE, hardware release 0.0.3.1, TPI 5214 are all unstated). Firmware-update compatibility is a separate question from plugin-host compatibility: Phase L says nothing about the 5.9.6 plugin loader, runtime or API. Full texts: [15](15-clubalfa-post-transcriptions.md) §9. For this document the practical point is: **this whole document is about the plugin host (Uconnect LIVE 5.9.6 vs 5.18.2). Phase L adds no evidence to it.** Statements below that "no upgrade sequence on an identified unit is established" remain true for 11.02 → 12.00.24.01 (nothing retrieved); an 11.02.00.00 → 13.x report now exists but concerns the firmware installer, not the plugin host.

Question: can we establish whether the unit's 5.9.6 application host supports the same plugin architecture as 5.18.2?
**Short answer: not established. There is no 5.9.6 host binary or documentation in this project, and nothing in 12.x proves the contract is older than 5.18.2.**
What follows separates what the 12.x host shows (CONFIRMED), what carries over to 5.9.6 only by inference, and what is unknown.

Compared hosts: `UConnectApp.exe 5.18.2.22014`, `UConnect.Utility.dll 5.18.2.21993`, `UConnect.Controls.dll 5.18.2.21999`, `Continental.GUI 1.0.0.0` (12.x), against the owner's reading "Uconnect LIVE 5.9.6", and the
13.00.78.01 `UConnect.Utility 5.21.0.24663` (author's published identity).

## 1. What the 12.x host does (CONFIRMED, static)

| Topic | Evidence (12.x) |
|---|---|
| Discovery | `UConnect.Utility.PluginEnumerator::DiscoverInstalledPlugins` scans `{root}*` directories named `PLUG_*`, reads `*.bin`, picks `*app.dll` / `*manager.dll`; descriptor errors are caught ("Exception in deserializing apps config file"). `UConnectApp.exe` calls it from `ReadConfigurationFiles` after loading `UConnectApp.configuration` and `UconnectApp.usersettings`. |
| Loading | `PresenterController::LoadAppAssemblyInstance`: `Assembly.LoadFrom` → `GetType` → `Activator.CreateInstance` → `PlugIn.set_AppCode/AppColor/ApplicationAssemblyPath` → `PlugIn.Init` → `add_ApplicationCommunication`, under `Monitor`; separate catch/log messages for `LoadFrom`, `GetTypes`, `Init` and the load phase ("The app will not be active"). One special case for plugin ID `100100`. |
| Descriptor | protobuf key/value list; my encoder reproduces **all 8 factory descriptors byte-for-byte** (`tools/make_hello_assets.py --selftest`). Keys: 0 name, 1 ID, 2 network flag, 3/4 icons, 6 type (`APP`, `NAV_MANAGER`), 7 managed class, 8 order letter, 9–11 RGB, 12 disabled main image, 101/102 pronunciations. |
| Plugin ID handling | No hard-coded ID allow-list is *applied*: `FilterDiscoveredPlugins` builds a per-"{carline}-{proxi}" filter from `CataloguePlugins` (IDs 100100, 100200, 200100, 200200, 200300, 300100, 300200, **300400, 300600**, 400100, constructor key `9-96`) **but nothing calls it** (no call sites in `UConnectApp.exe`; the reference author says the same). Enablement instead goes through subscriptions: `EnablePlugins`/`RequestACL`, and `HandleSubscriptionForAlwaysAvailableApps` activates plugins whose `NetworkAccessRequired` is false (key 2 = `False`) via `UpdateSubscritionStatus` + `LastActiveAppsManager.AddActiveApp`. |
| PlugIn contract | `UConnect.Utility.PlugIn.PlugIn`: 12 abstract members; typed signatures in [11](11-hello-world-design.md). |
| UI | `Continental.GUI.Widgets.Widget : System.Windows.Forms.Control`; `Button`, `ButtonStyles` (13 values), `GraphicsContext` (`DrawString(string, Fonts, Color, RectangleF[...])`, `FillRectangle`, `DrawImage`, `DrawLine`), events `KnobTurn`, `HardKeyDown/Up`, `MouseLong*`, `OnWidgetPaint`. |
| .NET CF | host and libraries reference `mscorlib/System/System.Drawing/System.Windows.Forms 3.5.0.0`, runtime header `v2.0.50727`. `EcoDriveApp` and `UpdateManager`'s `UConnect.Utility` additionally reference `mscorlib 2.0.0.0` (via the third-party `Ionic.Zip.CF`, built against CF 2.0), so a 2.0 reference can coexist with 3.5 in the host. This does **not** show that a plugin compiled only against CF 2.0 would load. |
| Version / compatibility checks | **None found** between host and plugins in discovery, loading or enablement: no `Assembly.GetName`/version compare, no signature or strong-name check, no `requiredFirmware` read in the host. `requiredFirmware` lives in the `.amf` manifests and is evaluated by the installer layer (`Continental.AppManagement`/UpdateManager), not by `PluginEnumerator`/`PresenterController`. |
| Developer facilities | `UConnectDevSettingsView` ("Copy files from USB" → `\Hard Disk\ConfigFiles\Settings.txt`, "Close UC", subscription selector with a local-XML option, a crash button), `DebugSettings.ini`, `DevSettings.ini`, `RamSettings.ini`, `EnableDevelMode.bin`; how any of them is reached is **unknown** (no caller for `get_DevelMode` found). |

## 2. What 12.x says about older generations

1. **Update Manager is the same version as on the unit.** `UpdateManager.amf appVersion 05041` = 5.4.1; `UpdateManager.exe 5.4.1.28425` with its own `UConnect.Utility 5.4.1.28415`. If the unit's Update Manager is this build (version-equal; not hash-verified), the platform under the Giulietta already provides:
   - CF 3.5 (`mscorlib 3.5.0.0`, `System.Windows.Forms 3.5.0.0`, `System.Drawing 3.5.0.0`),
   - `Continental.GUI 1.0.0.0`, `Continental.Configuration`, `Continental.ConfigurationLibrary`, `Continental.AppManagement(.OTA)`, `Continental.Communication.SDKPCFApp/SDKcvtoApp`, `Continental.Audio`, `Continental.General.Logger`, `P2PMessageQueue`, `Ionic.Zip.CF`.
   Classification: **INFERRED** (strength: moderate — a same-numbered app could be rebuilt, and a GAC assembly version of 1.0.0.0 can hide different contents).
2. **[CORRECTED in Phase H, see [14](14-phase-H-11x-discovery.md) §1: this is Update Manager's *private* copy, not a shared or earlier version of the plugin host's library; the original text below is kept as written.]** **That older shared library has no plugin contract.** The 5.4.1 `UConnect.Utility` has 90 types and **no `PlugIn`, `CommunicationEventArgs`, `AppVisualInfo`, `PluginEnumerator`** (5.18.2 has 178, including all of them). It only contains `PlugIn.MsgEventArgs` and subscription types. So it yields **no information** about when the plugin contract appeared or whether it changed between 5.9.6 and 5.18.2.
3. **Platform minimum.** `UConnectApp.amf requiredFirmware 8.0.44.1` (UpdateManager: 8.00.31.0). If this uses the same scheme as the engineering-menu "baseline" (the thread's numbering suggests so), the 5.18.2 app was built for platforms ≥ 8.0.44.1, and the unit's 11.02 would satisfy it. **INFERRED, weak.**
4. **Product history (REFERENCE, partial).** Uconnect 5-inch Radio Nav launched in 2013 on the Fiat 500L (TomTom/FCA press), with "Uconnect LIVE" services. The 12.x package ships the app set Deezer, TuneIn, Reuters, Twitter, Facebook, MyCar, EcoDrive. A Jeep page lists the same services as Uconnect LIVE features. These establish that LIVE apps existed on 5-inch units for years, **not** that each was a `PLUG_*` .NET plugin at 5.9.6.
5. **API stability 5.18.2 → 5.21.0.** The reference plugin, written against 13.00.78.01 (`UConnect.Utility 5.21.0.24663`), uses calls whose arity and, where I checked them, parameter types match the 5.18.2 signatures. That suggests the contract was stable over that range (**INFERRED** — I did not have the 5.21.0 binary).

## 3. What cannot be established

| Question | Status |
|---|---|
| Does the 5.9.6 host discover `PLUG_*` directories the same way? | **UNKNOWN** |
| Does it use the same descriptor keys and the same `PlugIn` abstract set? | **UNKNOWN** |
| Is the same `ApplicationCommunication` handshake (Forward/Back) used? | **UNKNOWN** |
| Is the `FilterDiscoveredPlugins` catalogue filter still uncalled (i.e. do unknown IDs get through)? | **UNKNOWN** — 5.9.6 may apply it; if it does, only catalogued IDs (e.g. 300400, 300600) could load |
| Are there host-side version checks? | None in 5.18.2; **UNKNOWN** at 5.9.6 |
| CF 3.5 on the unit | **INFERRED** from Update Manager 5.4.1 (moderate) |
| Whether an older host has widgets/`GraphicsContext.DrawString(…Fonts…)` | **UNKNOWN** |

## 4. Direct answer

"Can we establish whether the 5.9.6 host is likely to support the same plugin architecture?" **No — there is no evidence either way for 5.9.6 itself.** The indirect evidence supports a platform with CF 3.5 and the Continental GUI libraries (via Update Manager 5.4.1), and an application generation 5.9.6 → 5.18.2 that the platform can host side by side (the 5.18.2 manifest only requires firmware ≥ 8.0.44.1), but it says nothing about whether 5.9.6 loads third-party `PLUG_*` assemblies. I do not assume compatibility from the 12.x comparison.

## 5. Evidence that would settle it (none acquired)

- A package containing Uconnect LIVE ≈ 5.9.x (ideally the 11.x baseline's `UConnectApp.CAB`) → compare the `PlugIn` contract, `DiscoverInstalledPlugins` and `LoadAppAssemblyInstance` directly.
- Fiat's update documentation (`UpdateDocumentationVP2.pdf`, not downloaded) for version chains.
- The owner's engineering-menu screens that list assembly/app versions beyond those already given — only if the owner decides to offer them.

## 6. Phase H addendum (2026-12-17; discovery only, nothing downloaded) — newly discovered evidence is labelled

Full note and source list: [14](14-phase-H-11x-discovery.md). Summary:

- **NEW, CONFIRMED (local package evidence):** `UConnect.Utility 5.4.1.28415` lives in `\Applications\UpdateManager\PROG` beside `UpdateManager.exe 5.4.1.28425` (CAB `_setup.xml`, `AppName "SDKApp UpdateManager"`); the 5.18.2 host has its own, separate copy in `\Applications\UConnectApp\PROG`. Labels must stay distinct: baseline 11.02.00.00 / Uconnect LIVE (UConnectApp) 5.9.6 / Update Manager 5.4.1 / `UConnect.Utility` (per-application library). §1 item 2 and §2 item 2 above are therefore **not evidence about the plugin host's era**; they only show Update Manager has no plugin contract (expected).
- **NEW, INFERRED:** each application ships a `UConnect.Utility` whose version tracks the app (5.18.2.22014/5.18.2.21993; 5.4.1.28425/5.4.1.28415), so the unit's Uconnect LIVE 5.9.6 would carry a `UConnect.Utility 5.9.6.x`. Plugins in the 12.x tree all pin `UConnect.Utility 5.18.2.21993`, and Hello World does the same. A plugin for the unit would likely need to be built against the unit's own library (not available). CF's behaviour on a mismatched pin is UNKNOWN.
- **NEW, REPORTED [PARTLY SUPERSEDED by §7 and [14](14-phase-H-11x-discovery.md) §8: the "11.02.00.00" part reflects only what my scripted tools could reach; ClubAlfa was 403 to me; 11.02.00.00 on a Giulietta is REPORTED, owner-relayed]:** no public source I could read documents any 10.x/11.x package or the strings "11.02.00.00"/"5.9.6" in a Uconnect context; the public firmware library starts at 12.00.24.01 (post of 2018-07-30; earlier 01/04/06.xx "taken down"). Pre-12 baselines reported by users: 05.01.13.03 (Giulietta), 08.05.08.00, 8.5.8.0, 09.00.48.00. The reference project claims only MiTo + 13.00.78.01.
- **Status of §3 table:** every 5.9.6 row remains UNKNOWN; nothing in Phase H moves one to CONFIRMED except that an app labelled Uconnect LIVE 5.9.6 exists on the unit (owner reading).

## 7. Phase I addendum (2026-12-17): owner-relayed ClubAlfa evidence; update-metadata inspection

Details: [14](14-phase-H-11x-discovery.md) §8 (the Phase H conclusion "no credible 11.x evidence" is **corrected there**; this document's §6 bullet "no public source documents … 11.02.00.00" should be read with that correction: no public *package* exists that I know of, but 11.02.00.00 on a Giulietta 5-inch non-nav unit is **REPORTED** (ClubAlfa thread 111112, post #1, 2017-01-31) and 12.00.24.01 on Giulietta is **REPORTED** (thread 113860, post #4 2017-07-14; posts #8–#10 2017-08-07/08; page 21). Owner-relayed; my scripted fetches got HTTP 403.)

- **INFERRED only:** chronological progression 11.02 → 12.00.24.01; no upgrade sequence on an identified unit is established. *[Phase M: still true for 12.00.24.01. Phase L adds one **reported** 11.02.00.00 → 13.x update (Sbiellato, 2022-08, target text "31.0.57.5", reading 13.00.57.05 INFERRED); it is about the installer, not the plugin host, and a 13.x medium installs a different host build than 12.00.24.01.]*
- **Still UNKNOWN (unchanged):** everything about the 5.9.6 plugin host, `UConnect.Utility` contents, CF binding policy, AutoLauncher and plugin ID handling. Update metadata of the 12.x package is about *installing* an update, not about the plugin host; it adds no evidence on the host.
- **Labels stay distinct:** baseline 11.02.00.00 ≠ Uconnect LIVE 5.9.6 ≠ Update Manager 5.4.1 ≠ the per-application `UConnect.Utility`; and the **SWL manager** (`SSW_SWLMANAGER.DLL`, the OS-level installer that reads `EcuOrder.txt`) is a fourth, separate component.

**Phase J consistency notes.** (1) Source classes for this document: owner readings = DEVICE / CONFIRMED (owner reading); ClubAlfa posts = RELAYED / REPORTED (owner-relayed); Fiat Forum/iFixit/GitHub pages I read = READ / REPORTED; package analysis = PACKAGE / CONFIRMED (about the package only); legend in [14](14-phase-H-11x-discovery.md) §0. (2) **Nothing in this document, and nothing in the update-metadata inspection ([14](14-phase-H-11x-discovery.md) §8.3), states or implies that an 11.02 unit accepts 12.00.24.01.** (3) Posts still needed for the installer's starting baseline: [14](14-phase-H-11x-discovery.md) §9.

## 8. Phase K addendum (2026-12-17): ClubAlfa posts retrieved from the original pages

Details and verbatim texts: [15](15-clubalfa-post-transcriptions.md). Changes to this document's picture:
- **ORIGINAL (retrieved by me):** 11.02.00.00 on a Giulietta MY16 Super 1.6 JTDm-2 120 CV with "uConnect 5" no nav" (thread 111112 #1, 2017-01-31, realdamiano). Source class changes from RELAYED to ORIGINAL; this is still a **report by a forum user**, not a firmware artifact.
- **ORIGINAL + ARCHIVED:** 12.00.24.01 installed on a Giulietta on 2017-08-07 by **Pissa**, starting version **06.02.00.00** (his own posts, 2017-02-23 and 2017-05-20); success after a manual restart. The 11.02.00.00 reporter and the installer are **different people**. **No documented 11.02.00.00 → 12.00.24.01 upgrade was found.** This document's Phase I statement of an "apparent progression" stands only as a chronology of different units.
- **ORIGINAL:** after the update, LIVE services/icon were missing until "IMPOSTAZIONI → Ripristino APPS" on APPS-button units (thread 113860 #25–#30, 2017-08-11/13; also page 21, 2018-08). Relevant to the plugin-host question as REPORTED behaviour of the app set after a full update; whether it removes extra `PLUG_*` folders is **UNKNOWN**.
- **Still UNKNOWN:** everything about the 5.9.6 plugin host. Nothing in Phase K is about the plugin loader, `UConnect.Utility` contents or AutoLauncher.

## 9. Phase M addendum (2026-12-17): firmware-update reports do not inform the plugin host

- Phase L ([15](15-clubalfa-post-transcriptions.md) §9) found ClubAlfa reports that 11.02.00.00 Giulietta units were updated to 13.x (Sbiellato) or were on 13.00.74.00 afterwards (saiojitsu, path unstated). **Class: ORIGINAL (forum posts) about *firmware media acceptance* of other units.**
- These reports say nothing about: the 5.9.6 plugin loader, descriptor format, `UConnect.Utility` 5.9.6.x contents, CF binding to the 5.18.2.21993 pin, AutoLauncher presence, plugin-ID filtering, writable storage, or whether "Ripristino APPS" removes added `PLUG_*` folders. All remain **UNKNOWN** (§3 table unchanged).
- Do not read a possible 11.02 → 13.x/12.x firmware update as a way to "gain" the 5.18.2 host: that is a flash decision outside the standing rule, whose acceptance by the owner's unit is UNKNOWN, and nothing in this project recommends it.
