// Track 4 Pure-Math Driving Physics & Wear Watchdogs (docs/71):
//   - IndirectTpms: Torque-compensated 4-corner indirect TPMS (+0.40% 3-drive slow-puncture alarm)
//   - DieselWearSuite: VGT boost/fuel watchdog, zero-OBD DPF regen detector, TCT shift-settle, brake-pad MJ budget, thermostat slope
//   - VirtualDyno: Slope-corrected Natural vs Dynamic power & torque curves (250 rpm bins, FCA 1485 kg coastdown)
// 100% DEVICE-verified read-only CAN signals, zero new factory APIs, pure logic C# 2.0.
using System;
using Media.Core;

namespace Drive.Core
{
    /// <summary>Verified FCA 2016 Giulietta 1.6 JTDm-2 TCT coastdown & mass constants (docs/71 Track 4).</summary>
    public static class GiuliettaPhysics
    {
        public const double MassKg = 1485.0;
        public const double DragA = 154.8, DragB = 0.25, DragC = 0.0386;  // F(v) = A + B*v + C*v^2 [N, v in km/h]
        public const double G = 9.80665;

        public static double CoastdownForceN(double kmh)
        {
            if (kmh <= 0) return 0;
            return DragA + DragB * kmh + DragC * kmh * kmh;
        }
    }

    /// <summary>Torque-compensated 4-corner indirect TPMS (signals 346=RR, 347=RL, 348=FR, 349=FL; docs/71 Track 4.1).</summary>
    public sealed class IndirectTpms
    {
        /// <summary>Measured front-wheel share shift per +100 raw torque steps on this FWD Giulietta (+0.15%/100 raw).</summary>
        public const double FrontSlipPerRawTorque = 0.000015;
        public const double MinSpeedKmh = 30.0, MaxLatG = 0.03, MaxLongG = 0.03;
        public const double AlarmDeltaPct = 0.40;
        public const int MinSamples = 60, ConfirmDrives = 3;

        private readonly double[] sumShare = new double[4];
        private readonly double[] baseline = { 1.0, 1.0, 1.0, 1.0 };
        private readonly int[] streak = new int[4];
        private bool calibrated;
        private int samples;

        public int Samples { get { return samples; } }
        public bool Calibrated { get { return calibrated; } }

        public void ResetDrive()
        {
            Array.Clear(sumShare, 0, 4);
            samples = 0;
        }

        /// <summary>"Calibra gomme": sets current steady wheel shares (or unity if too few samples) as the baseline.</summary>
        public void Calibrate()
        {
            if (samples >= MinSamples)
                for (int i = 0; i < 4; i++) baseline[i] = sumShare[i] / samples;
            else
                for (int i = 0; i < 4; i++) baseline[i] = 1.0;
            calibrated = true;
            Array.Clear(streak, 0, 4);
        }

        /// <summary>Sets an explicit baseline (e.g., loaded from persistent wear storage).</summary>
        public void SetBaseline(double[] shares)
        {
            if (shares == null || shares.Length != 4) return;
            for (int i = 0; i < 4; i++) baseline[i] = shares[i];
            calibrated = true;
        }

        /// <summary>Feeds one reading. wheels = { RR, RL, FR, FL } raw speeds, rawTorque = signal 280, fuelLph = L/h.</summary>
        public bool Add(double kmh, double latG, double longG, double rawTorque, double fuelLph, double[] wheels)
        {
            if (wheels == null || wheels.Length != 4) return false;
            if (double.IsNaN(kmh) || kmh < MinSpeedKmh) return false;
            if (!double.IsNaN(latG) && Math.Abs(latG) > MaxLatG) return false;
            if (!double.IsNaN(longG) && Math.Abs(longG) > MaxLongG) return false;

            double mean = (wheels[0] + wheels[1] + wheels[2] + wheels[3]) * 0.25;
            if (!(mean > 0)) return false;
            for (int i = 0; i < 4; i++)
                if (!(Math.Abs(wheels[i] / mean - 1.0) < 0.05)) return false;

            // Regress out FWD front/rear torque slip: positive drive torque speeds front wheels slightly relative to rear.
            double netTorque = double.IsNaN(rawTorque) ? 0 : Math.Max(0, rawTorque - CarScale.FreeWarm);
            if (!double.IsNaN(fuelLph) && fuelLph <= 0.01) netTorque = 0; // pure DFCO coasting
            double slip = netTorque * FrontSlipPerRawTorque;

            // Front = indices 2, 3 (FR, FL); Rear = indices 0, 1 (RR, RL)
            double[] corr = new double[4];
            corr[0] = wheels[0] * (1.0 + slip * 0.5);
            corr[1] = wheels[1] * (1.0 + slip * 0.5);
            corr[2] = wheels[2] * (1.0 - slip * 0.5);
            corr[3] = wheels[3] * (1.0 - slip * 0.5);
            double cMean = (corr[0] + corr[1] + corr[2] + corr[3]) * 0.25;
            for (int i = 0; i < 4; i++) sumShare[i] += corr[i] / cMean;
            samples++;
            return true;
        }

