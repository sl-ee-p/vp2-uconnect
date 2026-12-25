// Media.Core tests (Mono; runner from navlink/tests/TestFramework.cs). Readings are the unit's own from 2026-12-25 (docs/03).
using System;
using System.Collections.Generic;
using Media.Core;
using NavLink.Core;

namespace NavLink.Tests
{
    public static class MediaTests
    {
        static readonly string[] Fonts = { "FONT_16R", "FONT_18R", "FONT_20R", "FONT_24R", "FONT_26R", "FONT_30R", "FONT_36R", "FONT_44R" };

        static MediaReading Usb(Deck d, int no, int count, int pos, int dur)
        {
            MediaReading r = new MediaReading();
            r.Source = MediaSource.Usb; r.Deck = d; r.TrackNo = no; r.TrackCount = count; r.PositionS = pos; r.DurationS = dur;
            return r;
        }

        [Test]
        public static void StatusScreensHaveTheirOwnToneAndIcon()
        {
            MediaReading bt = new MediaReading(); bt.Source = MediaSource.Bluetooth; bt.Deck = Deck.Unloaded;
            MediaModel m = MediaDisplay.Build(bt, Lang.It, false);
            Assert.Equal("st_btoff", m.MessageIcon, "BT lost: struck-through BT");
            Assert.Equal("blue", MediaColors.ToneOf(m.MessageIcon), "BT screens are blue");
            MediaReading radio = new MediaReading(); radio.Source = MediaSource.Radio;
            Assert.Equal("teal", MediaColors.ToneOf(MediaDisplay.Build(radio, Lang.It, false).MessageIcon), "radio playing: teal");
            MediaReading dead = new MediaReading(); dead.ServiceOk = false;
            Assert.Equal("amber", MediaColors.ToneOf(MediaDisplay.Build(dead, Lang.It, false).MessageIcon), "errors: amber");
            bool bg = false;
            foreach (DrawOp o in MediaLayout.Render(m, new ApproxMeasurer())) if (o.Image == "bg_msg_blue_n") bg = true;
            Assert.True(bg, "drawn on the blue background");
        }

        [Test]
        public static void LoadingAnimatesTrackDoesNotUseDots()
        {
            MediaReading r = new MediaReading(); r.Source = MediaSource.Usb; r.Deck = Deck.Loading; r.TrackCount = 0;
            MediaContext c = Context(Lang.It, false);
            c.NowMs = MediaDisplay.EqStepMs;
            MediaModel m = MediaDisplay.Build(r, c);
            Assert.Equal(MediaScreen.Loading, m.Kind, "loading screen");
            Assert.Equal(1, m.BusyPhase, "second dot lit");
            Assert.Equal("st_usb", m.MessageIcon, "USB stick icon");
        }

        [Test]
        public static void EmptyStickShowsTheFactoryMessage()
        {
            MediaReading r = Usb(Deck.Stop, 0, 0, 0, 0);   // unit 2026-12-25 R1: probe stick, FILE_TRACK_NOT_FOUND
            r.NoFiles = true;
            MediaModel m = MediaDisplay.Build(r, Lang.It, false);
            Assert.Equal(MediaScreen.NoMedia, m.Kind, "kind");
            Assert.Equal("Nessun file multimediale trovato", m.Message, "same words as the factory Media screen");
            Assert.Equal("USB", m.SourceLabel, "source");
        }

        [Test]
        public static void TestMusicWithoutMetadata()
        {
            // unit 2026-12-25 R1b run 1: PLAY, 4 tracks, track 1, 120 s, position 28 s
            MediaModel m = MediaDisplay.Build(Usb(Deck.Play, 1, 4, 28, 120), Lang.It, false);
            Assert.Equal(MediaScreen.Track, m.Kind, "kind");
            Assert.Equal("Brano 1", m.Title, "fallback title");
            Assert.True(m.TitleIsFallback, "fallback flag");
            Assert.Equal("1 di 4", m.Counter, "counter");
            Assert.Equal("0:28", m.Elapsed, "elapsed");
            Assert.Equal("-1:32", m.Remaining, "remaining");
            Assert.Equal(233, m.ProgressPermille, "progress");
            Assert.True(m.Playing, "playing");
            Assert.Equal("", m.StateNote, "no note while playing");
            Assert.True(m.ControlsShown && !m.ControlsEnabled, "controls shown, disabled until R2");
        }

