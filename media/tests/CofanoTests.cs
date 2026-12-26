// The Media screen's look against the owner's design (media/cofano, docs/59 §5): the numbers are the ones in its specification.
using System;
using System.Collections.Generic;
using Media.Core;
using NavLink.Core;

namespace NavLink.Tests
{
    public static class CofanoTests
    {
        /// <summary>The font the design was measured with is wider: 1 px more or less must not matter here, so a plain rule does.</summary>
        sealed class Half : ITextMeasurer { public int Width(string text, int px) { return text.Length * px / 2; } }
        static readonly ITextMeasurer Meas = new Half();

        static MediaReading Song(string title, string artist, string album)
        {
            MediaReading r = new MediaReading();
            r.Source = MediaSource.Usb; r.Deck = Deck.Play; r.TrackNo = 3; r.TrackCount = 12; r.PositionS = 102; r.DurationS = 248;
            r.Title = title; r.Artist = artist; r.Album = album;
            return r;
        }

        static List<DrawOp> Draw(MediaReading r) { return CofanoLayout.Render(MediaDisplay.Build(r, MediaTests.Context(Lang.It, true)), Meas); }

        static string At(List<DrawOp> ops, string text)
        {
            foreach (DrawOp o in ops) if (o.Kind == DrawKind.Text && o.Text == text) return o.FontPx + "@" + o.Y;
            return "missing";
        }

        static int Images(List<DrawOp> ops, string stem)
        {
            int n = 0;
            foreach (DrawOp o in ops) if (o.Kind == DrawKind.Image && o.Image.StartsWith("cf_" + stem)) n++;
            return n;
        }

        [Test]
        public static void OneLineTitleWithArtistAndAlbum()
        {
            List<DrawOp> ops = Draw(Song("Ultimo Casello", "Officina", "Strade"));
            Assert.Equal("44@66", At(ops, "Ultimo Casello"), "title");
            Assert.Equal("22@118", At(ops, "Officina"), "artist");
            Assert.Equal("22@118", At(ops, " · Strade"), "album on the same line");
            Assert.Equal("18@40", At(ops, "3 di 12"), "track number");
            Assert.Equal("20@187", At(ops, "1:42"), "elapsed");
            Assert.Equal("20@187", At(ops, "-2:26"), "remaining");
            Assert.True(ops.Exists(delegate(DrawOp o) { return o.Image == "cf_ring_15_n"; }), "ring: 40 x 102 / 248 = 16 steps");
            Assert.Equal(1, Images(ops, "progress_16"), "15 at once and one more");
            DrawOp a = ops.Find(delegate(DrawOp o) { return o.Text == "Officina"; }), b = ops.Find(delegate(DrawOp o) { return o.Text == " · Strade"; });
            Assert.True(a.X + a.W == b.X && Math.Abs(a.X - (400 - b.X - b.W)) <= 1, "one line, centred as a whole");
        }

        [Test]
        public static void MissingTextsLeaveTheRestInPlace()
        {
            Assert.Equal("44@80", At(Draw(Song("Ultimo", null, null)), "Ultimo"), "a title alone sits lower");
            Assert.Equal("22@118", At(Draw(Song("Ultimo", null, "Strade")), "Strade"), "an album alone, without the dot");
            List<DrawOp> ops = Draw(Song("Ultimo", "Officina Notturna di Torino", "Strade Bianche"));
            Assert.Equal("22@118/missing", At(ops, "Officina Notturna di Torino") + "/" + At(ops, " · Strade Bianche"), "no room for both: the artist");
        }

        [Test]
        public static void LongTitlesTakeTwoEvenLinesThenAreCut()
        {
            List<DrawOp> ops = Draw(Song("Conversazioni con il navigatore satellitare", "Orchestra", "Album"));      // 43 characters
            Assert.Equal("32@64/32@98", At(ops, "Conversazioni con il") + "/" + At(ops, "navigatore satellitare"), "split where the lines are most even, as large as fits");
            Assert.Equal("20@132/missing", At(ops, "Orchestra") + "/" + At(ops, " · Album"), "the artist only, smaller");
            ops = Draw(Song("Conversazioni notturne con il navigatore satellitare lungo la statale", "Orchestra", null));
            int cut = 0;
            foreach (DrawOp o in ops) if (o.Kind == DrawKind.Text && o.FontPx == 28) { cut++; Assert.Equal(cut == 1 ? 68 : 98, o.Y, "line " + cut); if (cut == 2) Assert.True(o.Text.EndsWith("…"), "cut"); }
            Assert.Equal(2, cut, "two lines at 28 px");
        }

        [Test]
        public static void WithoutATitleTheTrackNumberStandsIn()
        {
            List<DrawOp> ops = Draw(Song(null, null, null));
            Assert.Equal("62@59/24@125/missing", At(ops, "Brano 3") + "/" + At(ops, "di 12") + "/" + At(ops, "3 di 12"), "large, and not said twice");
            MediaReading r = new MediaReading(); r.Source = MediaSource.Bluetooth; r.Deck = Deck.Play;
            ops = Draw(r);
            Assert.Equal("36@84", At(ops, "Musica dal telefono"), "Bluetooth without any data");
            Assert.Equal(0, Images(ops, "progress_") + Images(ops, "ring_"), "no time, no ring");
        }

