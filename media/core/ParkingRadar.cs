// Camera-Free Cofano Rear Parking Radar (docs/71 Track 1 Stage 1A): pure-logic state machine and 400x240 Cofano layout.
// Uses only DEVICE-verified read-only CAN signals from the 27 Dec S1/S2 scan (docs/66):
//   273 ReverseGearSts, 234 ShiftLeverPosition, 117 NSPControlSts, 116 NSPFailSts,
//   115 LHRNSPBuzzerReqSts, 114 RHRNSPBuzzerReqSts, 118 LHRPulsePeriodTimeSts, 119 RHRPulsePeriodTimeSts.
// Shared by both VP2Drive and VP2Media. Pure logic, C# 2.0, caller-supplied time.
using System;
using System.Collections.Generic;
using NavLink.Core;

namespace Media.Core
{
    /// <summary>Signal numbers, band mapping, and timing constants of the rear parking radar (docs/66, docs/71).</summary>
    public static class ParkingRadar
    {
        public const int ReverseGearSts = 273, ShiftLeverPosition = 234;
        public const int RHRNSPBuzzerReqSts = 114, LHRNSPBuzzerReqSts = 115, NSPFailSts = 116, NSPControlSts = 117, LHRPulsePeriodTimeSts = 118, RHRPulsePeriodTimeSts = 119;
        public const int LeverReverse = 2, ControlActive = 0, ControlRest = 3, NoObstacle = 15, NotSent = 0;
        /// <summary>Stay up briefly after leaving Reverse so rapid R -> N/D -> R shifts do not flicker.</summary>
        public const int ExitDebounceMs = 400;
        /// <summary>In R without a word from the sensors for so long: they are not available.</summary>
        public const int SilentMs = 1500;
        public const int BandClear = 0, BandFar = 1, BandMedium = 2, BandClose = 3, BandStop = 4;

        /// <summary>Maps raw LHR/RHRPulsePeriodTimeSts (15 clear, 10 far .. 1 closest) to a visual band 0..4.</summary>
        public static int BandOf(ulong raw)
        {
            if (raw == 0 || raw > 10) return BandClear;
            if (raw >= 8) return BandFar;
            if (raw >= 5) return BandMedium;
            if (raw >= 2) return BandClose;
            return BandStop;
        }

        public static int ClampRaw(ulong raw) { return raw > NoObstacle ? NoObstacle : (int)raw; }
    }

    /// <summary>Immutable snapshot of the rear parking radar at one moment.</summary>
    public sealed class ParkingState
    {
        public static readonly ParkingState Off = new ParkingState(false, false, false, false, false, false, ParkingRadar.NoObstacle, ParkingRadar.NoObstacle);

        public readonly bool Active, InReverse, SensorActive, Fault, BeepLeft, BeepRight;
        /// <summary>The sensors work and say something about both sides. Only then may the screen say that the way is clear: a signal that is not sent reads 0, and one at rest 15.</summary>
        public readonly bool Known;
        public readonly int RawLeft, RawRight, LeftBand, RightBand, WorstBand;

        public ParkingState(bool active, bool inReverse, bool sensorActive, bool fault, bool beepLeft, bool beepRight, int rawLeft, int rawRight)
        {
            Active = active;
            InReverse = inReverse;
            SensorActive = sensorActive;
            Fault = fault;
            BeepLeft = beepLeft;
            BeepRight = beepRight;
            RawLeft = rawLeft;
            RawRight = rawRight;
            Known = sensorActive && rawLeft > ParkingRadar.NotSent && rawRight > ParkingRadar.NotSent;
            LeftBand = active && !fault ? ParkingRadar.BandOf((ulong)(rawLeft < 0 ? 0 : rawLeft)) : ParkingRadar.BandClear;
            RightBand = active && !fault ? ParkingRadar.BandOf((ulong)(rawRight < 0 ? 0 : rawRight)) : ParkingRadar.BandClear;
            WorstBand = Math.Max(LeftBand, RightBand);
        }

        /// <summary>True when both snapshots draw the exact same screen.</summary>
        public bool Same(ParkingState o)
        {
            if (ReferenceEquals(this, o)) return true;
            if (o == null) return false;
            return Active == o.Active && Fault == o.Fault && Known == o.Known && LeftBand == o.LeftBand && RightBand == o.RightBand;
        }
    }

