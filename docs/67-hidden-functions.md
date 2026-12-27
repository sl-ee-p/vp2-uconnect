# 67 — What the unit and the car offer that was not written down before

*2026-12-27, off-car. The owner asked for functions nobody had documented yet. Everything here is **STATIC** (read from the 12.00.24.01 binaries) unless marked; nothing was run on the unit.*

## 1. DNA switch: the signal is known

- `DriveStyleSts` (130) is what the factory reads for its DNA pop-ups (`CVTOVEHFUNCDEVICE.DLL` `0x1001f5cc`, table `0x100286c8`): **0 Natural, 2 Dynamic, 3 All Weather, 7 not available.**
- The factory's map lists it as sent by the Giulietta (`ecoDriveDataMap.xml`, `A940`, `STATUS_BCM2.DriveStyleSts`), and the pop-ups are on for this car without any coding (carline 11 on network 2, `HS_VP2HMI.DLL` `0x102763b0`).
- "0 in every recording" therefore probably means that all three were made in Natural. **To be proven:** a signal that is not sent reads 0 as well (docs/66 §1), and the plan of D3 asked for Dynamic; whether the switch was moved then is not
  recorded. Turn the switch once with the key on.
- **DEVICE, 2026-12-27: signal 130 follows the switch** (key on; VP2Drive's trace: 3 All Weather, 2 Dynamic). The question below is settled, the second way not needed.
- **OWNER, 2026-12-27: the unit does show the pop-up when the switch is turned.** So the mode reaches the unit. Open: why 130 read 0 in the engine test of 26 December too, for which the owner was asked to set Dynamic.
- **Second way, if 130 stays 0:** the factory's service posts message `0x0A50` with type 2 and the state (1 Dynamic, 2 Natural, 3 All Weather) to every window registered for it (`CVTOVEHFUNCDEVICE.DLL` `0x10021388`). The managed library registers
  for its "car in motion" message; whether it gets type 2 as well is UNKNOWN. A new call: rehearsal and a go first (docs/01 rule 9).
- The unit has a setting for the pop-ups (`StSettingsDNAMessages`; **Impostazioni, at the bottom of the list: "Messaggi DNA", on and off**, OWNER 2026-12-27; it was not among the pages seen by remote control that day); shown or not: EmbReg `0x04008298`. Off would leave the place to our own.

## 2. The car's own trip computer

`ecoDriveDataMap.xml` lists these as sent by the Giulietta, with scales: average consumption (328, 0.1), average speed (329, 1 km/h), distance (332, 0.1 km), all of trip A, each with a "valid" flag (83, 84, 86); air-conditioning compressor (269).
DRIVE could show the car's own average and correct its fuel scale (docs/65 §2.10) with it. Not read yet: they were not among the 30 signals of D3 and D4.

## 3. Hardware flags and coding, all readable with `Erg.exe` (proven call, docs/03)

**Hardware, one value of 4 bytes: `0x02004100`** (`SDKCONFIGURATION.DLL` `0x10003668`, masks from `Continental.Configuration.HardwareVariantInfo`):

| Mask | Part | Mask | Part |
|---|---|---|---|
| `0x20` | GPS | `0x10000` | **video input** |
| `0x200` | USB | `0x20000` | NAND size |
| `0x400` | Bluetooth | `0x40000` | RAM size |
| `0x800` / `0x1000` | low / high speed CAN | `0x80000` / `0x100000` | internal / external drive |
| `0x80` | Ethernet | `0x200000`, `0x400000` | microphones |
| `0x10` | eMMC | `0x8000000` | second tuner |

**Coding, one byte each, in the copy this car's network uses:**

| Key | Option | Key | Option |
|---|---|---|---|
| `0x01008199` | gear shift indicator | `0x010081A8` | outside temperature sensor |
| `0x0100819A` | interior lighting with dimming | `0x010081A9` | convergence configuration |
| `0x0100819D` | cornering lights | `0x010081AA` | engine type |
| `0x0100819E` | rain sensor | `0x010081AC` | audio system |
| `0x0100819F` | twilight sensor | `0x010081AE` | switch-off time (changed 2026-12-24) |
| `0x010081A0` / `A1` | tyre size / track | `0x010081AF` | TMC Pro |
| `0x010081A2` | steering wheel buttons | `0x010081B1` / `B2` / `B4` | FM2 / DAB / GPS present |
| `0x010081A4` | HMI configuration | `0x010081B6` | gearbox variant (6 = DCT, 7 = manual in `ecoTripConfig.xml`) |
| `0x010081A6` | menu entry for daytime lights | **`0x010081B8`** | **rear view camera** |
| `0x010081A7` | menu entry for automatic locking | `0x010081DB` | apps present |
| `0x010081CA` / `CB` | turbo display / kind of turbo scale | `0x010081CC` / `CD` | turbo scale: maximum / type |
| `0x010081AD` | acoustic configuration (which equaliser table) | `0x010081DE` | gearbox |
| `0x010081DA` | tyre pressure sensors on the network | `0x010081DF` | parking sensors on the network |
| `0x010081EE` | DNA switch | | |

Not coding but counters of the unit: `0x04008104` operating time since the first key-on (4 bytes), `0x04008106` number of key-ons (**2 bytes**).

`0x0200C122` is the car model: 0 = 330, 3 = 312, 9 = 263, **11 = 940 (Giulietta)**, 12 = 955, 20 = 846.

**Rear view camera:** the firmware has the whole path (docs/50 §4: video input chip, guide lines, reverse gear from the network). It needs the chip (`0x10000` above) and the coding byte. UNKNOWN: both values on this unit, and which pins of the
connector carry the picture.

**Read on 2026-12-27 (DEVICE, §7):** hardware flags `00 0E 28 0D`, as a little-endian number `0x0D280E00`: USB, Bluetooth, low speed CAN, internal drive, microphone and second tuner are set, which fits this car; **no GPS and no video input**
(read the other way round, USB and Bluetooth would be missing, so this order is right: INFERRED). Rear view camera coded off (`00`), HMI configuration `00`, interior lighting with dimming off (`00`), car model `0B` = Giulietta.
**So a rear view camera would need another unit, not only coding.** The steering wheel key (`0x010081A2`) cannot be read (error -501415929). The menu entry for the DNA pop-ups (`0x04008298`) is `01`: shown.

**Worth reading next (names from `SysCfgCstFile.xml`, checked 2026-12-27; the call is proven, the keys are new, needs a go):** `tools/vp2shot.py erg read 010081CA,010081CB,010081CC,010081CD,010081AD,010081DE,010081B6,010081AA,010081EE,010081DA,010081DF`; the counters
apart, because of their length: `erg read 04008104 4` and `erg read 04008106 2`. It could settle the scale of the turbo pressure (docs/65 §2.9). The gearbox (TCT) and the parking sensors are known from the owner, so their keys show how to read the others.

## 4. What an app may send to the car

`DEVDRIVVEHICLEACCESS.DLL` lets exactly 35 signals through (tables `0x10013e40`, `0x1001b130`) and refuses everything else ("Signal is not allowed to send"):

- **settings:** units (14–16), 12/24 h (17), automatic locking (19), light sensor level (23), rain sensor level (27), daytime lights (29), greeting lights (30), adaptive lights (31), cornering lights (32), automatic high beam (34), language (28, 62)
- **clock and date** (35–46); **trip computer:** trip B on or off (24), reset B and A (25, 26)
- power mode (0), chimes (1, 2, 61), audio status (60), eco index for the instrument cluster (63)

**So not possible for any app on the unit: Start&Stop, windows, unlocking doors, DNA.** What a permitted signal does on this car is UNKNOWN. We have never sent one; our own practice stays read-only.

## 5. Ruled out

- **Text on the instrument cluster:** the driver for it exists (`cvtoICDisplay.dll`: radio, phone, turn arrows, lists), but on this network it serves only carlines 3 (Fiat 500) and 10; for others it logs "NOT 312_E" (`HS_CVTOVEHFUNCWRAPPER.DLL` `0x1001f2b4`).
- **Traffic messages over FM:** the radio decodes TMC only for the navigation variant; neither the managed nor the HMI interface has it.

## 6. Phone

`Continental.Communication.SDKcvtoApp` reports the phone's battery (6 steps), signal, operator, roaming, missed calls, call state with name and number, and call lists; it can dial. Never called by us, and side effects are UNKNOWN (docs/01 rule 9).

## 7. One read that would answer the open questions — done 2026-12-27, results in §3

Parked, unit on, no key needed; the call was proven, the keys were new.

`tools/vp2shot.py erg read 02004100 4` and `tools/vp2shot.py erg read 010081B8,010081A2,010081A4,0100819A,0200C122,04008298`
