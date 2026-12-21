# Hardware / software baseline of the test unit

## Owner-reported values (engineering menu and screens)

| Item | Value |
|---|---|
| Vehicle | 2016 Alfa Romeo Giulietta (project code reported as 191) |
| Unit | Continental Uconnect VP2, 5-inch, **no navigation** |
| Uconnect LIVE | 5.9.6 |
| Update Manager | 5.4.1 |
| Engineering-menu "baseline" | 11.02.00.00 |
| TPI | 5214 |
| Coverage / region | EURO |
| AF / REG / Diversity | ON / AUTO / OFF |
| Hardware release | 0.0.3.1 |
| Firmware release | 0.0.0.2 |
| Flash loader | 11.2.0.0 |

State: operational. These values were supplied by the owner; none were independently read by the assistant.

## What the "baseline" is (REPORTED)

A Fiat service document quoted on the forum says the line labelled "Base line" under Engineering Mode > General
is the software version
([post 4524816](https://www.fiatforum.com/threads/uconnect-5-firmware-update-13-00-80-01.455993/page-4)).
So 11.02.00.00 sits in the same numbering scheme as 12.00.24.01 and 13.00.80.01, and is older than the oldest
public package (12.00.24.01).

## Fields that do not discriminate between units

"Hardware release 0.0.3.1" and "firmware release 0.0.0.2" also appear on a Lancia Ypsilon unit whose baseline is
10.01.03.00 ([post 4705759](https://www.fiatforum.com/threads/uconnect-5-firmware-update-13-00-80-01.455993/page-8)).
They therefore do not identify the hardware variant on their own.

## Still unknown (not assumed)

CPU part number, RAM size, display controller, bootloader details, exact hardware variant, whether the
engineering-menu "hardware release" maps to the package `HwIdMap.txt` entries, which UConnectApp internals run at
5.9.6, and what CF/assembly versions the unit carries.

## What can be said about architecture (from other firmware, not from this unit)

- Windows CE with the .NET Compact Framework 3.5 (12.x and 13.x packages; CONFIRMED for those packages only).
- 32-bit ARM binaries: PE machine type 0x01C2 on every native binary inspected in 12.00.24.01 (CONFIRMED for that
  package). This identifies the instruction-set family, not the SoC.
- The 5-inch screen is driven at a 400×240 logical size by the reference project (REPORTED, owner-reported there).