        /// <summary>Current drive's torque-compensated wheel shares (around 1.0); NaN if fewer than MinSamples.</summary>
        public double[] Shares()
        {
            double[] r = new double[4];
            for (int i = 0; i < 4; i++) r[i] = samples >= MinSamples ? sumShare[i] / samples : double.NaN;
            return r;
        }

        /// <summary>Per-corner % delta vs baseline (positive = faster spinning = lower pressure / smaller rolling radius).</summary>
        public double[] DeltaPct()
        {
            double[] s = Shares(), d = new double[4];
            for (int i = 0; i < 4; i++) d[i] = double.IsNaN(s[i]) ? double.NaN : (s[i] / baseline[i] - 1.0) * 100.0;
            return d;
        }

        /// <summary>Commits end-of-drive shares to the 3-drive confirmation counter. Returns corner index (0..3) if alarmed, else -1.</summary>
        public int FinishDrive()
        {
            if (samples < MinSamples) return -1;
            if (!calibrated) { Calibrate(); ResetDrive(); return -1; }
            double[] d = DeltaPct();
            int worst = -1;
            double worstVal = AlarmDeltaPct;
            for (int i = 0; i < 4; i++)
            {
                if (d[i] >= AlarmDeltaPct) streak[i]++;
                else streak[i] = 0;
                if (streak[i] >= ConfirmDrives && d[i] >= worstVal) { worstVal = d[i]; worst = i; }
            }
            ResetDrive();
            return worst;
        }
    }

    /// <summary>1.6 JTDm-2 Diesel &amp; TCT Wear Suite (docs/71 Track 4.2).</summary>
    public sealed class DieselWearSuite
    {
        public const double BaselineBoostPerFuel = 0.0733; // bar / (L/h) on 26 Dec drive
        public const int DpfCoastAnomalyMs = 6000;

        // VGT Boost/Fuel ratio & spool timing
        private double boostFuelSum;
        private int boostFuelN;
        private long spoolStart = long.MinValue;
        private double lastSpoolS = double.NaN;

        // DPF regen detection
        private long anomalyStart = long.MinValue;
        private bool dpfActive;

        // TCT upshift settle time
        private int lastGear = -1;
        private long shiftStart = long.MinValue;
        private double lastRpm = double.NaN;
        private double shiftSumS;
        private int shiftCount;

        // Brake-pad heat budget (MJ) & DFCO coasting %
        private long prevMs = long.MinValue;
        private double prevKmh = double.NaN;
        private double brakeJoules;
        private int movingSamples, dfcoSamples;

        // Thermostat warm-up slope (°C/km from 40 to 70 °C)
        private double kmTotal, warmStartKm = double.NaN, warmStartC = double.NaN, warmupSlope = double.NaN;

        public double BoostPerFuel { get { return boostFuelN > 0 ? boostFuelSum / boostFuelN : double.NaN; } }
        public double LastSpoolSeconds { get { return lastSpoolS; } }
        public bool DpfRegenActive { get { return dpfActive; } }
        public double MeanShiftSettleS { get { return shiftCount > 0 ? shiftSumS / shiftCount : double.NaN; } }
        public double BrakeEnergyMJ { get { return brakeJoules / 1e6; } }
        public double DfcoPct { get { return movingSamples > 0 ? 100.0 * dfcoSamples / movingSamples : 0; } }
        public double WarmupDegPerKm { get { return warmupSlope; } }

