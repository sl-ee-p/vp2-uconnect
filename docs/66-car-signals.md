# 66 — Every signal the car sends: what is known, and how the rest will be found out

*Owner, 2026-12-27: **all the data the car sends is to be documented**, whether anything is ever done with it or not. This is the place for it.*

**State:** 30 of the 358 signals have been read on the car (2026-12-26: engine off, engine running, a 10-minute drive). The full scan (§2) needs the car running; the owner says when.

## 1. What the list is

- The factory's library knows 358 receive signals of the Giulietta's network by name (`VecAccRxNetClassBSignalId`, STATIC; `tools/car_signals_classb.txt`). It was made for several cars, so **a name does not mean that this car sends it.**
- **A signal that is not sent reads 0 and "ok"** (DEVICE, docs/65 §2.7). Only a value that is not 0, or that changes, proves a signal. One that stays 0 while its subject is operated (a door opened) counts as not sent.
- "Listed": marked as present for the Giulietta (`A940`) in the factory's `ecoDriveDataMap.xml`.
- Not in the list at all: oil temperature, oil level, exhaust and intake air temperature.
- Reading only, as before: `InitCanNetwork`, `GetActualCANNetworkID`, `GetDirectCanSigValueBySigId` (docs/65 §2.2).

## 2. The full scan (ready, not run)

`ALL=$(tools/car_signals.py list all)`; the numbers need no new call, only more of the proven one. Each run needs the owner in the car.

| Run | Command | What the owner does |
|---|---|---|
| **S1** parked, engine running, 5 min | `tools/vp2shot.py car net read:$ALL rec:300:500:$ALL` | one thing after the other, about 10 s each, noting the order: brake pedal; handbrake; gear lever through P, R, N, D and manual mode, handbrake on and foot on the brake (the car is a TCT); in R with a cardboard box about half a metre behind the car, put there before (parking sensors: 114–119, 238, 239); each door, boot, bonnet; seat belt; parking lights, low beam, high beam, indicators left and right, hazard lights; wipers; air conditioning on and off, heated rear window; DNA to each position; Start&Stop button; steering wheel left and right; cruise control on; trip button |
| **S2** a drive, 10 min | `tools/vp2shot.py car net rec:600:1000:$ALL` | a normal drive; cruise control with a set speed once, if possible |
| **S3** evaluation | `tools/car_signals.py doc "engine on=DIR" "drive 26 Dec=DIR" "S1=DIR" "S2=DIR"` | off-car: the table below, then the meaning of each signal that moved, by the time of each action |

One row of all signals should take about 0.35 s (30 took at most 28 ms), so S1 samples twice a second at best. Mileage, date and time are kept out of the public table ("withheld"); the recordings stay in `~/research/vp2/readback`.

## 3. The signals

Raw values, lowest–highest; **bold** = it changed. Empty = not read yet.

