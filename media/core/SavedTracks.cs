// 1-Tap "Salva Brano" track bookmarking (docs/71 Track 3.1): appends "YYYY-MM-DD HH:MM | Artist — Title" to SavedTracks.txt
// beside VP2Media.exe. Zero new factory SDK calls, pure logic C# 2.0, caller-supplied time.
using System;
using System.Globalization;
using NavLink.Core;

namespace Media.Core
{
    public interface IBookmarkStore { void Append(string name, string line); }

    public sealed class SavedTracks
    {
        public const string File = "SavedTracks.txt";
        public const int ToastMs = 2200;

        private readonly IBookmarkStore store;
        private readonly LogLine log;
        private string lastKey = "";
        private long toastUntil = long.MinValue;
        private int count;

        public SavedTracks(IBookmarkStore store, LogLine log) { this.store = store; this.log = log; }

        public int SavedCount { get { return count; } }

        /// <summary>Formats one bookmark line; empty if the track has no real title.</summary>
        public static string Format(MediaModel m, DateTime local)
        {
            if (m == null || m.Kind != MediaScreen.Track || m.Title.Length == 0 || m.TitleIsFallback) return "";
            string stamp = local.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            string body = m.Artist.Length > 0 ? m.Artist + " — " + m.Title : m.Title;
            return stamp + " | " + body;
        }

        /// <summary>Saves the current track once (deduplicating consecutive taps on the same song). True when newly appended.</summary>
        public bool Save(MediaModel m, DateTime local, long nowMs)
        {
            string line = Format(m, local);
            if (line.Length == 0) return false;
            string key = m.Artist + "\0" + m.Title;
            toastUntil = nowMs + ToastMs;
            if (key == lastKey) return false;
            lastKey = key;
            count++;
            if (store != null)
            {
                try { store.Append(File, line); }
                catch (Exception ex) { if (log != null) log("save track: " + ex.GetType().Name); }
            }
            if (log != null) log("saved track: " + line);
            return true;
        }

        /// <summary>Short confirmation text while the toast is active; empty otherwise.</summary>
        public string Toast(long nowMs, Lang lang)
        {
            if (toastUntil == long.MinValue || nowMs >= toastUntil) return "";
            return lang == Lang.It ? "Brano salvato" : "Track saved";
        }
    }
}
