// How hot the turbocharger probably is (docs/70 §6): no signal of the car says it, so it is taken from the turbo pressure, averaged over about the last minute. After hard driving its bearings want oil
// for a little longer, so the engine should idle before it is switched off. On the drive of 2026-12-26, an ordinary one, the average never went above 0.31 bar. Pure logic, C# 2.0.
using System;

namespace Drive.Core
{
    public sealed class TurboHeat
    {
        /// <summary>Bar, averaged: hot from HotFrom on, and until it is down to CoolTo. A rule of thumb (INFERRED): idling for half a minute to a minute after a motorway or a hard climb.</summary>
        public const double HotFrom = 0.45, CoolTo = 0.30;
        /// <summary>The average forgets with this time; nobody is asked to wait longer than MostS.</summary>
        public const int TauS = 60, MostS = 60;
        /// <summary>Readings further apart say nothing about the time between them: it counts as idling.</summary>
        public const int GapMs = 2000;

        private double heat;
        private long at = long.MinValue;
        private bool hot;

        public bool Hot { get { return hot; } }
        public double Heat { get { return heat; } }

        /// <summary>Seconds of idling until it is cool; 0: it is.</summary>
        public int Seconds { get { return heat <= CoolTo ? 0 : Math.Min(MostS, (int)Math.Ceiling(TauS * Math.Log(heat / CoolTo))); } }

        /// <summary>bar: NaN if the car sent none.</summary>
        public void Add(long ms, double bar)
        {
            if (double.IsNaN(bar)) return;
            if (at == long.MinValue) { at = ms; return; }
            long gap = ms - at;
            at = ms;
            double keep = Math.Exp(-gap / 1000.0 / TauS);
            heat = heat * keep + (gap > GapMs ? 0 : bar * (1 - keep));
            hot = heat > (hot ? CoolTo : HotFrom);
        }
    }
}
