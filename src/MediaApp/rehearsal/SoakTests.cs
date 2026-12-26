// Hours of simulated driving (docs/59 §8). Checked after every turn: no stale title, no wrong track number, nothing drawn
// outside the screen, the image budget; at the end: no native fault, no piled-up handles, memory and log growth.
// Runs in the rehearsal build (all switches) and in the shipped configuration (none).
using System;
using System.Collections.Generic;
using Media.Core;
using NavLink.Core;
using NavLink.Tests;
using Vp2Fake;
using Vp2Media;

namespace Rehearsal
{
    public static class SoakTests
    {
        sealed class Drive
        {
            public readonly Rig R;
            readonly Random rnd;
            readonly List<Song> usb = new List<Song>(), phone = new List<Song>();
            readonly ScreenPainter painter = new ScreenPainter(new UnitFont());
            readonly Dictionary<string, bool> images = new Dictionary<string, bool>();
            Song btSong;
            int usbNo = 1, startedAt, basePos;
            int seenTrack, seenCount;
            ScreenFrame last;
            // Stations: the name the decoder gives may lag behind the frequency, as the titles do.
            static readonly object[][] Fm = { new object[] { 99700, "DEEJAY" }, new object[] { 102500, "RTL102.5" }, new object[] { 104500, "Virgin" },
                new object[] { 89300, "RAI R1" }, new object[] { 94500, "RAI R3" }, new object[] { 95500, "Capital" }, new object[] { 107900, null } };
            string station, stationSeen;
            int tuned, decoded;
            public int Stations, Named;
            public int Switches, MaxImages, MaxOptional, Titled, Skips, Opens, OnRadio, Aways, Throws, Hours;
            public Dictionary<string, int> Screens = new Dictionary<string, int>();

            public Drive(int seed, int startTick)
            {
                Rig.Fresh();
                rnd = new Random(seed);
                for (int i = 1; i <= 128; i++) usb.Add(new Song("Usb " + i, "Artista " + i % 9, "Disco " + i % 23, 60 + i % 97));
                for (int i = 1; i <= 200; i++) phone.Add(new Song("Phone " + i, "Artist " + i % 31, "Record " + i % 57, 61 + i % 101));
                R = new Rig(startTick);
                R.After = Check;
                R.Session.BluetoothFirst = seed % 2 == 0;       // from the first reopening on
                World.OnCommand = delegate(string c)
                {
                    if (!c.EndsWith("ENTERTAINMENT_BT") || rnd.Next(4) == 0) return;    // now and then the unit does not follow
                    Switches++;
                    R.PlayBt(btSong, rnd.Next(2500));
                    Started(0);
                };
                btSong = phone[0];
                startedAt = FakeClock.Now;
                R.PlayUsb(usb, usbNo);
                World.Frequency = (int)Fm[1][0]; station = (string)Fm[1][1];
            }

            void Check(Rig r)
            {
                Position();
                if (r.GoodPoll) { seenTrack = World.TrackNo; seenCount = World.Tracks; }
                r.NoStaleTitle();
                MediaModel m = r.Model;
                if (r.GoodPoll) stationSeen = station;
                RadioModel s = r.Radio;
                if (s != null && s.Kind == RadioScreen.Station && !s.NameIsFallback && s.Name.Length > 0)
                {
                    if (s.Name != stationSeen) throw new Exception("stale station: '" + s.Name + "', tuned to '" + stationSeen + "' at " + FakeClock.Now
                        + "\n  " + string.Join("\n  ", r.History.ToArray()));
                    Named++;
                }
                if (object.ReferenceEquals(r.Session.Frame, last)) return;
                last = r.Session.Frame;
                int n;
                Screens.TryGetValue(last.Name, out n);
                Screens[last.Name] = n + 1;
                if (m.Kind == MediaScreen.Track && m.DialNumber.Length > 0) Assert.Equal(seenTrack.ToString(), m.DialNumber, "track number");
                if (m.Kind == MediaScreen.Track && m.Counter.Length > 0) Assert.Equal(seenTrack + " di " + seenCount, m.Counter, "counter");
                if (m.Kind == MediaScreen.Track && !m.TitleIsFallback && m.Title.Length > 0) Titled++;
                foreach (DrawOp o in painter.Ops(last))
                {
                    if (o.Kind != DrawKind.Line) Assert.True(o.X >= 0 && o.Y >= 0 && o.X + o.W <= 400 && o.Y + o.H <= 240, "inside: " + o.Text + o.Image);
                    if (o.Kind == DrawKind.Image) images[o.Image] = true;
                }
                MaxImages = Math.Max(MaxImages, painter.Budget.Images);
                MaxOptional = Math.Max(MaxOptional, painter.Budget.OptionalBytes);
            }

