// The driving data screen as draw lists for navlink/mockup/render.js: the app's own engine and layout on the simulated drive (docs/65).
// Usage: Drive.Harness.exe OUTDIR
// or:   Drive.Harness.exe --replay CAR_REC.TXT [slow]   a recorded drive through the app's own engine: what the trip and engine pages say at its end, and every sprint.
//                                                       slow: as while another app is on the screen
// or:   Drive.Harness.exe --health CAR_REC.TXT          a recording through the health page: every change of what it says
// or:   Drive.Harness.exe --parking CAR_REC.TXT         a recording through the rear parking radar in both DriveEngine and CarGlancer
// or:   Drive.Harness.exe --intel CAR_REC.TXT           Track 4 physics validation (TPMS, VGT, DPF, Road Intelligence, Virtual Dyno)
// or:   Drive.Harness.exe --dna OUTDIR    the pop-ups over the live page, every picture the player shows, and how long it stands (media/dna/build.sh)
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Drive.Core;
using Media.Core;
using Media.Harness;
using NavLink.Core;
using Vp2Common;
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

        /// <summary>Files that only live in memory.</summary>
        public sealed class Paper : ITextStore
        {
            public readonly Dictionary<string, List<string>> Files = new Dictionary<string, List<string>>();
            public int Saves;
            public string[] Load(string name) { return Files.ContainsKey(name) ? Files[name].ToArray() : null; }
            public void Save(string name, string line) { Saves++; Files[name] = new List<string>(new string[] { line }); }
            public void Append(string name, string line) { if (!Files.ContainsKey(name)) Files[name] = new List<string>(); Files[name].Add(line); }
        }

        /// <summary>A recording of the car (tools/vp2shot.py car rec:).</summary>
        sealed class Recorded : ICarSource
        {
            readonly List<int> numbers = new List<int>();
            readonly List<string[]> rows = new List<string[]>();
            int row;
            public Recorded(string path)
            {
                foreach (string line in File.ReadAllLines(path))
                {
                    string[] c = line.Trim().Split(' ');
                    if (c[0] == "ms") for (int i = 1; i < c.Length; i++) numbers.Add(int.Parse(c[i]));
                    else if (c.Length == numbers.Count + 1) rows.Add(c);
                }
            }
            public long End { get { return long.Parse(rows[rows.Count - 1][0]); } }
            public void At(long ms) { while (row + 1 < rows.Count && long.Parse(rows[row + 1][0]) <= ms) row++; }
            public bool Open() { return true; }
            public bool Read(int signal, out ulong raw)
            {
                raw = 0;
                int i = numbers.IndexOf(signal);
                return i >= 0 && ulong.TryParse(rows[row][i + 1], out raw);
            }
        }

        static int Replay(string path, bool slow)
        {
            Recorded car = new Recorded(path);
            Paper notes = new Paper();
            DriveEngine e = new DriveEngine(car, CarScale.Car, Lang.En, new LogLine(Console.WriteLine), notes);
            while (e.Page != DrivePage.Trip) e.Turn(false);
            DateTime begun = new DateTime(2026, 12, 26, 20, 33, 0);
            long t = 0;
            while (t <= car.End)
            {
                car.At(t);
                if (slow) t += e.Watch(t, begun.AddMilliseconds(t));
                else { e.Step(t, begun.AddMilliseconds(t)); t += DriveEngine.SampleMs; }
            }
            e.Resume();
            e.Step(t, begun.AddMilliseconds(t));
            Console.WriteLine("trip " + e.Model.Value + " km|" + e.Model.Under + "|" + e.Model.Under2 + "|" + string.Join("|", e.Model.SmallValues));
            while (e.Page != DrivePage.Engine) e.Turn(false);
            e.Step(t, begun.AddMilliseconds(t));
            Console.WriteLine("engine " + e.Model.Peak + " hp|" + string.Join("|", e.Model.SmallValues) + "|" + e.Model.Under);
            e.Flush(t);
            Console.WriteLine("wear " + notes.Files[WearLog.NowFile][0]);
            return 0;
        }

        static int ReplayHealth(string path)
        {
            Recorded car = new Recorded(path);
            DriveEngine e = new DriveEngine(car, CarScale.Car, Lang.En, new LogLine(Console.WriteLine));
            while (e.Page != DrivePage.Health) e.Turn(false);
            string before = "";
            for (long t = 0; t <= car.End; t += DriveEngine.SampleMs)
            {
                car.At(t);
                if (!e.Step(t, new DateTime(2026, 12, 27, 23, 0, 0).AddMilliseconds(t))) continue;
                DriveModel m = e.Model;
                string now = m.SmallLabels[2] + ": " + m.SmallValues[2] + "|service " + (m.Care[0] ? "near" : "far") + "|" + m.SmallValues[3] + "|" + m.SmallValues[5] + (m.Bonnet ? "|bonnet" : "");
                if (now != before) Console.WriteLine((t / 1000).ToString() + " s " + now);
                before = now;
            }
            return 0;
        }

        static string DescribeParking(ParkingState p)
        {
            if (!p.Active) return "off";
            if (p.Fault) return "fault";
            return "on L=" + p.LeftBand + "(" + p.RawLeft + ") R=" + p.RightBand + "(" + p.RawRight + ") " + ParkingLayout.StatusText(p, Lang.En)
                + " bL=" + (p.BeepLeft ? "1" : "0") + " bR=" + (p.BeepRight ? "1" : "0");
        }

        static int ReplayParking(string path)
        {
            Recorded dCar = new Recorded(path), mCar = new Recorded(path);
            DriveEngine de = new DriveEngine(dCar, CarScale.Car, Lang.En, new LogLine(Quiet));
            CarGlancer mg = new CarGlancer(mCar, new LogLine(Quiet));
            DateTime begun = new DateTime(2026, 12, 27, 22, 47, 52);
            string prevD = "off", prevM = "off";
            for (long t = 0; t <= dCar.End + 1000; t += DriveEngine.SampleMs)
            {
                dCar.At(t);
                de.Step(t, begun.AddMilliseconds(t));
                string nowD = DescribeParking(de.Model.Parking);
                if (nowD != prevD) { Console.WriteLine("drive " + t + " ms " + nowD); prevD = nowD; }
            }
            for (long t = 0; t <= mCar.End + 1000; t += CarGlancer.StepMs)
            {
                mCar.At(t);
                mg.Step(t);
                string nowM = DescribeParking(mg.Glance.Parking);
                if (nowM != prevM) { Console.WriteLine("media " + t + " ms " + nowM); prevM = nowM; }
            }
            return 0;
        }

        /// <summary>A page of the engine after a drive of `ms`, with some made-up trips from before.</summary>
        public static DriveModel PageAfter(int ms, DrivePage page, Lang lang, DateTime local, bool trips)
        {
            Paper p = new Paper();
            if (trips)
            {
                foreach (string s in new string[] { "2026-12-24 08:12:00;2026-12-24 08:39:00;14.210;1620;0.8810;92.4;1.31;0.41", "2026-12-24 18:03:00;2026-12-24 18:41:00;14.480;2280;1.0420;88.0;1.22;0.38",
                    "2026-12-25 10:20:00;2026-12-25 12:31:00;163.700;7860;8.9900;131.2;1.44;0.52", "2026-12-26 09:01:00;2026-12-26 09:08:00;2.310;420;-;51.0;0.90;0.29" })
                    p.Append(TripMeter.PastFile, "T2;" + s + ";end");
                p.Save(SprintTimer.File, "S2;11.32;4.05;end");
                p.Save(PullTimer.File, "P2;7.84;9.61;end");
            }
            SimulatedCar car = new SimulatedCar();
            DriveEngine e = new DriveEngine(car, CarScale.Car, lang, new LogLine(Quiet), p);
            while (e.Page != page) e.Turn(false);
            for (int t = 0; t <= ms; t += DriveEngine.SampleMs) { car.Now = t; e.Step(t, local.AddMilliseconds(t - ms)); }
            return e.Model;
        }

        public delegate void Change(SimulatedCar car);

        /// <summary>The health page after a drive of `ms`, on a car that `change` has done something to.</summary>
        public static DriveModel Health(int ms, Lang lang, DateTime local, Change change)
        {
            SimulatedCar car = new SimulatedCar();
            if (change != null) change(car);
            DriveEngine e = new DriveEngine(car, CarScale.Car, lang, new LogLine(Quiet));
            while (e.Page != DrivePage.Health) e.Turn(false);
            for (int t = 0; t <= ms; t += DriveEngine.SampleMs) { car.Now = t; e.Step(t, local.AddMilliseconds(t - ms)); }
            return e.Model;
        }

        /// <summary>The picture after a drive of `ms`.</summary>
        public static DriveModel After(int ms, bool boost, Lang lang, DateTime local)
        {
            SimulatedCar car = new SimulatedCar();
            car.SendsBoost = boost;
            DriveEngine e = new DriveEngine(car, CarScale.Car, lang, new LogLine(Quiet));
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
            l.Add(new KeyValuePair<string, DriveModel>("f_noturbo_brake", After(31400, false, lang, local)));
            DriveEngine none = new DriveEngine(new NoCar(), CarScale.Car, lang, new LogLine(Quiet));
            none.Step(0, local);
            l.Add(new KeyValuePair<string, DriveModel>("g_nodata", none.Model));
            l.Add(new KeyValuePair<string, DriveModel>("h_trip", PageAfter(760000, DrivePage.Trip, lang, local, true)));
            l.Add(new KeyValuePair<string, DriveModel>("i_trip_start", PageAfter(5000, DrivePage.Trip, lang, local, false)));
            l.Add(new KeyValuePair<string, DriveModel>("j_drives", PageAfter(760000, DrivePage.Drives, lang, local, true)));
            l.Add(new KeyValuePair<string, DriveModel>("k_drives_none", PageAfter(5000, DrivePage.Drives, lang, local, false)));
            l.Add(new KeyValuePair<string, DriveModel>("l_sprint_ready", PageAfter(2000, DrivePage.Sprint, lang, local, true)));
            l.Add(new KeyValuePair<string, DriveModel>("m_sprint_running", PageAfter(9000, DrivePage.Sprint, lang, local, true)));
            l.Add(new KeyValuePair<string, DriveModel>("n_sprint_done", PageAfter(16000, DrivePage.Sprint, lang, local, true)));
            l.Add(new KeyValuePair<string, DriveModel>("o_engine_cold", PageAfter(5200, DrivePage.Engine, lang, local, false)));
            l.Add(new KeyValuePair<string, DriveModel>("p_engine_warm", PageAfter(16 * 40000 + 8800, DrivePage.Engine, lang, local, false)));
            l.Add(new KeyValuePair<string, DriveModel>("q_engine_waiting", DriveEngine.Empty(local, lang, DrivePage.Engine)));
            l.Add(new KeyValuePair<string, DriveModel>("r_pull_ready", PageAfter(2000, DrivePage.Pull, lang, local, false)));
            l.Add(new KeyValuePair<string, DriveModel>("s_pull_running", PageAfter(12500, DrivePage.Pull, lang, local, true)));
            l.Add(new KeyValuePair<string, DriveModel>("t_pull_done", PageAfter(33000, DrivePage.Pull, lang, local, true)));
            l.Add(new KeyValuePair<string, DriveModel>("u_health", Health(560000, lang, local, null)));
            l.Add(new KeyValuePair<string, DriveModel>("v_health_care", Health(20000, lang, local, delegate(SimulatedCar c) { c.Fixed[CarHealth.GlowPlugFailSts] = 1; c.Fixed[CarHealth.DaysToService] = 12; })));
            l.Add(new KeyValuePair<string, DriveModel>("w_health_door", Health(20000, lang, local, delegate(SimulatedCar c) { c.Fixed[193] = 1; })));
            l.Add(new KeyValuePair<string, DriveModel>("x_health_open", Health(20000, lang, local, delegate(SimulatedCar c)
            {
                for (int i = 0; i < 5; i++) c.Fixed[CarHealth.DriverDoorSts + i] = 1;
                c.Fixed[CarHealth.BatteryLampSts] = c.Fixed[CarHealth.OilPressureSts] = c.Fixed[CarHealth.GlowPlugFailSts] = 1;
                c.Fixed[CarHealth.DistanceToService] = 900;
            })));
            l.Add(new KeyValuePair<string, DriveModel>("y_health_boot", Health(2000, lang, local, delegate(SimulatedCar c) { c.Fixed[195] = 1; })));
            l.Add(new KeyValuePair<string, DriveModel>("z_health_key_out", Health(2000, lang, local, delegate(SimulatedCar c) { c.Fixed.Clear(); })));
            foreach (DrivePage p in new DrivePage[] { DrivePage.Live, DrivePage.Engine })       // the gearbox in manual mode
            {
                DriveModel m = PageAfter(16 * 40000 + 8800, p, lang, local, false);
                m.Manual = true;
                l.Add(new KeyValuePair<string, DriveModel>("zh_manual_" + p.ToString().ToLowerInvariant(), m));
            }
            return l;
        }

        /// <summary>One film per pop-up: the live page, after a second the switch is turned or the engine has something to say, the pop-up, the live page again.</summary>
        static int Dna(string dir)
        {
            Directory.CreateDirectory(dir);
            UnitFont meas = new UnitFont();
            List<string> names = new List<string>();
            foreach (PopupKind m in new PopupKind[] { PopupKind.Dynamic, PopupKind.Natural, PopupKind.AllWeather, PopupKind.Warm, PopupKind.Turbo })
            {
                DnaPopup p = new DnaPopup();
                p.Feed(m == PopupKind.Natural ? DnaMode.Dynamic : DnaMode.Natural, 0);
                List<DrawOp> live = DriveLayout.Render(After(m == PopupKind.Turbo ? 2400 : 20000, true, Lang.It, new DateTime(2026, 12, 26, 21, 35, 0)), meas), before = null;
                StringBuilder film = new StringBuilder();
                const int CoolS = 6;
                int all = 1000 + (m == PopupKind.Turbo ? CoolS * 1000 + DnaPopup.DoneMs + 300 : DnaPopup.Length(m)) + 800, began = 0;       // painted like the unit does: at most every 100 ms
                string name = "";
                for (int t = 0; t <= all; t += 10)
                {
                    if (t == 1000 && m <= PopupKind.AllWeather) p.Feed((DnaMode)(int)m, t);
                    if (t == 1000 && m == PopupKind.Warm) p.Warm();
                    if (t >= 1000 && t % 1000 == 0 && m == PopupKind.Turbo) p.Cool(Math.Max(0, CoolS + 1 - t / 1000), t);
                    if (t == 1000) p.Begin(t);
                    if (t < all && t - began < 90 && t > 1000) continue;
                    List<DrawOp> ops = p.Over(live, t);
                    if (t < all && before != null && Dirty.Between(before, ops).Empty) continue;
                    if (name.Length > 0) film.Append("file 'screens/" + name + ".png'\noption framerate 100\nduration " + ((t - began) / 1000.0).ToString("0.00") + "\n");
                    if (t >= all) break;
                    name = DnaPopup.Film(m).Name + "_film_" + (t / 10).ToString("000");
                    names.Add(name);
                    File.WriteAllText(Path.Combine(dir, name + ".json"), DrawJson.Of(name, "Dna", ops));
                    before = ops; began = t;
                }
                File.WriteAllText(Path.Combine(dir, DnaPopup.Film(m).Name + ".film"), film.ToString());
            }
            File.WriteAllText(Path.Combine(dir, "index.json"), "[\"" + string.Join("\",\"", names.ToArray()) + "\"]");
            return 0;
        }

        static int ReplayIntel(string path)
        {
            Recorded car = new Recorded(path);
            IndirectTpms tpms = new IndirectTpms();
            DieselWearSuite wear = new DieselWearSuite();
            RoadIntelligence road = new RoadIntelligence();
            VirtualDyno dyno = new VirtualDyno();
            for (long t = 0; t <= car.End; t += 100)
            {
                car.At(t);
                ulong r;
                double kmh = car.Read(CarScale.SpeedSignal, out r) ? r * CarScale.SpeedFactor : double.NaN;
                double revs = car.Read(CarScale.RevsSignal, out r) ? r * CarScale.RevsFactor : double.NaN;
                double boost = car.Read(CarScale.BoostSignal, out r) && r < 250 ? r * CarScale.Car.BoostFactor : double.NaN;
                double fuel = car.Read(CarScale.FuelSignal, out r) ? r * CarScale.FuelFactor : double.NaN;
                double rawTrq = car.Read(CarScale.TorqueSignal, out r) ? (double)r : double.NaN;
                double gas = car.Read(207, out r) ? (double)r : double.NaN;
                double water = car.Read(CarScale.WaterSignal, out r) && r > 0 && r < 255 ? r + CarScale.WaterOffset : double.NaN;
                double longG = car.Read(CarScale.AlongSignal, out r) ? (r - CarScale.Rest) * CarScale.AlongFactor / GiuliettaPhysics.G : double.NaN;
                double latG = car.Read(CarScale.AsideSignal, out r) ? (r - CarScale.Rest) * CarScale.AsideFactor / GiuliettaPhysics.G : double.NaN;
                double rawYaw = car.Read(RoadIntelligence.YawSignal, out r) ? (double)r : double.NaN;
                int gear = car.Read(233, out r) ? (int)r : -1;
                bool brake = car.Read(144, out r) && r == 1;
                bool dpf = car.Read(276, out r) && r == 1;
                bool defrost = car.Read(291, out r) && r == 1;
                DnaMode dna = car.Read(CarScale.DnaSignal, out r) ? DnaPopup.Of(r) : DnaMode.Natural;
                double[] wh = new double[4];
                bool hasW = true;
                for (int i = 0; i < 4; i++) { if (car.Read(346 + i, out r)) wh[i] = r; else hasW = false; }
                if (hasW) tpms.Add(kmh, latG, longG, rawTrq, fuel, wh);
                wear.Step(t, kmh, revs, boost, fuel, rawTrq, gas, water, gear, brake, dpf, defrost);
                road.Step(t, kmh, rawYaw, latG);
                dyno.Add(dna, kmh, revs, longG, boost, gas);
            }
            road.Finish();
            double[] sh = tpms.Shares();
            Console.WriteLine("tpms samples=" + tpms.Samples + " shares=" + sh[0].ToString("F5") + "," + sh[1].ToString("F5") + "," + sh[2].ToString("F5") + "," + sh[3].ToString("F5"));
            Console.WriteLine("wear boost_per_fuel=" + wear.BoostPerFuel.ToString("F4") + " spool_s=" + wear.LastSpoolSeconds.ToString("F2")
                + " shift_s=" + wear.MeanShiftSettleS.ToString("F2") + " brake_mj=" + wear.BrakeEnergyMJ.ToString("F2")
                + " dfco_pct=" + wear.DfcoPct.ToString("F1") + " dpf=" + (wear.DpfRegenActive ? "1" : "0"));
            Console.WriteLine("road dist_m=" + road.DistanceM.ToString("F0") + " corners=" + road.Corners.Count + " roundabouts=" + road.Roundabouts
                + " best_g=" + (road.BestCorner == null ? "0.00" : road.BestCorner.PeakLatG.ToString("F2"))
                + " fp_bytes=" + road.Fingerprint().Length);
            Console.WriteLine("dyno peak_nat_cv=" + dyno.PeakCv(DnaMode.Natural).ToString("F1") + " peak_dyn_cv=" + dyno.PeakCv(DnaMode.Dynamic).ToString("F1"));
            return 0;
        }

        public static int Main(string[] args)
        {
            if (args[0] == "--replay") return Replay(args[1], args.Length > 2);
            if (args[0] == "--health") return ReplayHealth(args[1]);
            if (args[0] == "--parking") return ReplayParking(args[1]);
            if (args[0] == "--intel") return ReplayIntel(args[1]);
            if (args[0] == "--dna") return Dna(args[1]);
            Directory.CreateDirectory(args[0]);
            List<string> names = new List<string>();
            UnitFont meas = new UnitFont();
            ParkingState[] radarStates = {
                new ParkingState(true, true, true, false, false, false, 15, 15),
                new ParkingState(true, true, true, false, true, true, 9, 9),
                new ParkingState(true, true, true, false, true, true, 6, 6),
                new ParkingState(true, true, true, false, true, true, 3, 3),
                new ParkingState(true, true, true, false, true, true, 1, 1),
                new ParkingState(true, true, true, false, true, false, 3, 9),
                new ParkingState(true, true, false, true, false, false, 15, 15)
            };
            string[] radarNames = { "za_park_clear", "zb_park_far", "zc_park_medium", "zd_park_close", "ze_park_stop", "zf_park_asym", "zg_park_fault" };
            foreach (Lang lang in new Lang[] { Lang.It, Lang.En })
                foreach (bool night in new bool[] { true, false })
                {
                    foreach (KeyValuePair<string, DriveModel> s in Screens(lang, night))
                    {
                        string name = s.Key + "_" + lang.ToString().ToLowerInvariant() + (night ? "_night" : "_day");
                        names.Add(name);
                        File.WriteAllText(Path.Combine(args[0], name + ".json"), DrawJson.Of(name, "Drive", DriveLayout.Render(s.Value, meas)));
                    }
                    string clock = night ? "21:35" : "11:35";
                    for (int i = 0; i < radarStates.Length; i++)
                    {
                        string name = radarNames[i] + "_" + lang.ToString().ToLowerInvariant() + (night ? "_night" : "_day");
                        names.Add(name);
                        File.WriteAllText(Path.Combine(args[0], name + ".json"), DrawJson.Of(name, "Parking", ParkingLayout.Render(radarStates[i], night, clock, lang)));
                    }
                }
            File.WriteAllText(Path.Combine(args[0], "index.json"), "[\"" + string.Join("\",\"", names.ToArray()) + "\"]");
            return 0;
        }
    }
}
