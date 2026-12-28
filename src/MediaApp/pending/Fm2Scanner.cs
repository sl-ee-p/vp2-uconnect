// Track 3.3 Second Tuner (FM2, 0x8000000 DEVICE) Smarts (Rule-9 gated, NOT in shipped build):
//   - "Trova Frequenza Silenziosa": picks the center of the widest dead-quiet FM gap (87.5..108.0 MHz, 0.1 MHz steps)
//   - Silent Italian TA / TP Traffic Pill & RDS Clock Watchdog
//   - CodingDataGet (+0x04 uint32 HW) FM2 presence helper & 0-indexed docs/58 bounds guard (<= 50 stations)
// Pure logic, C# 2.0.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Vp2Pending
{
    public sealed class FmStation
    {
        public int Khz;           // e.g. 87900 for 87.9 MHz
        public int FieldStrength; // 0..100
        public string Name = "";
        public bool TaActive;
    }

    public static class Fm2Advisor
    {
        public const int MinKhz = 87500, MaxKhz = 108000, StepKhz = 100;
        public const int MaxListBatch = 50; // HS_RADAMFMWRAPPER.DLL hard cap (docs/69 A26)

        /// <summary>Finds the quietest empty FM frequency (kHz): minimizes adjacent-channel splatter, breaking quiet ties by widest gap to the nearest occupied station.</summary>
        public static int QuietestFrequencyKhz(List<FmStation> scanned)
        {
            if (scanned == null || scanned.Count == 0) return 87900;
            int bestKhz = 87900;
            double bestNoise = double.MaxValue;
            int bestNearest = -1;
            for (int f = MinKhz; f <= MaxKhz; f += StepKhz)
            {
                double noise = 0;
                int nearest = int.MaxValue;
                for (int i = 0; i < scanned.Count; i++)
                {
                    int dist = Math.Abs(f - scanned[i].Khz);
                    if (dist < nearest) nearest = dist;
                    int sig = Math.Max(1, scanned[i].FieldStrength);
                    if (dist == 0) noise += sig * 100.0;
                    else if (dist <= 100) noise += sig * 25.0;
                    else if (dist <= 200) noise += sig * 6.0;
                    else if (dist <= 400) noise += sig * 0.5;
                }
                if (noise < bestNoise - 1e-9 || (Math.Abs(noise - bestNoise) <= 1e-9 && nearest > bestNearest))
                {
                    bestNoise = noise;
                    bestNearest = nearest;
                    bestKhz = f;
                }
            }
            return bestKhz;
        }

        /// <summary>Returns the Italian TA station name if an active traffic bulletin is detected on FM2 while listening to BT.</summary>
        public static string ActiveTrafficStation(List<FmStation> scanned)
        {
            if (scanned == null) return "";
            for (int i = 0; i < scanned.Count; i++)
                if (scanned[i].TaActive) return scanned[i].Name.Length > 0 ? scanned[i].Name : (scanned[i].Khz / 1000.0).ToString("F1") + " FM";
            return "";
        }

        /// <summary>Silent RDS clock drift check: true when unit clock differs from RDS time by more than 90 seconds.</summary>
        public static bool ClockDrifted(DateTime unitClock, DateTime rdsClock)
        {
            return Math.Abs((unitClock - rdsClock).TotalSeconds) > 90.0;
        }

        /// <summary>Decodes amFmTunerCodingDataGet 13-byte struct (+0x04 uint32 HW: non-zero = Double Tuner FM2, docs/69 A26).</summary>
        public static bool HasSecondTuner(byte[] coding13)
        {
            if (coding13 == null || coding13.Length < 8) return false;
            uint hw = (uint)(coding13[4] | (coding13[5] << 8) | (coding13[6] << 16) | (coding13[7] << 24));
            return hw > 1;
        }

        /// <summary>Enforces 0-indexed HS_RADAMFMWRAPPER.DLL bounds (Pos >= 0, Pos + Count &lt;= min(listSize, 50), docs/69 A26).</summary>
        public static int SafeReadCount(int pos, int requested, int listSize)
        {
            if (pos < 0 || requested <= 0 || listSize <= 0 || pos >= listSize) return 0;
            int cap = Math.Min(listSize, MaxListBatch) - pos;
            return cap > 0 ? Math.Min(requested, cap) : 0;
        }
    }

#if VP2_FM2
    /// <summary>100% pure-C FM2 wrapper exports (zero C++ shim, immune to docs/58; ACS port 5287 coexistence UNKNOWN until rehearsed).</summary>
    internal static class Fm2Native
    {
        [DllImport("HS_RADAMFMWRAPPER.DLL")] internal static extern bool amFmTunerCodingDataGet(byte[] coding13);
        [DllImport("HS_RADAMFMWRAPPER.DLL")] internal static extern bool amFmTunerTAStateGet(out int taState);
        [DllImport("HS_RADAMFMWRAPPER.DLL")] internal static extern bool amFmTunerFmListStationsGet(uint pos, uint count, IntPtr buf);
    }
#endif
}