        [Test]
        public static void MessagesReadLikeTitles()
        {
            MediaReading r = new MediaReading(); r.Source = MediaSource.Bluetooth; r.Deck = Deck.Unloaded;
            List<DrawOp> ops = Draw(r);
            Assert.Equal("20@118", At(ops, "Ricollega il telefono"), "second line");
            Assert.Equal(1, Images(ops, "src_btoff"), "struck-through Bluetooth");
            Assert.True(Images(ops, "btn_prev_off") + Images(ops, "btn_play_off") + Images(ops, "btn_next_off") == 3, "buttons off, even when controls are on");
            r = new MediaReading(); r.Source = MediaSource.Usb; r.NoFiles = true; r.TrackCount = 0; r.Deck = Deck.Stop;
            ops = Draw(r);
            Assert.Equal("32@62/32@96/18@132", At(ops, "Nessun file") + "/" + At(ops, "multimediale trovato") + "/" + At(ops, "Copia la musica sulla chiavetta USB"), "message in two lines");
            r = new MediaReading(); r.Source = MediaSource.Radio;
            Assert.Equal(1, Images(Draw(r), "src_radio"), "radio icon");
        }

        [Test]
        public static void SquaresMoveWhileReading()
        {
            MediaReading r = new MediaReading(); r.Source = MediaSource.Usb; r.Deck = Deck.Loading; r.TrackCount = 0;
            MediaContext c = MediaTests.Context(Lang.It, false);
            string seen = "";
            for (int i = 0; i < 3; i++)
            {
                c.NowMs = i * MediaDisplay.EqStepMs;
                foreach (DrawOp o in CofanoLayout.Render(MediaDisplay.Build(r, c), Meas)) if (o.Kind == DrawKind.Rect && o.Color == CofanoColors.Night.Main) seen += o.X + " ";
            }
            Assert.Equal("178 196 214 ", seen, "the bright one moves on");
        }

        [Test]
        public static void ReadingWithoutAStickEndsInAnAnswer()
        {
            // 2026-12-25: 19 minutes of "reading" with no stick in.
            MediaReading r = new MediaReading(); r.Source = MediaSource.Usb; r.Deck = Deck.Loading; r.TrackCount = 0;
            MediaContext c = MediaTests.Context(Lang.It, false);
            c.ReadingMs = MediaDisplay.SilentMs - 1;
            Assert.Equal(MediaScreen.Loading, MediaDisplay.Build(r, c).Kind, "still reading");
            c.ReadingMs = MediaDisplay.SilentMs;
            Assert.Equal("Nessuna musica da USB", MediaDisplay.Build(r, c).Message, "then it says so");
            Assert.Equal(-1, MediaDisplay.Build(r, c).BusyPhase, "and stands still");
            r.TrackCount = 4;
            Assert.Equal(MediaScreen.Track, MediaDisplay.Build(r, c).Kind, "until tracks are found");
        }

        [Test]
        public static void OnlyAButtonThatIsOnLooksPressed()
        {
            MediaReading r = Song("T", null, null);
            MediaModel on = MediaDisplay.Build(r, MediaTests.Context(Lang.It, true)), off = MediaDisplay.Build(r, MediaTests.Context(Lang.It, false));
            Assert.Equal(1, Images(CofanoLayout.Render(on, Meas, MediaButton.PlayPause), "btn_pause_pressed"), "pressed");
            Assert.Equal(1, Images(CofanoLayout.Render(on, Meas, MediaButton.PlayPause), "btn_next_normal"), "the others not");
            Assert.Equal(1, Images(CofanoLayout.Render(off, Meas, MediaButton.PlayPause), "btn_pause_off"), "off stays off");
        }

        /// <summary>docs/64 O2: each image that is new to the HMI blocks the screen for 14 ms.</summary>
        [Test]
        public static void TheRingNeverNeedsMoreThanFiveImages()
        {
            for (int s = 0; s <= 40; s++)
            {
                MediaModel m = new MediaModel();
                m.ProgressPermille = s * 25;
                List<DrawOp> ops = CofanoLayout.Render(m, new Half());
                int ready = s / 5 * 5;
                string want = "", got = "";
                if (ready > 0) want += "cf_ring_" + ready.ToString("00") + " ";
                for (int i = ready + 1; i <= s; i++) want += "cf_progress_" + i.ToString("00") + " ";
                foreach (DrawOp o in ops) if (o.Image.StartsWith("cf_ring_") || o.Image.StartsWith("cf_progress_")) got += o.Image.Substring(0, o.Image.Length - 2) + " ";
                Assert.Equal(want, got, s + " steps");
            }
        }

        [Test]
        public static void TheRingFillsInFortySteps()
        {
            Assert.Equal("0 0 0 1 20 40 40", CofanoLayout.RingSteps(-1) + " " + CofanoLayout.RingSteps(0) + " " + CofanoLayout.RingSteps(12) + " " + CofanoLayout.RingSteps(13) + " "
                + CofanoLayout.RingSteps(500) + " " + CofanoLayout.RingSteps(1000) + " " + CofanoLayout.RingSteps(1200), "rounded, never beyond");
        }
    }
}
