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

    public enum MediaScreen { Track, NoMedia, BtIdle, OtherSource, Waiting, NoService, Loading, Disconnected }

    /// <summary>One poll of the factory services. -1 / null mean "not known" (not read, or not yet proven on the unit).</summary>
    public sealed class MediaReading
    {
        public bool ServiceOk = true;      // false: the reads threw or the player could not be created
        public MediaSource Source = MediaSource.Unknown;
        public bool AmFm;                  // with Source Radio: the AM/FM tuner, which has its own screen (not DAB or satellite)
        public Deck Deck = Deck.Unknown;
        public bool NoFiles;               // GetMediaEvent == FILE_TRACK_NOT_FOUND (unit, 2026-12-25: empty stick)
        public int TrackNo = -1, TrackCount = -1;
        public int PositionS = -1, DurationS = -1;
        public string Title, Artist, Album; // R1b metadata: null until browsing is proven on the unit
        public bool Shuffle, Repeat;

        public MediaReading Copy() { return (MediaReading)MemberwiseClone(); }
    }

    /// <summary>All user-visible text, English and Italian (localisation from day one).</summary>
    public static class MediaStrings
    {
        public const string Usb = "usb", Bluetooth = "bluetooth", TrackN = "track_n", Counter = "counter",
            NoMedia = "no_media", NoMediaSub = "no_media_sub", BtIdle = "bt_idle", BtIdleSub = "bt_idle_sub",
            OtherSource = "other_source", OtherSourceRadio = "other_source_radio", OtherSourceSub = "other_source_sub",
            Waiting = "waiting", NoService = "no_service", NoServiceSub = "no_service_sub",
            Paused = "paused", Stopped = "stopped", Loading = "loading", Shuffle = "shuffle", Repeat = "repeat",
            UsbLoading = "usb_loading", UsbLoadingSub = "usb_loading_sub", BtLost = "bt_lost", BtLostSub = "bt_lost_sub",
            UsbLost = "usb_lost", UsbLostSub = "usb_lost_sub", FromPhone = "from_phone";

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
            NoServiceSub, "Press MEDIA for the factory screen", "Premi MEDIA per la schermata di serie",
            Paused, "Paused", "In pausa",
            Stopped, "Stopped", "Fermo",
            Loading, "Loading…", "Caricamento…",
            Shuffle, "Shuffle", "Casuale",
            Repeat, "Repeat", "Ripeti",
            UsbLoading, "Reading the USB stick…", "Lettura della chiavetta USB…",
            UsbLoadingSub, "This can take a moment with many songs", "Con molti brani può volerci un po'",
            BtLost, "Bluetooth disconnected", "Bluetooth disconnesso",
            BtLostSub, "Reconnect the phone to keep listening", "Ricollega il telefono per continuare",
            UsbLost, "USB device removed", "Dispositivo USB rimosso",
            UsbLostSub, "Insert the USB stick again", "Inserisci di nuovo la chiavetta USB",
            FromPhone, "Music from the phone", "Musica dal telefono",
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

    /// <summary>Everything besides the reading that the screen depends on.</summary>
    public sealed class MediaContext
    {
        public Lang Language = Lang.It;
        /// <summary>Master switch for every command. False in the app until R2 (docs/59 §10).</summary>
        public bool ControlsEnabled;
        public int CommandKinds = CommandKind.All;   // which kinds the master switch turns on (owner go per kind)
        public int Allowed { get { return ControlsEnabled ? CommandKinds : CommandKind.None; } }
        public string Clock = "";             // "02:35", from the unit's clock; "" hides it
        public bool Night = true;             // theme: SunClock.IsNight(unit clock)
        public long NowMs = -1;               // drives the meter and the dots; -1: no animation
    }

    public sealed class MediaModel
    {
        public MediaScreen Kind;
        public bool Night = true;
        public MediaSource Source;
        public string SourceLabel = "", SourceIcon = "";   // icon stem: src_usb / src_bt
        public string Counter = "";                        // "3 di 12"
        public string Title = "", Artist = "", Album = "";
        public bool TitleIsFallback;                       // "Brano 3": no metadata
        public string DialNumber = "";                     // "3": the dial replaces the cover when nothing else is known
        public string Elapsed = "", Remaining = "";        // "1:23", "-2:37"
        public int ProgressPermille = -1;                  // 0..1000; -1: no bar
        public bool Playing;
        public string StateNote = "";                      // "In pausa" / "Fermo" / "Caricamento…"
        public string Message = "", MessageSub = "", MessageIcon = "";
        public bool ControlsShown;
        public int Allowed;                                // CommandKind bits; 0: every button is drawn disabled
        public bool ControlsEnabled { get { return Allowed != CommandKind.None; } }
        public bool Shuffle, Repeat;
        public string Clock = "";
        public int EqPhase = -1;                           // 0..3 while playing (animated bars); -1: none
        public int BusyPhase = -1;                         // 0..2 waiting, loading or awaiting a title (animated dots); -1: none
        public int ArtId;                                  // cover in the ArtStore; 0: none, the placeholder is drawn
        public int CoverVariant = -1;                      // 0..7 colour by album/artist; -1: neutral
        public int TitleFade = 1000, ArtistFade = 1000, AlbumFade = 1000;   // 0..1000: text colour from the background (Motion)

        /// <summary>The same screen with the placeholder cover.</summary>
        public MediaModel WithoutArt()
        {
            MediaModel m = (MediaModel)MemberwiseClone();
            m.ArtId = 0;
            return m;
        }

        /// <summary>The same screen without its album colour (ImageBudget).</summary>
        public MediaModel Neutral()
        {
            MediaModel m = (MediaModel)MemberwiseClone();
            m.CoverVariant = -1;
            m.ArtId = 0;
            return m;
        }
    }

    public static class MediaDisplay
    {
        public const int CoverVariants = 8, EqStepMs = 500;   // one step of the meter and the dots, taken with a poll (MediaEngine)

        /// <summary>Shorthand without clock and animation.</summary>
        public static MediaModel Build(MediaReading r, Lang L, bool controlsEnabled)
        {
            MediaContext c = new MediaContext();
            c.Language = L;
            c.ControlsEnabled = controlsEnabled;
            return Build(r, c);
        }

        public static MediaModel Build(MediaReading r, MediaContext ctx)
        {
            MediaModel m = BuildCore(r, ctx.Language, ctx.Allowed);
            m.Night = ctx.Night;
            m.Source = r == null ? MediaSource.Unknown : r.Source;
            m.Clock = ctx.Clock ?? "";
            if (m.Kind == MediaScreen.Track && m.Playing && ctx.NowMs >= 0) m.EqPhase = (int)(ctx.NowMs / EqStepMs % 4);
            if ((m.Kind == MediaScreen.Waiting || m.Kind == MediaScreen.Loading) && ctx.NowMs >= 0) m.BusyPhase = (int)(ctx.NowMs / EqStepMs % 3);
            return m;
        }

        static MediaModel BuildCore(MediaReading r, Lang L, int allowed)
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
                        MediaStrings.OtherSourceSub, r.Source == MediaSource.Radio ? "st_radio" : "st_media", L);
                return m;
            }

            if (r.Deck == Deck.Unloaded)
            {
                if (r.Source == MediaSource.Bluetooth) Message(m, MediaScreen.Disconnected, MediaStrings.BtLost, MediaStrings.BtLostSub, "st_btoff", L);
                else Message(m, MediaScreen.Disconnected, MediaStrings.UsbLost, MediaStrings.UsbLostSub, "st_usboff", L);
                return m;
            }
            if (r.Source == MediaSource.Usb && r.Deck == Deck.Loading && r.TrackCount <= 0)
            {
                Message(m, MediaScreen.Loading, MediaStrings.UsbLoading, MediaStrings.UsbLoadingSub, "st_usb", L);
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
            else if (r.TrackNo > 0) { m.Title = string.Format(MediaStrings.Get(MediaStrings.TrackN, L), r.TrackNo); m.TitleIsFallback = true; m.DialNumber = r.TrackNo.ToString(); }
            else if (r.Source == MediaSource.Bluetooth) { m.Title = MediaStrings.Get(MediaStrings.FromPhone, L); m.TitleIsFallback = true; }
            if (!Empty(r.Artist)) m.Artist = r.Artist.Trim();
            if (!Empty(r.Album)) m.Album = r.Album.Trim();

            // A position of 0 with no duration says nothing (BT without AVRCP position): show no times at all.
            if (r.PositionS > 0 || (r.PositionS == 0 && r.DurationS > 0))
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
            m.Allowed = allowed;
            m.Shuffle = r.Shuffle;
            m.Repeat = r.Repeat;
            string tint = !Empty(r.Album) ? r.Album : !Empty(r.Artist) ? r.Artist : null;
            if (tint != null) m.CoverVariant = (int)(Fnv(tint.Trim().ToLower(System.Globalization.CultureInfo.InvariantCulture)) % CoverVariants);
            return m;
        }

        /// <summary>FNV-1a over UTF-16 code units: the same value on the unit (.NET CF) and off-car (string.GetHashCode is not).</summary>
        public static uint Fnv(string s)
        {
            uint h = 2166136261;
            for (int i = 0; i < s.Length; i++) { h ^= s[i]; h *= 16777619; }
            return h;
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
            return m.Kind.ToString() + "|" + m.Night + "|" + m.SourceIcon + "|" + m.SourceLabel + "|" + m.Counter + "|" + m.Title + "|" + m.TitleIsFallback + "|" + m.Artist + "|" + m.Album
                + "|" + m.Elapsed + "|" + m.Remaining + "|" + m.ProgressPermille.ToString() + "|" + m.Playing + "|" + m.StateNote
                + "|" + m.Message + "|" + m.MessageSub + "|" + m.MessageIcon + "|" + m.ControlsShown + "|" + m.Allowed + "|" + m.Shuffle + "|" + m.Repeat
                + "|" + m.Clock + "|" + m.EqPhase.ToString() + "|" + m.BusyPhase.ToString() + "|" + m.CoverVariant.ToString()
                + "|" + m.DialNumber + "|" + m.ArtId.ToString() + "|" + m.TitleFade.ToString() + "|" + m.ArtistFade.ToString() + "|" + m.AlbumFade.ToString();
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