    /// <summary>Polls the reverse trigger and, only while engaged or debouncing, the six rear parking sensor signals.</summary>
    public sealed class ParkingTracker
    {
        public delegate bool RawReader(int signal, out ulong raw);

        private ParkingState state = ParkingState.Off;
        private bool engaged, sent;             // sent: the sensors have said something since R was engaged
        private long exitAt = long.MinValue, silentAt = long.MinValue;

        public ParkingState State { get { return state; } }

        public void Reset()
        {
            engaged = sent = false;
            exitAt = silentAt = long.MinValue;
            state = ParkingState.Off;
        }

        /// <summary>Reads the car at `now` ms. True when the visible radar state changed.</summary>
        public bool Step(long now, RawReader read)
        {
            ulong rawRev, rawLev;
            bool rev = (read(ParkingRadar.ReverseGearSts, out rawRev) && rawRev == 1)
                || (read(ParkingRadar.ShiftLeverPosition, out rawLev) && rawLev == ParkingRadar.LeverReverse);

            if (!rev && !engaged)
            {
                if (!state.Active) return false;
                state = ParkingState.Off;
                return true;
            }
            if (rev)
            {
                engaged = true;
                exitAt = long.MinValue;
            }
            else
            {
                if (exitAt == long.MinValue) exitAt = now;
                if (now - exitAt >= ParkingRadar.ExitDebounceMs)
                {
                    bool changed = state.Active;
                    Reset();
                    return changed;
                }
            }

            ulong ctrl, fail, bL, bR, rawL, rawR;
            bool sensorActive = read(ParkingRadar.NSPControlSts, out ctrl) && ctrl == ParkingRadar.ControlActive;
            bool fault = read(ParkingRadar.NSPFailSts, out fail) && fail != 0;
            bool beepL = read(ParkingRadar.LHRNSPBuzzerReqSts, out bL) && bL == 1;
            bool beepR = read(ParkingRadar.RHRNSPBuzzerReqSts, out bR) && bR == 1;
            int left = read(ParkingRadar.LHRPulsePeriodTimeSts, out rawL) ? ParkingRadar.ClampRaw(rawL) : ParkingRadar.NotSent;
            int right = read(ParkingRadar.RHRPulsePeriodTimeSts, out rawR) ? ParkingRadar.ClampRaw(rawR) : ParkingRadar.NotSent;

            if (left != ParkingRadar.NotSent || right != ParkingRadar.NotSent) sent = true;
            if (!sent) return false;                                             // a car without sensors: no radar at all
            ParkingState next = new ParkingState(true, rev, sensorActive, fault, beepL, beepR, left, right);
            if (next.Known || next.WorstBand != ParkingRadar.BandClear) silentAt = long.MinValue;
            else if (!rev) return false;                                         // out of R they fall silent: what was there stays until the radar goes
            else if (silentAt == long.MinValue) silentAt = now;
            else if (now - silentAt >= ParkingRadar.SilentMs) next = new ParkingState(true, rev, sensorActive, true, beepL, beepR, left, right);
            bool visualChanged = !next.Same(state);
            state = next;
            return visualChanged;
        }
    }

    /// <summary>400x240 Cofano Rear Parking Radar layout: 8-band Cofano gradient + 3 compact opaque patches (~40.4k px/frame) + native fonts.</summary>
    public static class ParkingLayout
    {
        public const int Width = CofanoLayout.Width, Height = CofanoLayout.Height;
        public const int BandHeight = 30;
        public const int CarX = 108, CarY = 0, CarW = 184, CarH = 114;
        public const int LeftX = 92, RightX = 200, SectorY = 114, SectorW = 108, SectorH = 90;
        public const int FaultX = 146, FaultY = 120, FaultW = 108, FaultH = 76;

        /// <summary>Must match media/parking/make.js BANDS (tested in tools/tests/test_drive_app.py).</summary>
        public static readonly uint[] NightBands = { 0xFF1C0408, 0xFF200409, 0xFF24050A, 0xFF29050B, 0xFF2D050D, 0xFF31050E, 0xFF36060F, 0xFF3A0610 };
        public static readonly uint[] DayBands = { 0xFFDFE0E5, 0xFFDDDDE3, 0xFFDADBDF, 0xFFD8D9DF, 0xFFD6D7DD, 0xFFD4D5DB, 0xFFD1D2D9, 0xFFCFD0D7 };

        private const uint RossoAlfa = 0xFFC8102E, PureWhite = 0xFFFFFFFF;

