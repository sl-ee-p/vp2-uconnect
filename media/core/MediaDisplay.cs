// Media screen display model (docs/59): turns one reading of the factory media/audio services into what the 400x240
// screen shows. Pure logic, C# 2.0, no Continental types: the unit adapter (src/MediaApp) fills MediaReading from
// IAudio/IMediaPlayer; tests and the mock-up harness fill it by hand. Shares DrawOp/Theme/Lang with NavLink.Core.
using System;
using NavLink.Core;

namespace Media.Core
{
    /// <summary>The entertainment source, from IAudio.CurrentEntertainmentAudioSource.</summary>
    public enum MediaSource { Unknown, Usb, Bluetooth, Radio, Other }

    /// <summary>Deck state, from IMediaPlayer.GetDeckStatus (PLAY/PAUSE/STOP/LOAD_CONNECT/... on the unit).</summary>
    public enum Deck { Unknown, Play, Pause, Stop, Loading, Unloaded, Seeking }

    public enum MediaScreen { Track, NoMedia, BtIdle, OtherSource, Waiting, NoService }

    /// <summary>One poll of the factory services. -1 / null mean "not known" (not read, or not yet proven on the unit).</summary>
    public sealed class MediaReading
    {
        public bool ServiceOk = true;      // false: the reads threw or the player could not be created
        public MediaSource Source = MediaSource.Unknown;
        public Deck Deck = Deck.Unknown;
        public bool NoFiles;               // GetMediaEvent == FILE_TRACK_NOT_FOUND (unit, 2026-12-25: empty stick)
        public int TrackNo = -1, TrackCount = -1;
        public int PositionS = -1, DurationS = -1;
        public string Title, Artist, Album; // R1b metadata: null until browsing is proven on the unit
        public bool Shuffle, Repeat;
    }

    /// <summary>All user-visible text, English and Italian (localisation from day one).</summary>
    public static class MediaStrings
    {
        public const string Usb = "usb", Bluetooth = "bluetooth", TrackN = "track_n", Counter = "counter",
            NoMedia = "no_media", NoMediaSub = "no_media_sub", BtIdle = "bt_idle", BtIdleSub = "bt_idle_sub",
            OtherSource = "other_source", OtherSourceRadio = "other_source_radio", OtherSourceSub = "other_source_sub",
            Waiting = "waiting", NoService = "no_service", NoServiceSub = "no_service_sub",
            Paused = "paused", Stopped = "stopped", Loading = "loading", Shuffle = "shuffle", Repeat = "repeat";

        static readonly string[] Table = new string[] {
            // key, English, Italian
            Usb, "USB", "USB",
            Bluetooth, "Bluetooth", "Bluetooth",
            TrackN, "Track {0}", "Brano {0}",
            Counter, "{0} of {1}", "{0} di {1}",
            NoMedia, "No media files found", "Nessun file multimediale trovato",
            NoMediaSub, "Copy music to the USB stick", "Copia la musica sulla chiavetta USB",
            BtIdle, "Bluetooth connected", "Bluetooth connesso",
            BtIdleSub, "Start playback on the phone", "Avvia la riproduzione sul telefono",
            OtherSource, "Media is not playing", "La musica non è in riproduzione",
            OtherSourceRadio, "The radio is playing", "È attiva la radio",
            OtherSourceSub, "Press MEDIA to play USB or Bluetooth", "Premi MEDIA per USB o Bluetooth",
            Waiting, "Reading media…", "Lettura in corso…",
            NoService, "Media service not available", "Servizio media non disponibile",
            NoServiceSub, "Use the MEDIA key for the factory screen", "Usa il tasto MEDIA per la schermata di serie",
            Paused, "Paused", "In pausa",
            Stopped, "Stopped", "Fermo",
            Loading, "Loading…", "Caricamento…",
            Shuffle, "Shuffle", "Casuale",
            Repeat, "Repeat", "Ripeti",
        };

        public static string Get(string key, Lang lang)
        {
            for (int i = 0; i < Table.Length; i += 3)
                if (Table[i] == key) return Table[i + 1 + (lang == Lang.It ? 1 : 0)];
            return key;
        }

        public static int Count { get { return Table.Length / 3; } }
        public static string KeyAt(int i) { return Table[i * 3]; }
        public static string English(int i) { return Table[i * 3 + 1]; }
        public static string Italian(int i) { return Table[i * 3 + 2]; }
    }

    public sealed class MediaModel
    {
        public MediaScreen Kind;
        public bool Night = true;
        public string SourceLabel = "", SourceIcon = "";   // icon stem: src_usb / src_bt
        public string Counter = "";                        // "3 di 12"
        public string Title = "", Artist = "", Album = "";
        public bool TitleIsFallback;                       // "Brano 3": no metadata
        public string Elapsed = "", Remaining = "";        // "1:23", "-2:37"
        public int ProgressPermille = -1;                  // 0..1000; -1: no bar
        public bool Playing;
        public string StateNote = "";                      // "In pausa" / "Fermo" / "Caricamento…"
        public string Message = "", MessageSub = "", MessageIcon = "";
        public bool ControlsShown, ControlsEnabled;        // enabled only after R2 (owner go per command kind)
        public bool Shuffle, Repeat;
    }