        static int Lit(List<DrawOp> ops)
        {
            int n = 0;
            foreach (DrawOp o in ops) if (o.Kind == DrawKind.Rect && o.W == 4 && o.H == 4 && o.Color == Palette.Night.Accents[0]) n++;
            return n;
        }

        static bool Draws(List<DrawOp> ops, string stem)
        {
            foreach (DrawOp o in ops) if (o.Kind == DrawKind.Image && o.Image.StartsWith(stem)) return true;
            return false;
        }

        [Test]
        public static void UntaggedTrackGetsTheDialTaggedTheCover()
        {
            ApproxMeasurer meas = new ApproxMeasurer();
            List<DrawOp> ops = MediaLayout.Render(MediaDisplay.Build(Usb(Deck.Play, 1, 4, 60, 120), Lang.It, false), meas);
            Assert.True(Draws(ops, "dial_") && !Draws(ops, "cover_"), "dial instead of the cover");
            Assert.Equal(16, Lit(ops), "half the song: the first 16 of 31 dots");
            Assert.Equal(1, Lit(MediaLayout.Render(MediaDisplay.Build(Usb(Deck.Play, 1, 4, 0, 120), Lang.It, false), meas)), "start");
            Assert.Equal(31, Lit(MediaLayout.Render(MediaDisplay.Build(Usb(Deck.Play, 1, 4, 120, 120), Lang.It, false), meas)), "end");
            Assert.Equal(0, Lit(MediaLayout.Render(MediaDisplay.Build(Usb(Deck.Play, 1, 4, 5, 0), Lang.It, false), meas)), "no duration: none lit");
            MediaReading r = Usb(Deck.Play, 1, 4, 60, 120); r.Title = "Volare"; r.Album = "Nel blu dipinto di blu";
            ops = MediaLayout.Render(MediaDisplay.Build(r, Lang.It, false), meas);
            Assert.True(Draws(ops, "cover_v") && !Draws(ops, "dial_"), "a tagged track keeps the cover in its colour");
            r = new MediaReading(); r.Source = MediaSource.Bluetooth; r.Deck = Deck.Play;
            Assert.False(Draws(MediaLayout.Render(MediaDisplay.Build(r, Lang.It, false), meas), "dial_"), "no number, no dial");
        }

        [Test]
        public static void MetadataWhenKnown()
        {
            MediaReading r = Usb(Deck.Pause, 2, 4, 61, 120);
            r.Title = " Prova Due è "; r.Artist = "VP2 Probe"; r.Album = "R1b Test";
            MediaModel m = MediaDisplay.Build(r, Lang.En, false);
            Assert.Equal("Prova Due è", m.Title, "trimmed title");
            Assert.False(m.TitleIsFallback, "real title");
            Assert.Equal("VP2 Probe", m.Artist, "artist");
            Assert.Equal("Paused", m.StateNote, "paused note");
            Assert.False(m.Playing, "not playing");
            Assert.Equal("2 of 4", m.Counter, "English counter");
        }

        [Test]
        public static void BluetoothConnectedButIdle()
        {
            MediaReading r = new MediaReading();
            r.Source = MediaSource.Bluetooth; r.Deck = Deck.Loading; r.TrackCount = 0;   // unit: LOAD_CONNECT, 0 tracks
            MediaModel m = MediaDisplay.Build(r, Lang.It, false);
            Assert.Equal(MediaScreen.BtIdle, m.Kind, "kind");
            Assert.Equal("Avvia la riproduzione sul telefono", m.MessageSub, "hint");
            Assert.Equal("src_bt", m.SourceIcon, "header icon kept");
        }

        [Test]
        public static void RadioAndServiceErrors()
        {
            MediaReading r = new MediaReading();
            r.Source = MediaSource.Radio;
            Assert.Equal(MediaScreen.OtherSource, MediaDisplay.Build(r, Lang.It, false).Kind, "radio");
            Assert.Equal("È attiva la radio", MediaDisplay.Build(r, Lang.It, false).Message, "radio text");
            r.ServiceOk = false;
            Assert.Equal(MediaScreen.NoService, MediaDisplay.Build(r, Lang.It, false).Kind, "no service");
            Assert.Equal(MediaScreen.Waiting, MediaDisplay.Build(null, Lang.It, false).Kind, "no reading yet");
            Assert.Equal(MediaScreen.Waiting, MediaDisplay.Build(new MediaReading(), Lang.It, false).Kind, "unknown source");
        }

