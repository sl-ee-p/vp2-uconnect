// The app's own Wiring, FactoryReader and MediaEngine against the scripted fake unit (Vp2Fake.World) on a virtual clock.
// Built and run by tools/tests/test_media_rehearsal.py with every pending switch on. Nothing here goes to the unit.
using System;
using System.Collections.Generic;
using Continental.Audio;
using Continental.Media;
using Media.Core;
using NavLink.Core;
using NavLink.Tests;
using Vp2Fake;
using Vp2Media;

namespace Rehearsal
{
    public sealed class Song
    {
        public string Title, Artist, Album;
        public int Duration;
        public Song(string t, string ar, string al, int d) { Title = t; Artist = ar; Album = al; Duration = d; }
        public string[] Fields { get { return new string[] { Title, Artist, Album }; } }
    }

    public sealed class Rig
    {
        public const string Usb = "ENTERTAINMENT_USB", Bt = "ENTERTAINMENT_BT", Fm = "ENTERTAINMENT_TUNER_FM", Am = "ENTERTAINMENT_TUNER_AM";
        public readonly IntPtr Window = FakeWin.Create();
        public readonly List<string> Log = new List<string>();
        public readonly Wiring Wiring;
        public MediaEngine Engine;
        public DateTime Local = new DateTime(2026, 12, 25, 12, 0, 0);
        /// <summary>Messages reach the app (false: the app only polls, as shipped).</summary>
        public bool Pump = true;
        /// <summary>Checked after every step.</summary>
        public Action<Rig> After;
        public int Steps, Repaints;
        /// <summary>The song that was playing at the engine's last poll: what the screen may show.</summary>
        public Song Seen;
        public Song Playing;
        private readonly MonoClock clock = new MonoClock();
        private int polls, lastTick;

        public Rig() : this(1000) { }

        public Rig(int startTick)
        {
            FakeClock.Reset(startTick);
            lastTick = startTick;
            Wiring = new Wiring(Window, new LogLine(Log.Add));
            Engine = Wiring.Open();
        }

        /// <summary>A new unit in its default state, before `new Rig()`.</summary>
        public static void Fresh() { World.Reset(); MediaPlayer.FakeForget(); }

        public long Now { get { return clock.Read(FakeClock.Now); } }
        public MediaModel Model { get { return Engine.Model; } }

        /// <summary>One turn of the worker loop in MediaApp.cs: messages, step, sleep.</summary>
        public void Step()
        {
            FakeWin.Msg m;
            while (FakeWin.Take(Window, out m)) if (Pump) Wiring.Events.Post(m.Message);
            Local = Local.AddMilliseconds(unchecked(FakeClock.Now - lastTick));
            lastTick = FakeClock.Now;
            if (Engine.Step(Now, Local)) Repaints++;
            Steps++;
            if (Engine.Polls != polls) { polls = Engine.Polls; Seen = Playing; }
            if (After != null) After(this);
            // The real worker is woken by a message; on the virtual clock: sleep in slices until one arrives.
            int left = Engine.SleepMs(Now);
            while (left > 0 && !Waiting()) { int d = Math.Min(10, left); FakeClock.Advance(d); left -= d; }
        }

        private bool Waiting() { return Pump && FakeWin.Any(Window); }

        public void Run(int ms)
        {
            int end = unchecked(FakeClock.Now + ms);
            while (unchecked(FakeClock.Now - end) < 0) Step();
        }

        public void PlayUsb(List<Song> list, int no)
        {
            World.Source = Usb;
            World.Playlist = new List<string[]>();
            foreach (Song s in list) World.Playlist.Add(s.Fields);
            World.Tracks = list.Count; World.TrackNo = no; World.DurationS = list[no - 1].Duration; World.PositionS = 0; World.Deck = "PLAY";
            Playing = list[no - 1];
        }

        /// <summary>A Bluetooth skip: duration and position change now, the SDK's title follows after lagMs.</summary>
        public void PlayBt(Song s, int lagMs)
        {
            World.Source = Bt;
            World.TrackNo = 0; World.Tracks = 0; World.DurationS = s.Duration; World.PositionS = 0; World.Deck = "PLAY";
            Playing = s;
            if (lagMs <= 0) World.Bt = s.Fields;
            else FakeClock.After(lagMs, delegate { World.Bt = s.Fields; });
        }

        public static void Notify(int msg)
        {
            if (msg < 0x800) AudioCoreFactory.FakeNotify(msg); else MediaPlayer.FakeNotify(msg);
        }

        /// <summary>The rule of docs/59 §4: a title on the screen is the title of the track that was last read.</summary>
        public void NoStaleTitle()
        {
            MediaModel m = Model;
            if (m.Kind != MediaScreen.Track || m.TitleIsFallback || m.Title.Length == 0) return;
            if (Seen == null || m.Title != Seen.Title || m.Artist != Seen.Artist || m.Album != Seen.Album)
                throw new Exception("stale: screen shows '" + m.Title + "' / '" + m.Artist + "', playing '" + (Seen == null ? "nothing" : Seen.Title)
                    + "' at " + FakeClock.Now);
        }

        public static List<Song> Album(int n)
        {
            List<Song> l = new List<Song>();
            for (int i = 1; i <= n; i++) l.Add(new Song("Brano prova " + i, "Artista " + i % 3, "Album " + i % 2, 180 + i));
            return l;
        }
    }
}
