// LastSong (docs/59 §4): the last song over Bluetooth, kept over a switch-off, so that opening the app shows it instead of "reading" while
// the unit starts Bluetooth (up to 5.5 s, 2026-12-26). Only its text: no times, and the buttons are off until something plays. Steady decides
// when it shows. The file is written once per song, when the song has stayed for SettleMs or the app is left: it lies on the unit's flash.
// Pure logic, C# 2.0. The worker's thread writes, the GUI thread may read: the song is one object that is replaced, never changed.
using System;
using NavLink.Core;

namespace Media.Core
{
    /// <summary>Where the text is kept (src/MediaApp/SongFile.cs). Both may throw.</summary>
    public interface ISongStore
    {
        string[] Load();                    // null: nothing there
        void Save(string[] lines);
    }

    public sealed class LastSong
    {
        public const int SettleMs = 10000, MaxChars = 200;
        const string Head = "VP2Media song 1", End = "end";

        private sealed class Song
        {
            public string Title, Artist, Album;
            public bool Is(string t, string ar, string al) { return Title == t && Artist == ar && Album == al; }
        }

        private readonly ISongStore store;  // null: remembered while the app runs
        private readonly LogLine log;
        private volatile Song song;
        private Song saved;
        private long since;
        private bool loaded;

        public LastSong(ISongStore store, LogLine log) { this.store = store; this.log = log; }

        public bool Known { get { return song != null; } }

        /// <summary>Once per process. A file that is missing, cut off or not ours is no song.</summary>
        public void Load()
        {
            if (loaded || store == null) return;
            loaded = true;
            try
            {
                string[] l = store.Load();
                if (l == null || l.Length != 5 || l[0] != Head || l[4] != End || l[1].Length == 0) return;
                saved = Make(l[1], l[2], l[3]);
                if (song == null) song = saved;
            }
            catch (Exception ex) { Say("last song not read: " + ex.GetType().Name); }
        }

        /// <summary>A song with its own title is on the screen.</summary>
        public void Shown(MediaModel m, long nowMs)
        {
            if (m.Source != MediaSource.Bluetooth) return;      // opening the app goes to Bluetooth
            string t = Clean(m.Title), ar = Clean(m.Artist), al = Clean(m.Album);
            if (t.Length == 0 || (song != null && song.Is(t, ar, al))) return;
            song = Make(t, ar, al);
            since = nowMs;
        }

        /// <summary>After every turn. leaving: the app is left or ends, so write now.</summary>
        public void Save(long nowMs, bool leaving)
        {
            Song s = song;
            if (store == null || s == null || s == saved || (!leaving && nowMs - since < SettleMs)) return;
            bool same = saved != null && saved.Is(s.Title, s.Artist, s.Album);
            saved = s;                                          // also when it fails: the next song is the next try
            if (same) return;
            try { store.Save(new string[] { Head, s.Title, s.Artist, s.Album, End }); }
            catch (Exception ex) { Say("last song not saved: " + ex.GetType().Name); }
        }

        /// <summary>The song in place of the "reading" picture m, with its clock and theme. null: no song known.</summary>
        public MediaModel Picture(MediaModel m, Lang language)
        {
            Song s = song;
            if (s == null) return null;
            MediaModel p = new MediaModel();
            p.Kind = MediaScreen.Track;
            p.Recalled = true;
            p.Source = MediaSource.Bluetooth;
            p.SourceLabel = MediaStrings.Get(MediaStrings.Bluetooth, language);
            p.SourceIcon = "src_bt";
            p.Title = s.Title; p.Artist = s.Artist; p.Album = s.Album;
            p.Clock = m.Clock;
            p.Night = m.Night;
            return p;
        }

        static Song Make(string t, string ar, string al)
        {
            Song s = new Song();
            s.Title = t; s.Artist = ar; s.Album = al;
            return s;
        }

        /// <summary>One line of the file.</summary>
        static string Clean(string s)
        {
            s = s.Replace('\r', ' ').Replace('\n', ' ').Trim();
            return s.Length > MaxChars ? s.Substring(0, MaxChars).Trim() : s;
        }

        private void Say(string s) { if (log != null) log(s); }
    }
}