        public void Step(long nowMs, double kmh, double revs, double boostBar, double fuelLph, double rawTorque, double gasPedal,
            double waterC, int gear, bool brakePedal, bool dpfSignal, bool rearDefrost)
        {
            double dt = prevMs == long.MinValue ? 0 : (nowMs - prevMs) / 1000.0;
            bool cont = dt > 0 && dt <= 2.5;

            if (cont && !double.IsNaN(kmh) && kmh > 0)
            {
                double vMs = kmh / 3.6;
                kmTotal += (kmh * dt) / 3600.0;
                movingSamples++;
                if (!double.IsNaN(fuelLph) && fuelLph <= 0.01) dfcoSamples++;

                // Brake-pad energy (separating friction brakes from coastdown + engine drag)
                if (!double.IsNaN(prevKmh) && kmh < prevKmh)
                {
                    double a = (kmh - prevKmh) / 3.6 / dt; // negative m/s^2
                    double dragN = GiuliettaPhysics.CoastdownForceN((kmh + prevKmh) * 0.5);
                    double engineDragN = (!double.IsNaN(fuelLph) && fuelLph <= 0.01) ? 280.0 : 0.0;
                    double totalDecelN = -GiuliettaPhysics.MassKg * a;
                    double frictionN = brakePedal ? Math.Max(0, totalDecelN - dragN - engineDragN) : 0;
                    brakeJoules += frictionN * vMs * dt;
                }
            }

            // VGT boost/fuel ratio during clean loaded operation
            if (!double.IsNaN(boostBar) && !double.IsNaN(fuelLph) && !double.IsNaN(revs)
                && boostBar >= 0.30 && fuelLph >= 3.0 && revs >= 1400)
            {
                boostFuelSum += boostBar / fuelLph;
                boostFuelN++;
            }

            // VGT spool time t(+0.4 bar: 0.2 -> 0.6 bar under throttle)
            if (!double.IsNaN(boostBar))
            {
                if (spoolStart == long.MinValue && boostBar >= 0.20 && boostBar < 0.45 && (double.IsNaN(gasPedal) || gasPedal >= 80))
                    spoolStart = nowMs;
                else if (spoolStart != long.MinValue)
                {
                    if (boostBar >= 0.60)
                    {
                        double s = (nowMs - spoolStart) / 1000.0;
                        if (s > 0.05 && s < 6.0) lastSpoolS = s;
                        spoolStart = long.MinValue;
                    }
                    else if (boostBar < 0.15 || nowMs - spoolStart > 6000) spoolStart = long.MinValue;
                }
            }

            // Zero-OBD DPF Regen detector: CAN flag OR persistent DFCO overrun fuel-cut anomaly
            bool zeroPedalCoast = !double.IsNaN(kmh) && kmh >= 30 && !double.IsNaN(revs) && revs >= 1300
                && !double.IsNaN(gasPedal) && gasPedal <= 1 && !double.IsNaN(rawTorque) && rawTorque <= CarScale.FreeWarm + 2;
            bool fuelDuringCoast = zeroPedalCoast && !double.IsNaN(fuelLph) && fuelLph >= 0.35;
            if (dpfSignal) dpfActive = true;
            else if (fuelDuringCoast)
            {
                if (anomalyStart == long.MinValue) anomalyStart = nowMs;
                int needMs = rearDefrost ? DpfCoastAnomalyMs / 2 : DpfCoastAnomalyMs;
                if (nowMs - anomalyStart >= needMs) dpfActive = true;
            }
            else if (zeroPedalCoast && !double.IsNaN(fuelLph) && fuelLph <= 0.01)
            {
                anomalyStart = long.MinValue;
                dpfActive = false; // clean DFCO cut proves regen is over
            }
            else if (!zeroPedalCoast) anomalyStart = long.MinValue;

            // TCT upshift RPM-settle baseline (gears 1..5 -> 2..6)
            if (gear >= 1 && gear <= 6)
            {
                if (lastGear >= 1 && gear == lastGear + 1) shiftStart = nowMs;
                else if (shiftStart != long.MinValue)
                {
                    double el = (nowMs - shiftStart) / 1000.0;
                    if (!double.IsNaN(revs) && !double.IsNaN(lastRpm) && revs >= lastRpm - 20 && el >= 0.15)
                    {
                        if (el <= 3.0) { shiftSumS += el; shiftCount++; }
                        shiftStart = long.MinValue;
                    }
                    else if (el > 3.0) shiftStart = long.MinValue;
                }
                lastGear = gear;
            }

            // Thermostat warm-up slope (40 -> 70 °C)
            if (!double.IsNaN(waterC) && double.IsNaN(warmupSlope))
            {
                if (double.IsNaN(warmStartKm) && waterC >= 40 && waterC < 60) { warmStartKm = kmTotal; warmStartC = waterC; }
                else if (!double.IsNaN(warmStartKm) && waterC >= 70 && kmTotal - warmStartKm > 0.2)
                    warmupSlope = (waterC - warmStartC) / (kmTotal - warmStartKm);
            }

            prevMs = nowMs;
            prevKmh = kmh;
            lastRpm = revs;
        }
    }

