// A made-up drive of 40 seconds, over and over: for the rehearsal, the mock-ups and the stick probe's "demo" (docs/65 D6). The installed app never
// uses it (tools/tests/test_drive_app.py). Raw values are cut into the same steps as the car's.
using System;
using System.Collections.Generic;
using Media.Core;

namespace Vp2Common
{
    public sealed class SimulatedCar : ICarSource
    {
        /// <summary>Seconds, speed at the end (km/h), revs per km/h, turbo pressure (bar).</summary>
        static readonly double[] Drive = {
            3, 0, 0, 0,        2.6, 42, 105, 1.2,   0.5, 42, 60, 0,     3.4, 78, 60, 1.3,   0.5, 78, 41, 0,   4.5, 108, 41, 1.1,
            9, 110, 30, 0.3,   3, 88, 30, 0,        3, 90, 41, 0.4,     3, 40, 60, 0,       3.5, 0, 60, 0,    4, 0, 0, 0 };
        const int Idle = 850;
        /// <summary>The DNA switch, 10 s each; as in the car it goes back to Natural between the other two.</summary>
        static readonly ulong[] Switch = { 0, 0, 2, 0, 0, 3, 0, 0 };

        /// <summary>The other drive, for the pop-ups of the engine: the coolant gets warm at 20 s, the turbo works hard until the car parks at ParkedAt; the DNA switch stays where it is.</summary>
        private readonly bool events;
        public const int ParkedAt = 36000;

        public SimulatedCar() : this(false) { }
        public SimulatedCar(bool events)
        {
            this.events = events;
            Fixed[199] = 4; Fixed[100] = 87; Fixed[333] = 9800; Fixed[334] = 214;
        }

        /// <summary>What the car is asked for at this moment; the caller moves it on.</summary>
        public long Now;
        /// <summary>Signals that only change when somebody does something (docs/66): key, battery voltage, service, and what a test puts there. Others that are not driven read 0, as in the car.</summary>
        public readonly Dictionary<int, ulong> Fixed = new Dictionary<int, ulong>();
        /// <summary>False: a car that does not send its turbo pressure.</summary>
        public bool SendsBoost = true;

        public bool Open() { return true; }

        public bool Read(int signal, out ulong raw)
        {
            if (Fixed.TryGetValue(signal, out raw)) return true;
            double speed, revs, boost;
            At(Now, out speed, out revs, out boost);
            if (events && Now >= ParkedAt) { speed = boost = 0; revs = Idle; }
            else if (events) boost = 1.3;
            if (signal == CarScale.AlongSignal || signal == CarScale.AsideSignal)
            {
                double before, x;
                At(Math.Max(0, Now - 100), out before, out x, out x);
                double along = (speed - before) / 3.6 * 10, aside = speed < 20 ? 0 : 4.5 * Math.Sin(Now / 900.0);      // m/s²: bends
                raw = (ulong)(CarScale.Rest + (signal == CarScale.AlongSignal ? along : aside) / CarScale.AlongFactor);
                return true;
            }
            if (signal == CarScale.DnaSignal) { raw = events ? 0 : Switch[Now / 1000 % 80 / 10]; return true; }
            if (signal == CarScale.LeverSignal) { raw = speed > 0 ? 4u : (ulong)CarScale.Parked; return true; }
            if (signal == CarScale.WaterSignal && events) { raw = (ulong)(Math.Min(88, 40 + Now / 500) - CarScale.WaterOffset); return true; }
            if (signal == CarScale.WaterSignal) { raw = (ulong)(Math.Min(90, 24 + Now / 8000.0) - CarScale.WaterOffset); return true; }
            if (signal == CarScale.TorqueSignal) { raw = (ulong)(boost > 0 ? CarScale.FreeCold + boost * 80 : speed > 0 ? 0 : CarScale.FreeCold); return true; }
            if (signal == CarScale.FuelSignal) { raw = (ulong)((revs / 1500 + boost * revs / 180) / CarScale.FuelFactor); return true; }
            if (signal != CarScale.SpeedSignal && signal != CarScale.RevsSignal && signal != CarScale.BoostSignal) return true;           // raw is 0
            raw = signal == CarScale.SpeedSignal ? (ulong)(speed / CarScale.SpeedFactor) : signal == CarScale.RevsSignal ? (ulong)(revs / CarScale.RevsFactor) : (ulong)Math.Round(boost / CarScale.Car.BoostFactor);
            return signal != CarScale.BoostSignal || SendsBoost;
        }

        public static void At(long ms, out double speed, out double revs, out double boost)
        {
            double all = 0, from = 0;
            for (int i = 0; i < Drive.Length; i += 4) all += Drive[i];
            double t = ms / 1000.0 % all;
            int k = 0;
            while (t >= Drive[k]) { t -= Drive[k]; from = Drive[k + 1]; k += 4; }
            double part = t / Drive[k];
            speed = from + (Drive[k + 1] - from) * part;
            revs = Math.Max(Idle, speed * Drive[k + 2]);
            boost = Drive[k + 3] * Math.Min(1, t / 0.8);       // it builds up
        }
    }
}
