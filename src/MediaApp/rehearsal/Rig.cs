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

    /// <summary>A cover file of the rehearsal: a real PNG header (400x300), then one colour byte.</summary>
    public sealed class FakeDecoder : IImageDecoder
    {
        public static int Calls;
        public static byte[] File(int colour)
        {
            byte[] d = new byte[40];
            byte[] head = new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R', 0, 0, 1, 0x90, 0, 0, 1, 0x2C };
            Array.Copy(head, d, head.Length);
            d[30] = (byte)colour;
            d[39] = 1;
            return d;
        }
        public Pixels Decode(byte[] data)
        {
            Calls++;
            if (data[30] == 255) throw new OutOfMemoryException("fake");
            Pixels p = new Pixels(400, 300);
            for (int i = 0; i < p.Argb.Length; i++) p.Argb[i] = unchecked((int)0xFF000000) | data[30];
            return p;
        }
    }

    public sealed class Rig
    {
        public const string Usb = "ENTERTAINMENT_USB", Bt = "ENTERTAINMENT_BT", Fm = "ENTERTAINMENT_TUNER_FM", Am = "ENTERTAINMENT_TUNER_AM";
        public readonly IntPtr Window = FakeWin.Create();
        public readonly List<string> Log = new List<string>();
        public readonly Wiring Wiring;
        public readonly MediaSession Session;
        public DateTime Local = new DateTime(2026, 12, 25, 12, 0, 0);
        /// <summary>Messages reach the app (false: the app only polls, as shipped).</summary>
        public bool Pump = true;
        /// <summary>Checked after every step.</summary>
        public Action<Rig> After;
        public int Steps, Repaints;
        /// <summary>The song that was playing at the engine's last poll: what the screen may show.</summary>
        public Song Seen;
        public Song Playing;
        /// <summary>The last things that happened, for a failure message.</summary>
        public readonly Queue<string> History = new Queue<string>();
        public void Note(string s) { History.Enqueue(FakeClock.Now + " " + s); if (History.Count > 14) History.Dequeue(); }
        /// <summary>The last step read the unit.</summary>
        public bool GoodPoll;
        private int polls, lastTick;
        private bool failed, unseen;
        private int lastBegun;
        // Songs begun since the last good read: more than one, and the app saw a single change (docs/59 §8, limits).
        private readonly List<Begun> started = new List<Begun>(), between = new List<Begun>();
        private sealed class Begun { public Song S; public int At; }
        /// <summary>How long a title from in between may stand: the hold, one request and a late message.</summary>
        public const int BetweenMs = 8000;
        public int BetweenShown;

        public Rig() : this(1000) { }

        public Rig(int startTick)
        {
            FakeClock.Reset(startTick);
            lastTick = startTick;
            Wiring = new Wiring(Window, new LogLine(Write), new FakeDecoder());
            Session = new MediaSession(Wiring, new LogLine(Write));
            Session.BluetoothFirst = false;
            Session.Open();
        }

        /// <summary>A new unit in its default state, before `new Rig()`.</summary>
        public static void Fresh() { World.Reset(); MediaPlayer.FakeForget(); }

        /// <summary>Set: the log throws once, which makes a turn fail inside the engine.</summary>
        public int LogThrows;

        private void Write(string s)
        {
            if (LogThrows > 0) { LogThrows--; throw new InvalidOperationException("test: log"); }
            Log.Add(s);
            Note(s);
        }

        public MediaEngine Engine { get { return Session.Engine; } }
        public MediaModel Model { get { return Session.Frame.Media; } }
        public RadioModel Radio { get { return Session.Frame.Radio; } }

        public void Reopen()
        {
            Session.Close();
            Session.Frame = MediaSession.Waiting(Local);
            Session.Open();
            polls = 0;
            Seen = null;
            failed = false;
        }

        /// <summary>One turn of the worker loop in MediaApp.cs: messages, step, sleep.</summary>
        public void Step()
        {
            FakeWin.Msg m;
            while (FakeWin.Take(Window, out m)) if (Pump) Wiring.Events.Post(m.Message);
            Local = Local.AddMilliseconds(unchecked(FakeClock.Now - lastTick));
            lastTick = FakeClock.Now;
            bool changed;
            int left = Session.Turn(FakeClock.Now, Local, out changed);
            if (changed) Repaints++;
            Steps++;
            GoodPoll = false;
            if (Session.Failures > 0) failed = true;   // this turn drew nothing; the next one will
            else if (Engine != null && (failed || Engine.Polls != polls))
            {
                // A failed read or a moment without a source tells nothing: the last good reading stays up to 2 s (Stabilizer).
                failed = false;
                polls = Engine.Polls;
                GoodPoll = Wiring.Reader.Failures == 0 && World.Source != "UNKNOWN";
                if (GoodPoll)
                {
                    if (started.Count > 1 && Seen != null)
                    {
                        Begun b = new Begun(); b.S = Seen; b.At = FakeClock.Now; between.Add(b);   // same duration as now: no change at all
                    }
                    if (started.Count > 1) unseen = true;                                  // the app saw one change for these
                    else if (started.Count > 0 && unchecked(started[0].At - lastBegun) > TrackTracker.StaleHoldMs) unseen = false;
                    if (started.Count > 0) lastBegun = started[started.Count - 1].At;
                    if (unseen) between.AddRange(started);                                 // also for skips right after them
                    started.Clear();
                    Seen = Playing;
                }
            }
            if (After != null) After(this);
            // The real worker is woken by a message; on the virtual clock: sleep in slices until one arrives.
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
            Playing = new Song(list[no - 1].Title, "", "", list[no - 1].Duration);   // USB gives the title only (docs/58 §9)
        }

        /// <summary>A Bluetooth skip: duration and position change now, the SDK's title follows after lagMs.</summary>
        public void PlayBt(Song s, int lagMs)
        {
            World.Source = Bt;
            World.TrackNo = 1; World.Tracks = 1; World.DurationS = s.Duration; World.PositionS = 0; World.Deck = "PLAY";
            Playing = s;
            int no = ++btSongs;
            Begun b = new Begun(); b.S = s; b.At = FakeClock.Now; started.Add(b);
            Note("phone plays " + s.Title + " " + s.Duration + " s, title " + lagMs + " ms later");
            if (lagMs <= 0) { btShown = no; World.Bt = s.Fields; }
            else FakeClock.After(lagMs, delegate { if (no > btShown) { btShown = no; World.Bt = s.Fields; } });   // titles arrive in order
        }

        private int btSongs, btShown;
        public bool BtTitlePending { get { return btShown != btSongs; } }

        public static void Notify(int msg)
        {
            if (msg < 0x800) AudioCoreFactory.FakeNotify(msg); else MediaPlayer.FakeNotify(msg);
        }

        /// <summary>The rule of docs/59 §4: a title on the screen is the title of the track that was last read.</summary>
        public void NoStaleTitle()
        {
            MediaModel m = Model;
            if (m.Kind != MediaScreen.Track || m.TitleIsFallback || m.Title.Length == 0) return;
            between.RemoveAll(delegate(Begun b) { return unchecked(FakeClock.Now - b.At) > BetweenMs; });
            foreach (Begun b in started) if (b.S.Title == m.Title) return;           // begun after the last read: ahead, not behind
            foreach (Begun b in between) if (b.S != Seen && b.S.Title == m.Title) { BetweenShown++; return; }
            if (Playing != null && m.Title == Playing.Title) return;   // ahead of the last read: it is what plays now
            if (Seen == null || m.Title != Seen.Title || m.Artist != Seen.Artist || m.Album != Seen.Album)
                throw new Exception("stale: screen shows '" + m.Title + "' / '" + m.Artist + "', playing '" + (Seen == null ? "nothing" : Seen.Title)
                    + "' at " + FakeClock.Now + " position " + World.PositionS + "\n  " + string.Join("\n  ", History.ToArray()));
        }

        public static List<Song> Album(int n)
        {
            List<Song> l = new List<Song>();
            for (int i = 1; i <= n; i++) l.Add(new Song("Brano prova " + i, "Artista " + i % 3, "Album " + i % 2, 180 + i));
            return l;
        }
    }
}