            public int DistinctImages { get { return images.Count; } }

            void Position() { if (World.Deck == "PLAY") World.PositionS = Math.Min(World.DurationS, basePos + unchecked(FakeClock.Now - startedAt) / 1000); }

            static bool Playing() { return World.Source == Rig.Usb || World.Source == Rig.Bt; }

            void Started(int pos) { startedAt = FakeClock.Now; basePos = pos; World.PositionS = pos; }

            void Tell(int msg) { if (rnd.Next(10) > 0) Rig.Notify(msg); }   // now and then the unit says nothing

            bool OnUsb { get { return World.Source == Rig.Usb; } }

            void Skip()
            {
                Skips++;
                if (OnUsb) { usbNo = rnd.Next(4) == 0 ? rnd.Next(128) + 1 : usbNo % 128 + 1; R.PlayUsb(usb, usbNo); }
                else
                {
                    Song next = phone[rnd.Next(phone.Count)];
                    while (next.Duration == btSong.Duration) next = phone[rnd.Next(phone.Count)];
                    btSong = next;
                    R.PlayBt(btSong, rnd.Next(2500));
                }
                Started(0);
                Tell(0x804);
                Tell(0x801);
            }

            void Radio()
            {
                World.Source = Rig.Fm;          // the station of last time first, then on to others
                R.Run(700 + rnd.Next(3000));
                for (int i = rnd.Next(1, 7); i > 0; i--)
                {
                    object[] f = Fm[rnd.Next(Fm.Length)];
                    if ((int)f[0] == World.Frequency) continue;
                    Stations++;
                    World.Tuning = rnd.Next(2) == 0;
                    station = World.Tuning ? null : (string)f[1];
                    World.Frequency = (int)f[0];
                    int no = ++tuned;
                    R.Note("tuned to " + f[0] + " " + f[1]);
                    FakeClock.After(rnd.Next(2500), delegate { if (no > decoded) { decoded = no; World.Ps = (string)f[1]; World.RadioText = f[1] == null ? null : "Testo di " + f[1]; } });
                    Tell(0x751);
                    R.Run(600 + rnd.Next(900));
                    World.Tuning = false;
                    station = (string)f[1];
                    R.Run(600 + rnd.Next(12000));
                }
                World.Source = Rig.Usb; R.PlayUsb(usb, usbNo); Started(0); R.Run(3000);
            }

            void Flip()
            {
                if (OnUsb)
                {
                    World.Source = Rig.Bt;
                    R.PlayBt(btSong, 0);
                    if (rnd.Next(2) == 0) { World.Source = Rig.Bt; Skip(); return; }   // the phone moved on meanwhile
                }
                else R.PlayUsb(usb, usbNo);
                Started(rnd.Next(30));
                Tell(0x751);
            }

