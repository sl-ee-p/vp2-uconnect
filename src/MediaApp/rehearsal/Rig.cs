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
        private bool failed;
        // Every song that played, in order; Ended: when the next one began.
        private sealed class Played { public Song S; public int No, Ended; }
        private readonly List<Played> played = new List<Played>();
        private int playedNo, shownNo;
        /// <summary>How long a song that is over may stay on the screen (docs/59 §4): Steady.KeepMs, one poll, one request, a late
        /// message. While messages get lost (FakeWin.ChaosLose) a request must be given up and made again, now and then twice.</summary>
        public const int OverMs = 8000, OverLostMs = 25000;
        public int LongestOver, LongestOverLost;
        private int lostAt = int.MinValue / 2;

        public Rig() : this(1000) { }

        public Rig(int startTick) : this(startTick, null) { }

        /// <summary>songs: what the app remembers from the time before (LastSong).</summary>
        public Rig(int startTick, ISongStore songs)
        {
            FakeClock.Reset(startTick);
            lastTick = startTick;
            Wiring = new Wiring(Window, new LogLine(Write), new FakeDecoder());
            Session = new MediaSession(Wiring, new LogLine(Write), songs);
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
            if (FakeWin.ChaosLose) lostAt = FakeClock.Now;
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
            Begins(new Song(list[no - 1].Title, "", "", list[no - 1].Duration));   // USB gives the title only (docs/58 §9)
        }

        private void Begins(Song s)
        {
            Playing = s;
            if (played.Count > 0) played[played.Count - 1].Ended = FakeClock.Now;
            Played p = new Played(); p.S = s; p.No = ++playedNo;
            played.Add(p);
            if (played.Count > 200) played.RemoveAt(0);
        }

        /// <summary>Another screen has the focus for ms, as in Worker.Pause: messages pile up, nothing is read, the picture stays.</summary>
        public void Away(int ms, Action during)
        {
            int t0 = FakeClock.Now;
            if (during != null) during();
            FakeClock.Advance(Math.Max(0, ms - unchecked(FakeClock.Now - t0)));
            Session.Left(t0);
            Session.Frame = Session.Opening(Session.Frame, ms >= MediaEngine.OpenedAgainMs, Local) ?? Session.Frame;
            foreach (Played p in played) if (p.S.Title == Model.Title && p.Ended != 0) p.Ended = FakeClock.Now;    // the time counts from now
            Session.Resume(unchecked(FakeClock.Now - t0), FakeClock.Now);
        }

        /// <summary>A Bluetooth skip: duration and position change now, the SDK's title follows after lagMs.</summary>
        public void PlayBt(Song s, int lagMs)
        {
            World.Source = Bt;
            World.TrackNo = 1; World.Tracks = 1; World.DurationS = s.Duration; World.PositionS = 0; World.Deck = "PLAY";
            Begins(s);
            int no = ++btSongs;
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

        /// <summary>The rule of docs/59 §4: a title on the screen is a song that plays or that ended a moment ago, whole (its own artist and
        /// album), and the screen never goes back to a song before the one it showed last.</summary>
        public void NoStaleTitle()
        {
            MediaModel m = Model;
            if (m.Kind != MediaScreen.Track || m.TitleIsFallback || m.Title.Length == 0) { recalledAt = -1; return; }
            if (m.Recalled) { Recalled(m); return; }
            recalledAt = -1;
            if (m.Source == MediaSource.Bluetooth) lastBt = m.Title + "|" + m.Artist + "|" + m.Album;
            Played next = null, latest = null;
            foreach (Played p in played)
            {
                if (p.S.Title != m.Title || p.S.Artist != m.Artist || p.S.Album != m.Album) continue;
                if (next == null && p.No >= shownNo) next = p;
                latest = p;
            }
            string what = "'" + m.Title + "' / '" + m.Artist + "' while '" + (Playing == null ? "nothing" : Playing.Title) + "' plays, at " + FakeClock.Now + "\n  " + string.Join("\n  ", History.ToArray());
            if (latest == null) throw new Exception("mixed or unknown: " + what);
            if (next == null) throw new Exception("back to an older song: " + what);
            shownNo = next.No;
            if (m.Source == MediaSource.Bluetooth) lastBtNo = next.No;
            int over = latest.Ended == 0 ? 0 : unchecked(FakeClock.Now - latest.Ended);
            bool lost = unchecked(FakeClock.Now - lostAt) < OverLostMs;
            if (lost) LongestOverLost = Math.Max(LongestOverLost, over); else LongestOver = Math.Max(LongestOver, over);
            if (over > (lost ? OverLostMs : OverMs)) throw new Exception("over for " + over + " ms: " + what);
        }

        /// <summary>The song of last time, while nothing is known yet: the newest one shown over Bluetooth, whole, without times or buttons, and not for long.</summary>
        private void Recalled(MediaModel m)
        {
            Recalls++;
            if (recalledAt < 0) recalledAt = FakeClock.Now;
            string what = "recalled '" + m.Title + "' at " + FakeClock.Now + "\n  " + string.Join("\n  ", History.ToArray());
            bool coming = false;               // left while that song was still giving way to this one (SongSlide): the newer one is the right one
            foreach (Played p in played) coming |= p.No > lastBtNo && p.S.Title == m.Title && p.S.Artist == m.Artist && p.S.Album == m.Album;
            if (lastBt != null && m.Title + "|" + m.Artist + "|" + m.Album != lastBt && !coming) throw new Exception("not the last song, '" + lastBt + "': " + what);
            if (m.ControlsShown || m.Elapsed.Length + m.Remaining.Length > 0 || m.ProgressPermille >= 0) throw new Exception("looks live: " + what);
            if (unchecked(FakeClock.Now - recalledAt) > Steady.RecallMs + 2500) throw new Exception("for " + unchecked(FakeClock.Now - recalledAt) + " ms: " + what);
        }

        public int Recalls;                // turns with it on the screen
        private int recalledAt = -1;
        private string lastBt;
        private int lastBtNo;

        public static List<Song> Album(int n)
        {
            List<Song> l = new List<Song>();
            for (int i = 1; i <= n; i++) l.Add(new Song("Brano prova " + i, "Artista " + i % 3, "Album " + i % 2, 180 + i));
            return l;
        }
    }
}
