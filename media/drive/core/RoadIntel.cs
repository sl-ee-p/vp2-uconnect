// Track 4.3 Zero-GPS "Alfa Road Intelligence" (< 1 KB RAM, Yaw-Only Zeroing; docs/71):
//   - Strictly zeroes ONLY YawRate (340) at standstills (never LongAccel/LatAccel, preserving road slope!)
//   - Auto-segments straights, signature corners (R = v / |yaw|, apex speed, peak G -> "Curva Migliore"), and roundabouts (>= 115 deg L turn)
//   - Compresses a drive into a compact 72-byte (dist_m, signed_deg) commute fingerprint for zero-GPS "Confronto Tragitto"
// Pure logic, C# 2.0, caller-supplied time.
using System;
using System.Collections.Generic;
using Media.Core;

namespace Drive.Core
{
    public sealed class CornerEvent
    {
        public double DistanceM, SignedDeg, RadiusM, ApexKmh, PeakLatG;
        public bool IsRoundabout;
    }

    /// <summary>Zero-GPS route segmenter, roundabout detector, best-corner finder, and 72-byte commute fingerprinter.</summary>
    public sealed class RoadIntelligence
    {
        public const int YawSignal = 340;
        public const double YawFactor = 0.00145;        // rad/s per step around 2048, left positive (docs/66)
        public const double TurnThresholdRadS = 0.055;  // ~3.1 deg/s
        public const double CornerMinDeg = 25.0;
        public const double RoundaboutMinDeg = 115.0;
        public const int MaxFingerprintSegments = 18;   // 18 * 4 bytes = 72 bytes

        private double yawZero = CarScale.Rest;
        private int zeroSamples;
        private long prevMs = long.MinValue;
        private double xM, yM, headingRad, totalDistM;

        // Active segment tracking
        private bool inTurn;
        private int turnSign;
        private double straightDistM;
        private double turnDeg, turnDistM, turnApexKmh, turnPeakG, turnMaxYaw;

        private readonly List<CornerEvent> corners = new List<CornerEvent>();
        private readonly List<int> fpDist = new List<int>();
        private readonly List<int> fpDeg = new List<int>();
        private CornerEvent bestCorner;
        private int roundabouts;

        public double X { get { return xM; } }
        public double Y { get { return yM; } }
        public double HeadingDeg { get { return headingRad * 180.0 / Math.PI; } }
        public double DistanceM { get { return totalDistM; } }
        public double YawZero { get { return yawZero; } }
        public int Roundabouts { get { return roundabouts; } }
        public CornerEvent BestCorner { get { return bestCorner; } }
        public List<CornerEvent> Corners { get { return corners; } }

        public void Step(long nowMs, double kmh, double rawYaw, double latG)
        {
            if (double.IsNaN(kmh) || double.IsNaN(rawYaw)) { prevMs = nowMs; return; }

            // Strictly zero ONLY YawRate at standstills (never LongAccel/LatAccel!)
            if (kmh <= 0.1 && Math.Abs(rawYaw - CarScale.Rest) < 40)
            {
                zeroSamples++;
                double alpha = zeroSamples <= 20 ? 1.0 / zeroSamples : 0.05;
                yawZero = yawZero + alpha * (rawYaw - yawZero);
            }

            double dt = prevMs == long.MinValue ? 0 : (nowMs - prevMs) / 1000.0;
            prevMs = nowMs;
            if (dt <= 0 || dt > 2.5) return;

            double vMs = kmh / 3.6;
            double ds = vMs * dt;
            double yawRadS = kmh <= 0.5 ? 0 : (rawYaw - yawZero) * YawFactor;
            double dTheta = yawRadS * dt;

            // Midpoint dead-reckoning integration
            double mid = headingRad + 0.5 * dTheta;
            xM += ds * Math.Cos(mid);
            yM += ds * Math.Sin(mid);
            headingRad += dTheta;
            totalDistM += ds;

            if (kmh < 4.0) return;

            double absYaw = Math.Abs(yawRadS);
            int sign = yawRadS >= 0 ? 1 : -1;
            double absLatG = double.IsNaN(latG) ? 0 : Math.Abs(latG);

            if (!inTurn)
            {
                straightDistM += ds;
                if (absYaw >= TurnThresholdRadS)
                {
                    inTurn = true;
                    turnSign = sign;
                    turnDeg = dTheta * 180.0 / Math.PI;
                    turnDistM = ds;
                    turnApexKmh = kmh;
                    turnPeakG = absLatG;
                    turnMaxYaw = absYaw;
                }
            }
            else
            {
                if (absYaw >= TurnThresholdRadS * 0.65 && sign == turnSign)
                {
                    turnDeg += dTheta * 180.0 / Math.PI;
                    turnDistM += ds;
                    if (kmh < turnApexKmh) turnApexKmh = kmh;
                    if (absLatG > turnPeakG) turnPeakG = absLatG;
                    if (absYaw > turnMaxYaw) turnMaxYaw = absYaw;
                }
                else
                {
                    CloseTurn();
                    if (absYaw >= TurnThresholdRadS && sign != turnSign)
                    {
                        inTurn = true;
                        turnSign = sign;
                        turnDeg = dTheta * 180.0 / Math.PI;
                        turnDistM = ds;
                        turnApexKmh = kmh;
                        turnPeakG = absLatG;
                        turnMaxYaw = absYaw;
                    }
                    else
                    {
                        straightDistM += ds;
                    }
                }
            }
        }

