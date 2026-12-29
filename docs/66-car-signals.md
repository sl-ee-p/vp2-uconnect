# 66 — Every signal the car sends: what is known, and how the rest will be found out

*Owner, 2026-12-27: **all the data the car sends is to be documented**, whether anything is ever done with it or not. This is the place for it.*

**State:** all 358 signals have been read on the car with the engine off (S1, 2026-12-27), and on a 10-minute drive (S2, the same night). Open: DNA and cruise control while driving, warnings that this car has not shown.

## 1. What the list is

- The factory's library knows 358 receive signals of the Giulietta's network by name (`VecAccRxNetClassBSignalId`, STATIC; `tools/car_signals_classb.txt`). It was made for several cars, so **a name does not mean that this car sends it.**
- **A signal that is not sent reads 0 and "ok"** (DEVICE, docs/65 §2.7). Only a value that is not 0, or that changes, proves a signal. One that stays 0 while its subject is operated (a door opened) counts as not sent.
- "Listed": marked as present for the Giulietta (`A940`) in the factory's `ecoDriveDataMap.xml`.
- Not in the list at all: oil temperature, oil level, exhaust and intake air temperature.
- Reading only, as before: `InitCanNetwork`, `GetActualCANNetworkID`, `GetDirectCanSigValueBySigId` (docs/65 §2.2).

## 2. The full scan (done 2026-12-27)

`ALL=$(tools/car_signals.py list all)`; the numbers need no new call, only more of the proven one. Each run needs the owner in the car.

| Run | Command | What the owner does |
|---|---|---|
| ~~**S1**~~ parked, key on, **engine off** (the owner does not let it run while parked) | `tools/vp2shot.py car net read:$ALL rec:240:500:$ALL`, three times | **done 2026-12-27.** Round 1: brake, handbrake, lever P R N D manual P, Start&Stop off and on, cruise control, trip button. Round 2: four doors, boot, bonnet. Round 3: seat belt, lights, indicators, hazard lights, wipers. About 2 min of key on each; each action 5 s on, 5 s off, always in the order of the list |
| **S2** a drive, 10 min | `tools/record_drive.sh check`, `start`, `finish`. **Done 2026-12-27:** 598 rows in 600 s, longest 961 ms, `end fails=0` | the list below; without the 0-100 and the cruise control |
| **S3** evaluation | `tools/car_signals.py doc "engine on=DIR" "drive 26 Dec=DIR" "S1=DIR" "S2=DIR"` | off-car: the table below, then the meaning of each signal that moved, by the time of each action |

**S2, step by step** (the owner does not idle the engine, so everything is ready before it starts):

1. Key on, so that the unit is on; the key may go out again. Spare phone plugged in, in the Wi-Fi. `record_drive.sh check` (200 s). Meanwhile: trip computer to zero, DNA as wanted.
2. Engine on (the unit does not restart from it: both apps ran through the start of 26 December, INFERRED from their logs), then `record_drive.sh start`. The unit jumps to its Media screen, opens MEDIA and DRIVE by itself; about 25 s after the start it records.
3. Drive with DRIVE on the screen: once in reverse near something until it beeps; cruise control with a set speed; where it is allowed one 0-100 and one full pull in third gear (manual mode); then MEDIA with music for the song change. Not the unit's on/off knob, not the plug of the phone.
4. Back in the Wi-Fi: trip computer's km and l/100 km. `record_drive.sh finish`; it refuses while the recording may still run.

**What S2 showed (DEVICE):**

- **The trip computer itself is among the signals** (trip A 328-332, trip B 318-322), and the distance in steps of 10 m (213). Comparison with ours: [65](65-drive-screen-plan.md) §2.13.
- **Parking sensors:** 114 and 115 are 1 while it beeps; 118 and 119 are the pause between two tones (15 none, 10 far, 1 close). How the side and the very nearest are sent: S4, below.
- **Service:** 333 goes down with every km of the odometer, 334 went down by one after the car's midnight. So km and days.
- **Lamps that go out with the engine:** oil pressure (264), battery (128). They read 1 with the key on and 0 running, so a 1 while the engine runs is a warning.
- The glow plugs' fault (260) stayed 0 for the whole recording: it is only sent for some seconds after key on.
- Of the panel's messages only 388 / 258 was left while driving, not shown (356 to 358 all 0); 385 / 518 needs the engine off.
- Still 0 with the engine running, so unproven: 272 oil life, 276 particulate filter, 361 brake pads, 259 water in the fuel, 190 brake fluid, 265 coolant warning.

**What S4 showed (DEVICE, 2026-12-29):** the owner in R with the key on and the engine off, somebody walking about behind the car, the eight signals of the parking sensors five times a second for 85 s (`rec:85:200:273,234,116,117,114,115,118,119`; 422 rows).

