// Track 5.2 "Doctor Alfa" Hardware Telemetry & FGA AUTOSAR DEM 24-bit UDS DTC Decoder (Rule 1 & Rule 9 gated, NOT in shipped build):
//   - Decodes 24-bit ISO-14229 UDS DTCs extracted from 4010132_FGA/.../ssw_DiagServer.dll (.text 0x037348..0x0374fc, docs/69 V20)
//   - Combines verified FCA base DTCs (B-CAN/ECU timeouts, 4-ch speakers B1404/08/0C/3A, power/thermal, USB/antennas/mic/aux)
//     with full ISO-14229 FTB byte decoding (11/12/13/16/17/19/1A/4B/87/88)
//   - Parses stateless SLS0: hardware telemetry (docs/69 V16: IOCTL 2008 mV, 2003/2005 temps, 2001/1018 fan, 2007 wake, 2021 ign, 1050 load-shed)
//   - Read-only ssw_errLogAccess.dll worker-thread bindings (4,000 ms DSR1: timeout; NEVER imports sswClearErrors / sswControlStorage / sswSyncExternalErrorStore)
// Pure logic, C# 2.0.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Vp2Pending
{
    /// <summary>Stateless SLS0: PLS_IOControl opcodes (L7e_ssw_sysLifecycle.dll, STATIC, docs/69 V16; Rule 1 required).</summary>
    public static class SlsIoctl
    {
        public const string DeviceName = "SLS0:";
        public const int FanRpm = 1018;
        public const int LoadShedding = 1050;
        public const int FanStatus = 2001;
        public const int TempMain = 2003;
        public const int TempAmp = 2005;
        public const int WakeupReason = 2007;
        public const int VoltageUbattMili = 2008;
        public const int IgnState = 2021;

        public static string WakeupName(int reason)
        {
            switch (reason)
            {
                case 1: return "On/Off";
                case 2: return "IGN";
                case 4: return "PLTF_STP";
                case 6: return "B-CAN";
                default: return "Code " + reason.ToString();
            }
        }
    }

    public sealed class SlsTelemetry
    {
        public int BatteryMv;
        public int[] ThermistorsC = new int[4];
        public int FanRpm;
        public int WakeupReason;
        public int LoadSheddingLevel;

        public double BatteryVolts { get { return BatteryMv / 1000.0; } }
        public bool OverTemp { get { for (int i = 0; i < 4; i++) if (ThermistorsC[i] >= 80) return true; return false; } }
        public string WakeupLabel { get { return SlsIoctl.WakeupName(WakeupReason); } }
    }

    /// <summary>One stored fault returned by ssw_errLogAccess.dll (DSR1:, 4 s timeout -> worker thread only).</summary>
    public sealed class DtcRecord
    {
        public uint Raw24;
        public byte Status;
        public byte Frequency;
        public int MileageKm;
        public string Timestamp = "";
    }

    public static class DtcDecoder
    {
        private static readonly char[] Prefix = { 'P', 'C', 'B', 'U' };
        private static readonly Dictionary<string, string> BaseNames = BuildBaseNames();
        private static readonly Dictionary<byte, string> FtbNames = BuildFtbNames();

        /// <summary>Verified FCA/VP2 AUTOSAR DEM base DTCs from ssw_DiagServer.dll (docs/69 §2.6 &amp; V20; speaker channel order INFERRED).</summary>
        private static Dictionary<string, string> BuildBaseNames()
        {
            Dictionary<string, string> d = new Dictionary<string, string>();
            // B-CAN & ECU communication timeouts
            d["U0019"] = "Linea B-CAN";
            d["U0101"] = "TCM — Centralina cambio TCT";
            d["U0121"] = "ABS/ESC — Centralina freni";
            d["U0140"] = "BCM — Body Computer";
            d["U0155"] = "IPC — Quadro strumenti";
            d["U0159"] = "PAM — Centralina sensori parcheggio";
            d["U1701"] = "ECM — Centralina motore";
            d["U1703"] = "IPC — Nodo quadro strumenti";
            d["U1706"] = "BSM — Nodo freni";
            // 4-channel speakers (exact FL/FR/RL/RR channel order INFERRED per docs/69 V20)
            d["B1404"] = "Altoparlante canale 1 (Ant. SX)";
            d["B1408"] = "Altoparlante canale 2 (Ant. DX)";
            d["B140C"] = "Altoparlante canale 3 (Post. SX)";
            d["B143A"] = "Altoparlante canale 4 (Post. DX)";
            // Power & thermal
            d["B1001"] = "Alimentazione batteria VP2";
            d["B210A"] = "Tensione sistema VP2";
            d["B142A"] = "Temperatura interna VP2";
            // USB, antennas, microphone, AUX
            d["B143D"] = "Antenna FM2 / Diversity";
            d["B1562"] = "Antenna FM1";
            d["B156B"] = "Microfono vivavoce";
            d["B1570"] = "Porta USB / VBUS";
            d["B1577"] = "Ingresso AUX sinistro";
            d["B1578"] = "Ingresso AUX destro";
            d["B1579"] = "Ingresso AUX massa";
            d["B157A"] = "Ingresso AUX rilevamento";
            return d;
        }

        /// <summary>ISO-14229 Failure Type Byte (FTB) descriptions (docs/69 §2.6).</summary>
        private static Dictionary<byte, string> BuildFtbNames()
        {
            Dictionary<byte, string> f = new Dictionary<byte, string>();
            f[0x11] = "corto a massa";
            f[0x12] = "corto a batteria";
            f[0x13] = "circuito aperto";
            f[0x16] = "tensione bassa";
            f[0x17] = "tensione alta";
            f[0x19] = "sovracorrente";
            f[0x1A] = "resistenza bassa";
            f[0x4B] = "sovratemperatura";
            f[0x87] = "messaggio assente";
            f[0x88] = "bus off";
            return f;
        }

        /// <summary>Formats a 24-bit AUTOSAR DEM UDS DTC (e.g. 0xC15987 -> "U0159-87").</summary>
        public static string Format24Bit(uint raw24)
        {
            int cat = (int)((raw24 >> 22) & 0x3);
            int d1 = (int)((raw24 >> 20) & 0x3);
            int d234 = (int)((raw24 >> 8) & 0xFFF);
            int ftb = (int)(raw24 & 0xFF);
            return Prefix[cat].ToString() + d1.ToString() + d234.ToString("X3") + "-" + ftb.ToString("X2");
        }

        public static string DescribeFtb(byte ftb)
        {
            string s;
            return FtbNames.TryGetValue(ftb, out s) ? s : "";
        }

        public static string Describe(uint raw24)
        {
            string code = Format24Bit(raw24);
            string baseCode = code.Substring(0, 5);
            byte ftb = (byte)(raw24 & 0xFF);
            string part, detail;
            bool hasBase = BaseNames.TryGetValue(baseCode, out part);
            bool hasFtb = FtbNames.TryGetValue(ftb, out detail);
            if (hasBase && hasFtb) return code + ": " + part + " — " + detail;
            if (hasBase) return code + ": " + part;
            if (hasFtb) return code + ": DTC generico — " + detail;
            return code + ": DTC generico";
        }
    }

#if VP2_DOCTOR
    /// <summary>Rule-1 &amp; Rule-9 gated READ-ONLY P/Invoke surface for ssw_errLogAccess.dll (worker thread only: 4,000 ms DSR1: timeout).
    /// Mutating exports (sswClearErrors, sswControlStorage, sswSyncExternalErrorStore) are intentionally NEVER declared.</summary>
    internal static class ErrLogNative
    {
        public const int TimeoutMs = 4000;
        [DllImport("ssw_errLogAccess.dll")] internal static extern int sswInitErrorLogAccess();
        [DllImport("ssw_errLogAccess.dll")] internal static extern int sswGetErrorList(IntPtr buf, ref int count);
        [DllImport("ssw_errLogAccess.dll")] internal static extern int sswGetErrorDetailByIndex(int index, IntPtr detailBuf);
        [DllImport("ssw_errLogAccess.dll")] internal static extern int sswGetErrorDetailByDtc(uint raw24, IntPtr detailBuf);
    }
#endif
}