    public static class MediaDisplay
    {
        /// <summary>Build the screen model. controlsEnabled stays false until play/pause/next are proven on the unit (R2).</summary>
        public static MediaModel Build(MediaReading r, Lang L, bool controlsEnabled)
        {
            MediaModel m = new MediaModel();
            if (r == null) { Message(m, MediaScreen.Waiting, MediaStrings.Waiting, "", "st_media", L); return m; }
            if (!r.ServiceOk) { Message(m, MediaScreen.NoService, MediaStrings.NoService, MediaStrings.NoServiceSub, "st_error", L); return m; }

            if (r.Source == MediaSource.Usb) { m.SourceLabel = MediaStrings.Get(MediaStrings.Usb, L); m.SourceIcon = "src_usb"; }
            else if (r.Source == MediaSource.Bluetooth) { m.SourceLabel = MediaStrings.Get(MediaStrings.Bluetooth, L); m.SourceIcon = "src_bt"; }
            else if (r.Source == MediaSource.Unknown) { Message(m, MediaScreen.Waiting, MediaStrings.Waiting, "", "st_media", L); return m; }
            else
            {
                Message(m, MediaScreen.OtherSource, r.Source == MediaSource.Radio ? MediaStrings.OtherSourceRadio : MediaStrings.OtherSource,
                        MediaStrings.OtherSourceSub, "st_media", L);
                return m;
            }

            if (r.Source == MediaSource.Usb && (r.NoFiles || r.TrackCount == 0) && r.Deck != Deck.Loading)
            {
                Message(m, MediaScreen.NoMedia, MediaStrings.NoMedia, MediaStrings.NoMediaSub, "st_nofiles", L);
                return m;
            }
            if (r.Source == MediaSource.Bluetooth && r.TrackCount <= 0 && r.Deck != Deck.Play && r.Deck != Deck.Pause)
            {
                Message(m, MediaScreen.BtIdle, MediaStrings.BtIdle, MediaStrings.BtIdleSub, "st_bt", L);
                return m;
            }

            m.Kind = MediaScreen.Track;
            m.Playing = r.Deck == Deck.Play || r.Deck == Deck.Seeking;
            if (r.Deck == Deck.Pause) m.StateNote = MediaStrings.Get(MediaStrings.Paused, L);
            else if (r.Deck == Deck.Stop) m.StateNote = MediaStrings.Get(MediaStrings.Stopped, L);
            else if (r.Deck == Deck.Loading) m.StateNote = MediaStrings.Get(MediaStrings.Loading, L);

            if (r.TrackNo > 0 && r.TrackCount > 0)
                m.Counter = string.Format(MediaStrings.Get(MediaStrings.Counter, L), r.TrackNo, r.TrackCount);
            if (!Empty(r.Title)) m.Title = r.Title.Trim();
            else if (r.TrackNo > 0) { m.Title = string.Format(MediaStrings.Get(MediaStrings.TrackN, L), r.TrackNo); m.TitleIsFallback = true; }
            if (!Empty(r.Artist)) m.Artist = r.Artist.Trim();
            if (!Empty(r.Album)) m.Album = r.Album.Trim();

            if (r.PositionS >= 0)
            {
                int pos = r.DurationS > 0 ? Math.Min(r.PositionS, r.DurationS) : r.PositionS;
                m.Elapsed = Clock(pos);
                if (r.DurationS > 0)
                {
                    m.Remaining = "-" + Clock(r.DurationS - pos);
                    m.ProgressPermille = (int)((long)pos * 1000 / r.DurationS);
                }
            }
            m.ControlsShown = true;
            m.ControlsEnabled = controlsEnabled;
            m.Shuffle = r.Shuffle;
            m.Repeat = r.Repeat;
            return m;
        }

        /// <summary>m:ss below an hour, h:mm:ss above.</summary>
        public static string Clock(int s)
        {
            if (s < 0) s = 0;
            int h = s / 3600, mi = s / 60 % 60, se = s % 60;
            return h > 0 ? h.ToString() + ":" + mi.ToString("00") + ":" + se.ToString("00") : mi.ToString() + ":" + se.ToString("00");
        }

        /// <summary>Everything the layout reads: a change means a repaint.</summary>
        public static string Key(MediaModel m)
        {
            return m.Kind.ToString() + "|" + m.Night + "|" + m.SourceIcon + "|" + m.Counter + "|" + m.Title + "|" + m.Artist + "|" + m.Album
                + "|" + m.Elapsed + "|" + m.Remaining + "|" + m.ProgressPermille.ToString() + "|" + m.Playing + "|" + m.StateNote
                + "|" + m.Message + "|" + m.MessageSub + "|" + m.ControlsShown + "|" + m.ControlsEnabled + "|" + m.Shuffle + "|" + m.Repeat;
        }

        static void Message(MediaModel m, MediaScreen k, string title, string sub, string icon, Lang L)
        {
            m.Kind = k;
            m.Message = MediaStrings.Get(title, L);
            m.MessageSub = sub.Length > 0 ? MediaStrings.Get(sub, L) : "";
            m.MessageIcon = icon;
        }

        static bool Empty(string s) { return s == null || s.Trim().Length == 0; }
    }
}