            public void Hour()
            {
                Hours++;
                int end = unchecked(FakeClock.Now + 3600000);
                while (unchecked(FakeClock.Now - end) < 0)
                {
                    World.FillMs = 150 + rnd.Next(900);
                    FakeWin.ChaosDelayMs = rnd.Next(3) == 0 ? rnd.Next(700) : 0;
                    FakeWin.ChaosDouble = rnd.Next(4) == 0;
                    FakeWin.ChaosSwap = rnd.Next(4) == 0;
                    FakeWin.ChaosLose = rnd.Next(6) == 0;
                    int what = rnd.Next(100);
                    if (what < 45) { Skip(); R.Run(rnd.Next(60000)); }
                    else if (what < 60) for (int i = rnd.Next(2, 9); i > 0; i--) { Skip(); R.Run(rnd.Next(1200)); }   // impatient
                    else if (what < 70) { Flip(); R.Run(rnd.Next(20000)); }
                    else if (what < 76)                                                  // phone or stick gone, and back
                    {
                        World.Deck = "UNLOAD_DISCONNECT"; Tell(0x800); R.Run(rnd.Next(30000));
                        if (OnUsb)
                        {
                            World.Deck = "READ_ANALYSIS"; World.Tracks = 0; World.TrackNo = 0; Tell(0x801); R.Run(5000 + rnd.Next(60000));   // slow stick
                            R.PlayUsb(usb, usbNo);
                        }
                        World.Deck = "PLAY"; Started(0); Tell(0x801); R.Run(rnd.Next(20000));
                    }
                    else if (what < 82)                                                  // the service fails for a while
                    {
                        Throws++;
                        World.Throw = true; R.Run(rnd.Next(25000)); World.Throw = false; R.Run(rnd.Next(10000));
                    }
                    else if (what < 85) Radio();
                    else if (what < 87) { World.Source = rnd.Next(2) == 0 ? "ENTERTAINMENT_DAB" : "UNKNOWN"; Tell(0x751); R.Run(rnd.Next(8000)); World.Source = Rig.Usb; R.PlayUsb(usb, usbNo); Started(0); R.Run(3000); }
                    else if (what < 93) { int p = World.PositionS; World.Deck = "PAUSE"; Tell(0x801); R.Run(rnd.Next(40000)); World.Deck = "PLAY"; Started(p); R.Run(2000); }
                    else if (what < 97)                                                  // another screen, then back
                    {
                        if (rnd.Next(3) > 0)                                              // the session waits (Worker.Pause)
                        {
                            Aways++;
                            R.Away(rnd.Next(60000), delegate { for (int i = rnd.Next(4); i > 0; i--) { if (!Playing()) break; Skip(); FakeClock.Advance(rnd.Next(9000)); } Position(); });
                            painter.Budget.Reset(); R.Run(rnd.Next(5000));
                            continue;
                        }
                        while (R.BtTitlePending) R.Run(500);                             // see docs/59 §8, limits
                        bool radio = R.Session.BluetoothFirst && rnd.Next(2) == 0;       // opened while the radio plays
                        if (radio) { World.Source = Rig.Fm; OnRadio++; }
                        R.Reopen(); painter.Budget.Reset(); Opens++; R.Run(3000);
                        if (radio && World.Source == Rig.Fm) { R.Run(5000); if (World.Source == Rig.Fm) { World.Source = Rig.Usb; R.PlayUsb(usb, usbNo); Started(0); R.Run(3000); } }
                    }
                    else if (what < 98) { R.LogThrows = 5; World.Throw = !World.Throw; R.Run(3000); World.Throw = false; R.Run(5000); R.LogThrows = 0; }   // our own bug
                    else { World.CreateThrows = 2; R.Run(1000); }
                }
            }
        }

        static long Memory()
        {
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
            return GC.GetTotalMemory(true);
        }

