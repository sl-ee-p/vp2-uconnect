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
        public const int LeverReverse = 2, ControlActive = 0, ControlRest = 3, NoObstacle = 15, NotSent = 0, Nearest = 1, Farthest = 10;
        /// <summary>Stay up briefly after leaving Reverse so rapid R -> N/D -> R shifts do not flicker.</summary>
        public const int ExitDebounceMs = 400;
        /// <summary>In R without a word from the sensors for so long: they are not available.</summary>
        public const int SilentMs = 1500;
        public const int BandClear = 0, BandFar = 1, BandMedium = 2, BandClose = 3, BandStop = 4;

        /// <summary>One side: 1 the nearest .. 10, 15 nothing there, 0 not sent. The car sends one distance for both sides (118 and 119 have never differed) and says with 114 and 115 on which of them it is.
        /// The distance is the pause between two tones, so at the very nearest it is 0, one long tone (DEVICE, 29 Dec): only a 0 without a tone is a signal that is not sent.</summary>
        public static int Side(int raw, int other, bool beeps, bool otherBeeps)
        {
            if (!beeps) return otherBeeps && raw == other ? NoObstacle : raw;
            if (raw == NotSent) return Nearest;
            return raw > Farthest && raw < NoObstacle ? Farthest : raw;
        }

        /// <summary>Maps one side's distance (15 clear, 10 far .. 1 closest) to a visual band 0..4.</summary>
        public static int BandOf(ulong raw)
        {
            if (raw == 0 || raw > 10) return BandClear;
            if (raw >= 8) return BandFar;
            if (raw >= 5) return BandMedium;
            if (raw >= 2) return BandClose;
            return BandStop;
        }

        /// <summary>How near, as the car counts and as the picture shows it: 1 the nearest .. 10; 0: nothing there.</summary>
        public static int StepOf(int raw) { return raw >= 1 && raw <= 10 ? raw : 0; }

        public static int ClampRaw(ulong raw) { return raw > NoObstacle ? NoObstacle : (int)raw; }
    }

    /// <summary>Immutable snapshot of the rear parking radar at one moment.</summary>
    public sealed class ParkingState
    {
        public static readonly ParkingState Off = new ParkingState(false, false, false, false, false, false, ParkingRadar.NoObstacle, ParkingRadar.NoObstacle);

        public readonly bool Active, InReverse, SensorActive, Fault, BeepLeft, BeepRight;
        /// <summary>The sensors work and say something about both sides. Only then may the screen say that the way is clear: a signal that is not sent reads 0, and one at rest 15.</summary>
        public readonly bool Known;
        /// <summary>RawLeft, RawRight: as ParkingRadar.Side gives them.</summary>
        public readonly int RawLeft, RawRight, LeftStep, RightStep, LeftBand, RightBand, WorstBand;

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
            LeftStep = active && !fault ? ParkingRadar.StepOf(rawLeft) : 0;
            RightStep = active && !fault ? ParkingRadar.StepOf(rawRight) : 0;
            LeftBand = active && !fault ? ParkingRadar.BandOf((ulong)(rawLeft < 0 ? 0 : rawLeft)) : ParkingRadar.BandClear;
            RightBand = active && !fault ? ParkingRadar.BandOf((ulong)(rawRight < 0 ? 0 : rawRight)) : ParkingRadar.BandClear;
            WorstBand = Math.Max(LeftBand, RightBand);
        }

        /// <summary>True when both snapshots draw the exact same screen.</summary>
        public bool Same(ParkingState o)
        {
            if (ReferenceEquals(this, o)) return true;
            if (o == null) return false;
            return Active == o.Active && Fault == o.Fault && Known == o.Known && LeftStep == o.LeftStep && RightStep == o.RightStep;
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
            int both = left;
            left = ParkingRadar.Side(left, right, beepL, beepR);
            right = ParkingRadar.Side(right, both, beepR, beepL);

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

    /// <summary>The car from behind, and behind it a curtain of light that stands where the obstacle is, in the ten steps the car counts (media/parking/make.js). Left and right apart; at the same
    /// distance they are one.</summary>
    public static class ParkingLayout
    {
        public static uint TextColor(int band, bool night)
        {
            if (band == ParkingRadar.BandMedium) return night ? 0xFFFFC857 : 0xFF7A4600;
            if (band == ParkingRadar.BandClose) return night ? 0xFFFF7B54 : 0xFFA81E0A;
            if (band == ParkingRadar.BandStop) return night ? 0xFFFF4B55 : 0xFFA80D25;
            return CofanoColors.For(night).Main;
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
            Picture(ops, "ground", c);
            if (s.Fault) Picture(ops, "fault", c);
            else if (s.LeftStep == s.RightStep) { if (s.LeftStep > 0) Picture(ops, "b" + s.LeftStep.ToString(), c); }
            else
            {
                if (s.LeftStep > 0) Picture(ops, "l" + s.LeftStep.ToString(), c);
                if (s.RightStep > 0) Picture(ops, "r" + s.RightStep.ToString(), c);
            }

            ops.Add(Draw.Txt(16, 14, 100, 16, "FONT_16R", c.Quiet, lang == Lang.It ? "Retromarcia" : "Reversing", Align.Left));
            if (clock != null && clock.Length > 0) ops.Add(Draw.Txt(304, 11, 80, 22, "FONT_22R", c.Main, clock, Align.Right));

            string text = StatusText(s, lang);
            if (s.Fault) ops.Add(Draw.Txt(16, 208, 368, 18, "FONT_18R", TextColor(ParkingRadar.BandMedium, night), text, Align.Center));
            else if (s.WorstBand == ParkingRadar.BandStop) ops.Add(Draw.Txt(100, 198, 200, 34, "FONT_34R", TextColor(s.WorstBand, night), text, Align.Center));
            else if (text.Length > 0) ops.Add(Draw.Txt(100, 205, 200, 24, "FONT_24R", s.WorstBand == ParkingRadar.BandClear ? c.Second : TextColor(s.WorstBand, night), text, Align.Center));
            return ops;
        }

        static void Picture(List<DrawOp> ops, string name, CofanoColors c)
        {
            int i = Array.IndexOf(ParkingPictures.Name, name);
            ops.Add(Draw.Img("pk_" + name + c.Suffix, ParkingPictures.X[i], ParkingPictures.Y[i], ParkingPictures.W[i], ParkingPictures.H[i]));
        }
    }
}