        [Test]
        public static void ClockFormat()
        {
            Assert.Equal("0:00", MediaDisplay.Clock(-5), "negative");
            Assert.Equal("4:05", MediaDisplay.Clock(245), "minutes");
            Assert.Equal("1:02:03", MediaDisplay.Clock(3723), "hours");
            MediaModel m = MediaDisplay.Build(Usb(Deck.Play, 1, 1, 500, 120), Lang.It, false);
            Assert.Equal("2:00", m.Elapsed, "position clamped to the duration");
            Assert.Equal(1000, m.ProgressPermille, "full bar");
            m = MediaDisplay.Build(Usb(Deck.Play, 1, 1, 10, 0), Lang.It, false);
            Assert.Equal(-1, m.ProgressPermille, "no duration, no bar");
            Assert.Equal("", m.Remaining, "no remaining");
        }

        [Test]
        public static void TouchZonesOnlyWhenEnabled()
        {
            MediaModel off = MediaDisplay.Build(Usb(Deck.Play, 1, 4, 28, 120), Lang.It, false);
            Assert.Equal(MediaButton.None, MediaLayout.Hit(off, 200, 220), "disabled");
            MediaModel on = MediaDisplay.Build(Usb(Deck.Play, 1, 4, 28, 120), Lang.It, true);
            Assert.Equal(MediaButton.Previous, MediaLayout.Hit(on, 10, 230), "prev");
            Assert.Equal(MediaButton.PlayPause, MediaLayout.Hit(on, 200, 200), "play");
            Assert.Equal(MediaButton.Next, MediaLayout.Hit(on, 399, 239), "next");
            Assert.Equal(MediaButton.None, MediaLayout.Hit(on, 200, 150), "above the row");
            MediaReading r = new MediaReading(); r.Source = MediaSource.Radio;
            Assert.Equal(MediaButton.None, MediaLayout.Hit(MediaDisplay.Build(r, Lang.It, true), 200, 220), "message screen");
        }

        [Test]
        public static void StringsComplete()
        {
            Dictionary<string, bool> seen = new Dictionary<string, bool>();
            for (int i = 0; i < MediaStrings.Count; i++)
            {
                string k = MediaStrings.KeyAt(i);
                Assert.False(seen.ContainsKey(k), "duplicate key " + k);
                seen[k] = true;
                Assert.True(MediaStrings.English(i).Length > 0 && MediaStrings.Italian(i).Length > 0, "both languages: " + k);
            }
        }

        [Test]
        public static void EveryScreenStaysInsideAndUsesUnitFonts()
        {
            ApproxMeasurer meas = new ApproxMeasurer();
            foreach (MediaModel m in Samples())
                foreach (DrawOp o in MediaLayout.Render(m, meas))
                {
                    string what = m.Kind + " " + o.Kind + " '" + o.Text + o.Image + "'";
                    if (o.Kind == DrawKind.Line)
                    {
                        Assert.True(o.X >= 0 && o.W < 400 && o.Y >= 0 && o.H < 240, "line inside: " + what);
                        continue;
                    }
                    Assert.True(o.X >= 0 && o.Y >= 0 && o.X + o.W <= 400 && o.Y + o.H <= 240, "inside 400x240: " + what);
                    if (o.Kind == DrawKind.Text)
                    {
                        Assert.True(Array.IndexOf(Fonts, o.Font) >= 0, "unit font: " + what);
                        Assert.True(meas.Width(o.Text, o.FontPx) <= o.W + 1, "text fits its box: " + what);
                    }
                }
        }

        [Test]
        public static void LongTitleWrapsToTwoLinesWithEllipsis()
        {
            MediaReading r = Usb(Deck.Play, 3, 12, 10, 300);
            r.Title = "Un titolo davvero molto lungo che non entra in una sola riga dello schermo da quattrocento pixel";
            r.Artist = "Artista";
            List<DrawOp> ops = MediaLayout.Render(MediaDisplay.Build(r, Lang.It, false), new ApproxMeasurer());
            int titleLines = 0;
            string last = "";
            foreach (DrawOp o in ops)
                if (o.Kind == DrawKind.Text && o.Font == "FONT_24R") { titleLines++; last = o.Text; }
            Assert.Equal(2, titleLines, "two title lines");
            bool artist = false;
            foreach (DrawOp o in ops) if (o.Kind == DrawKind.Text && o.Text == "Artista") artist = true;
            Assert.True(artist, "the artist is still shown under a two-line title");
            Assert.True(last.EndsWith("…"), "ellipsis on the last line: " + last);
        }