        public void Finish()
        {
            if (inTurn) CloseTurn();
        }

        private void CloseTurn()
        {
            inTurn = false;
            double absDeg = Math.Abs(turnDeg);
            if (absDeg >= CornerMinDeg && turnDistM >= 3.0)
            {
                CornerEvent ev = new CornerEvent();
                ev.DistanceM = totalDistM;
                ev.SignedDeg = turnDeg;
                ev.ApexKmh = turnApexKmh;
                ev.PeakLatG = turnPeakG;
                double rads = absDeg * Math.PI / 180.0;
                ev.RadiusM = rads > 0.05 ? turnDistM / rads : 999.0;
                // Italian LHD roundabout: sustained left (positive yaw) turn >= 115 deg
                ev.IsRoundabout = turnDeg >= RoundaboutMinDeg;
                if (ev.IsRoundabout) roundabouts++;
                corners.Add(ev);
                if (!ev.IsRoundabout && ev.ApexKmh >= 15.0 && (bestCorner == null || ev.PeakLatG > bestCorner.PeakLatG))
                    bestCorner = ev;

                if (fpDist.Count < MaxFingerprintSegments)
                {
                    fpDist.Add((int)Math.Round(Math.Min(65535, straightDistM + turnDistM)));
                    fpDeg.Add((int)Math.Round(Math.Max(-32767, Math.Min(32767, turnDeg))));
                    straightDistM = 0;
                }
            }
            else
            {
                straightDistM += turnDistM;
            }
        }

        /// <summary>72-byte commute fingerprint: up to 18 (ushort dist_m, short signed_deg) pairs.</summary>
        public byte[] Fingerprint()
        {
            byte[] buf = new byte[MaxFingerprintSegments * 4];
            for (int i = 0; i < fpDist.Count && i < MaxFingerprintSegments; i++)
            {
                ushort d = (ushort)Math.Max(0, Math.Min(65535, fpDist[i]));
                short a = (short)Math.Max(-32767, Math.Min(32767, fpDeg[i]));
                buf[4 * i] = (byte)(d & 0xFF);
                buf[4 * i + 1] = (byte)((d >> 8) & 0xFF);
                buf[4 * i + 2] = (byte)(a & 0xFF);
                buf[4 * i + 3] = (byte)((a >> 8) & 0xFF);
            }
            return buf;
        }

        /// <summary>Compares two 72-byte commute fingerprints (returns similarity 0..100%; >= 75% after >= 3 turns = same commute).</summary>
        public static double Match(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != 72 || b.Length != 72) return 0;
            int n = 0;
            double score = 0;
            for (int i = 0; i < MaxFingerprintSegments; i++)
            {
                int da = a[4 * i] | (a[4 * i + 1] << 8);
                int db = b[4 * i] | (b[4 * i + 1] << 8);
                short aa = (short)(a[4 * i + 2] | (a[4 * i + 3] << 8));
                short ab = (short)(b[4 * i + 2] | (b[4 * i + 3] << 8));
                if (da == 0 && aa == 0 && db == 0 && ab == 0) break;
                if (da == 0 || db == 0) break;
                n++;
                double dErr = Math.Abs(da - db) / Math.Max(30.0, Math.Max(da, db));
                double aErr = Math.Abs(aa - ab) / Math.Max(35.0, Math.Max(Math.Abs((int)aa), Math.Abs((int)ab)));
                double seg = Math.Max(0, 1.0 - 0.5 * dErr - 0.5 * aErr);
                if ((aa > 0) != (ab > 0)) seg *= 0.2;
                score += seg;
            }
            return n < 3 ? 0 : 100.0 * score / n;
        }
    }
}