<!-- table: car_signals.py doc -->
| No. | Signal | Listed | key on, engine off | engine on, parked | drive 26 Dec | Meaning, scale |
|---|---|---|---|---|---|---|
| 0 | `ConsumptionUnit` | yes |  |  |  |  |
| 1 | `TemperatureUnit` |  |  |  |  |  |
| 2 | `DistanceUnit` | yes |  |  |  |  |
| 3 | `HourMode` |  |  |  |  |  |
| 5 | `SpeedLockDoorEnable` |  |  |  |  |  |
| 9 | `ExternalLightSensorLevel` |  |  |  |  |  |
| 10 | `Trip_B_Enable` |  |  |  |  |  |
| 11 | `ETMSetupACKCntrl` |  |  |  |  |  |
| 12 | `RainSensorLevel` |  |  |  |  |  |
| 13 | `DRLEnable` |  |  |  |  |  |
| 14 | `GreetingLightsEnable` |  |  |  |  |  |
| 15 | `HHDisablingCommandSts` |  |  |  |  |  |
| 16 | `CorneringEnable` |  |  |  |  |  |
| 18 | `AutoHighBeamEnable` |  |  |  |  |  |
| 19 | `AFSEnable` |  |  |  |  |  |
| 20 | `CMMDisablingRequestSts` |  |  |  |  |  |
| 21 | `PsngrBagRequestSts` |  |  |  |  |  |
| 22 | `Hour2` |  |  |  |  |  |
| 23 | `Hour1` |  |  |  |  |  |
| 24 | `Minute2` |  |  |  |  |  |
| 25 | `Minute1` |  |  |  |  |  |
| 26 | `Day2` |  |  |  |  |  |
| 27 | `Day1` |  |  |  |  |  |
| 28 | `Month2` |  |  |  |  |  |
| 29 | `Month1` |  |  |  |  |  |
| 30 | `Year2` |  |  |  |  |  |
| 31 | `Year1` |  |  |  |  |  |
| 32 | `Year4` |  |  |  |  |  |
| 33 | `Year3` |  |  |  |  |  |
| 34 | `AverageFuelConsumptionB_Digit2` |  |  |  |  |  |
| 35 | `AverageFuelConsumptionB_Digit1` |  |  |  |  |  |
| 36 | `AverageSpeedBValidData` |  |  |  |  |  |
| 37 | `AverageFuelConsumptionBValidData` |  |  |  |  |  |
| 38 | `AverageFuelConsumptionB_Digit3` |  |  |  |  |  |
| 39 | `AverageSpeedB` |  |  |  |  |  |
| 40 | `TravelingTimeB_Hour2` |  |  |  |  |  |
| 41 | `TravelingTimeB_Hour1` |  |  |  |  |  |
| 42 | `TravelingTimeB_Minute2` |  |  |  |  |  |
| 43 | `TravelingTimeB_Minute1` |  |  |  |  |  |
| 44 | `PartialOdometerBValidData` |  |  |  |  |  |
| 45 | `ResetTripB_ACK` |  |  |  |  |  |
| 46 | `AverageFuelConsumptionA_Digit2` |  |  |  |  |  |
| 47 | `AverageFuelConsumptionA_Digit1` |  |  |  |  |  |
| 48 | `AverageSpeedAValidData` |  |  |  |  |  |
| 49 | `AverageFuelConsumptionAValidData` |  |  |  |  |  |
| 50 | `AverageFuelConsumptionA_Digit3` |  |  |  |  |  |
| 51 | `AverageSpeedA` |  |  |  |  |  |
| 52 | `TravelingTimeA_Hour2` |  |  |  |  |  |
| 53 | `TravelingTimeA_Hour1` |  |  |  |  |  |
| 54 | `TravelingTimeA_Minute2` |  |  |  |  |  |
| 55 | `TravelingTimeA_Minute1` |  |  |  |  |  |
| 56 | `PartialOdometerAValidData` |  |  |  |  |  |
| 57 | `ResetTripAACK` |  |  |  |  |  |
| 58 | `IstantaneusFuelConsumption2_1` |  |  |  |  |  |
| 59 | `IstantaneusFuelConsumption1_1` |  |  |  |  |  |
| 60 | `IstantaneusFuelConsumption3_1` |  |  |  |  |  |
| 61 | `AutonomyDistanceValidData_1` |  |  |  |  |  |
| 62 | `IPC_FuelMode_Xr_Trip_A_B` |  |  |  |  |  |
| 63 | `IstantFuelConsumptionValidData_1` |  |  |  |  |  |
| 64 | `IstantaneusFuelConsumption2` |  |  |  |  |  |
| 65 | `IstantaneusFuelConsumption1` |  |  |  |  |  |
| 66 | `IstantaneusFuelConsumption3` |  |  |  |  |  |
| 67 | `AutonomyDistanceValidData` | yes |  |  |  |  |
| 68 | `IstantFuelConsumptionValidData` |  |  |  |  |  |
| 69 | `AverageFuelConsBPlusValidData_1` |  |  |  |  |  |
| 70 | `AverageSpeedBPlusValidData_1` |  |  |  |  |  |
| 71 | `ResetTripBPlusACK_1` |  |  |  |  |  |
| 72 | `IPC_FuelMode_Xr_Trip_B` |  |  |  |  |  |
| 73 | `PartialOdometerBPlusValidData_1` |  |  |  |  |  |
| 74 | `AverageFuelConsBPlusValidData` |  |  |  |  |  |
| 75 | `AverageSpeedBPlusValidData` |  |  |  |  |  |
| 76 | `ResetTripBPlusACK` |  |  |  |  |  |
| 77 | `PartialOdometerBPlusValidData` |  |  |  |  |  |
| 78 | `AverageFuelConsAPlusValidData_1` |  |  |  |  |  |
| 79 | `AverageSpeedAPlusValidData_1` |  |  |  |  |  |
| 80 | `ResetTripAPlusACK_1` |  |  |  |  |  |
| 81 | `IPC_FuelMode_Xr_Trip_A` |  |  |  |  |  |
| 82 | `PartialOdometerAPlusValidData_1` |  |  |  |  |  |
| 83 | `AverageFuelConsAPlusValidData` | yes |  |  |  |  |
| 84 | `AverageSpeedAPlusValidData` | yes |  |  |  |  |
| 85 | `ResetTripAPlusACK` |  |  |  |  |  |
| 86 | `PartialOdometerAPlusValidData` | yes |  |  |  |  |
| 87 | `DaysToServiceValidData` |  |  |  |  |  |
| 88 | `DistanceToServiceValidData` | yes |  |  |  |  |
| 90 | `SpeedLimitActivationIPC` |  |  |  |  |  |
| 93 | `CSFailSts` |  |  |  |  |  |
| 94 | `CCSLValidData` |  |  |  |  |  |
| 95 | `CCSLResumeSts` |  |  |  |  |  |
| 96 | `CCSLSetDownSts` |  |  |  |  |  |
| 97 | `CCSLSetUpSts` |  |  |  |  |  |
| 98 | `CCSLActivation` |  |  |  |  |  |
| 99 | `ExternalTemperature` | yes | 145 | **144–146** | **140–151** | 0.5 °C, offset -40; this car's sensor is faulty (owner) |
| 100 | `BatteryVoltageLevel` |  | **75–76** | **85–87** | **83–88** | 0.16 V a step (another project; 12.0 V engine off, 14.1 V running fits) |
| 101 | `ExternalTemperatureFailSts` | yes |  |  |  |  |
| 102 | `CurrentFailStsIBS` |  |  |  |  |  |
| 103 | `BatteryChargeSts` |  |  |  |  |  |
| 104 | `ACPressure` |  |  |  |  |  |
| 105 | `AtmosphericPressure` |  | 198 | 198 | 198 | 5 mbar a step fits (990 mbar) |
| 106 | `TyreInflationState` |  |  |  |  |  |
| 107 | `TPMActivitySts` |  |  |  |  |  |
| 108 | `TyrePositionSts` |  |  |  |  |  |
| 109 | `TyrePressureSystemFailSts` | yes |  |  |  |  |
| 110 | `TyrePressureSysProgrammedSts` |  |  |  |  |  |
| 111 | `PressureUnfitForSpeed` |  |  |  |  |  |
| 112 | `SensorFailSts` |  |  |  |  |  |
| 113 | `TyrePressureValue` |  |  |  |  |  |
| 114 | `RHRNSPBuzzerReqSts` |  |  |  |  | parking sensors by its name (NSP); the car has them (owner) |
| 115 | `LHRNSPBuzzerReqSts` |  |  |  |  | parking sensors by its name (NSP); the car has them (owner) |
| 116 | `NSPFailSts` |  |  |  |  | parking sensors by its name (NSP); the car has them (owner) |
| 117 | `NSPControlSts` |  |  |  |  | parking sensors by its name (NSP); the car has them (owner) |
| 118 | `LHRPulsePeriodTimeSts` |  |  |  |  | parking sensors by its name: pause between two tones? |
| 119 | `RHRPulsePeriodTimeSts` |  |  |  |  | parking sensors by its name: pause between two tones? |
| 120 | `ABSLamp_FailSts` |  |  |  |  |  |
| 121 | `NQSType` |  |  |  |  |  |
| 122 | `InternalLightLevel` |  |  |  |  |  |
| 123 | `SeatBeltLamp_FailSts` |  |  |  |  |  |
| 124 | `PsngrBagLamp_FailSts` |  |  |  |  |  |
| 125 | `ClusterLightSts` |  |  |  |  |  |
| 126 | `IceRiskIndication` |  |  |  |  |  |
| 127 | `PowerModeSts` |  |  |  |  |  |
| 128 | `BatteryLampSts` |  |  |  |  |  |
| 129 | `NightAndDaySensorFailSts` |  |  |  |  |  |
| 130 | `DriveStyleSts` | yes | 0 | 0 | 0 | DNA: 0 Natural, 2 Dynamic, 3 All Weather (docs/67); follows the switch (DEVICE 27 Dec), 0 in every recording |
| 131 | `StopStartActivationSts` |  |  |  |  |  |
| 132 | `StopStartVisualizationCode` |  |  |  |  |  |
| 133 | `Command_08` |  |  |  |  |  |
| 134 | `Command_07` |  |  |  |  |  |
| 135 | `Command_06` |  |  |  |  |  |
| 136 | `Command_05` |  |  |  |  |  |
| 137 | `Command_04` |  |  |  |  |  |
| 138 | `Command_03` |  |  |  |  |  |
| 139 | `Command_02` |  |  |  |  |  |
| 140 | `Command_01` |  |  |  |  |  |
| 141 | `Command_10` |  |  |  |  |  |
| 142 | `Command_09` |  |  |  |  |  |
| 143 | `ThrottlePosition` |  | 0 | 0 | 0 | 0 in every recording, pedal pressed too |
| 144 | `BrakePedalSwitchNOSts` |  |  |  |  |  |
| 145 | `BrakePedalSwitchNCSts` |  |  |  |  |  |
| 146 | `CruiseControlSts` |  |  |  |  |  |
| 147 | `ABSActive` |  |  |  |  |  |
| 148 | `TyreInflationState_1` |  |  |  |  |  |
| 149 | `TyrePressureSystemFailSts_1` |  |  |  |  |  |
| 150 | `EngineSts` |  | 0 | 2 | 2 | 0 off, 2 running |
| 151 | `FpsFailSts` |  |  |  |  |  |
| 152 | `FpsCommand` |  |  |  |  |  |
| 153 | `PsngrBagSts` |  |  |  |  |  |
| 154 | `AirBagFailSts` |  |  |  |  |  |
| 155 | `SBR1RowDriverSeatConfigSts` |  |  |  |  |  |
| 156 | `SBR1RowCentralSeatConfigSts` |  |  |  |  |  |
| 157 | `SBR1RowPsngrSeatConfigSts` |  |  |  |  |  |
| 158 | `SBR2RowDriverSeatConfigSts` |  |  |  |  |  |
| 159 | `SBR2RowCentralSeatConfigSts` |  |  |  |  |  |
| 160 | `SBR2RowPsngrSeatConfigSts` |  |  |  |  |  |
| 161 | `SBR3RowDriverSeatConfigSts` |  |  |  |  |  |
| 162 | `SBR3RowPsngrSeatConfigSts` |  |  |  |  |  |
| 163 | `SBR1RowDriverSeatSts` |  |  |  |  |  |
| 164 | `SBR1RowCentralSeatSts` |  |  |  |  |  |
| 165 | `SBR1RowPsngrSeatSts` |  |  |  |  |  |
| 166 | `SBR2RowDriverSeatSts` |  |  |  |  |  |
| 167 | `SBR2RowCentralSeatSts` |  |  |  |  |  |
| 168 | `SBR2RowPsngrSeatSts` |  |  |  |  |  |
| 169 | `SBR3RowDriverSeatSts` |  |  |  |  |  |
| 170 | `SBR3RowPsngrSeatSts` |  |  |  |  |  |
| 171 | `CrashOutputFrontPtSts` |  |  |  |  |  |
| 172 | `CrashOutputFront1LevelSts` |  |  |  |  |  |
| 173 | `CrashOutputFront2LevelSts` |  |  |  |  |  |
| 174 | `CrashOutputPsngrSideSts` |  |  |  |  |  |
| 175 | `CrashOutputDriverSideSts` |  |  |  |  |  |
| 176 | `CrashOutputRearSts` |  |  |  |  |  |
| 177 | `CrashOutputRolloverSts` |  |  |  |  |  |
| 178 | `CrashOutputPedestrianSts` |  |  |  |  |  |
| 179 | `FpsConfirm` |  |  |  |  |  |
| 180 | `CompressorACReqSts` |  |  |  |  |  |
| 181 | `MaxDefrostSts` |  |  |  |  |  |
| 182 | `RHeatedWindowCntrl` |  |  |  |  |  |
| 183 | `FHeatedWindowCntrl` |  |  |  |  |  |
| 184 | `PTCFailSts` |  |  |  |  |  |
| 185 | `PTCSts` |  |  |  |  |  |
| 186 | `StopStartEnable` |  |  |  |  |  |
| 187 | `SysEOLSts` |  |  |  |  |  |
| 188 | `InternalLightSts` |  |  |  |  |  |
| 189 | `HandBrakeSts` |  |  |  |  |  |
| 190 | `BrakeFluidLevelSts` | yes |  |  |  |  |
| 191 | `DriverDoorSts` |  |  |  |  |  |
| 192 | `PsngrDoorSts` |  |  |  |  |  |
| 193 | `LHRDoorSts` |  |  |  |  |  |
| 194 | `RHRDoorSts` |  |  |  |  |  |
| 195 | `RHatchSts` |  |  |  |  |  |
| 196 | `BonnetSts` |  |  |  |  |  |
| 197 | `WarningKeyInSts` |  |  |  |  |  |
| 198 | `RechargeSts` |  |  |  |  |  |
| 199 | `KeySts` |  | 4 | 4 | 4 | 1 key out, 4 key on |
| 200 | `FuelLevelFailSts` | yes |  |  |  |  |
| 201 | `LowFuelWarningSts` |  |  |  |  |  |
| 202 | `FuelLevel` | yes | 85 | **84–85** | **83–85** | probably % |
| 203 | `IMMOCodeWarningLightSts` |  |  |  |  |  |
| 204 | `FpsNotAvailable` |  |  |  |  |  |
| 205 | `CityModeSts` |  |  |  |  |  |
| 206 | `RainSensorFailSts` |  |  |  |  |  |
| 207 | `GasPedalPosition` |  | 0 | **0–164** | **0–123** | follows the pedal; full scale unknown |
| 208 | `GasPedalPositionValidData` |  | 0 | 0 | 0 |  |
| 209 | `AYSStat` |  | 0 | 0 | 0 |  |
| 210 | `AXSStat` |  | 0 | 0 | 0 |  |
| 211 | `YRSStat` |  | 0 | 0 | 0 |  |
| 212 | `VehicleSpeedFailSts` | yes |  |  |  |  |
| 213 | `TravelDistance` | yes |  |  |  |  |
| 214 | `BoostPressureIndication` |  | 0 | **0–13** | **0–144** | 0.01 bar a step, INFERRED (docs/65 §2.9) |
| 215 | `GearShiftIndication` |  |  |  |  |  |
| 216 | `SpeedLimitSts` |  |  |  |  |  |
| 217 | `AlternativeFuelFillingTank` | yes |  |  |  |  |
| 218 | `FuelModeDriverReqSts` |  |  |  |  |  |
| 219 | `StopStartFaultSts` |  |  |  |  |  |
| 220 | `StartRelayECMFeedbackFault` |  |  |  |  |  |
| 221 | `StartRelayBCMFeedbackFault` |  |  |  |  |  |
| 222 | `EngineStopStartSts` |  |  |  |  |  |
| 223 | `StopStartSts` |  |  |  |  |  |
| 224 | `ETCFailSts` |  |  |  |  |  |
| 225 | `SAMInfo` |  |  |  |  |  |
| 226 | `ChkFuelCap` |  |  |  |  |  |
| 227 | `HALF_LF_CHIME_RQSts` |  |  |  |  |  |
| 228 | `HALF_RF_CHIME_RQSts` |  |  |  |  |  |
| 229 | `HALF_CHIME_TYPESts` |  |  |  |  |  |
| 230 | `NumberOfGears` |  |  |  |  |  |
| 231 | `DriveModeSts` |  |  |  |  |  |
| 232 | `ShiftModeSts` | yes |  |  |  | TCT: automatic or manual mode? |
| 233 | `ActualGearForDisplay` |  | 15 | 15 | **1–14** | 1-6 forward gears; 14 before moving off and while manoeuvring (R or N), 15 parked (P); the car is a TCT |
| 234 | `ShiftLeverPosition` |  |  |  |  |  |
| 235 | `TypeOfGearBox` |  |  |  |  |  |
| 236 | `BuzzerReqSts` |  |  |  |  |  |
| 237 | `GearIndicationSts` |  |  |  |  |  |
| 238 | `ParkingFailSts` |  |  |  |  |  |
| 239 | `ParkingSts` |  |  |  |  |  |
| 240 | `ShiftLeverUnLockReq` |  |  |  |  |  |
| 241 | `RoboticTransmissionWarnings` |  |  |  |  |  |
| 242 | `RoboticTransmissionFailCodes` |  |  |  |  |  |
| 243 | `ESCIntervention` |  |  |  |  |  |
| 244 | `TC_ASR_ELDIntervention` |  |  |  |  |  |
| 245 | `ESCFailSts` |  |  |  |  |  |
| 246 | `TC_ASRFailSts` |  |  |  |  |  |
| 247 | `EBDFailSts` |  |  |  |  |  |
| 248 | `ABSFailSts` |  |  |  |  |  |
| 249 | `DSTFailSts` |  |  |  |  |  |
| 250 | `BSMButtonSts` |  |  |  |  |  |
| 251 | `RHRPulseCounterFailSts` |  |  |  |  |  |
| 252 | `LHRPulseCounterFailSts` |  |  |  |  |  |
| 253 | `HillHolderFailSts` |  |  |  |  |  |
| 254 | `CMMIntervention` |  |  |  |  |  |
| 255 | `ElectricSteeringFailSts` |  |  |  |  |  |
| 256 | `CNGGasolineMode` |  |  |  |  |  |
| 257 | `GPLGasolineMode` | yes |  |  |  |  |
| 258 | `CruiseControlLampSts` |  |  |  |  |  |
| 259 | `FuelWaterPresentFailSts` |  |  |  |  |  |
| 260 | `GlowPlugFailSts` |  |  |  |  |  |
| 261 | `GlowPlugLampSts` |  |  |  |  |  |
| 262 | `FuelWaterPresentSts` |  |  |  |  |  |
| 263 | `OilPressureFailSts` |  |  |  |  |  |
| 264 | `OilPressureSts` |  |  |  |  |  |
| 265 | `EngineWaterTempWarningLightSts` |  |  |  |  |  |
| 266 | `FpsActuated` |  |  |  |  |  |
| 267 | `EngineWaterTempFailSts` |  |  |  |  |  |
| 268 | `EMSFailSts` |  |  |  |  |  |
| 269 | `CompressorSts` | yes |  |  |  |  |
| 270 | `EngineWaterTemp` |  | 76 | **72–78** | **68–111** | raw - 40 °C (another project; rises plausibly while driving) |
| 271 | `EngineSpeed` | yes | 0 | **26–64** | **24–82** | 32 rpm |
| 272 | `OilLifeSts` | yes |  |  |  |  |
| 273 | `ReverseGearSts` |  |  |  |  |  |
| 274 | `EngineSpeedValidData` | yes | 0 | 0 | 0 |  |
| 275 | `FuelConsumptionValidData` | yes |  |  |  |  |
| 276 | `DPFSts` | yes |  |  |  |  |
| 277 | `CMMActivitySts` |  |  |  |  |  |
| 278 | `CMMTemporaryFailSts` |  |  |  |  |  |
| 279 | `CMMFailSts` |  |  |  |  |  |
| 280 | `EngineTorque` |  | 0 | **0–75** | **0–178** | 1.6 Nm a step, INFERRED, about 10 % either way; the engine's own friction is in it: 47 cold, 30 warm without load (docs/65 §2.11) |
| 281 | `RHRWheelSpeedValidData` |  |  |  |  |  |
| 282 | `LHRWheelSpeedValidData` |  |  |  |  |  |
| 283 | `RHFWheelSpeedValidData` |  |  |  |  |  |
| 284 | `LHFWheelSpeedValidData` |  |  |  |  |  |
| 285 | `BrakePedalSts` |  |  |  |  |  |
| 286 | `LowBeamSts` |  |  |  |  |  |
| 287 | `HighBeamSts` |  |  |  |  |  |
| 288 | `LHParkingLightSts` |  |  |  |  |  |
| 289 | `RHParkingLightSts` |  |  |  |  |  |
| 290 | `HeatedMirrorSts` |  |  |  |  |  |
| 291 | `RHeatedWindowSts` |  |  |  |  |  |
| 292 | `RHTurnSignalSts` |  |  |  |  |  |
| 293 | `LHTurnSignalSts` |  |  |  |  |  |
| 294 | `FHeatedWindowSts` |  |  |  |  |  |
| 295 | `StopLightFault` |  |  |  |  |  |
| 296 | `LHTurnLightFault` |  |  |  |  |  |
| 297 | `RHTurnLightFault` |  |  |  |  |  |
| 298 | `ReverseGearLightFault` |  |  |  |  |  |
| 299 | `DRLFault` |  |  |  |  |  |
| 300 | `PlateLightFault` |  |  |  |  |  |
| 301 | `ParkingLightFault` |  |  |  |  |  |
| 305 | `KeyOnCounter` |  |  |  |  |  |
| 306 | `LanguageSelection2` |  |  |  |  |  |
| 307 | `PartialOdometerB` |  |  |  |  |  |
| 308 | `PartialOdometerA` |  |  |  |  |  |
| 309 | `TotalOdometer_1` |  |  |  |  |  |
| 310 | `AutonomyDistance_1` |  |  |  |  |  |
| 311 | `TotalOdometer` | yes |  |  |  |  |
| 312 | `AutonomyDistance` | yes | 831 | **831–836** | **792–831** | km |
| 313 | `AverageFuelConsumptionBPlus_1` |  |  |  |  |  |
| 314 | `AverageSpeedBPlus_1` |  |  |  |  |  |
| 315 | `TravelingTimeBPlus_Hour_1` |  |  |  |  |  |
| 316 | `TravelingTimeBPlus_Minute_1` |  |  |  |  |  |
| 317 | `PartialOdometerBPlus_1` |  |  |  |  |  |
| 318 | `AverageFuelConsumptionBPlus` |  |  |  |  |  |
| 319 | `AverageSpeedBPlus` |  |  |  |  |  |
| 320 | `TravelingTimeBPlus_Hour` |  |  |  |  |  |
| 321 | `TravelingTimeBPlus_Minute` |  |  |  |  |  |
| 322 | `PartialOdometerBPlus` |  |  |  |  |  |
| 323 | `AverageFuelConsumptionAPlus_1` |  |  |  |  |  |
| 324 | `AverageSpeedAPlus_1` |  |  |  |  |  |
| 325 | `TravelingTimeAPlus_Hour_1` |  |  |  |  |  |
| 326 | `TravelingTimeAPlus_Minute_1` |  |  |  |  |  |
| 327 | `PartialOdometerAPlus_1` |  |  |  |  |  |
| 328 | `AverageFuelConsumptionAPlus` | yes |  |  |  |  |
| 329 | `AverageSpeedAPlus` | yes |  |  |  |  |
| 330 | `TravelingTimeAPlus_Hour` |  |  |  |  |  |
| 331 | `TravelingTimeAPlus_Minute` |  |  |  |  |  |
| 332 | `PartialOdometerAPlus` | yes |  |  |  |  |
| 333 | `DistanceToService` | yes |  |  |  |  |
| 334 | `DaysToService` |  |  |  |  |  |
| 336 | `VehicleSpeedSetIPC` |  |  |  |  |  |
| 337 | `LwsAngle` |  | 0 | 0 | 0 | 0 in every recording |
| 338 | `LongAcceleration` |  | **2048–2051** | **2048–2052** | **1808–2172** | 0.02 m/s² around 2048, measured (docs/65 §2.9) |
| 339 | `LatAcceleration` |  | **2044–2048** | **2044–2048** | **1833–2303** | 0.02 m/s² around 2048, left turn positive, measured |
| 340 | `YawRate` |  | **2046–2050** | **2046–2050** | **1560–2584** | 0.00145 rad/s around 2048, left turn positive, measured |
| 341 | `VehicleSpeed` | yes | 0 | 0 | **0–1315** | 0.0625 km/h |
| 342 | `ColdStartLampIndication` |  |  |  |  |  |
| 343 | `LHRPulseCounter` |  |  |  |  |  |
| 344 | `RHRPulseCounter` |  |  |  |  |  |
| 345 | `FuelConsumption` | yes | 0 | **0–2800** | **0–8354** | 0.0022 a step; l/h fits (7.2 l/100 km on the drive) |
| 346 | `RHRWheelSpeed` |  | 0 | 0 | **0–1316** | 0.0625 km/h |
| 347 | `LHRWheelSpeed` |  | 0 | 0 | **0–1316** | 0.0625 km/h |
| 348 | `RHFWheelSpeed` |  | 0 | 0 | **0–1314** | 0.0625 km/h |
| 349 | `LHFWheelSpeed` |  | 0 | 0 | **0–1316** | 0.0625 km/h |
| 350 | `LanguageSelection` |  |  |  |  |  |
| 351 | `DistanceToServiceValidData_1` |  |  |  |  |  |
| 352 | `DaysToServiceValidData_1` |  |  |  |  |  |
| 353 | `DayOfTheWeek` |  |  |  |  |  |
| 354 | `SendingNumber` |  |  |  |  |  |
| 355 | `IconShown` |  |  |  |  |  |
| 356 | `TellTaleShown` |  |  |  |  |  |
| 357 | `FailActive` |  |  |  |  |  |
| 358 | `TextMessageShown` |  |  |  |  |  |
| 359 | `TPMActivitySts_1` |  |  |  |  |  |
| 360 | `TyrePositionSts_1` |  |  |  |  |  |
| 361 | `BrakePadWearSts` |  |  |  |  |  |
| 362 | `BrakePedalSwitchNOStsB` |  |  |  |  |  |
| 363 | `CNGGasolineModeB` |  |  |  |  |  |
| 364 | `DistanceToService_1` |  |  |  |  |  |
| 365 | `DaysToService_1` |  |  |  |  |  |
| 366 | `IconCode` |  |  |  |  |  |
| 367 | `TellTaleCode` |  |  |  |  |  |
| 368 | `TellTaleColor` |  |  |  |  |  |
| 369 | `TextMessageCode` |  |  |  |  |  |
<!-- end of table -->
