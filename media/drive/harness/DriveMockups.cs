// The driving data screen as draw lists for navlink/mockup/render.js: the app's own engine and layout on the simulated drive (docs/65).
// Usage: Drive.Harness.exe OUTDIR
using System;
using System.Collections.Generic;
using System.IO;
using Drive.Core;
using Media.Core;
using Media.Harness;
using NavLink.Core;
using Vp2DriveApp;

namespace Drive.Harness
{
    public static class DriveMockups
    {
        sealed class NoCar : ICarSource
        {
            public bool Open() { return false; }
            public bool Read(int signal, out ulong raw) { throw new InvalidOperationException("must not be read"); }
        }

        static void Quiet(string s) { }

        /// <summary>The picture after a drive of `ms`.</summary>
        public static DriveModel After(int ms, bool boost, Lang lang, DateTime local)
        {
            SimulatedCar car = new SimulatedCar();
            car.SendsBoost = boost;
            DriveEngine e = new DriveEngine(car, SimulatedCar.Scale(), lang, new LogLine(Quiet));
            for (int t = 0; t <= ms; t += DriveEngine.SampleMs) { car.Now = t; e.Step(t, local); }
            return e.Model;
        }

        /// <summary>Every kind of screen, by name.</summary>
        public static List<KeyValuePair<string, DriveModel>> Screens(Lang lang, bool night)
        {
            DateTime local = new DateTime(2026, 12, 26, night ? 21 : 11, 35, 0);
            List<KeyValuePair<string, DriveModel>> l = new List<KeyValuePair<string, DriveModel>>();
            l.Add(new KeyValuePair<string, DriveModel>("a_waiting", DriveEngine.Empty(local, lang)));
            l.Add(new KeyValuePair<string, DriveModel>("b_standing", After(2400, true, lang, local)));
            l.Add(new KeyValuePair<string, DriveModel>("c_launch", After(5200, true, lang, local)));
            l.Add(new KeyValuePair<string, DriveModel>("d_motorway", After(20000, true, lang, local)));
            l.Add(new KeyValuePair<string, DriveModel>("e_noturbo_launch", After(5200, false, lang, local)));
            l.Add(new KeyValuePair<string, DriveModel>("f_noturbo_brake", After(34400, false, lang, local)));
            DriveEngine none = new DriveEngine(new NoCar(), CarScale.Car, lang, new LogLine(Quiet));
            none.Step(0, local);
            l.Add(new KeyValuePair<string, DriveModel>("g_nodata", none.Model));
            return l;
        }

        public static int Main(string[] args)
        {
            Directory.CreateDirectory(args[0]);
            List<string> names = new List<string>();
            UnitFont meas = new UnitFont();
            foreach (Lang lang in new Lang[] { Lang.It, Lang.En })
                foreach (bool night in new bool[] { true, false })
                    foreach (KeyValuePair<string, DriveModel> s in Screens(lang, night))
                    {
                        string name = s.Key + "_" + lang.ToString().ToLowerInvariant() + (night ? "_night" : "_day");
                        names.Add(name);
                        File.WriteAllText(Path.Combine(args[0], name + ".json"), DrawJson.Of(name, "Drive", DriveLayout.Render(s.Value, meas)));
                    }
            File.WriteAllText(Path.Combine(args[0], "index.json"), "[\"" + string.Join("\",\"", names.ToArray()) + "\"]");
            return 0;
        }
    }
}
