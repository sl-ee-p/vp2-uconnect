# Documentation

You only want the apps? Read [installing](install.md) ([italiano](installazione.md)) and, for MEDIA in detail, the [Italian guide](62-guida-vp2media.md).

The rest is the working record of a hobby project: notes written while finding out how this radio works. The numbers in the file names are only the order in which
they were written. Later documents correct earlier ones, so when two disagree, trust the later one.

**How sure is a statement?** Most documents mark it: *DEVICE* or *VERIFIED* was seen on the radio, *OWNER* was reported by the car's owner, *STATIC* was read in the software and never tried,
*INFERRED* is a conclusion, *UNKNOWN* is what it says. [24](24-evidence-and-unknowns.md) keeps the list.

## Good places to start

| If you want to know | Read |
|---|---|
| what the car tells the radio | [66 Every signal the car sends](66-car-signals.md), measured on the road |
| how to write a plugin for Uconnect LIVE | [02 Plugin guide](02-plugin-guide.md) |
| how the two apps are built | [59 MEDIA](59-media-app-plan.md), [65 DRIVE](65-drive-screen-plan.md), [70 The animations](70-dna-popups.md) |
| how to compile them | [Building](building.md) |
| what the radio is made of | [07 Overview](07-platform-architecture.md), then [08 Hardware and Windows CE](08-hardware-and-windows-ce.md) |
| what happened on the car, step by step | [03 Device log](03-device-log.md) |
| what went wrong | [58 The reset of 25 December](58-incident-2026-12-25-media-probe-reset.md), and the lessons at the end of [03](03-device-log.md) |

## The apps

| | |
|---|---|
| [59](59-media-app-plan.md) | MEDIA: design, how titles and times are read, robustness |
| [60](60-radio-screen-plan.md) | A radio screen for MEDIA: built, not switched on |
| [63](63-beyond-the-factory-screen.md) | Notifications from the phone, and running beside Uconnect LIVE |
| [64](64-performance-plan.md) | What makes the radio slow, measured, and what helped |
| [65](65-drive-screen-plan.md) | DRIVE: signals, scales, two recorded drives compared with the trip computer |
| [66](66-car-signals.md) | All 358 signals with what each one read |
| [67](67-hidden-functions.md) | Functions of the radio and the car that aren't documented elsewhere |
| [68](68-ideas.md) | Ideas and what became of them |
| [70](70-dna-popups.md) | The animations for the DNA switch and the engine |
| [71](71-gemini-dev-plan.md) | The parking radar, comfort functions and analysis modules built by Gemini; what was corrected (end) |
| [72](72-six-screens-plan.md) | A plan for six more screens, not approved yet |

## Working on the radio

| | |
|---|---|
| [01](01-status.md) | Where the project stands, and the rules we follow so as not to break the car |
| [02](02-plugin-guide.md) | Building and installing a Uconnect LIVE plugin |
| [03](03-device-log.md) | Every contact with the radio and its result |
| [04](04-firmware-and-platform.md) | The software version, and how programs get onto the radio |
| [05](05-companion-and-pcf.md) | The data link to a phone over Bluetooth |
| [24](24-evidence-and-unknowns.md) | What is proved, what is only read in code, what is unknown |
| [42](42-m1-m3-test-plan.md), [57](57-radio-media-screens-plan.md), [61](61-car-session-checklist.md) | Test plans for sessions in the car |
| [56](56-remote-control.md) | Working the radio from the desk: screenshots, keys, touches |

## Reference: how the radio works

Read from software version 12.00.24.01 without running it. Mostly written with the help of AI tools and then checked against the files; what is still unchecked is listed in
[24 §1.4](24-evidence-and-unknowns.md).

| Topic | Overview | In depth |
|---|---|---|
| Platform, processes, storage | [07](07-platform-architecture.md), [08](08-hardware-and-windows-ce.md), [09](09-application-and-process-architecture.md), [18](18-storage-registry-and-persistence.md) | [43](43-wince-xip-hives-and-boot-configuration.md), [48](48-complete-firmware-and-binary-inventory.md), [49](49-ssw-core-drivers-pic-protocol-embreg-and-k2l-acs.md) |
| Screens and drawing | [10](10-hmi-and-ui-architecture.md), [11](11-graphics-and-rendering-framework.md) | [31](31-hmi-extension-point-catalogue.md), [33](33-graphics-and-multimedia-performance.md), [45](45-hmi-graphics-resource-file-and-live-host-internals.md), [50](50-hs-radpicode-hmi-internals-display-stack-and-secret-menus.md) |
| The APPS menu and installing | [12](12-appmanager-and-installation.md) | [06](06-appmanager-reverse-engineering.md), [25](25-standalone-app-implementation-spec.md), [30](30-appmanager-complete-reference.md) |
| Uconnect LIVE and its plugins | [13](13-uconnect-live-and-plugins.md) | [54](54-live-plugins-and-complete-gac-api-reference.md), [55](55-interoperability-formats-and-plugin-contract.md) |
| Bluetooth, phone, network | [14](14-bluetooth-and-phone-integration.md), [15](15-networking-and-communication.md) | [28](28-phone-integration-findings.md), [32](32-pcf-protocol-deep-analysis.md), [52](52-bluetooth-phone-pcf-networking-and-httpd-internals.md) |
| Audio, radio, media | [16](16-audio-radio-and-media.md) | [46](46-native-subsystems-speech-dsp-mcu-and-syscfg.md), [51](51-entertainment-audio-radio-media-and-dsp-codecs.md) |
| The car's network | [17](17-vehicle-integration.md) | [53](53-vehicle-can-antitheft-climate-ic-and-uds-diagnostics.md) |
| Programming interfaces | [22](22-api-and-interface-catalogue.md) | [34](34-factory-api-and-hidden-capabilities.md), [36](36-undocumented-interface-discoveries.md), [47](47-complete-gac-enum-and-wm-message-reference.md) |
| Updates, start-up, recovery | [19](19-firmware-and-update-architecture.md), [23](23-security-reliability-and-recovery.md) | [35](35-failure-isolation-and-recovery.md), [44](44-bootloaders-swl-recovery-and-autolauncher.md) |
| What a custom interface could do | [21](21-ui-customisation-feasibility.md) | [26](26-ui-customisation-capabilities.md), [27](27-lifecycle-and-reliability.md), [29](29-recommended-system-architecture.md), [37](37-ui-revamp-feasibility.md) to [41](41-ui-performance-and-rendering-constraints.md) |
| Navigation from the phone (on hold) | [20](20-android-companion-and-navigation.md) | [NavLink protocol](../navlink/) |

## Older material

[archive/](archive/README.md) holds the documents of the first phases, December 16 to 21, kept as they were. `assets/` holds pictures and raw output that the documents refer to.
