// Opening the app with the last song (docs/59 §4, 0.18.0): what the unit did on 2026-12-26 (docs/03), on the virtual clock, and the waiting app
// with real threads.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Media.Core;
using NavLink.Core;
using NavLink.Tests;
using Vp2Fake;
using Vp2Media;

namespace Rehearsal
{
    public static class OpeningTests
    {
        sealed class Shelf : ISongStore
        {
            public string[] Lines;
            public Shelf(Song s) { if (s != null) Lines = new string[] { "VP2Media song 1", s.Title, s.Artist, s.Album, "end" }; }
            public string[] Load() { return Lines; }
            public void Save(string[] l) { Lines = l; }
        }

        /// <summary>The radio plays; Bluetooth is asked for, follows after 0.25 s and starts the phone's music after 3.2 s; its title lags 0.6 s.</summary>
        static Rig OnTheRadio(Shelf shelf, Song phone)
        {
            Rig.Fresh();
            World.Source = Rig.Fm;
            World.Deck = "LOAD_CONNECT";
            World.FillMs = 130;
            Rig r = new Rig(1000, shelf);
            r.Session.Close();
            r.Session.BluetoothFirst = true;
            r.Session.Open();
            World.OnCommand = delegate(string c)
            {
                FakeClock.After(250, delegate { World.Source = Rig.Bt; World.Deck = "LOAD_CONNECT"; World.Tracks = World.TrackNo = World.DurationS = World.PositionS = 0; });
                FakeClock.After(3200, delegate { r.PlayBt(phone, 600); });
            };
            return r;
        }

        static string Shown(Rig r) { MediaModel m = r.Model; return m.Kind + (m.Recalled ? " recalled " : " ") + m.Title; }

        static List<string> Screens(Rig r, int ms)
        {
            List<string> l = new List<string>();
            r.After = delegate(Rig x) { if (l.Count == 0 || l[l.Count - 1] != Shown(x)) l.Add(Shown(x)); };
            r.Run(ms);
            r.After = null;
            return l;
        }

        [Test]
        public static void OpeningAfterASwitchOffGoesFromSongToSong()
        {
            List<Song> l = Rig.Album(3);
            Assert.Equal("Waiting ,Track Brano prova 1", string.Join(",", Screens(OnTheRadio(new Shelf(null), l[0]), 12000).ToArray()), "the very first time, as before");
            Assert.Equal("Track recalled Brano prova 1,Track Brano prova 1", string.Join(",", Screens(OnTheRadio(new Shelf(l[0]), l[0]), 12000).ToArray()), "the same song goes on");
            Shelf shelf = new Shelf(l[0]);
            Rig r = OnTheRadio(shelf, l[1]);
            Assert.Equal("Track recalled Brano prova 1,Track Brano prova 2", string.Join(",", Screens(r, 12000).ToArray()), "another one: corrected");
            r.Run(LastSong.SettleMs);
            Assert.Equal(l[1].Title + "/" + l[1].Artist + "/" + l[1].Album, shelf.Lines[1] + "/" + shelf.Lines[2] + "/" + shelf.Lines[3], "and remembered for next time");
        }

        [Test]
        public static void WithoutAPhoneTheRadioIsSaidAtOnce()
        {
            Rig r = OnTheRadio(new Shelf(Rig.Album(1)[0]), null);
            World.Phone = false;
            List<string> s = Screens(r, 5000);
            Assert.Equal("OtherSource ", string.Join(",", s.ToArray()), "from the first read on");
            Assert.Equal(0, World.Commands.Count, "and nothing is asked");
        }

        /// <summary>A unit that takes the request and then says nothing.</summary>
        [Test]
        public static void WhenNothingComesItSaysSo()
        {
            Rig r = OnTheRadio(new Shelf(Rig.Album(1)[0]), null);
            World.OnCommand = delegate(string c) { World.Source = "UNKNOWN"; };
            List<string> s = Screens(r, 30000);
            Assert.Equal("Track recalled Brano prova 1,Waiting ", string.Join(",", s.ToArray()), "not the last song for ever");
        }

        /// <summary>Listened, changed to the radio with its key, opened again later: the last picture was "the radio is playing".</summary>
        [Test]
        public static void BackFromTheRadioLaterTheLastSongIsThereAtOnce()
        {
            List<Song> l = Rig.Album(2);
            Rig r = OnTheRadio(new Shelf(null), l[0]);
            r.Run(12000);
            World.Source = Rig.Fm;
            World.Deck = "LOAD_CONNECT";
            r.Run(3000);                                                 // the thread runs on for a second after the focus is lost
            Assert.Equal(MediaScreen.OtherSource, r.Model.Kind, "what was read last");
            r.Away(600000, null);
            Assert.Equal("Track recalled Brano prova 1", Shown(r), "the first picture, before anything is read");
            Assert.Equal(r.Local.ToString("HH:mm"), r.Model.Clock, "with the clock of now");
            Assert.Equal("Track recalled Brano prova 1,Track Brano prova 1", string.Join(",", Screens(r, 9000).ToArray()), "and on to the song");
        }

