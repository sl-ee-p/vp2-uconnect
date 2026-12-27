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
        public bool NoPhone;               // another source plays, and the Bluetooth player says that no phone is connected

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
            BtLost = "bt_lost", BtLostSub = "bt_lost_sub",
            UsbLost = "usb_lost", UsbLostSub = "usb_lost_sub", FromPhone = "from_phone", OfN = "of_n", Radio = "radio",
            UsbSilent = "usb_silent", UsbSilentSub = "usb_silent_sub", NoPhoneSub = "no_phone_sub";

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
            OtherSourceSub, "Tap for Bluetooth", "Tocca per il Bluetooth",
            Waiting, "Reading media…", "Lettura in corso…",
            NoService, "Media service not available", "Servizio media non disponibile",
            NoServiceSub, "Press MEDIA for the factory screen", "Premi MEDIA per la schermata di serie",
            Paused, "Paused", "In pausa",
            Stopped, "Stopped", "Fermo",
            Loading, "Loading…", "Caricamento…",
            Shuffle, "Shuffle", "Casuale",
            Repeat, "Repeat", "Ripeti",
            BtLost, "Bluetooth disconnected", "Bluetooth disconnesso",
            BtLostSub, "Reconnect the phone", "Ricollega il telefono",
            UsbLost, "USB device removed", "Dispositivo USB rimosso",
            UsbLostSub, "Insert the USB stick again", "Inserisci di nuovo la chiavetta USB",
            FromPhone, "Music from the phone", "Musica dal telefono",
            OfN, "of {0}", "di {0}",
            Radio, "Radio", "Radio",
            UsbSilent, "No music from USB", "Nessuna musica da USB",
            UsbSilentSub, "Tap for Bluetooth", "Tocca per il Bluetooth",
            NoPhoneSub, "Connect the phone for Bluetooth", "Collega il telefono per il Bluetooth",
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
        /// <summary>Master switch for every command (docs/59 §10).</summary>
        public bool ControlsEnabled;
        public int CommandKinds = CommandKind.All;   // which kinds the master switch turns on (owner go per kind)
        public int Allowed { get { return ControlsEnabled ? CommandKinds : CommandKind.None; } }
        public string Clock = "";             // "02:35", from the unit's clock; "" hides it
        public bool Night = true;             // theme: SunClock.IsNight(unit clock)
        public long NowMs = -1;               // drives the squares; -1: no animation
        public bool Switching;                // Bluetooth was just asked for and has not come yet (BluetoothFirst)
        public long ReadingMs;                // how long the USB player has been reading without finding a track
    }

    public sealed class MediaModel
    {
        public MediaScreen Kind;
        public bool Night = true;
        public MediaSource Source;
        public string SourceLabel = "", SourceIcon = "";   // icon stem: src_usb / src_bt
        public string Counter = "";                        // "3 di 12"
        public string CountNote = "";                      // "di 12", under the track number that stands in for a title
        public string Title = "", Artist = "", Album = "";
        public bool TitleIsFallback;                       // "Brano 3": no metadata
        public bool Recalled;                              // the song of last time, while nothing is known yet (LastSong)
        public string DialNumber = "";                     // "3": no title is known, the number stands in for it
        public string Elapsed = "", Remaining = "";        // "1:23", "-2:37"
        public int ProgressPermille = -1;                  // 0..1000; -1: no bar
        public bool Playing;
        public string StateNote = "";                      // "In pausa" / "Fermo" / "Caricamento…"
        public string Message = "", MessageSub = "", MessageIcon = "";
        public bool TapForBluetooth;                       // a message screen that asks for the tap
        public bool ControlsShown;
        public int Allowed;                                // CommandKind bits; 0: every button is drawn disabled
        public bool ControlsEnabled { get { return Allowed != CommandKind.None; } }
        public bool Shuffle, Repeat;
        public string Clock = "";
        public int BusyPhase = -1;                         // 0..2 waiting, loading or awaiting a title (animated dots); -1: none
        public int ArtId;                                  // cover in the ArtStore; 0: none (not drawn: no cover in the design)
        public int CoverVariant = -1;                      // 0..7 colour by album/artist; -1: neutral
        public int TitleFade = 1000, SecondFade = 1000;    // 0..1000: text colour from the background; second: the line with artist and album
        public int TitleX, SecondX;                        // pixels beside its place (SongSlide)

        public MediaModel Copy() { return (MediaModel)MemberwiseClone(); }
    }

    public static class MediaDisplay
    {
        public const int CoverVariants = 8, EqStepMs = 500;   // one step of the squares (radio: dots), taken with a poll (MediaEngine)
        public const int SilentMs = 30000;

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
            MediaModel m = BuildCore(ctx.Switching ? null : r, ctx.Language, ctx.Allowed, ctx.ReadingMs);
            m.Night = ctx.Night;
            m.Source = r == null ? MediaSource.Unknown : r.Source;
            m.Clock = ctx.Clock ?? "";
            if ((m.Kind == MediaScreen.Waiting || m.Kind == MediaScreen.Loading) && ctx.NowMs >= 0) m.BusyPhase = (int)(ctx.NowMs / EqStepMs % 3);
            return m;
        }

        static MediaModel BuildCore(MediaReading r, Lang L, int allowed, long readingMs)
        {
            MediaModel m = new MediaModel();
            if (r == null) { Message(m, MediaScreen.Waiting, MediaStrings.Waiting, "", "st_media", L); return m; }
            if (!r.ServiceOk) { Message(m, MediaScreen.NoService, MediaStrings.NoService, MediaStrings.NoServiceSub, "st_error", L); return m; }

            if (r.Source == MediaSource.Usb) { m.SourceLabel = MediaStrings.Get(MediaStrings.Usb, L); m.SourceIcon = "src_usb"; }
            else if (r.Source == MediaSource.Bluetooth) { m.SourceLabel = MediaStrings.Get(MediaStrings.Bluetooth, L); m.SourceIcon = "src_bt"; }
            else if (r.Source == MediaSource.Unknown) { Message(m, MediaScreen.Waiting, MediaStrings.Waiting, "", "st_media", L); return m; }
            else
            {
                if (r.Source == MediaSource.Radio) { m.SourceLabel = MediaStrings.Get(MediaStrings.Radio, L); m.SourceIcon = "src_radio"; }
                Message(m, MediaScreen.OtherSource, r.Source == MediaSource.Radio ? MediaStrings.OtherSourceRadio : MediaStrings.OtherSource,
                        r.NoPhone ? MediaStrings.NoPhoneSub : MediaStrings.OtherSourceSub, r.Source == MediaSource.Radio ? "st_radio" : "st_media", L);
                m.Allowed = allowed;
                m.TapForBluetooth = !r.NoPhone;
                return m;
            }

            if (r.Deck == Deck.Unloaded)
            {
                if (r.Source == MediaSource.Bluetooth) { m.SourceIcon = "src_btoff"; Message(m, MediaScreen.Disconnected, MediaStrings.BtLost, MediaStrings.BtLostSub, "st_btoff", L); }
                else Message(m, MediaScreen.Disconnected, MediaStrings.UsbLost, MediaStrings.UsbLostSub, "st_usboff", L);
                return m;
            }
            if (r.Source == MediaSource.Usb && r.Deck == Deck.Loading && r.TrackCount <= 0)
            {
                // Without a stick the unit can say "reading" for ever (19 min on 2026-12-25).
                if (readingMs >= SilentMs)
                {
                    Message(m, MediaScreen.NoMedia, MediaStrings.UsbSilent, r.NoPhone ? MediaStrings.NoPhoneSub : MediaStrings.UsbSilentSub, "st_nofiles", L);
                    m.Allowed = allowed;
                    m.TapForBluetooth = !r.NoPhone;
                }
                else Message(m, MediaScreen.Loading, MediaStrings.Waiting, "", "st_usb", L);
                return m;
            }
            if (r.Source == MediaSource.Usb && (r.NoFiles || r.TrackCount == 0) && r.Deck != Deck.Loading)
            {
                Message(m, MediaScreen.NoMedia, MediaStrings.NoMedia, MediaStrings.NoMediaSub, "st_nofiles", L);
                return m;
            }
            if (r.Source == MediaSource.Bluetooth && r.TrackCount <= 0 && r.Deck != Deck.Play && r.Deck != Deck.Pause && r.Deck != Deck.Seeking)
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
            if (r.TrackNo > 0 && r.TrackCount > 0) m.CountNote = string.Format(MediaStrings.Get(MediaStrings.OfN, L), r.TrackCount);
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
                + "|" + m.Message + "|" + m.MessageSub + "|" + m.MessageIcon + "|" + m.ControlsShown + "|" + m.Allowed + "|" + m.CountNote
                + "|" + m.Clock + "|" + m.BusyPhase.ToString()
                + "|" + m.DialNumber + "|" + m.TitleFade.ToString() + "|" + m.SecondFade.ToString() + "|" + m.TitleX.ToString() + "|" + m.SecondX.ToString();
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