- **One distance for both sides:** 118 and 119 are the same in every row, as on the drive of 27 December.
- **The side is in the tones:** 115 alone is left, 114 alone right. Both together: the middle (INFERRED; the instrument panel has three zones, left and right with two steps each and the middle with four (owner's photo)).
- **0 is the very nearest:** the pause between two tones is gone, one long tone. Every one of the 45 rows with 0 has a tone (114 or 115), the longest stretch took 1.8 s. A 0 without a tone is a signal that is not sent. Once 14 and once 11 with a tone: farther than 10.
- 117 stayed 0 and 116 too all the time in R. The tone's signals follow the distance by up to 0.2 s.
- **Nothing else among the 358 moves with the beeping** (drive of 27 December): the panel's zones with a distance each do not reach the radio.

**What S1 showed (DEVICE):**

- One row of all 358 takes at most 0.33 s; twice a second works, no reset, power steady.
- Operated and seen: brake, handbrake, lever, reverse, Start&Stop, cruise control, four doors, boot, driver's belt, low and high beam, indicators. The meanings are in the table.
- **Operated and not seen, so not sent as far as known:** bonnet (196), wipers, trip button.
- **P and N read the same in 233 (15);** only 234 tells them apart. DRIVE 0.9.0 took 233 for its turbo pop-up, 0.9.1 takes 234: [70](70-dna-popups.md) §6.
- **Messages of the instrument panel come through as numbers** (366, 369). The owner reads two there: service due soon, and "Far controllare candelette". 394 / 519 belongs to the glow plugs (it comes and goes with 260); which of 385 / 518 and 388 / 258 is the service is UNKNOWN.
- **260 is 1 only for some seconds after key on** (gone 5 and 18 s after the start of the recording) although the fault stays: whoever shows it has to remember it. In round 1 it was missed.
- Not seen yet: the parking sensors' tones (nothing beeped, box half a metre behind the car; seen in S4, also with the engine off), everything that needs the engine.

S1's column in the table holds the rows with the key on only (`~/research/vp2/readback/20261227-S1-key-on`). Mileage, date and time are kept out of the public table ("withheld"); the recordings stay in `~/research/vp2/readback`.

## 3. The signals

Raw values, lowest–highest; **bold** = it changed. Empty = not read yet.

<!-- table: car_signals.py doc -->
| No. | Signal | Listed | engine off 26 Dec | engine on, parked | drive 26 Dec | S1, key on, engine off | S2, drive 27 Dec | Meaning, scale |
|---|---|---|---|---|---|---|---|---|
| 0 | `ConsumptionUnit` | yes |  |  |  | 0 | 0 |  |
| 1 | `TemperatureUnit` |  |  |  |  | 0 | 0 |  |
| 2 | `DistanceUnit` | yes |  |  |  | 0 | 0 |  |
| 3 | `HourMode` |  |  |  |  | 0 | 0 |  |
| 5 | `SpeedLockDoorEnable` |  |  |  |  | 1 | 1 |  |
| 9 | `ExternalLightSensorLevel` |  |  |  |  | 1 | 1 |  |
| 10 | `Trip_B_Enable` |  |  |  |  | 1 | 1 |  |
| 11 | `ETMSetupACKCntrl` |  |  |  |  | 0 | 0 |  |
| 12 | `RainSensorLevel` |  |  |  |  | 0 | 0 |  |
| 13 | `DRLEnable` |  |  |  |  | 0 | 0 |  |
| 14 | `GreetingLightsEnable` |  |  |  |  | 0 | 0 |  |
| 15 | `HHDisablingCommandSts` |  |  |  |  | 0 | 0 |  |
| 16 | `CorneringEnable` |  |  |  |  | 0 | 0 |  |
| 18 | `AutoHighBeamEnable` |  |  |  |  | 0 | 0 |  |
| 19 | `AFSEnable` |  |  |  |  | 1 | 1 |  |
| 20 | `CMMDisablingRequestSts` |  |  |  |  | 0 | 0 |  |
| 21 | `PsngrBagRequestSts` |  |  |  |  | 0 | 0 |  |
| 22 | `Hour2` |  |  |  |  | withheld | withheld |  |
| 23 | `Hour1` |  |  |  |  | withheld | withheld |  |
| 24 | `Minute2` |  |  |  |  | withheld | withheld |  |
| 25 | `Minute1` |  |  |  |  | withheld | withheld |  |
| 26 | `Day2` |  |  |  |  | withheld | withheld |  |
| 27 | `Day1` |  |  |  |  | withheld | withheld |  |
| 28 | `Month2` |  |  |  |  | withheld | withheld |  |
| 29 | `Month1` |  |  |  |  | withheld | withheld |  |
| 30 | `Year2` |  |  |  |  | withheld | withheld |  |
| 31 | `Year1` |  |  |  |  | withheld | withheld |  |
| 32 | `Year4` |  |  |  |  | withheld | withheld |  |
| 33 | `Year3` |  |  |  |  | withheld | withheld |  |
| 34 | `AverageFuelConsumptionB_Digit2` |  |  |  |  | 0 | 0 |  |
| 35 | `AverageFuelConsumptionB_Digit1` |  |  |  |  | 0 | 0 |  |
| 36 | `AverageSpeedBValidData` |  |  |  |  | 0 | 0 |  |
| 37 | `AverageFuelConsumptionBValidData` |  |  |  |  | 0 | 0 |  |
| 38 | `AverageFuelConsumptionB_Digit3` |  |  |  |  | 0 | 0 |  |
| 39 | `AverageSpeedB` |  |  |  |  | 0 | 0 |  |
| 40 | `TravelingTimeB_Hour2` |  |  |  |  | 0 | 0 |  |
| 41 | `TravelingTimeB_Hour1` |  |  |  |  | 0 | 0 |  |
| 42 | `TravelingTimeB_Minute2` |  |  |  |  | 0 | 0 |  |
| 43 | `TravelingTimeB_Minute1` |  |  |  |  | 0 | 0 |  |
| 44 | `PartialOdometerBValidData` |  |  |  |  | 0 | 0 |  |
| 45 | `ResetTripB_ACK` |  |  |  |  | 0 | 0 |  |
| 46 | `AverageFuelConsumptionA_Digit2` |  |  |  |  | 0 | 0 |  |
| 47 | `AverageFuelConsumptionA_Digit1` |  |  |  |  | 0 | 0 |  |
| 48 | `AverageSpeedAValidData` |  |  |  |  | 0 | 0 |  |
| 49 | `AverageFuelConsumptionAValidData` |  |  |  |  | 0 | 0 |  |
| 50 | `AverageFuelConsumptionA_Digit3` |  |  |  |  | 0 | 0 |  |
| 51 | `AverageSpeedA` |  |  |  |  | 0 | 0 |  |
| 52 | `TravelingTimeA_Hour2` |  |  |  |  | 0 | 0 |  |
| 53 | `TravelingTimeA_Hour1` |  |  |  |  | 0 | 0 |  |
| 54 | `TravelingTimeA_Minute2` |  |  |  |  | 0 | 0 |  |
| 55 | `TravelingTimeA_Minute1` |  |  |  |  | 0 | 0 |  |
| 56 | `PartialOdometerAValidData` |  |  |  |  | 0 | 0 |  |
| 57 | `ResetTripAACK` |  |  |  |  | 0 | 0 |  |
| 58 | `IstantaneusFuelConsumption2_1` |  |  |  |  | 0 | 0 |  |
| 59 | `IstantaneusFuelConsumption1_1` |  |  |  |  | 0 | 0 |  |
| 60 | `IstantaneusFuelConsumption3_1` |  |  |  |  | 0 | 0 |  |
| 61 | `AutonomyDistanceValidData_1` |  |  |  |  | 0 | 0 |  |
| 62 | `IPC_FuelMode_Xr_Trip_A_B` |  |  |  |  | 0 | 0 |  |
| 63 | `IstantFuelConsumptionValidData_1` |  |  |  |  | 0 | 0 |  |
| 64 | `IstantaneusFuelConsumption2` |  |  |  |  | 5 | **0–9** | digits of the consumption at this moment, km/l: 65 tens, 64 units, 66 tenths (INFERRED) |
| 65 | `IstantaneusFuelConsumption1` |  |  |  |  | 0 | **0–5** | digits of the consumption at this moment, km/l: 65 tens, 64 units, 66 tenths (INFERRED) |
| 66 | `IstantaneusFuelConsumption3` |  |  |  |  | 5 | **0–9** | digits of the consumption at this moment, km/l: 65 tens, 64 units, 66 tenths (INFERRED) |
| 67 | `AutonomyDistanceValidData` | yes |  |  |  | 0 | 0 |  |
| 68 | `IstantFuelConsumptionValidData` |  |  |  |  | 1 | **0–1** |  |
| 69 | `AverageFuelConsBPlusValidData_1` |  |  |  |  | 0 | 0 |  |
| 70 | `AverageSpeedBPlusValidData_1` |  |  |  |  | 0 | 0 |  |
| 71 | `ResetTripBPlusACK_1` |  |  |  |  | 0 | 0 |  |
| 72 | `IPC_FuelMode_Xr_Trip_B` |  |  |  |  | 0 | 0 |  |
| 73 | `PartialOdometerBPlusValidData_1` |  |  |  |  | 0 | 0 |  |
| 74 | `AverageFuelConsBPlusValidData` |  |  |  |  | 0 | 0 |  |
| 75 | `AverageSpeedBPlusValidData` |  |  |  |  | 0 | 0 |  |
| 76 | `ResetTripBPlusACK` |  |  |  |  | 0 | 0 |  |
| 77 | `PartialOdometerBPlusValidData` |  |  |  |  | 0 | 0 |  |
| 78 | `AverageFuelConsAPlusValidData_1` |  |  |  |  | 0 | 0 |  |
| 79 | `AverageSpeedAPlusValidData_1` |  |  |  |  | 0 | 0 |  |
| 80 | `ResetTripAPlusACK_1` |  |  |  |  | 0 | 0 |  |
| 81 | `IPC_FuelMode_Xr_Trip_A` |  |  |  |  | 0 | 0 |  |
| 82 | `PartialOdometerAPlusValidData_1` |  |  |  |  | 0 | 0 |  |
| 83 | `AverageFuelConsAPlusValidData` | yes |  |  |  | 0 | **0–1** |  |
| 84 | `AverageSpeedAPlusValidData` | yes |  |  |  | 0 | **0–1** |  |
| 85 | `ResetTripAPlusACK` |  |  |  |  | 0 | 0 |  |
| 86 | `PartialOdometerAPlusValidData` | yes |  |  |  | 0 | 0 |  |
| 87 | `DaysToServiceValidData` |  |  |  |  | 0 | 0 |  |
| 88 | `DistanceToServiceValidData` | yes |  |  |  | 0 | 0 |  |
| 90 | `SpeedLimitActivationIPC` |  |  |  |  | 0 | 0 |  |
| 93 | `CSFailSts` |  |  |  |  | 0 | 0 |  |
| 94 | `CCSLValidData` |  |  |  |  | 0 | 0 |  |
| 95 | `CCSLResumeSts` |  |  |  |  | 0 | 0 |  |
| 96 | `CCSLSetDownSts` |  |  |  |  | 0 | 0 |  |
| 97 | `CCSLSetUpSts` |  |  |  |  | 0 | 0 |  |
| 98 | `CCSLActivation` |  |  |  |  | 0 | 0 |  |
| 99 | `ExternalTemperature` | yes | 145 | **144–146** | **140–151** | 151 | **153–155** | 0.5 °C, offset -40; this car's sensor is faulty (owner) |
| 100 | `BatteryVoltageLevel` |  | **75–76** | **85–87** | **83–88** | **71–73** | **78–87** | 0.16 V a step (another project; 12.0 V engine off, 14.1 V running fits) |
| 101 | `ExternalTemperatureFailSts` | yes |  |  |  | 0 | 0 |  |
| 102 | `CurrentFailStsIBS` |  |  |  |  | 0 | 0 |  |
| 103 | `BatteryChargeSts` |  |  |  |  | 2 | **0–2** | 2 engine off, 0 or 1 or 2 running: meaning unknown |
| 104 | `ACPressure` |  |  |  |  | 0 | 0 |  |
| 105 | `AtmosphericPressure` |  | 198 | 198 | 198 | 192 | 192 | 5 mbar a step fits (990 mbar) |
| 106 | `TyreInflationState` |  |  |  |  | 0 | 0 |  |
| 107 | `TPMActivitySts` |  |  |  |  | 0 | 0 |  |
| 108 | `TyrePositionSts` |  |  |  |  | 0 | 0 |  |
| 109 | `TyrePressureSystemFailSts` | yes |  |  |  | 0 | 0 |  |
| 110 | `TyrePressureSysProgrammedSts` |  |  |  |  | 0 | 0 |  |
| 111 | `PressureUnfitForSpeed` |  |  |  |  | 0 | 0 |  |
| 112 | `SensorFailSts` |  |  |  |  | 0 | 0 |  |
| 113 | `TyrePressureValue` |  |  |  |  | 0 | 0 |  |
| 114 | `RHRNSPBuzzerReqSts` |  |  |  |  | 0 | **0–1** | parking sensors: 1 while they beep on the right or in the middle (DEVICE 27 and 29 Dec) |
| 115 | `LHRNSPBuzzerReqSts` |  |  |  |  | 0 | **0–1** | parking sensors: 1 while they beep on the left or in the middle (DEVICE 27 and 29 Dec) |
| 116 | `NSPFailSts` |  |  |  |  | 0 | 0 | parking sensors by its name (NSP); 0 so far |
| 117 | `NSPControlSts` |  |  |  |  | **0–3** | **0–3** | parking sensors: 3 at rest, 0 in R (DEVICE 27 Dec) |
| 118 | `LHRPulsePeriodTimeSts` |  |  |  |  | 15 | **1–15** | parking sensors, pause between two tones: 15 none, then 14 down to 1 the nearer it gets, 0 the very nearest; always the same in 118 and 119, the side is in 114 and 115 (DEVICE 27 and 29 Dec) |
| 119 | `RHRPulsePeriodTimeSts` |  |  |  |  | 15 | **1–15** | parking sensors, pause between two tones: 15 none, then 14 down to 1 the nearer it gets, 0 the very nearest; always the same in 118 and 119, the side is in 114 and 115 (DEVICE 27 and 29 Dec) |
| 120 | `ABSLamp_FailSts` |  |  |  |  | 0 | 0 |  |
| 121 | `NQSType` |  |  |  |  | 0 | 0 |  |
| 122 | `InternalLightLevel` |  |  |  |  | 7 | 7 |  |
| 123 | `SeatBeltLamp_FailSts` |  |  |  |  | 0 | 0 |  |
| 124 | `PsngrBagLamp_FailSts` |  |  |  |  | 0 | 0 |  |
| 125 | `ClusterLightSts` |  |  |  |  | 1 | 1 |  |
| 126 | `IceRiskIndication` |  |  |  |  | 0 | 0 |  |
| 127 | `PowerModeSts` |  |  |  |  | 0 | 0 |  |
| 128 | `BatteryLampSts` |  |  |  |  | 1 | 0 | battery lamp: 1 engine off, 0 running |
| 129 | `NightAndDaySensorFailSts` |  |  |  |  | 0 | 0 |  |
| 130 | `DriveStyleSts` | yes | 0 | 0 | 0 | 2 | 0 | DNA: 0 Natural, 2 Dynamic, 3 All Weather (docs/67); follows the switch (DEVICE 27 Dec) |
| 131 | `StopStartActivationSts` |  |  |  |  | **0–1** | 1 | Start&Stop: 1 on, 0 switched off with its button (DEVICE 27 Dec) |
| 132 | `StopStartVisualizationCode` |  |  |  |  | 0 | 0 |  |
| 133 | `Command_08` |  |  |  |  | 0 | 0 |  |
| 134 | `Command_07` |  |  |  |  | 0 | 0 |  |
| 135 | `Command_06` |  |  |  |  | 0 | 0 |  |
| 136 | `Command_05` |  |  |  |  | 0 | 0 |  |
| 137 | `Command_04` |  |  |  |  | 0 | 0 |  |
| 138 | `Command_03` |  |  |  |  | 0 | 0 |  |
| 139 | `Command_02` |  |  |  |  | 0 | 0 |  |
| 140 | `Command_01` |  |  |  |  | 0 | 0 |  |
| 141 | `Command_10` |  |  |  |  | 0 | 0 |  |
| 142 | `Command_09` |  |  |  |  | 0 | 0 |  |
| 143 | `ThrottlePosition` |  | 0 | 0 | 0 | 0 | 0 | 0 in every recording, pedal pressed too |
| 144 | `BrakePedalSwitchNOSts` |  |  |  |  | **0–1** | **0–1** | brake pedal: 1 pressed (DEVICE 27 Dec) |
| 145 | `BrakePedalSwitchNCSts` |  |  |  |  | 0 | 0 | did not move with the brake pedal: not sent |
| 146 | `CruiseControlSts` |  |  |  |  | 0 | 0 |  |
| 147 | `ABSActive` |  |  |  |  | 0 | 0 |  |
| 148 | `TyreInflationState_1` |  |  |  |  | 0 | 0 |  |
| 149 | `TyrePressureSystemFailSts_1` |  |  |  |  | 0 | 0 |  |
| 150 | `EngineSts` |  | 0 | 2 | 2 | 0 | 2 | 0 off, 2 running |
| 151 | `FpsFailSts` |  |  |  |  | 0 | 0 |  |
| 152 | `FpsCommand` |  |  |  |  | 0 | 0 |  |
| 153 | `PsngrBagSts` |  |  |  |  | 0 | 0 |  |
| 154 | `AirBagFailSts` |  |  |  |  | 0 | 0 |  |
| 155 | `SBR1RowDriverSeatConfigSts` |  |  |  |  | 1 | 1 |  |
| 156 | `SBR1RowCentralSeatConfigSts` |  |  |  |  | 0 | 0 |  |
| 157 | `SBR1RowPsngrSeatConfigSts` |  |  |  |  | 1 | 1 |  |
| 158 | `SBR2RowDriverSeatConfigSts` |  |  |  |  | 1 | 1 |  |
| 159 | `SBR2RowCentralSeatConfigSts` |  |  |  |  | 1 | 1 |  |
| 160 | `SBR2RowPsngrSeatConfigSts` |  |  |  |  | 1 | 1 |  |
| 161 | `SBR3RowDriverSeatConfigSts` |  |  |  |  | 0 | 0 |  |
| 162 | `SBR3RowPsngrSeatConfigSts` |  |  |  |  | 0 | 0 |  |
| 163 | `SBR1RowDriverSeatSts` |  |  |  |  | **0–1** | 0 | driver's seat belt: 1 open, 0 fastened (DEVICE 27 Dec) |
| 164 | `SBR1RowCentralSeatSts` |  |  |  |  | 0 | 0 |  |
| 165 | `SBR1RowPsngrSeatSts` |  |  |  |  | 0 | 0 |  |
| 166 | `SBR2RowDriverSeatSts` |  |  |  |  | 1 | 1 |  |
| 167 | `SBR2RowCentralSeatSts` |  |  |  |  | 1 | 1 |  |
| 168 | `SBR2RowPsngrSeatSts` |  |  |  |  | 1 | 1 |  |
| 169 | `SBR3RowDriverSeatSts` |  |  |  |  | 0 | 0 |  |
| 170 | `SBR3RowPsngrSeatSts` |  |  |  |  | 0 | 0 |  |
| 171 | `CrashOutputFrontPtSts` |  |  |  |  | 0 | 0 |  |
| 172 | `CrashOutputFront1LevelSts` |  |  |  |  | 0 | 0 |  |
| 173 | `CrashOutputFront2LevelSts` |  |  |  |  | 0 | 0 |  |
| 174 | `CrashOutputPsngrSideSts` |  |  |  |  | 0 | 0 |  |
| 175 | `CrashOutputDriverSideSts` |  |  |  |  | 0 | 0 |  |
| 176 | `CrashOutputRearSts` |  |  |  |  | 0 | 0 |  |
| 177 | `CrashOutputRolloverSts` |  |  |  |  | 0 | 0 |  |
| 178 | `CrashOutputPedestrianSts` |  |  |  |  | 0 | 0 |  |
| 179 | `FpsConfirm` |  |  |  |  | 1 | 1 |  |
| 180 | `CompressorACReqSts` |  |  |  |  | 0 | **0–1** | air conditioning: 1 on; went off by itself at full throttle |
| 181 | `MaxDefrostSts` |  |  |  |  | 0 | **0–1** |  |
| 182 | `RHeatedWindowCntrl` |  |  |  |  | 0 | 0 |  |
| 183 | `FHeatedWindowCntrl` |  |  |  |  | 0 | 0 |  |
| 184 | `PTCFailSts` |  |  |  |  | 0 | 0 |  |
| 185 | `PTCSts` |  |  |  |  | 0 | 0 |  |
| 186 | `StopStartEnable` |  |  |  |  | 1 | **0–1** | probably Start&Stop allowed: came at 66 °C on the drive of 27 Dec (INFERRED) |
| 187 | `SysEOLSts` |  |  |  |  | 0 | 0 |  |
| 188 | `InternalLightSts` |  |  |  |  | **0–1** | 1 | 1 together with the low beam (DEVICE 27 Dec) |
| 189 | `HandBrakeSts` |  |  |  |  | **0–1** | **0–1** | handbrake: 1 on, 0 off (DEVICE 27 Dec) |
| 190 | `BrakeFluidLevelSts` | yes |  |  |  | 0 | 0 |  |
| 191 | `DriverDoorSts` |  |  |  |  | **0–1** | 0 | driver's door: 1 open (DEVICE 27 Dec) |
| 192 | `PsngrDoorSts` |  |  |  |  | **0–1** | 0 | front passenger's door: 1 open (DEVICE 27 Dec) |
| 193 | `LHRDoorSts` |  |  |  |  | **0–1** | 0 | rear left door: 1 open (DEVICE 27 Dec) |
| 194 | `RHRDoorSts` |  |  |  |  | **0–1** | 0 | rear right door: 1 open (DEVICE 27 Dec) |
| 195 | `RHatchSts` |  |  |  |  | **0–1** | 0 | boot: 1 open (DEVICE 27 Dec) |
| 196 | `BonnetSts` |  |  |  |  | 0 | 0 | stayed 0 with the bonnet open: not sent (DEVICE 27 Dec) |
| 197 | `WarningKeyInSts` |  |  |  |  | 0 | 0 |  |
| 198 | `RechargeSts` |  |  |  |  | 1 | 0 | 1 engine off, 0 running |
| 199 | `KeySts` |  | 4 | 4 | 4 | 4 | 4 | 1 key out, 4 key on |
| 200 | `FuelLevelFailSts` | yes |  |  |  | 0 | 0 |  |
| 201 | `LowFuelWarningSts` |  |  |  |  | 0 | 0 |  |
| 202 | `FuelLevel` | yes | 85 | **84–85** | **83–85** | 82 | **82–83** | probably % |
| 203 | `IMMOCodeWarningLightSts` |  |  |  |  | 11 | 11 |  |
| 204 | `FpsNotAvailable` |  |  |  |  | 0 | 0 |  |
| 205 | `CityModeSts` |  |  |  |  | 0 | 0 |  |
| 206 | `RainSensorFailSts` |  |  |  |  | 0 | 0 |  |
| 207 | `GasPedalPosition` |  | 0 | **0–164** | **0–123** | 0 | **0–228** | follows the pedal; full scale unknown |
| 208 | `GasPedalPositionValidData` |  | 0 | 0 | 0 | 0 | 0 |  |
| 209 | `AYSStat` |  | 0 | 0 | 0 | 0 | 0 |  |
| 210 | `AXSStat` |  | 0 | 0 | 0 | 0 | 0 |  |
| 211 | `YRSStat` |  | 0 | 0 | 0 | 0 | 0 |  |
| 212 | `VehicleSpeedFailSts` | yes |  |  |  | 0 | 0 |  |
| 213 | `TravelDistance` | yes |  |  |  | 156 | **0–255** | distance: one step 10 m, back to 0 after 255; agrees with the trip computer (drive of 27 Dec) |
| 214 | `BoostPressureIndication` |  | 0 | **0–13** | **0–144** | 0 | **0–124** | 0.01 bar a step, INFERRED (docs/65 §2.9) |
| 215 | `GearShiftIndication` |  |  |  |  | 0 | **0–2** | 2: the panel's arrow to change up? (manual mode, INFERRED) |
| 216 | `SpeedLimitSts` |  |  |  |  | 0 | 0 |  |
| 217 | `AlternativeFuelFillingTank` | yes |  |  |  | 49 | 49 |  |
| 218 | `FuelModeDriverReqSts` |  |  |  |  | 0 | 0 |  |
| 219 | `StopStartFaultSts` |  |  |  |  | 0 | 0 |  |
| 220 | `StartRelayECMFeedbackFault` |  |  |  |  | 0 | 0 |  |
| 221 | `StartRelayBCMFeedbackFault` |  |  |  |  | 0 | 0 |  |
| 222 | `EngineStopStartSts` |  |  |  |  | 1 | 1 |  |
| 223 | `StopStartSts` |  |  |  |  | 0 | 0 |  |
| 224 | `ETCFailSts` |  |  |  |  | 0 | 0 |  |
| 225 | `SAMInfo` |  |  |  |  | 1 | 7 |  |
| 226 | `ChkFuelCap` |  |  |  |  | 0 | 0 |  |
| 227 | `HALF_LF_CHIME_RQSts` |  |  |  |  | 0 | 0 |  |
| 228 | `HALF_RF_CHIME_RQSts` |  |  |  |  | 0 | 0 |  |
| 229 | `HALF_CHIME_TYPESts` |  |  |  |  | 0 | 0 |  |
| 230 | `NumberOfGears` |  |  |  |  | 3 | 3 |  |
| 231 | `DriveModeSts` |  |  |  |  | 2 | 0 |  |
| 232 | `ShiftModeSts` | yes |  |  |  | **0–1** | **0–1** | TCT: 1 automatic, 0 manual mode (DEVICE 27 Dec) |
| 233 | `ActualGearForDisplay` |  | 15 | 15 | **1–14** | **1–15** | **1–15** | 1-6 forward gears, 14 R, 15 P and N alike (DEVICE 27 Dec); for P take 234 |
| 234 | `ShiftLeverPosition` |  |  |  |  | **0–4** | **0–4** | lever: 1 P, 2 R, 3 N, 4 D, 0 manual (DEVICE 27 Dec) |
| 235 | `TypeOfGearBox` |  |  |  |  | 3 | 3 |  |
| 236 | `BuzzerReqSts` |  |  |  |  | 0 | 0 |  |
| 237 | `GearIndicationSts` |  |  |  |  | 0 | 0 |  |
| 238 | `ParkingFailSts` |  |  |  |  | 0 | 0 |  |
| 239 | `ParkingSts` |  |  |  |  | 0 | 0 |  |
| 240 | `ShiftLeverUnLockReq` |  |  |  |  | **0–1** | **0–1** | comes with the brake pedal while the lever is in P (DEVICE 27 Dec) |
| 241 | `RoboticTransmissionWarnings` |  |  |  |  | 0 | 0 |  |
| 242 | `RoboticTransmissionFailCodes` |  |  |  |  | 0 | 0 |  |
| 243 | `ESCIntervention` |  |  |  |  | 0 | 0 |  |
| 244 | `TC_ASR_ELDIntervention` |  |  |  |  | 0 | 0 |  |
| 245 | `ESCFailSts` |  |  |  |  | 0 | 0 |  |
| 246 | `TC_ASRFailSts` |  |  |  |  | 0 | 0 |  |
| 247 | `EBDFailSts` |  |  |  |  | 0 | 0 |  |
| 248 | `ABSFailSts` |  |  |  |  | 0 | 0 |  |
| 249 | `DSTFailSts` |  |  |  |  | 0 | 0 |  |
| 250 | `BSMButtonSts` |  |  |  |  | 0 | 0 |  |
| 251 | `RHRPulseCounterFailSts` |  |  |  |  | 0 | 0 |  |
| 252 | `LHRPulseCounterFailSts` |  |  |  |  | 0 | 0 |  |
| 253 | `HillHolderFailSts` |  |  |  |  | 0 | 0 |  |
| 254 | `CMMIntervention` |  |  |  |  | 0 | 0 |  |
| 255 | `ElectricSteeringFailSts` |  |  |  |  | 0 | 0 |  |
| 256 | `CNGGasolineMode` |  |  |  |  | 0 | 0 |  |
| 257 | `GPLGasolineMode` | yes |  |  |  | 0 | 0 |  |
| 258 | `CruiseControlLampSts` |  |  |  |  | **0–1** | 0 | cruise control: 1 switched on (DEVICE 27 Dec) |
| 259 | `FuelWaterPresentFailSts` |  |  |  |  | 0 | 0 |  |
| 260 | `GlowPlugFailSts` |  |  |  |  | **0–1** | 0 | 1 for some seconds after key on, together with message 394 / 519; the instrument panel says "Far controllare candelette" (OWNER 27 Dec) |
| 261 | `GlowPlugLampSts` |  |  |  |  | 0 | 0 |  |
| 262 | `FuelWaterPresentSts` |  |  |  |  | 0 | 0 |  |
| 263 | `OilPressureFailSts` |  |  |  |  | 0 | 0 |  |
| 264 | `OilPressureSts` |  |  |  |  | 1 | 0 | oil pressure lamp: 1 engine off, 0 running (DEVICE, drive of 27 Dec) |
| 265 | `EngineWaterTempWarningLightSts` |  |  |  |  | 0 | 0 |  |
| 266 | `FpsActuated` |  |  |  |  | 0 | 0 |  |
| 267 | `EngineWaterTempFailSts` |  |  |  |  | 0 | 0 |  |
| 268 | `EMSFailSts` |  |  |  |  | 2 | 0 |  |
| 269 | `CompressorSts` | yes |  |  |  | 2 | **2–3** | 3 compressor on, 2 off |
| 270 | `EngineWaterTemp` |  | 76 | **72–78** | **68–111** | 44 | **46–113** | raw - 40 °C (another project; rises plausibly while driving) |
| 271 | `EngineSpeed` | yes | 0 | **26–64** | **24–82** | 0 | **27–106** | 32 rpm |
| 272 | `OilLifeSts` | yes |  |  |  | 0 | 0 |  |
| 273 | `ReverseGearSts` |  |  |  |  | **0–1** | **0–1** | 1 in R (DEVICE 27 Dec) |
| 274 | `EngineSpeedValidData` | yes | 0 | 0 | 0 | 0 | 0 |  |
| 275 | `FuelConsumptionValidData` | yes |  |  |  | 0 | 0 |  |
| 276 | `DPFSts` | yes |  |  |  | 0 | 0 |  |
| 277 | `CMMActivitySts` |  |  |  |  | 0 | 0 |  |
| 278 | `CMMTemporaryFailSts` |  |  |  |  | 0 | 0 |  |
| 279 | `CMMFailSts` |  |  |  |  | 0 | 0 |  |
| 280 | `EngineTorque` |  | 0 | **0–75** | **0–178** | 0 | **0–205** | 1.6 Nm a step, INFERRED, about 10 % either way; the engine's own friction is in it: 47 cold, 30 warm without load (docs/65 §2.11) |
| 281 | `RHRWheelSpeedValidData` |  |  |  |  | 0 | 0 |  |
| 282 | `LHRWheelSpeedValidData` |  |  |  |  | 0 | 0 |  |
| 283 | `RHFWheelSpeedValidData` |  |  |  |  | 0 | 0 |  |
| 284 | `LHFWheelSpeedValidData` |  |  |  |  | 0 | 0 |  |
| 285 | `BrakePedalSts` |  |  |  |  | 0 | 0 | did not move with the brake pedal: not sent |
| 286 | `LowBeamSts` |  |  |  |  | **0–1** | 1 | low beam: 1 on (DEVICE 27 Dec) |
| 287 | `HighBeamSts` |  |  |  |  | **0–1** | 0 | high beam: 1 on (DEVICE 27 Dec) |
| 288 | `LHParkingLightSts` |  |  |  |  | **0–1** | 1 | 1 together with the low beam; parking lights alone not seen (DEVICE 27 Dec) |
| 289 | `RHParkingLightSts` |  |  |  |  | 0 | 0 | stayed 0 with the lights on: not sent |
| 290 | `HeatedMirrorSts` |  |  |  |  | 0 | 0 |  |
| 291 | `RHeatedWindowSts` |  |  |  |  | 0 | 1 | heated rear window: 1 on? (whole drive of 27 Dec) |
| 292 | `RHTurnSignalSts` |  |  |  |  | **0–1** | **0–1** | right indicator: every blink; with 293 the hazard lights (DEVICE 27 Dec) |
| 293 | `LHTurnSignalSts` |  |  |  |  | **0–1** | **0–1** | left indicator: every blink; with 292 the hazard lights (DEVICE 27 Dec) |
| 294 | `FHeatedWindowSts` |  |  |  |  | 0 | 0 |  |
| 295 | `StopLightFault` |  |  |  |  | 0 | 0 |  |
| 296 | `LHTurnLightFault` |  |  |  |  | 0 | 0 |  |
| 297 | `RHTurnLightFault` |  |  |  |  | 0 | 0 |  |
| 298 | `ReverseGearLightFault` |  |  |  |  | 0 | 0 |  |
| 299 | `DRLFault` |  |  |  |  | 0 | 0 |  |
| 300 | `PlateLightFault` |  |  |  |  | 0 | 0 |  |
| 301 | `ParkingLightFault` |  |  |  |  | 0 | 0 |  |
| 305 | `KeyOnCounter` |  |  |  |  | withheld | withheld |  |
| 306 | `LanguageSelection2` |  |  |  |  | 0 | 0 |  |
| 307 | `PartialOdometerB` |  |  |  |  | withheld | withheld |  |
| 308 | `PartialOdometerA` |  |  |  |  | withheld | withheld |  |
| 309 | `TotalOdometer_1` |  |  |  |  | withheld | withheld |  |
| 310 | `AutonomyDistance_1` |  |  |  |  | 0 | 0 |  |
| 311 | `TotalOdometer` | yes |  |  |  | withheld | withheld |  |
| 312 | `AutonomyDistance` | yes | 831 | **831–836** | **792–831** | 780 | **738–786** | km |
| 313 | `AverageFuelConsumptionBPlus_1` |  |  |  |  | 0 | 0 |  |
| 314 | `AverageSpeedBPlus_1` |  |  |  |  | 0 | 0 |  |
| 315 | `TravelingTimeBPlus_Hour_1` |  |  |  |  | 0 | 0 |  |
| 316 | `TravelingTimeBPlus_Minute_1` |  |  |  |  | 0 | 0 |  |
| 317 | `PartialOdometerBPlus_1` |  |  |  |  | withheld | withheld |  |
| 318 | `AverageFuelConsumptionBPlus` |  |  |  |  | withheld | withheld |  |
| 319 | `AverageSpeedBPlus` |  |  |  |  | withheld | withheld |  |
| 320 | `TravelingTimeBPlus_Hour` |  |  |  |  | withheld | withheld |  |
| 321 | `TravelingTimeBPlus_Minute` |  |  |  |  | withheld | withheld |  |
| 322 | `PartialOdometerBPlus` |  |  |  |  | withheld | withheld |  |
| 323 | `AverageFuelConsumptionAPlus_1` |  |  |  |  | 0 | 0 |  |
| 324 | `AverageSpeedAPlus_1` |  |  |  |  | 0 | 0 |  |
| 325 | `TravelingTimeAPlus_Hour_1` |  |  |  |  | 0 | 0 |  |
| 326 | `TravelingTimeAPlus_Minute_1` |  |  |  |  | 0 | 0 |  |
| 327 | `PartialOdometerAPlus_1` |  |  |  |  | withheld | withheld |  |
| 328 | `AverageFuelConsumptionAPlus` | yes |  |  |  | withheld | withheld | trip computer, trip A: 0.1 km/l a step |
| 329 | `AverageSpeedAPlus` | yes |  |  |  | withheld | withheld | trip computer, trip A |
| 330 | `TravelingTimeAPlus_Hour` |  |  |  |  | withheld | withheld | trip computer, trip A |
| 331 | `TravelingTimeAPlus_Minute` |  |  |  |  | withheld | withheld | trip computer, trip A |
| 332 | `PartialOdometerAPlus` | yes |  |  |  | withheld | withheld | trip computer, trip A: 0.1 km a step; 0 after its reset |
| 333 | `DistanceToService` | yes |  |  |  | withheld | withheld | km to the service: goes down with every km of 311 (DEVICE, drive of 27 Dec) |
| 334 | `DaysToService` |  |  |  |  | withheld | withheld | days to the service: one less after the car's midnight (DEVICE, drive of 27 Dec) |
| 336 | `VehicleSpeedSetIPC` |  |  |  |  | 511 | 511 |  |
| 337 | `LwsAngle` |  | 0 | 0 | 0 | 0 | 0 | 0 in every recording |
| 338 | `LongAcceleration` |  | **2048–2051** | **2048–2052** | **1808–2172** | **2043–2052** | **1929–2165** | 0.02 m/s² around 2048, measured (docs/65 §2.9) |
| 339 | `LatAcceleration` |  | **2044–2048** | **2044–2048** | **1833–2303** | **2034–2052** | **1877–2249** | 0.02 m/s² around 2048, left turn positive, measured |
| 340 | `YawRate` |  | **2046–2050** | **2046–2050** | **1560–2584** | **2045–2051** | **1709–2328** | 0.00145 rad/s around 2048, left turn positive, measured |
| 341 | `VehicleSpeed` | yes | 0 | 0 | **0–1315** | 0 | **0–1788** | 0.06353 km/h, so that speed times time is the trip computer's distance; the factory's table says 0.0625, which is 1.65 % less (docs/65 §2.13) |
| 342 | `ColdStartLampIndication` |  |  |  |  | 0 | 0 |  |
| 343 | `LHRPulseCounter` |  |  |  |  | 0 | **0–8181** |  |
| 344 | `RHRPulseCounter` |  |  |  |  | 0 | **0–8155** |  |
| 345 | `FuelConsumption` | yes | 0 | **0–2800** | **0–8354** | 0 | **0–11009** | 0.0022 a step; l/h fits: within 1.5 % of the trip computer (drive of 27 Dec, docs/65 §2.13) |
| 346 | `RHRWheelSpeed` |  | 0 | 0 | **0–1316** | 0 | **0–1770** | as 341 |
| 347 | `LHRWheelSpeed` |  | 0 | 0 | **0–1316** | 0 | **0–1783** | as 341 |
| 348 | `RHFWheelSpeed` |  | 0 | 0 | **0–1314** | 0 | **0–1785** | as 341 |
| 349 | `LHFWheelSpeed` |  | 0 | 0 | **0–1316** | 0 | **0–1789** | as 341 |
| 350 | `LanguageSelection` |  |  |  |  | 0 | 0 |  |
| 351 | `DistanceToServiceValidData_1` |  |  |  |  | 0 | 0 |  |
| 352 | `DaysToServiceValidData_1` |  |  |  |  | 0 | 0 |  |
| 353 | `DayOfTheWeek` |  |  |  |  | **0–1** | **0–7** |  |
| 354 | `SendingNumber` |  |  |  |  | 1 | 1 |  |
| 355 | `IconShown` |  |  |  |  | **0–1** | 0 |  |
| 356 | `TellTaleShown` |  |  |  |  | **0–1** | 0 |  |
| 357 | `FailActive` |  |  |  |  | **0–1** | 0 |  |
| 358 | `TextMessageShown` |  |  |  |  | **0–1** | 0 |  |
| 359 | `TPMActivitySts_1` |  |  |  |  | 0 | 0 |  |
| 360 | `TyrePositionSts_1` |  |  |  |  | **0–3** | **0–3** |  |
| 361 | `BrakePadWearSts` |  |  |  |  | 0 | 0 |  |
| 362 | `BrakePedalSwitchNOStsB` |  |  |  |  | 0 | 0 | did not move with the brake pedal: not sent |
| 363 | `CNGGasolineModeB` |  |  |  |  | 0 | 0 |  |
| 364 | `DistanceToService_1` |  |  |  |  | 0 | 0 |  |
| 365 | `DaysToService_1` |  |  |  |  | 0 | 0 |  |
| 366 | `IconCode` |  |  |  |  | **385–394** | 388 | messages of the instrument panel, one after the other: 366 / 369 = 388 / 258 (also with the key out), 385 / 518 (key on), 394 / 519 (glow plugs, with 260) |
| 367 | `TellTaleCode` |  |  |  |  | **385–394** | 388 | the same number as 366 |
| 368 | `TellTaleColor` |  |  |  |  | **2–3** | 3 | colour of the message: 3 with 388, 2 with 385 and 394 |
| 369 | `TextMessageCode` |  |  |  |  | **258–519** | 258 | messages of the instrument panel, one after the other: 366 / 369 = 388 / 258 (also with the key out), 385 / 518 (key on), 394 / 519 (glow plugs, with 260) |
<!-- end of table -->
