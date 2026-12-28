// Zero-cache Cofano overlays & Glance Mode for VP2Drive (docs/71 Track 2.2 & Track 2.3):
//   - TripDebrief: 5-second "Riepilogo a Motore Spento" card triggered on EngineSts 2->0 in P after > 0.5 km
//   - RecordCard: Standstill-only (VehicleSpeed == 0) Personal Best celebration card for 0-100 / 60-100 / 80-120
//   - GlanceLayout: Autostrada minimal view using zero-RAM native FONT_118R (142 px tabular digits)
//   - AlertCardLayout: Zero-cache DPF Regeneration & Indirect TPMS Tyre-Corner alert cards
// All rendered purely with Cofano gradient bands + native fonts (0 CAFE image cache slots). Pure logic, C# 2.0.
using System;
using System.Collections.Generic;
using System.Globalization;
using Media.Core;
using NavLink.Core;

namespace Drive.Core
{
    public enum GlanceMetric { Speed, Boost, Water }

    /// <summary>Immutable snapshot shown on the "Riepilogo a Motore Spento" card.</summary>
    public sealed class TripDebriefData
    {
        public double Km, AvgL100, PeakBoost, PeakPower, MaxG, MaxWater, DfcoPct;
        public string RecordNote = "";
    }

    /// <summary>Triggers a 5-second debrief card once when EngineSts transitions 2->0 while lever is in P after a real trip.</summary>
    public sealed class TripDebriefTracker
    {
        public const double MinTripKm = 0.5;
        public const int ShowMs = 5000;

        private bool engineRunning;
        private bool shownForStop;
        private long showUntil = long.MinValue;
        private TripDebriefData current;

        public TripDebriefData Current { get { return current; } }

        public bool Active(long now) { return current != null && now < showUntil; }

        public void Dismiss() { current = null; showUntil = long.MinValue; }

        public void Reset() { engineRunning = false; shownForStop = false; Dismiss(); }

        /// <summary>Returns true when a new debrief card just opened.</summary>
        public bool Update(long now, bool running, bool parked, TripDebriefData candidate)
        {
            if (running)
            {
                engineRunning = true;
                shownForStop = false;
                if (current != null) Dismiss();
                return false;
            }
            if (engineRunning && parked && !shownForStop && candidate != null && candidate.Km >= MinTripKm)
            {
                engineRunning = false;
                shownForStop = true;
                current = candidate;
                showUntil = now + ShowMs;
                return true;
            }
            if (!running) engineRunning = false;
            if (current != null && now >= showUntil) Dismiss();
            return false;
        }
    }

    /// <summary>Holds a new personal best until the car comes to a complete standstill (VehicleSpeed == 0) so it never distracts mid-pull.</summary>
    public sealed class StandstillRecordCard
    {
        public const int ShowMs = 4500;
        public string Discipline = "";
        public double NewSeconds, DeltaSeconds;

        private bool pending;
        private long showUntil = long.MinValue;

        public bool Pending { get { return pending; } }
        public bool Active(long now) { return !pending && showUntil != long.MinValue && now < showUntil; }

        public void Queue(string discipline, double newSeconds, double oldBest)
        {
            Discipline = discipline;
            NewSeconds = newSeconds;
            DeltaSeconds = double.IsNaN(oldBest) ? 0 : newSeconds - oldBest;
            pending = true;
            showUntil = long.MinValue;
        }

        /// <summary>Returns true on the tick the card activates at standstill.</summary>
        public bool Step(long now, double speedKmh)
        {
            if (pending && !double.IsNaN(speedKmh) && speedKmh <= 0.5)
            {
                pending = false;
                showUntil = now + ShowMs;
                return true;
            }
            if (showUntil != long.MinValue && now >= showUntil) showUntil = long.MinValue;
            return false;
        }

        public void Dismiss() { pending = false; showUntil = long.MinValue; }
    }

    /// <summary>Zero-cache Cofano renderers (0 CAFE slots) for Debrief, Record, Glance Mode, DPF Regen, and Tyre-Corner alerts.</summary>
    public static class CofanoCards
    {
        private const uint RossoAlfa = 0xFFC8102E, PureWhite = 0xFFFFFFFF;

        static readonly uint[] NightBands = { 0xFF1C0408, 0xFF200409, 0xFF24050A, 0xFF29050B, 0xFF2D050D, 0xFF31050E, 0xFF36060F, 0xFF3A0610 };
        static readonly uint[] DayBands = { 0xFFDFE0E5, 0xFFDDDDE3, 0xFFDADBDF, 0xFFD8D9DF, 0xFFD6D7DD, 0xFFD4D5DB, 0xFFD1D2D9, 0xFFCFD0D7 };

        static void Gradient(List<DrawOp> ops, bool night)
        {
            uint[] bands = night ? NightBands : DayBands;
            for (int i = 0; i < bands.Length; i++) ops.Add(Draw.Rect(0, i * 30, 400, 30, bands[i]));
        }