        /// <summary>The picture that opened the app must go when the first read finds what was there before, although the engine has nothing new to say.</summary>
        [Test]
        public static void ThePictureItOpensWithIsAlwaysReplaced()
        {
            Rig r = OnTheRadio(new Shelf(Rig.Album(1)[0]), null);
            World.Phone = false;
            r.Run(3000);
            Assert.Equal(MediaScreen.OtherSource, r.Model.Kind, "no phone");
            r.Away(MediaEngine.OpenedAgainMs, null);
            Assert.True(r.Model.Recalled, "opens with the last song");
            r.Step();
            Assert.Equal(MediaScreen.OtherSource, r.Model.Kind, "and after one read says again that the radio plays");
        }

        static bool Within(int ms, Func<bool> done)
        {
            int t0 = Environment.TickCount;
            while (Environment.TickCount - t0 < ms) { if (done()) return true; Thread.Sleep(10); }
            return done();
        }

        /// <summary>Started by the unit (AUTO). On the unit the clock says 1 January 2014, 0:00, for a while (trace of 2026-12-26).</summary>
        [Test]
        public static void WorkerKeepsTheRightPictureReadyWhileUnseen()
        {
            Rig.Fresh();
            FakeClock.Manual = false;
            World.Source = Rig.Fm;
            MediaWorker w = new MediaWorker(FakeWin.Create(), new LogLine(delegate(string s) { }), new FakeDecoder(), new Shelf(Rig.Album(1)[0]));
            w.WaitUntilSeen();
            w.Start();
            Assert.True(Within(2000, delegate { return w.Frame.Media.Recalled; }), "the last song waits");
            w.Prepare(Environment.TickCount, new DateTime(2014, 1, 1, 0, 0, 40), false);
            Assert.Equal("00:00 True", w.Frame.Media.Clock + " " + w.Frame.Media.Night, "the unit's clock at switch-on");
            int v = w.Version;
            for (int s = 41; s < 59; s++) w.Prepare(Environment.TickCount, new DateTime(2014, 1, 1, 0, 0, s), false);
            Assert.Equal(v, w.Version, "nothing to do within a minute");
            w.Prepare(Environment.TickCount, new DateTime(2026, 6, 26, 12, 30, 0), false);
            Assert.Equal("12:30 False Brano prova 1", w.Frame.Media.Clock + " " + w.Frame.Media.Night + " " + w.Frame.Media.Title, "set: the right time, by day the day theme");
            Assert.True(w.Unseen, "still not opened");
            Assert.Equal(0, World.Reads, "nothing is read for it");
            Assert.Equal(0, World.Commands.Count, "nothing is sent");
            w.Prepare(Environment.TickCount, DateTime.Now, true);
            w.Start();
            w.Seen();
            Assert.True(Within(2000, delegate { return World.Commands.Count > 0; }), "opened: to Bluetooth");
            v = w.Version;
            w.Prepare(Environment.TickCount, new DateTime(2026, 6, 26, 12, 31, 0), true);
            Assert.Equal(v, w.Version, "from now on the pictures are the thread's");
            w.Stop("exit");
            Assert.True(w.Join(2000), "ends");
        }

        [Test]
        public static void WorkerRemembersTheSongWhenItIsLeftAndWhenItEnds()
        {
            foreach (bool left in new bool[] { true, false })
            {
                Rig.Fresh();
                FakeClock.Manual = false;
                Song s = Rig.Album(1)[0];
                World.Source = Rig.Bt; World.Deck = "PLAY"; World.Tracks = World.TrackNo = 1; World.DurationS = 180; World.Bt = s.Fields; World.FillMs = 50;
                Shelf shelf = new Shelf(null);
                MediaWorker w = new MediaWorker(FakeWin.Create(), new LogLine(delegate(string x) { }), new FakeDecoder(), shelf);
                IntPtr window = FakeWin.Create();
                w.Attach(window);
                w.Start();
                FakeWin.Msg m;
                Assert.True(Within(4000, delegate { while (FakeWin.Take(window, out m)) w.OnMessage(m.Message); return w.Frame.Media.Title == s.Title; }), "playing");
                Assert.True(shelf.Lines == null, "not yet: it may be skipped");
                if (left)
                {
                    w.PauseSoon(Environment.TickCount);
                    w.Check(unchecked(Environment.TickCount + MediaWorker.LeaveMs));
                    Assert.True(Within(2000, delegate { return shelf.Lines != null; }), "written when another screen comes");
                }
                w.Stop("exit");
                Assert.True(w.Join(2000), "ends");
                Assert.Equal(s.Title, shelf.Lines[1], "written");
            }
        }

        [Test]
        public static void WorkerSongFileReadsWhatItWrote()
        {
            string p = Path.Combine(Path.GetTempPath(), "vp2-lastsong-" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                SongFile f = new SongFile(p);
                Assert.True(f.Load() == null, "none yet");
                string[] l = { "VP2Media song 1", "Perché però 音楽", "Ligabue", "", "end" };
                f.Save(l);
                f.Save(l);
                Assert.Equal(string.Join("|", l), string.Join("|", f.Load()), "the same, once");
                byte[] b = File.ReadAllBytes(p);
                for (int n = 0; n < b.Length - 5; n++)                    // the power goes while it is written
                {
                    byte[] part = new byte[n];
                    Array.Copy(b, part, n);
                    File.WriteAllBytes(p, part);
                    LastSong s = new LastSong(new SongFile(p), null);
                    s.Load();
                    Assert.False(s.Known, "cut off after " + n + " bytes");
                }
            }
            finally { File.Delete(p); }
        }
    }
}
