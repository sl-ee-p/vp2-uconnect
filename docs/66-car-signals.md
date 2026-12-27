# 66 — Every signal the car sends: what is known, and how the rest will be found out

*Owner, 2026-12-27: **all the data the car sends is to be documented**, whether anything is ever done with it or not. This is the place for it.*

**State:** all 358 signals have been read on the car with the engine off (S1, 2026-12-27), 30 of them also with the engine running and on a 10-minute drive (2026-12-26). Next: S2, all of them on a drive (§2).

## 1. What the list is

- The factory's library knows 358 receive signals of the Giulietta's network by name (`VecAccRxNetClassBSignalId`, STATIC; `tools/car_signals_classb.txt`). It was made for several cars, so **a name does not mean that this car sends it.**
- **A signal that is not sent reads 0 and "ok"** (DEVICE, docs/65 §2.7). Only a value that is not 0, or that changes, proves a signal. One that stays 0 while its subject is operated (a door opened) counts as not sent.
- "Listed": marked as present for the Giulietta (`A940`) in the factory's `ecoDriveDataMap.xml`.
- Not in the list at all: oil temperature, oil level, exhaust and intake air temperature.
- Reading only, as before: `InitCanNetwork`, `GetActualCANNetworkID`, `GetDirectCanSigValueBySigId` (docs/65 §2.2).

## 2. The full scan (S1 done 2026-12-27, S2 next)

`ALL=$(tools/car_signals.py list all)`; the numbers need no new call, only more of the proven one. Each run needs the owner in the car.

| Run | Command | What the owner does |
|---|---|---|
| ~~**S1**~~ parked, key on, **engine off** (the owner does not let it run while parked) | `tools/vp2shot.py car net read:$ALL rec:240:500:$ALL`, three times | **done 2026-12-27.** Round 1: brake, handbrake, lever P R N D manual P, Start&Stop off and on, cruise control, trip button. Round 2: four doors, boot, bonnet. Round 3: seat belt, lights, indicators, hazard lights, wipers. About 2 min of key on each; each action 5 s on, 5 s off, always in the order of the list |
| **S2** a drive, 10 min | `tools/record_drive.sh check`, `start`, `finish` (prepared and rehearsed with the key out, 2026-12-27) | the list below |
| **S3** evaluation | `tools/car_signals.py doc "engine on=DIR" "drive 26 Dec=DIR" "S1=DIR" "S2=DIR"` | off-car: the table below, then the meaning of each signal that moved, by the time of each action |

**S2, step by step** (the owner does not idle the engine, so everything is ready before it starts):

1. Key on, so that the unit is on; the key may go out again. Spare phone plugged in, in the Wi-Fi. `record_drive.sh check` (200 s). Meanwhile: trip computer to zero, DNA as wanted.
2. Engine on (the unit does not restart from it: both apps ran through the start of 26 December, INFERRED from their logs), then `record_drive.sh start`. The unit jumps to its Media screen, opens MEDIA and DRIVE by itself; about 25 s after the start it records.
3. Drive with DRIVE on the screen: once in reverse near something until it beeps; cruise control with a set speed; where it is allowed one 0-100 and one full pull in third gear (manual mode); then MEDIA with music for the song change. Not the unit's on/off knob, not the plug of the phone.
4. Back in the Wi-Fi: trip computer's km and l/100 km. `record_drive.sh finish`; it refuses while the recording may still run.

**What S1 showed (DEVICE):**

- One row of all 358 takes at most 0.33 s; twice a second works, no reset, power steady.
- Operated and seen: brake, handbrake, lever, reverse, Start&Stop, cruise control, four doors, boot, driver's belt, low and high beam, indicators. The meanings are in the table.
- **Operated and not seen, so not sent as far as known:** bonnet (196), wipers, trip button.
- **P and N read the same in 233 (15);** only 234 tells them apart. DRIVE 0.9.0 took 233 for its turbo pop-up, 0.9.1 takes 234: [70](70-dna-popups.md) §6.
- **Messages of the instrument panel come through as numbers** (366, 369). The owner reads two there: service due soon, and "Far controllare candelette". 394 / 519 belongs to the glow plugs (it comes and goes with 260); which of 385 / 518 and 388 / 258 is the service is UNKNOWN.
- **260 is 1 only for some seconds after key on** (gone 5 and 18 s after the start of the recording) although the fault stays: whoever shows it has to remember it. In round 1 it was missed.
- Not seen yet: the parking sensors' tones (nothing beeped, box half a metre behind the car, engine off), everything that needs the engine.

S1's column in the table holds the rows with the key on only (`~/research/vp2/readback/20261227-S1-key-on`). Mileage, date and time are kept out of the public table ("withheld"); the recordings stay in `~/research/vp2/readback`.

## 3. The signals

Raw values, lowest–highest; **bold** = it changed. Empty = not read yet.