    /// <summary>Slope-corrected Natural vs Dynamic Virtual Dyno across 250 rpm bins (1500..4500 rpm; docs/71 Track 4.4).</summary>
    public sealed class VirtualDyno
    {
        public const int MinRpm = 1500, MaxRpm = 4500, BinStep = 250;
        public const int Bins = (MaxRpm - MinRpm) / BinStep + 1; // 13 bins

        private readonly double[] natKw = new double[Bins], dynKw = new double[Bins];
        private readonly int[] natN = new int[Bins], dynN = new int[Bins];

        /// <summary>Feeds one sample. longSensorG MUST be unzeroed LongAcceleration in g (automatically encodes road slope!).</summary>
        public bool Add(DnaMode mode, double kmh, double revs, double longSensorG, double boostBar, double gasPedal)
        {
            if (double.IsNaN(kmh) || double.IsNaN(revs) || double.IsNaN(longSensorG)) return false;
            if (kmh < 25 || revs < MinRpm - 125 || revs > MaxRpm + 125) return false;
            bool fullLoad = (!double.IsNaN(gasPedal) && gasPedal >= 140) || (!double.IsNaN(boostBar) && boostBar >= 0.75);
            if (!fullLoad || longSensorG <= 0.04) return false;

            int bin = (int)Math.Round((revs - MinRpm) / BinStep);
            if (bin < 0 || bin >= Bins) return false;

            // Unzeroed accelerometer reads (dv/dt + g*sin(slope)), so m*a_sensor + F_drag directly cancels road grade!
            double forceN = GiuliettaPhysics.MassKg * (longSensorG * GiuliettaPhysics.G) + GiuliettaPhysics.CoastdownForceN(kmh);
            double kw = forceN * (kmh / 3.6) / 1000.0;
            if (kw <= 5 || kw > 160) return false; // sanity bounds for 1.6 JTDm-2

            if (mode == DnaMode.Dynamic) { dynKw[bin] += kw; dynN[bin]++; }
            else { natKw[bin] += kw; natN[bin]++; }
            return true;
        }

        public int RpmOf(int bin) { return MinRpm + bin * BinStep; }

        /// <summary>Mean power in CV (metric horsepower) for bin i; NaN if no samples.</summary>
        public double PowerCv(DnaMode mode, int bin)
        {
            double[] sum = mode == DnaMode.Dynamic ? dynKw : natKw;
            int[] cnt = mode == DnaMode.Dynamic ? dynN : natN;
            return cnt[bin] > 0 ? (sum[bin] / cnt[bin]) * CarScale.HorsesPerKw : double.NaN;
        }

        /// <summary>Mean torque in Nm for bin i; NaN if no samples.</summary>
        public double TorqueNm(DnaMode mode, int bin)
        {
            double cv = PowerCv(mode, bin);
            if (double.IsNaN(cv)) return double.NaN;
            double kw = cv / CarScale.HorsesPerKw;
            return kw * 1000.0 / (RpmOf(bin) * Math.PI / 30.0);
        }

        public double PeakCv(DnaMode mode)
        {
            double best = double.NaN;
            for (int i = 0; i < Bins; i++)
            {
                double v = PowerCv(mode, i);
                if (!double.IsNaN(v) && (double.IsNaN(best) || v > best)) best = v;
            }
            return best;
        }
    }
}