        [Test]
        public static void KeyChangesWithTheClock()
        {
            string a = MediaDisplay.Key(MediaDisplay.Build(Usb(Deck.Play, 1, 4, 28, 120), Lang.It, false));
            string b = MediaDisplay.Key(MediaDisplay.Build(Usb(Deck.Play, 1, 4, 29, 120), Lang.It, false));
            string c = MediaDisplay.Key(MediaDisplay.Build(Usb(Deck.Play, 1, 4, 29, 120), Lang.It, false));
            Assert.False(a == b, "a second later repaints");
            Assert.Equal(b, c, "same reading, same key");
        }

        /// <summary>One model per screen, both languages; also used by the mock-up harness.</summary>
        public static List<MediaModel> Samples()
        {
            List<MediaModel> list = new List<MediaModel>();
            foreach (Lang L in new Lang[] { Lang.It, Lang.En })
                foreach (MediaReading r in Readings())
                {
                    list.Add(MediaDisplay.Build(r, L, false));
                    list.Add(MediaDisplay.Build(r, Context(L, true)));
                }
            list.Add(MediaDisplay.Build(null, Lang.It, false));
            return list;
        }

        /// <summary>The look on the unit: clock shown, indicator at a mid phase.</summary>
        public static MediaContext Context(Lang L, bool controls)
        {
            MediaContext c = new MediaContext();
            c.Language = L; c.ControlsEnabled = controls; c.Clock = "02:35"; c.NowMs = MediaDisplay.EqStepMs * 2;
            return c;
        }

        public static List<MediaReading> Readings()
        {
            List<MediaReading> l = new List<MediaReading>();
            MediaReading r = Usb(Deck.Stop, 0, 0, 0, 0); r.NoFiles = true; l.Add(r);
            l.Add(Usb(Deck.Play, 1, 4, 28, 120));
            r = Usb(Deck.Pause, 2, 4, 61, 120); r.Title = "Prova Due è"; r.Artist = "VP2 Probe"; r.Album = "R1b Test"; l.Add(r);
            r = Usb(Deck.Play, 7, 128, 3725, 4210);
            r.Title = "Un titolo davvero molto lungo che non entra in una sola riga dello schermo";
            r.Artist = "Un artista con un nome altrettanto lungo e complicato"; r.Album = "Album dal nome lunghissimo, edizione speciale"; l.Add(r);
            r = new MediaReading(); r.Source = MediaSource.Bluetooth; r.Deck = Deck.Loading; r.TrackCount = 0; l.Add(r);
            r = new MediaReading(); r.Source = MediaSource.Bluetooth; r.Deck = Deck.Play; r.TrackNo = 0; r.TrackCount = 0;
            r.PositionS = 83; r.DurationS = 214; r.Title = "Bohemian Rhapsody"; r.Artist = "Queen"; r.Album = "A Night at the Opera"; l.Add(r);
            r = new MediaReading(); r.Source = MediaSource.Bluetooth; r.Deck = Deck.Play; l.Add(r);
            r = new MediaReading(); r.Source = MediaSource.Bluetooth; r.Deck = Deck.Unloaded; l.Add(r);
            r = Usb(Deck.Loading, 0, 0, 0, 0); l.Add(r);
            r = Usb(Deck.Play, 5, 12, 140, 251); r.Title = "Volare"; r.Artist = "Domenico Modugno"; r.Album = "Nel blu dipinto di blu";
            r.Shuffle = true; r.Repeat = true; l.Add(r);
            r = new MediaReading(); r.Source = MediaSource.Radio; l.Add(r);
            r = new MediaReading(); r.ServiceOk = false; l.Add(r);
            r = Usb(Deck.Unloaded, 0, 0, 0, 0); l.Add(r);
            l.Add(Usb(Deck.Play, 1284, 2310, 170, 200));   // four digits on the dial
            l.Add(new MediaReading());   // source not known yet: Waiting
            return l;
        }
    }
}