<!-- table: car_signals.py doc -->
| No. | Signal | Listed | engine off 26 Dec | engine on, parked | drive 26 Dec | S1, key on, engine off | Meaning, scale |
|---|---|---|---|---|---|---|---|
| 0 | `ConsumptionUnit` | yes |  |  |  | 0 |  |
| 1 | `TemperatureUnit` |  |  |  |  | 0 |  |
| 2 | `DistanceUnit` | yes |  |  |  | 0 |  |
| 3 | `HourMode` |  |  |  |  | 0 |  |
| 5 | `SpeedLockDoorEnable` |  |  |  |  | 1 |  |
| 9 | `ExternalLightSensorLevel` |  |  |  |  | 1 |  |
| 10 | `Trip_B_Enable` |  |  |  |  | 1 |  |
| 11 | `ETMSetupACKCntrl` |  |  |  |  | 0 |  |
| 12 | `RainSensorLevel` |  |  |  |  | 0 |  |
| 13 | `DRLEnable` |  |  |  |  | 0 |  |
| 14 | `GreetingLightsEnable` |  |  |  |  | 0 |  |
| 15 | `HHDisablingCommandSts` |  |  |  |  | 0 |  |
| 16 | `CorneringEnable` |  |  |  |  | 0 |  |
| 18 | `AutoHighBeamEnable` |  |  |  |  | 0 |  |
| 19 | `AFSEnable` |  |  |  |  | 1 |  |
| 20 | `CMMDisablingRequestSts` |  |  |  |  | 0 |  |
| 21 | `PsngrBagRequestSts` |  |  |  |  | 0 |  |
| 22 | `Hour2` |  |  |  |  | withheld |  |
| 23 | `Hour1` |  |  |  |  | withheld |  |
| 24 | `Minute2` |  |  |  |  | withheld |  |
| 25 | `Minute1` |  |  |  |  | withheld |  |
| 26 | `Day2` |  |  |  |  | withheld |  |
| 27 | `Day1` |  |  |  |  | withheld |  |
| 28 | `Month2` |  |  |  |  | withheld |  |
| 29 | `Month1` |  |  |  |  | withheld |  |
| 30 | `Year2` |  |  |  |  | withheld |  |
| 31 | `Year1` |  |  |  |  | withheld |  |
| 32 | `Year4` |  |  |  |  | withheld |  |
| 33 | `Year3` |  |  |  |  | withheld |  |
| 34 | `AverageFuelConsumptionB_Digit2` |  |  |  |  | 0 |  |
| 35 | `AverageFuelConsumptionB_Digit1` |  |  |  |  | 0 |  |
| 36 | `AverageSpeedBValidData` |  |  |  |  | 0 |  |
| 37 | `AverageFuelConsumptionBValidData` |  |  |  |  | 0 |  |
| 38 | `AverageFuelConsumptionB_Digit3` |  |  |  |  | 0 |  |
| 39 | `AverageSpeedB` |  |  |  |  | 0 |  |
| 40 | `TravelingTimeB_Hour2` |  |  |  |  | 0 |  |
| 41 | `TravelingTimeB_Hour1` |  |  |  |  | 0 |  |
| 42 | `TravelingTimeB_Minute2` |  |  |  |  | 0 |  |
| 43 | `TravelingTimeB_Minute1` |  |  |  |  | 0 |  |
| 44 | `PartialOdometerBValidData` |  |  |  |  | 0 |  |
| 45 | `ResetTripB_ACK` |  |  |  |  | 0 |  |
| 46 | `AverageFuelConsumptionA_Digit2` |  |  |  |  | 0 |  |
| 47 | `AverageFuelConsumptionA_Digit1` |  |  |  |  | 0 |  |
| 48 | `AverageSpeedAValidData` |  |  |  |  | 0 |  |
| 49 | `AverageFuelConsumptionAValidData` |  |  |  |  | 0 |  |
| 50 | `AverageFuelConsumptionA_Digit3` |  |  |  |  | 0 |  |
| 51 | `AverageSpeedA` |  |  |  |  | 0 |  |
| 52 | `TravelingTimeA_Hour2` |  |  |  |  | 0 |  |
| 53 | `TravelingTimeA_Hour1` |  |  |  |  | 0 |  |
| 54 | `TravelingTimeA_Minute2` |  |  |  |  | 0 |  |
| 55 | `TravelingTimeA_Minute1` |  |  |  |  | 0 |  |
| 56 | `PartialOdometerAValidData` |  |  |  |  | 0 |  |
| 57 | `ResetTripAACK` |  |  |  |  | 0 |  |
| 58 | `IstantaneusFuelConsumption2_1` |  |  |  |  | 0 |  |
| 59 | `IstantaneusFuelConsumption1_1` |  |  |  |  | 0 |  |
| 60 | `IstantaneusFuelConsumption3_1` |  |  |  |  | 0 |  |
| 61 | `AutonomyDistanceValidData_1` |  |  |  |  | 0 |  |
| 62 | `IPC_FuelMode_Xr_Trip_A_B` |  |  |  |  | 0 |  |
| 63 | `IstantFuelConsumptionValidData_1` |  |  |  |  | 0 |  |
| 64 | `IstantaneusFuelConsumption2` |  |  |  |  | 5 |  |
| 65 | `IstantaneusFuelConsumption1` |  |  |  |  | 0 |  |
| 66 | `IstantaneusFuelConsumption3` |  |  |  |  | 5 |  |
| 67 | `AutonomyDistanceValidData` | yes |  |  |  | 0 |  |
| 68 | `IstantFuelConsumptionValidData` |  |  |  |  | 1 |  |
| 69 | `AverageFuelConsBPlusValidData_1` |  |  |  |  | 0 |  |
| 70 | `AverageSpeedBPlusValidData_1` |  |  |  |  | 0 |  |
| 71 | `ResetTripBPlusACK_1` |  |  |  |  | 0 |  |
| 72 | `IPC_FuelMode_Xr_Trip_B` |  |  |  |  | 0 |  |
| 73 | `PartialOdometerBPlusValidData_1` |  |  |  |  | 0 |  |
| 74 | `AverageFuelConsBPlusValidData` |  |  |  |  | 0 |  |
| 75 | `AverageSpeedBPlusValidData` |  |  |  |  | 0 |  |
| 76 | `ResetTripBPlusACK` |  |  |  |  | 0 |  |
| 77 | `PartialOdometerBPlusValidData` |  |  |  |  | 0 |  |
| 78 | `AverageFuelConsAPlusValidData_1` |  |  |  |  | 0 |  |
| 79 | `AverageSpeedAPlusValidData_1` |  |  |  |  | 0 |  |
| 80 | `ResetTripAPlusACK_1` |  |  |  |  | 0 |  |
| 81 | `IPC_FuelMode_Xr_Trip_A` |  |  |  |  | 0 |  |
| 82 | `PartialOdometerAPlusValidData_1` |  |  |  |  | 0 |  |
| 83 | `AverageFuelConsAPlusValidData` | yes |  |  |  | 0 |  |
| 84 | `AverageSpeedAPlusValidData` | yes |  |  |  | 0 |  |
| 85 | `ResetTripAPlusACK` |  |  |  |  | 0 |  |
| 86 | `PartialOdometerAPlusValidData` | yes |  |  |  | 0 |  |
| 87 | `DaysToServiceValidData` |  |  |  |  | 0 |  |
| 88 | `DistanceToServiceValidData` | yes |  |  |  | 0 |  |
| 90 | `SpeedLimitActivationIPC` |  |  |  |  | 0 |  |
| 93 | `CSFailSts` |  |  |  |  | 0 |  |
| 94 | `CCSLValidData` |  |  |  |  | 0 |  |
| 95 | `CCSLResumeSts` |  |  |  |  | 0 |  |
| 96 | `CCSLSetDownSts` |  |  |  |  | 0 |  |
| 97 | `CCSLSetUpSts` |  |  |  |  | 0 |  |
| 98 | `CCSLActivation` |  |  |  |  | 0 |  |
| 99 | `ExternalTemperature` | yes | 145 | **144–146** | **140–151** | 151 | 0.5 °C, offset -40; this car's sensor is faulty (owner) |
| 100 | `BatteryVoltageLevel` |  | **75–76** | **85–87** | **83–88** | **71–73** | 0.16 V a step (another project; 12.0 V engine off, 14.1 V running fits) |
| 101 | `ExternalTemperatureFailSts` | yes |  |  |  | 0 |  |
| 102 | `CurrentFailStsIBS` |  |  |  |  | 0 |  |
| 103 | `BatteryChargeSts` |  |  |  |  | 2 |  |
| 104 | `ACPressure` |  |  |  |  | 0 |  |
| 105 | `AtmosphericPressure` |  | 198 | 198 | 198 | 192 | 5 mbar a step fits (990 mbar) |
| 106 | `TyreInflationState` |  |  |  |  | 0 |  |
| 107 | `TPMActivitySts` |  |  |  |  | 0 |  |
| 108 | `TyrePositionSts` |  |  |  |  | 0 |  |
| 109 | `TyrePressureSystemFailSts` | yes |  |  |  | 0 |  |
| 110 | `TyrePressureSysProgrammedSts` |  |  |  |  | 0 |  |
| 111 | `PressureUnfitForSpeed` |  |  |  |  | 0 |  |
| 112 | `SensorFailSts` |  |  |  |  | 0 |  |
| 113 | `TyrePressureValue` |  |  |  |  | 0 |  |
| 114 | `RHRNSPBuzzerReqSts` |  |  |  |  | 0 | parking sensors by its name (NSP); the car has them (owner) |
| 115 | `LHRNSPBuzzerReqSts` |  |  |  |  | 0 | parking sensors by its name (NSP); the car has them (owner) |
| 116 | `NSPFailSts` |  |  |  |  | 0 | parking sensors by its name (NSP); the car has them (owner) |
| 117 | `NSPControlSts` |  |  |  |  | **0–3** | parking sensors: 3 at rest, 0 in R (DEVICE 27 Dec); the four of the tones not seen yet, nothing beeped |
| 118 | `LHRPulsePeriodTimeSts` |  |  |  |  | 15 | parking sensors by its name: pause between two tones? |
| 119 | `RHRPulsePeriodTimeSts` |  |  |  |  | 15 | parking sensors by its name: pause between two tones? |
| 120 | `ABSLamp_FailSts` |  |  |  |  | 0 |  |
| 121 | `NQSType` |  |  |  |  | 0 |  |
| 122 | `InternalLightLevel` |  |  |  |  | 7 |  |
| 123 | `SeatBeltLamp_FailSts` |  |  |  |  | 0 |  |
| 124 | `PsngrBagLamp_FailSts` |  |  |  |  | 0 |  |
| 125 | `ClusterLightSts` |  |  |  |  | 1 |  |
| 126 | `IceRiskIndication` |  |  |  |  | 0 |  |
| 127 | `PowerModeSts` |  |  |  |  | 0 |  |
| 128 | `BatteryLampSts` |  |  |  |  | 1 | 1 key on, engine off; 0 key out |
| 129 | `NightAndDaySensorFailSts` |  |  |  |  | 0 |  |
| 130 | `DriveStyleSts` | yes | 0 | 0 | 0 | 2 | DNA: 0 Natural, 2 Dynamic, 3 All Weather (docs/67); follows the switch (DEVICE 27 Dec) |
| 131 | `StopStartActivationSts` |  |  |  |  | **0–1** | Start&Stop: 1 on, 0 switched off with its button (DEVICE 27 Dec) |
| 132 | `StopStartVisualizationCode` |  |  |  |  | 0 |  |
| 133 | `Command_08` |  |  |  |  | 0 |  |
| 134 | `Command_07` |  |  |  |  | 0 |  |
| 135 | `Command_06` |  |  |  |  | 0 |  |
| 136 | `Command_05` |  |  |  |  | 0 |  |
| 137 | `Command_04` |  |  |  |  | 0 |  |
| 138 | `Command_03` |  |  |  |  | 0 |  |
| 139 | `Command_02` |  |  |  |  | 0 |  |
| 140 | `Command_01` |  |  |  |  | 0 |  |
| 141 | `Command_10` |  |  |  |  | 0 |  |
| 142 | `Command_09` |  |  |  |  | 0 |  |
| 143 | `ThrottlePosition` |  | 0 | 0 | 0 | 0 | 0 in every recording, pedal pressed too |
| 144 | `BrakePedalSwitchNOSts` |  |  |  |  | **0–1** | brake pedal: 1 pressed (DEVICE 27 Dec) |
| 145 | `BrakePedalSwitchNCSts` |  |  |  |  | 0 | did not move with the brake pedal: not sent |
| 146 | `CruiseControlSts` |  |  |  |  | 0 |  |
| 147 | `ABSActive` |  |  |  |  | 0 |  |
| 148 | `TyreInflationState_1` |  |  |  |  | 0 |  |
| 149 | `TyrePressureSystemFailSts_1` |  |  |  |  | 0 |  |
| 150 | `EngineSts` |  | 0 | 2 | 2 | 0 | 0 off, 2 running |
| 151 | `FpsFailSts` |  |  |  |  | 0 |  |
| 152 | `FpsCommand` |  |  |  |  | 0 |  |
| 153 | `PsngrBagSts` |  |  |  |  | 0 |  |
| 154 | `AirBagFailSts` |  |  |  |  | 0 |  |
| 155 | `SBR1RowDriverSeatConfigSts` |  |  |  |  | 1 |  |
| 156 | `SBR1RowCentralSeatConfigSts` |  |  |  |  | 0 |  |
| 157 | `SBR1RowPsngrSeatConfigSts` |  |  |  |  | 1 |  |
| 158 | `SBR2RowDriverSeatConfigSts` |  |  |  |  | 1 |  |
| 159 | `SBR2RowCentralSeatConfigSts` |  |  |  |  | 1 |  |
| 160 | `SBR2RowPsngrSeatConfigSts` |  |  |  |  | 1 |  |
| 161 | `SBR3RowDriverSeatConfigSts` |  |  |  |  | 0 |  |
| 162 | `SBR3RowPsngrSeatConfigSts` |  |  |  |  | 0 |  |
| 163 | `SBR1RowDriverSeatSts` |  |  |  |  | **0–1** | driver's seat belt: 1 open, 0 fastened (DEVICE 27 Dec) |
| 164 | `SBR1RowCentralSeatSts` |  |  |  |  | 0 |  |
| 165 | `SBR1RowPsngrSeatSts` |  |  |  |  | 0 |  |
| 166 | `SBR2RowDriverSeatSts` |  |  |  |  | 1 |  |
| 167 | `SBR2RowCentralSeatSts` |  |  |  |  | 1 |  |
| 168 | `SBR2RowPsngrSeatSts` |  |  |  |  | 1 |  |
| 169 | `SBR3RowDriverSeatSts` |  |  |  |  | 0 |  |
| 170 | `SBR3RowPsngrSeatSts` |  |  |  |  | 0 |  |
| 171 | `CrashOutputFrontPtSts` |  |  |  |  | 0 |  |
| 172 | `CrashOutputFront1LevelSts` |  |  |  |  | 0 |  |
| 173 | `CrashOutputFront2LevelSts` |  |  |  |  | 0 |  |
| 174 | `CrashOutputPsngrSideSts` |  |  |  |  | 0 |  |
| 175 | `CrashOutputDriverSideSts` |  |  |  |  | 0 |  |
| 176 | `CrashOutputRearSts` |  |  |  |  | 0 |  |
| 177 | `CrashOutputRolloverSts` |  |  |  |  | 0 |  |
| 178 | `CrashOutputPedestrianSts` |  |  |  |  | 0 |  |
| 179 | `FpsConfirm` |  |  |  |  | 1 |  |
| 180 | `CompressorACReqSts` |  |  |  |  | 0 |  |
| 181 | `MaxDefrostSts` |  |  |  |  | 0 |  |
| 182 | `RHeatedWindowCntrl` |  |  |  |  | 0 |  |
| 183 | `FHeatedWindowCntrl` |  |  |  |  | 0 |  |
| 184 | `PTCFailSts` |  |  |  |  | 0 |  |
| 185 | `PTCSts` |  |  |  |  | 0 |  |
| 186 | `StopStartEnable` |  |  |  |  | 1 |  |
| 187 | `SysEOLSts` |  |  |  |  | 0 |  |
| 188 | `InternalLightSts` |  |  |  |  | **0–1** | 1 together with the low beam (DEVICE 27 Dec) |
| 189 | `HandBrakeSts` |  |  |  |  | **0–1** | handbrake: 1 on, 0 off (DEVICE 27 Dec) |
| 190 | `BrakeFluidLevelSts` | yes |  |  |  | 0 |  |
| 191 | `DriverDoorSts` |  |  |  |  | **0–1** | driver's door: 1 open (DEVICE 27 Dec) |
| 192 | `PsngrDoorSts` |  |  |  |  | **0–1** | front passenger's door: 1 open (DEVICE 27 Dec) |
| 193 | `LHRDoorSts` |  |  |  |  | **0–1** | rear left door: 1 open (DEVICE 27 Dec) |
| 194 | `RHRDoorSts` |  |  |  |  | **0–1** | rear right door: 1 open (DEVICE 27 Dec) |
| 195 | `RHatchSts` |  |  |  |  | **0–1** | boot: 1 open (DEVICE 27 Dec) |
| 196 | `BonnetSts` |  |  |  |  | 0 | stayed 0 with the bonnet open: not sent (DEVICE 27 Dec) |
| 197 | `WarningKeyInSts` |  |  |  |  | 0 |  |
| 198 | `RechargeSts` |  |  |  |  | 1 |  |
| 199 | `KeySts` |  | 4 | 4 | 4 | 4 | 1 key out, 4 key on |
| 200 | `FuelLevelFailSts` | yes |  |  |  | 0 |  |
| 201 | `LowFuelWarningSts` |  |  |  |  | 0 |  |
| 202 | `FuelLevel` | yes | 85 | **84–85** | **83–85** | 82 | probably % |
| 203 | `IMMOCodeWarningLightSts` |  |  |  |  | 11 |  |
| 204 | `FpsNotAvailable` |  |  |  |  | 0 |  |
| 205 | `CityModeSts` |  |  |  |  | 0 |  |
| 206 | `RainSensorFailSts` |  |  |  |  | 0 |  |
| 207 | `GasPedalPosition` |  | 0 | **0–164** | **0–123** | 0 | follows the pedal; full scale unknown |
| 208 | `GasPedalPositionValidData` |  | 0 | 0 | 0 | 0 |  |
| 209 | `AYSStat` |  | 0 | 0 | 0 | 0 |  |
| 210 | `AXSStat` |  | 0 | 0 | 0 | 0 |  |
| 211 | `YRSStat` |  | 0 | 0 | 0 | 0 |  |
| 212 | `VehicleSpeedFailSts` | yes |  |  |  | 0 |  |
| 213 | `TravelDistance` | yes |  |  |  | 156 |  |
| 214 | `BoostPressureIndication` |  | 0 | **0–13** | **0–144** | 0 | 0.01 bar a step, INFERRED (docs/65 §2.9) |
| 215 | `GearShiftIndication` |  |  |  |  | 0 |  |
| 216 | `SpeedLimitSts` |  |  |  |  | 0 |  |
| 217 | `AlternativeFuelFillingTank` | yes |  |  |  | 49 |  |
| 218 | `FuelModeDriverReqSts` |  |  |  |  | 0 |  |
| 219 | `StopStartFaultSts` |  |  |  |  | 0 |  |
| 220 | `StartRelayECMFeedbackFault` |  |  |  |  | 0 |  |
| 221 | `StartRelayBCMFeedbackFault` |  |  |  |  | 0 |  |
| 222 | `EngineStopStartSts` |  |  |  |  | 1 |  |
| 223 | `StopStartSts` |  |  |  |  | 0 |  |
| 224 | `ETCFailSts` |  |  |  |  | 0 |  |
| 225 | `SAMInfo` |  |  |  |  | 1 |  |
| 226 | `ChkFuelCap` |  |  |  |  | 0 |  |
| 227 | `HALF_LF_CHIME_RQSts` |  |  |  |  | 0 |  |
| 228 | `HALF_RF_CHIME_RQSts` |  |  |  |  | 0 |  |
| 229 | `HALF_CHIME_TYPESts` |  |  |  |  | 0 |  |
| 230 | `NumberOfGears` |  |  |  |  | 3 |  |
| 231 | `DriveModeSts` |  |  |  |  | 2 |  |
| 232 | `ShiftModeSts` | yes |  |  |  | **0–1** | TCT: 1 automatic, 0 manual mode (DEVICE 27 Dec) |
| 233 | `ActualGearForDisplay` |  | 15 | 15 | **1–14** | **1–15** | 1-6 forward gears, 14 R, 15 P and N alike (DEVICE 27 Dec); for P take 234 |
| 234 | `ShiftLeverPosition` |  |  |  |  | **0–4** | lever: 1 P, 2 R, 3 N, 4 D, 0 manual (DEVICE 27 Dec) |
| 235 | `TypeOfGearBox` |  |  |  |  | 3 |  |
| 236 | `BuzzerReqSts` |  |  |  |  | 0 |  |
| 237 | `GearIndicationSts` |  |  |  |  | 0 |  |
| 238 | `ParkingFailSts` |  |  |  |  | 0 |  |
| 239 | `ParkingSts` |  |  |  |  | 0 |  |
| 240 | `ShiftLeverUnLockReq` |  |  |  |  | **0–1** | comes with the brake pedal while the lever is in P (DEVICE 27 Dec) |
| 241 | `RoboticTransmissionWarnings` |  |  |  |  | 0 |  |
| 242 | `RoboticTransmissionFailCodes` |  |  |  |  | 0 |  |
| 243 | `ESCIntervention` |  |  |  |  | 0 |  |
| 244 | `TC_ASR_ELDIntervention` |  |  |  |  | 0 |  |
| 245 | `ESCFailSts` |  |  |  |  | 0 |  |
| 246 | `TC_ASRFailSts` |  |  |  |  | 0 |  |
| 247 | `EBDFailSts` |  |  |  |  | 0 |  |
| 248 | `ABSFailSts` |  |  |  |  | 0 |  |
| 249 | `DSTFailSts` |  |  |  |  | 0 |  |
| 250 | `BSMButtonSts` |  |  |  |  | 0 |  |
| 251 | `RHRPulseCounterFailSts` |  |  |  |  | 0 |  |
| 252 | `LHRPulseCounterFailSts` |  |  |  |  | 0 |  |
| 253 | `HillHolderFailSts` |  |  |  |  | 0 |  |
| 254 | `CMMIntervention` |  |  |  |  | 0 |  |
| 255 | `ElectricSteeringFailSts` |  |  |  |  | 0 |  |
| 256 | `CNGGasolineMode` |  |  |  |  | 0 |  |
| 257 | `GPLGasolineMode` | yes |  |  |  | 0 |  |
| 258 | `CruiseControlLampSts` |  |  |  |  | **0–1** | cruise control: 1 switched on (DEVICE 27 Dec) |
| 259 | `FuelWaterPresentFailSts` |  |  |  |  | 0 |  |
| 260 | `GlowPlugFailSts` |  |  |  |  | **0–1** | 1 for some seconds after key on, together with message 394 / 519; the instrument panel says "Far controllare candelette" (OWNER 27 Dec) |
| 261 | `GlowPlugLampSts` |  |  |  |  | 0 |  |
| 262 | `FuelWaterPresentSts` |  |  |  |  | 0 |  |
| 263 | `OilPressureFailSts` |  |  |  |  | 0 |  |
| 264 | `OilPressureSts` |  |  |  |  | 1 | 1 key on with the engine off, 0 key out |
| 265 | `EngineWaterTempWarningLightSts` |  |  |  |  | 0 |  |
| 266 | `FpsActuated` |  |  |  |  | 0 |  |
| 267 | `EngineWaterTempFailSts` |  |  |  |  | 0 |  |
| 268 | `EMSFailSts` |  |  |  |  | 2 |  |
| 269 | `CompressorSts` | yes |  |  |  | 2 |  |
| 270 | `EngineWaterTemp` |  | 76 | **72–78** | **68–111** | 44 | raw - 40 °C (another project; rises plausibly while driving) |
| 271 | `EngineSpeed` | yes | 0 | **26–64** | **24–82** | 0 | 32 rpm |
| 272 | `OilLifeSts` | yes |  |  |  | 0 |  |
| 273 | `ReverseGearSts` |  |  |  |  | **0–1** | 1 in R (DEVICE 27 Dec) |
| 274 | `EngineSpeedValidData` | yes | 0 | 0 | 0 | 0 |  |
| 275 | `FuelConsumptionValidData` | yes |  |  |  | 0 |  |
| 276 | `DPFSts` | yes |  |  |  | 0 |  |
| 277 | `CMMActivitySts` |  |  |  |  | 0 |  |
| 278 | `CMMTemporaryFailSts` |  |  |  |  | 0 |  |
| 279 | `CMMFailSts` |  |  |  |  | 0 |  |
| 280 | `EngineTorque` |  | 0 | **0–75** | **0–178** | 0 | 1.6 Nm a step, INFERRED, about 10 % either way; the engine's own friction is in it: 47 cold, 30 warm without load (docs/65 §2.11) |
| 281 | `RHRWheelSpeedValidData` |  |  |  |  | 0 |  |
| 282 | `LHRWheelSpeedValidData` |  |  |  |  | 0 |  |
| 283 | `RHFWheelSpeedValidData` |  |  |  |  | 0 |  |
| 284 | `LHFWheelSpeedValidData` |  |  |  |  | 0 |  |
| 285 | `BrakePedalSts` |  |  |  |  | 0 | did not move with the brake pedal: not sent |
| 286 | `LowBeamSts` |  |  |  |  | **0–1** | low beam: 1 on (DEVICE 27 Dec) |
| 287 | `HighBeamSts` |  |  |  |  | **0–1** | high beam: 1 on (DEVICE 27 Dec) |
| 288 | `LHParkingLightSts` |  |  |  |  | **0–1** | 1 together with the low beam; parking lights alone not seen (DEVICE 27 Dec) |
| 289 | `RHParkingLightSts` |  |  |  |  | 0 | stayed 0 with the lights on: not sent |
| 290 | `HeatedMirrorSts` |  |  |  |  | 0 |  |
| 291 | `RHeatedWindowSts` |  |  |  |  | 0 |  |
| 292 | `RHTurnSignalSts` |  |  |  |  | **0–1** | right indicator: every blink; with 293 the hazard lights (DEVICE 27 Dec) |
| 293 | `LHTurnSignalSts` |  |  |  |  | **0–1** | left indicator: every blink; with 292 the hazard lights (DEVICE 27 Dec) |
| 294 | `FHeatedWindowSts` |  |  |  |  | 0 |  |
| 295 | `StopLightFault` |  |  |  |  | 0 |  |
| 296 | `LHTurnLightFault` |  |  |  |  | 0 |  |
| 297 | `RHTurnLightFault` |  |  |  |  | 0 |  |
| 298 | `ReverseGearLightFault` |  |  |  |  | 0 |  |
| 299 | `DRLFault` |  |  |  |  | 0 |  |
| 300 | `PlateLightFault` |  |  |  |  | 0 |  |
| 301 | `ParkingLightFault` |  |  |  |  | 0 |  |
| 305 | `KeyOnCounter` |  |  |  |  | withheld |  |
| 306 | `LanguageSelection2` |  |  |  |  | 0 |  |
| 307 | `PartialOdometerB` |  |  |  |  | withheld |  |
| 308 | `PartialOdometerA` |  |  |  |  | withheld |  |
| 309 | `TotalOdometer_1` |  |  |  |  | withheld |  |
| 310 | `AutonomyDistance_1` |  |  |  |  | 0 |  |
| 311 | `TotalOdometer` | yes |  |  |  | withheld |  |
| 312 | `AutonomyDistance` | yes | 831 | **831–836** | **792–831** | 780 | km |
| 313 | `AverageFuelConsumptionBPlus_1` |  |  |  |  | 0 |  |
| 314 | `AverageSpeedBPlus_1` |  |  |  |  | 0 |  |
| 315 | `TravelingTimeBPlus_Hour_1` |  |  |  |  | 0 |  |
| 316 | `TravelingTimeBPlus_Minute_1` |  |  |  |  | 0 |  |
| 317 | `PartialOdometerBPlus_1` |  |  |  |  | withheld |  |
| 318 | `AverageFuelConsumptionBPlus` |  |  |  |  | withheld |  |
| 319 | `AverageSpeedBPlus` |  |  |  |  | withheld |  |
| 320 | `TravelingTimeBPlus_Hour` |  |  |  |  | withheld |  |
| 321 | `TravelingTimeBPlus_Minute` |  |  |  |  | withheld |  |
| 322 | `PartialOdometerBPlus` |  |  |  |  | withheld |  |
| 323 | `AverageFuelConsumptionAPlus_1` |  |  |  |  | 0 |  |
| 324 | `AverageSpeedAPlus_1` |  |  |  |  | 0 |  |
| 325 | `TravelingTimeAPlus_Hour_1` |  |  |  |  | 0 |  |
| 326 | `TravelingTimeAPlus_Minute_1` |  |  |  |  | 0 |  |
| 327 | `PartialOdometerAPlus_1` |  |  |  |  | withheld |  |
| 328 | `AverageFuelConsumptionAPlus` | yes |  |  |  | withheld |  |
| 329 | `AverageSpeedAPlus` | yes |  |  |  | withheld |  |
| 330 | `TravelingTimeAPlus_Hour` |  |  |  |  | withheld |  |
| 331 | `TravelingTimeAPlus_Minute` |  |  |  |  | withheld |  |
| 332 | `PartialOdometerAPlus` | yes |  |  |  | withheld |  |
| 333 | `DistanceToService` | yes |  |  |  | withheld | live, plausible as km; to be compared with the instrument panel |
| 334 | `DaysToService` |  |  |  |  | withheld | live, plausible as days; the panel says the service is due soon (OWNER 27 Dec) |
| 336 | `VehicleSpeedSetIPC` |  |  |  |  | 511 |  |
| 337 | `LwsAngle` |  | 0 | 0 | 0 | 0 | 0 in every recording |
| 338 | `LongAcceleration` |  | **2048–2051** | **2048–2052** | **1808–2172** | **2043–2052** | 0.02 m/s² around 2048, measured (docs/65 §2.9) |
| 339 | `LatAcceleration` |  | **2044–2048** | **2044–2048** | **1833–2303** | **2034–2052** | 0.02 m/s² around 2048, left turn positive, measured |
| 340 | `YawRate` |  | **2046–2050** | **2046–2050** | **1560–2584** | **2045–2051** | 0.00145 rad/s around 2048, left turn positive, measured |
| 341 | `VehicleSpeed` | yes | 0 | 0 | **0–1315** | 0 | 0.0625 km/h |
| 342 | `ColdStartLampIndication` |  |  |  |  | 0 |  |
| 343 | `LHRPulseCounter` |  |  |  |  | 0 |  |
| 344 | `RHRPulseCounter` |  |  |  |  | 0 |  |
| 345 | `FuelConsumption` | yes | 0 | **0–2800** | **0–8354** | 0 | 0.0022 a step; l/h fits (7.2 l/100 km on the drive) |
| 346 | `RHRWheelSpeed` |  | 0 | 0 | **0–1316** | 0 | 0.0625 km/h |
| 347 | `LHRWheelSpeed` |  | 0 | 0 | **0–1316** | 0 | 0.0625 km/h |
| 348 | `RHFWheelSpeed` |  | 0 | 0 | **0–1314** | 0 | 0.0625 km/h |
| 349 | `LHFWheelSpeed` |  | 0 | 0 | **0–1316** | 0 | 0.0625 km/h |
| 350 | `LanguageSelection` |  |  |  |  | 0 |  |
| 351 | `DistanceToServiceValidData_1` |  |  |  |  | 0 |  |
| 352 | `DaysToServiceValidData_1` |  |  |  |  | 0 |  |
| 353 | `DayOfTheWeek` |  |  |  |  | **0–1** |  |
| 354 | `SendingNumber` |  |  |  |  | 1 |  |
| 355 | `IconShown` |  |  |  |  | **0–1** |  |
| 356 | `TellTaleShown` |  |  |  |  | **0–1** |  |
| 357 | `FailActive` |  |  |  |  | **0–1** |  |
| 358 | `TextMessageShown` |  |  |  |  | **0–1** |  |
| 359 | `TPMActivitySts_1` |  |  |  |  | 0 |  |
| 360 | `TyrePositionSts_1` |  |  |  |  | **0–3** |  |
| 361 | `BrakePadWearSts` |  |  |  |  | 0 |  |
| 362 | `BrakePedalSwitchNOStsB` |  |  |  |  | 0 | did not move with the brake pedal: not sent |
| 363 | `CNGGasolineModeB` |  |  |  |  | 0 |  |
| 364 | `DistanceToService_1` |  |  |  |  | 0 |  |
| 365 | `DaysToService_1` |  |  |  |  | 0 |  |
| 366 | `IconCode` |  |  |  |  | **385–394** | messages of the instrument panel, one after the other: 366 / 369 = 388 / 258 (also with the key out), 385 / 518 (key on), 394 / 519 (glow plugs, with 260) |
| 367 | `TellTaleCode` |  |  |  |  | **385–394** | the same number as 366 |
| 368 | `TellTaleColor` |  |  |  |  | **2–3** | colour of the message: 3 with 388, 2 with 385 and 394 |
| 369 | `TextMessageCode` |  |  |  |  | **258–519** | messages of the instrument panel, one after the other: 366 / 369 = 388 / 258 (also with the key out), 385 / 518 (key on), 394 / 519 (glow plugs, with 260) |
<!-- end of table -->