        static string Fmt(double v, int dec) { return double.IsNaN(v) ? "--" : v.ToString("F" + dec.ToString(), CultureInfo.InvariantCulture); }

        /// <summary>"Riepilogo a Motore Spento" 5-second debrief card.</summary>
        public static List<DrawOp> RenderDebrief(TripDebriefData d, bool night, string clock, Lang lang)
        {
            List<DrawOp> ops = new List<DrawOp>();
            CofanoColors c = CofanoColors.For(night);
            uint accent = night ? 0xFFFFC857 : 0xFF7A4600;
            uint divider = night ? 0xFF5A1824 : 0xFFB8BAC4;
            Gradient(ops, night);

            ops.Add(Draw.Rect(16, 12, 6, 22, RossoAlfa));
            ops.Add(Draw.Txt(28, 13, 270, 20, "FONT_20R", c.Main, lang == Lang.It ? "Riepilogo viaggio" : "Trip debrief", Align.Left));
            if (clock != null && clock.Length > 0) ops.Add(Draw.Txt(304, 11, 80, 22, "FONT_22R", c.Main, clock, Align.Right));
            ops.Add(Draw.Rect(16, 40, 368, 1, divider));

            // Row 1: Distance & Avg Consumption (large hero numbers)
            ops.Add(Draw.Txt(16, 48, 180, 16, "FONT_16R", c.Quiet, lang == Lang.It ? "Distanza" : "Distance", Align.Center));
            ops.Add(Draw.Txt(16, 68, 180, 38, "FONT_38R", c.Main, Fmt(d.Km, 1) + " km", Align.Center));
            ops.Add(Draw.Txt(204, 48, 180, 16, "FONT_16R", c.Quiet, lang == Lang.It ? "Consumo medio" : "Average fuel", Align.Center));
            ops.Add(Draw.Txt(204, 68, 180, 38, "FONT_38R", c.Main, Fmt(d.AvgL100, 1) + " l/100", Align.Center));

            ops.Add(Draw.Rect(16, 120, 368, 1, divider));

            // Row 2: 4 compact metrics (Peak Boost, Peak CV, Max G, DFCO %)
            string[] labels = lang == Lang.It
                ? new string[] { "Max turbo", "Max CV", "Max G", "Veleg. DFCO" }
                : new string[] { "Max boost", "Max hp", "Max G", "DFCO coast" };
            string[] values = new string[] { Fmt(d.PeakBoost, 1) + " b", Fmt(d.PeakPower, 0), Fmt(d.MaxG, 2), Fmt(d.DfcoPct, 0) + "%" };
            for (int i = 0; i < 4; i++)
            {
                int x = 10 + i * 95;
                ops.Add(Draw.Txt(x, 132, 92, 16, "FONT_16R", c.Quiet, labels[i], Align.Center));
                ops.Add(Draw.Txt(x, 154, 92, 24, "FONT_24R", i < 3 ? accent : c.Main, values[i], Align.Center));
            }

            // Footer: Max coolant + optional record badge
            string foot = d.RecordNote.Length > 0 ? d.RecordNote
                : (lang == Lang.It ? "Acqua max " : "Peak coolant ") + Fmt(d.MaxWater, 0) + " °C";
            ops.Add(Draw.Txt(16, 204, 368, 20, "FONT_20R", d.RecordNote.Length > 0 ? accent : c.Second, foot, Align.Center));
            return ops;
        }

        /// <summary>Standstill-only Personal Best record card.</summary>
        public static List<DrawOp> RenderRecord(string discipline, double seconds, double delta, bool night, Lang lang)
        {
            List<DrawOp> ops = new List<DrawOp>();
            CofanoColors c = CofanoColors.For(night);
            uint gold = night ? 0xFFFFC857 : 0xFF7A4600;
            uint good = night ? 0xFF3CE8B8 : 0xFF006650;
            Gradient(ops, night);

            ops.Add(Draw.Rect(110, 14, 180, 26, RossoAlfa));
            ops.Add(Draw.Txt(110, 17, 180, 20, "FONT_20R", PureWhite, lang == Lang.It ? "NUOVO RECORD" : "NEW RECORD", Align.Center));
            ops.Add(Draw.Txt(20, 50, 360, 22, "FONT_22R", c.Second, discipline, Align.Center));
            ops.Add(Draw.Txt(20, 82, 360, 62, "FONT_62R", gold, Fmt(seconds, 2) + " s", Align.Center));
            if (delta < -0.005)
                ops.Add(Draw.Txt(20, 170, 360, 26, "FONT_26R", good, delta.ToString("F2", CultureInfo.InvariantCulture) + " s", Align.Center));
            else
                ops.Add(Draw.Txt(20, 174, 360, 20, "FONT_20R", c.Quiet, lang == Lang.It ? "Primo tempo registrato" : "First recorded run", Align.Center));
            return ops;
        }

