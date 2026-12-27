// CarWatch with a real thread and real time: reads only while seen, never on a unit that has just started, and takes old values off the screen.
using System;
using System.Collections.Generic;
using System.Threading;
using Media.Core;
using NavLink.Tests;
using Vp2Common;
using Vp2Media;

namespace Rehearsal
{
    public static class CarWatchTests
    {
        sealed class Car : ICarSource
        {
            public int Opens, Reads;
            public volatile int HangMs;
            public ulong Dna;
            public bool Open() { Opens++; return true; }
            public bool Read(int signal, out ulong raw)
            {
                Interlocked.Increment(ref Reads);
                if (HangMs > 0) Thread.Sleep(HangMs);
                raw = signal == CarScale.DnaSignal ? Dna : 100;
                return true;
            }
        }

        static void Quiet(string s) { }

        static bool Within(int ms, Func<bool> done)
        {
            int t0 = Environment.TickCount;
            while (Environment.TickCount - t0 < ms) { if (done()) return true; Thread.Sleep(10); }
            return done();
        }

        [Test]
        public static void WorkerOfTheCarReadsOnlyWhileSeenAndDropsValuesWhenItHangs()
        {
            Car car = new Car();
            CarWatch w = new CarWatch(car, null, 0, new LogLine(Quiet));
            int news = 0;
            w.Changed += delegate { Interlocked.Increment(ref news); };
            try
            {
                Thread.Sleep(200);
                Assert.Equal(0, car.Opens + car.Reads, "not seen yet: nothing is asked");
                w.Seen();
                Assert.True(Within(1000, delegate { return w.Glance.Water == 60 && w.Glance.Dna == DnaMode.Natural; }), "read");
                car.Dna = 2;
                Assert.True(Within(400, delegate { return w.Glance.Dna == DnaMode.Dynamic; }), "a turn is seen soon");
                Assert.Equal(2, news, "raised only for news");
                w.Pause();
                Thread.Sleep(250);
                int reads = car.Reads;
                car.Dna = 0;
                Thread.Sleep(400);
                Assert.Equal(reads, car.Reads, "another screen in front: no reads");
                w.Check(unchecked(Environment.TickCount + 60000));
                Assert.Equal(60, w.Glance.Water, "and silence is normal");
                w.Seen();
                Assert.True(Within(500, delegate { return w.Glance.Dna == DnaMode.Natural; }), "goes on");
                car.HangMs = 700;
                Thread.Sleep(300);
                w.Check(unchecked(Environment.TickCount + CarWatch.StaleMs));
                Assert.True(w.Glance == CarGlance.Nothing, "a hanging call: nothing old on the screen");
                car.HangMs = 0;
                Assert.True(Within(3000, delegate { return w.Glance.Water == 60; }), "and back when it answers");
            }
            finally { w.Stop(); }
        }

        [Test]
        public static void WorkerOfTheCarLeavesAUnitAloneThatHasJustStarted()
        {
            Car car = new Car();
            CarWatch w = new CarWatch(car, null, int.MaxValue, new LogLine(Quiet));
            w.Seen();
            Thread.Sleep(200);
            Assert.True(car.Opens == 0 && !w.May(80000), "nothing yet");
            w.Stop();
            w = new CarWatch(car, null, CarWatch.LeaveAloneMs, new LogLine(Quiet));
            Assert.True(!w.May(89999) && w.May(90000) && w.May(int.MinValue), "from a minute and a half on, also after 25 days");
        }

        [Test]
        public static void WorkerOfTheMadeUpCarTurnsTheSwitch()
        {
            SimulatedCar c = new SimulatedCar();
            CarWatch w = new CarWatch(c, delegate(long ms) { c.Now = ms * 100; }, 0, new LogLine(Quiet));       // a hundred times as fast
            List<DnaMode> seen = new List<DnaMode>();
            w.Changed += delegate { lock (seen) if (!seen.Contains(w.Glance.Dna)) seen.Add(w.Glance.Dna); };
            w.Seen();
            Assert.True(Within(4000, delegate { lock (seen) return seen.Contains(DnaMode.Dynamic) && seen.Contains(DnaMode.AllWeather); }), "as in the stick test");
            w.Stop();
        }
    }
}