        public static uint ZoneColor(int band, bool night)
        {
            if (band == ParkingRadar.BandFar) return night ? 0xFF3CE8B8 : 0xFF006650;
            if (band == ParkingRadar.BandMedium) return night ? 0xFFFFC857 : 0xFF7A4600;
            if (band == ParkingRadar.BandClose) return night ? 0xFFFF7B54 : 0xFFA81E0A;
            if (band == ParkingRadar.BandStop) return night ? 0xFFFF4B55 : 0xFFA80D25;
            return CofanoColors.For(night).Quiet;
        }

        public static string StatusText(ParkingState s, Lang lang)
        {
            if (s.Fault) return lang == Lang.It ? "Sensori parcheggio non disponibili" : "Parking sensors unavailable";
            if (s.WorstBand == ParkingRadar.BandStop) return "STOP";
            if (s.WorstBand == ParkingRadar.BandClose) return lang == Lang.It ? "Vicino" : "Close";
            if (s.WorstBand == ParkingRadar.BandMedium) return lang == Lang.It ? "Attenzione" : "Caution";
            if (s.WorstBand == ParkingRadar.BandFar) return lang == Lang.It ? "Lontano" : "Far";
            return !s.Known ? "" : lang == Lang.It ? "Libero" : "Clear";
        }

        public static List<DrawOp> Render(ParkingState s, bool night, string clock, Lang lang)
        {
            List<DrawOp> ops = new List<DrawOp>();
            CofanoColors c = CofanoColors.For(night);
            uint[] bands = night ? NightBands : DayBands;
            for (int i = 0; i < bands.Length; i++) ops.Add(Draw.Rect(0, i * BandHeight, Width, BandHeight, bands[i]));

            // 3D Giulietta rear and proximity arcs (or fault icon) drawn before all text.
            ops.Add(Draw.Img("pk_car" + c.Suffix, CarX, CarY, CarW, CarH));
            if (s.Fault) ops.Add(Draw.Img("pk_fault" + c.Suffix, FaultX, FaultY, FaultW, FaultH));
            else
            {
                ops.Add(Draw.Img("pk_l" + s.LeftBand.ToString() + c.Suffix, LeftX, SectorY, SectorW, SectorH));
                ops.Add(Draw.Img("pk_r" + s.RightBand.ToString() + c.Suffix, RightX, SectorY, SectorW, SectorH));
            }

            // Top bar: crimson R pill + label on the left, live clock on the right.
            ops.Add(Draw.Rect(12, 11, 24, 24, RossoAlfa));
            ops.Add(Draw.Txt(12, 13, 24, 20, "FONT_20R", PureWhite, "R", Align.Center));
            ops.Add(Draw.Txt(40, 15, 66, 16, "FONT_16R", c.Quiet, lang == Lang.It ? "RETRO" : "REV", Align.Left));
            if (clock != null && clock.Length > 0) ops.Add(Draw.Txt(304, 11, 80, 22, "FONT_22R", c.Main, clock, Align.Right));

            // Flank orientation labels (L/R or SX/DX), highlighting whichever side detects an obstacle.
            if (!s.Fault)
            {
                ops.Add(Draw.Txt(12, 148, 72, 18, "FONT_18R", ZoneColor(s.LeftBand, night), lang == Lang.It ? "SX" : "L", Align.Center));
                ops.Add(Draw.Txt(316, 148, 72, 18, "FONT_18R", ZoneColor(s.RightBand, night), lang == Lang.It ? "DX" : "R", Align.Center));
            }

            // Bottom status banner: bold crimson STOP pill at band 4, fault warning, or graduated text.
            string text = StatusText(s, lang);
            if (s.Fault)
                ops.Add(Draw.Txt(16, 209, 368, 18, "FONT_18R", ZoneColor(ParkingRadar.BandMedium, night), text, Align.Center));
            else if (s.WorstBand == ParkingRadar.BandStop)
            {
                ops.Add(Draw.Rect(140, 205, 120, 30, RossoAlfa));
                ops.Add(Draw.Txt(140, 207, 120, 26, "FONT_26R", PureWhite, text, Align.Center));
            }
            else
                ops.Add(Draw.Txt(20, 208, 360, 22, "FONT_22R", s.WorstBand == 0 ? c.Second : ZoneColor(s.WorstBand, night), text, Align.Center));

            return ops;
        }
    }
}