        /// <summary>Autostrada "Glance Mode": one giant zero-RAM FONT_118R number.</summary>
        public static List<DrawOp> RenderGlance(GlanceMetric metric, string value, bool night, string clock, Lang lang)
        {
            List<DrawOp> ops = new List<DrawOp>();
            CofanoColors c = CofanoColors.For(night);
            Gradient(ops, night);

            string unit = metric == GlanceMetric.Speed ? "km/h"
                : metric == GlanceMetric.Boost ? "bar" : "°C";
            string title = metric == GlanceMetric.Speed ? (lang == Lang.It ? "VELOCITÀ" : "SPEED")
                : metric == GlanceMetric.Boost ? "TURBO" : (lang == Lang.It ? "ACQUA" : "COOLANT");
            ops.Add(Draw.Txt(16, 12, 160, 18, "FONT_18R", c.Quiet, title, Align.Left));
            if (clock != null && clock.Length > 0) ops.Add(Draw.Txt(304, 11, 80, 22, "FONT_22R", c.Main, clock, Align.Right));
            ops.Add(Draw.Txt(10, 48, 380, 118, "FONT_118R", c.Main, value, Align.Center));
            ops.Add(Draw.Txt(100, 198, 200, 22, "FONT_22R", c.Second, unit, Align.Center));
            return ops;
        }

        /// <summary>Active DPF Regeneration alert card (0 CAFE slots).</summary>
        public static List<DrawOp> RenderDpfRegen(bool slowWarning, bool night, Lang lang)
        {
            List<DrawOp> ops = new List<DrawOp>();
            CofanoColors c = CofanoColors.For(night);
            uint amber = night ? 0xFFFFC857 : 0xFF7A4600;
            uint ember = night ? 0xFFFF5D2E : 0xFFC8102E;
            Gradient(ops, night);

            // Minimal monolith honeycomb icon built from crisp zero-cache rects
            ops.Add(Draw.Rect(142, 34, 116, 62, night ? 0xFF340C14 : 0xFFC5C7D0));
            ops.Add(Draw.Rect(146, 38, 108, 54, ember));
            for (int r = 0; r < 3; r++)
                for (int col = 0; col < 6; col++)
                    ops.Add(Draw.Rect(154 + col * 16, 44 + r * 16, 10, 10, night ? 0xFF28060C : 0xFFE6E7EC));

            ops.Add(Draw.Txt(16, 116, 368, 24, "FONT_24R", amber, lang == Lang.It ? "Rigenerazione DPF in corso" : "DPF regeneration active", Align.Center));
            string sub = slowWarning
                ? (lang == Lang.It ? "Non spegnere il motore se possibile" : "Keep driving to finish cycle")
                : (lang == Lang.It ? "Mantieni andatura costante" : "Maintain steady speed");
            ops.Add(Draw.Txt(16, 160, 368, 20, "FONT_20R", c.Second, sub, Align.Center));
            return ops;
        }

        /// <summary>Indirect TPMS Tyre-Corner Alert card (corner: 0=RR, 1=RL, 2=FR, 3=FL matching signals 346..349).</summary>
        public static List<DrawOp> RenderTyreAlert(int corner, double deltaPct, bool night, Lang lang)
        {
            List<DrawOp> ops = new List<DrawOp>();
            CofanoColors c = CofanoColors.For(night);
            uint amber = night ? 0xFFFFC857 : 0xFF7A4600;
            uint body = night ? 0xFF4C1C26 : 0xFFA6AAB6;
            uint wheelOk = night ? 0xFF6B3540 : 0xFF7D818E;
            uint wheelBad = night ? 0xFFFF4B55 : 0xFFC8102E;
            Gradient(ops, night);

            // Top-down minimal chassis outline centered at x=200, y=28..134
            ops.Add(Draw.Rect(172, 28, 56, 106, body));
            ops.Add(Draw.Rect(178, 46, 44, 62, night ? 0xFF1F060C : 0xFFD8D9DF));
            // 4 wheel blocks: 0=RR(right,bottom), 1=RL(left,bottom), 2=FR(right,top), 3=FL(left,top)
            int[] wx = { 232, 154, 232, 154 }, wy = { 102, 102, 36, 36 };
            for (int i = 0; i < 4; i++) ops.Add(Draw.Rect(wx[i], wy[i], 14, 26, i == corner ? wheelBad : wheelOk));

            string name = corner == 3 ? (lang == Lang.It ? "Anteriore sinistra" : "Front left")
                : corner == 2 ? (lang == Lang.It ? "Anteriore destra" : "Front right")
                : corner == 1 ? (lang == Lang.It ? "Posteriore sinistra" : "Rear left")
                : (lang == Lang.It ? "Posteriore destra" : "Rear right");
            ops.Add(Draw.Txt(16, 148, 368, 22, "FONT_22R", amber, lang == Lang.It ? "Controllare pressione gomma" : "Check tyre pressure", Align.Center));
            ops.Add(Draw.Txt(16, 182, 368, 22, "FONT_22R", c.Main, name + " (+" + Fmt(deltaPct, 2) + "%)", Align.Center));
            return ops;
        }
    }
}