        static void Soak(int seed, int hours, int startTick)
        {
            Drive d = new Drive(seed, startTick);
            d.Hour();
            d.R.Log.Clear();
            long before = Memory();
            int timers = FakeClock.Timers;
            for (int h = 1; h < hours; h++) { d.Hour(); Assert.True(d.R.Log.Count < 6000, "log lines in an hour: " + d.R.Log.Count); d.R.Log.Clear(); }
            long grown = Memory() - before;
            string what = "seed " + seed + ": ";
            Console.WriteLine(what + hours + " h, " + d.R.Steps + " turns, " + d.R.Repaints + " repaints, " + d.Skips + " skips, " + d.Titled + " titled frames, " + d.Switches + " switches, " + d.Stations + " stations, " + d.Named + " named, "
                + d.DistinctImages + " images, max " + d.MaxImages + " at once, optional " + d.MaxOptional + " B, a song over for at most " + d.R.LongestOver + " ms (with lost messages " + d.R.LongestOverLost + "), memory " + grown + " B, " + d.R.Recalls + " turns with the last song, screens "
                + string.Join(",", new List<string>(d.Screens.Keys).ToArray()));
            Assert.Equal(0, World.NativeFaults, what + "native faults");
            Assert.True(World.MaxOpenHandles <= 2, what + "browse handles (one per player): " + World.MaxOpenHandles);
            Assert.True(World.Clients <= 3, what + "registrations");
            Assert.True(FakeClock.Timers < timers + 20, what + "timers");
            Assert.True(grown < 400000, what + "memory grew by " + grown);
            Assert.True(d.MaxOptional <= ImageBudget.MaxOptionalBytes, what + "image budget");
            foreach (string s in new string[] { "Track", "Disconnected", "Loading", "NoService", "OtherSource" })
                Assert.True(d.Screens.ContainsKey(s), what + "never saw the screen " + s);
            Assert.True(d.Named == 0 || (d.Screens.ContainsKey("RadioStation") && d.Screens.ContainsKey("RadioTuning")), what + "radio screens");
            Assert.True(d.Switches > 0 || d.OnRadio < 10, what + "never went to Bluetooth by itself");
            Assert.True(d.R.Recalls > 0, what + "never showed the last song");
            Assert.True(d.Skips > 100 * hours / 4 && d.Throws > 0 && d.Opens > 0 && d.Aways > 0, what + "a real workout");
        }

        [Test] public static void SoakTenHoursSeed1() { Soak(1, 10, 1000); }
        [Test] public static void SoakTenHoursSeed2() { Soak(2, 10, 1000); }
        [Test] public static void SoakTenHoursSeed3() { Soak(3, 10, 1000); }
        /// <summary>A wide run by hand: MEDIA_SOAK_SEEDS=40 python3 -m unittest tools/tests/test_media_rehearsal.py</summary>
        [Test]
        public static void SoakManySeedsWhenAsked()
        {
            string n = Environment.GetEnvironmentVariable("MEDIA_SOAK_SEEDS");
            for (int s = 0; s < (n == null || n.Length == 0 ? 0 : int.Parse(n)); s++) Soak(100 + s, 4, 1000 + s * 50000000);
        }

        /// <summary>The tick counter wraps after 24.9 days of uptime, two hours into this drive.</summary>
        [Test] public static void SoakAcrossTheTickWrap() { Soak(4, 5, int.MaxValue - 7200000); }

        [Test]
        public static void SoakAPlayerThatCannotBeCreatedIsTriedAgain()
        {
            Rig.Fresh();
            World.CreateThrows = 2;
            Rig r = new Rig();
            r.PlayUsb(Rig.Album(4), 2);
            r.Run(4000);
            Assert.Equal(MediaScreen.NoService, r.Model.Kind, "says so instead of an empty track screen");
            r.Run(60000);
            Assert.Equal(MediaScreen.Track, r.Model.Kind, "and recovers");
        }

        [Test]
        public static void SoakAFailingEngineIsReplaced()
        {
            Rig.Fresh();
            Rig r = new Rig();
            r.PlayUsb(Rig.Album(4), 1);
            r.Run(3000);
            for (int i = 0; i < 12; i++) { r.LogThrows = 1; r.PlayUsb(Rig.Album(4), i % 4 + 1); r.Run(700); }
            r.LogThrows = 0;
            r.Run(10000);
            Assert.Equal(MediaScreen.Track, r.Model.Kind, "back to normal");
            Assert.Equal("4 di 4", r.Model.Counter, "with the current track");
        }

        [Test]
        public static void SoakADeadServiceIsAskedLessOften()
        {
            Rig.Fresh();
            Rig r = new Rig();
            r.PlayUsb(Rig.Album(4), 1);
            r.Run(3000);
            World.Throw = true;
            r.Run(3000);
            int polls = r.Engine.Polls;
            r.Run(60000);
            Assert.True(r.Engine.Polls - polls <= 31, "every 2 s: " + (r.Engine.Polls - polls));
            Assert.Equal(MediaScreen.NoService, r.Model.Kind, "message");
            World.Throw = false;
            r.Run(2500);
            Assert.Equal(MediaScreen.Track, r.Model.Kind, "back within one slow poll");
        }
    }
}
