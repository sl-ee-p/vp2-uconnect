// PlaybackClock, Stabilizer and the v3 screens (loading, disconnected, BT without metadata, cover tint, indicator).
using System;
using System.Collections.Generic;
using Media.Core;
using NavLink.Core;

namespace NavLink.Tests
{
    public static class PlaybackTests
    {
        static MediaReading R(MediaSource s, Deck d, int no, int count, int pos, int dur)
        {
            MediaReading r = new MediaReading();
            r.Source = s; r.Deck = d; r.TrackNo = no; r.TrackCount = count; r.PositionS = pos; r.DurationS = dur;
            return r;
        }

        [Test]
        public static void ClockRunsBetweenSparseBluetoothUpdates()
        {
            PlaybackClock c = new PlaybackClock();
            Assert.Equal(40, c.Apply(R(MediaSource.Bluetooth, Deck.Play, 0, 0, 40, 200), 0).PositionS, "first reading as is");
            Assert.Equal(41, c.Apply(R(MediaSource.Bluetooth, Deck.Play, 0, 0, 40, 200), 1000).PositionS, "+1 s");
            Assert.Equal(42, c.Apply(R(MediaSource.Bluetooth, Deck.Play, 0, 0, 40, 200), 2100).PositionS, "+2 s");
            Assert.Equal(43, c.Apply(R(MediaSource.Bluetooth, Deck.Play, 0, 0, 40, 200), 9000).PositionS, "never more than 3 s ahead of the phone");
            Assert.Equal(45, c.Apply(R(MediaSource.Bluetooth, Deck.Play, 0, 0, 45, 200), 9500).PositionS, "a real update wins at once");
            Assert.Equal(30, c.Apply(R(MediaSource.Bluetooth, Deck.Play, 0, 0, 30, 200), 9600).PositionS, "also backwards (seek)");
        }

        [Test]
        public static void ClockStopsWhenPausedAndAtTheEnd()
        {
            PlaybackClock c = new PlaybackClock();
            c.Apply(R(MediaSource.Usb, Deck.Pause, 1, 4, 61, 120), 0);
            Assert.Equal(61, c.Apply(R(MediaSource.Usb, Deck.Pause, 1, 4, 61, 120), 5000).PositionS, "paused: frozen");
            Assert.Equal(61, c.Apply(R(MediaSource.Usb, Deck.Play, 1, 4, 61, 120), 5100).PositionS, "resume: no jump");
            Assert.Equal(62, c.Apply(R(MediaSource.Usb, Deck.Play, 1, 4, 61, 120), 6200).PositionS, "then runs");
            c.Apply(R(MediaSource.Usb, Deck.Play, 2, 4, 119, 120), 7000);
            Assert.Equal(120, c.Apply(R(MediaSource.Usb, Deck.Play, 2, 4, 119, 120), 10000).PositionS, "capped at the duration");
        }

        [Test]
        public static void NewTrackResetsTheClock()
        {
            PlaybackClock c = new PlaybackClock();
            c.Apply(R(MediaSource.Bluetooth, Deck.Play, 0, 0, 150, 200), 0);
            c.Apply(R(MediaSource.Bluetooth, Deck.Play, 0, 0, 150, 200), 2000);
            Assert.Equal(0, c.Apply(R(MediaSource.Bluetooth, Deck.Play, 0, 0, 0, 180), 2500).PositionS, "new track starts at its own position");
        }

        [Test]
        public static void StabilizerHidesAMomentaryUnknownSource()
        {
            Stabilizer s = new Stabilizer();
            MediaReading good = R(MediaSource.Usb, Deck.Play, 1, 4, 28, 120);
            Assert.True(s.Apply(good, 0) == good, "good passes");
            MediaReading blip = new MediaReading();
            Assert.True(s.Apply(blip, 800) == good, "unknown for 0.8 s: keep the last good screen");
            Assert.True(s.Apply(blip, 2500) == blip, "still unknown after 2 s: show it");
            MediaReading radio = R(MediaSource.Radio, Deck.Unknown, -1, -1, -1, -1);
            Assert.True(s.Apply(radio, 2600) == radio, "a real change shows at once");
            MediaReading dead = new MediaReading(); dead.ServiceOk = false;
            Assert.True(s.Apply(dead, 2700) == dead, "a dead service shows at once");
        }

        [Test]
        public static void AmbientOffUsesOnlyTheNeutralSet()
        {
            MediaReading r = R(MediaSource.Usb, Deck.Play, 5, 12, 140, 251);
            r.Album = "Nel blu dipinto di blu"; r.Shuffle = true;
            MediaModel m = MediaDisplay.Build(r, MediaTestsContext());
            Assert.True(m.CoverVariant >= 0, "the album has a tint");
            MediaLayout.Ambient = false;
            try
            {
                foreach (DrawOp o in MediaLayout.Render(m, new ApproxMeasurer()))
                {
                    if (o.Kind == DrawKind.Image) Assert.False(o.Image.IndexOf("_v") >= 0, "neutral image: " + o.Image);
                    if (o.Kind == DrawKind.Rect && o.H == MediaLayout.ProgH && o.X == MediaLayout.ColX && o.W < MediaLayout.ColW)
                        Assert.Equal(Palette.Night.Accents[0], o.Color, "neutral accent on the progress fill");
                }
            }
            finally { MediaLayout.Ambient = true; }
        }

        static MediaContext MediaTestsContext() { return MediaTests.Context(Lang.It, true); }

        [Test]
        public static void LoadingAndDisconnectedScreens()
        {
            Assert.Equal(MediaScreen.Loading, MediaDisplay.Build(R(MediaSource.Usb, Deck.Loading, 0, 0, 0, 0), Lang.It, false).Kind, "USB indexing");
            MediaModel bt = MediaDisplay.Build(R(MediaSource.Bluetooth, Deck.Unloaded, 0, 0, 0, 0), Lang.It, false);
            Assert.Equal(MediaScreen.Disconnected, bt.Kind, "BT lost");
            Assert.Equal("Bluetooth disconnesso", bt.Message, "text");
            Assert.Equal(MediaScreen.Disconnected, MediaDisplay.Build(R(MediaSource.Usb, Deck.Unloaded, 0, 0, 0, 0), Lang.En, false).Kind, "USB removed");
        }

        [Test]
        public static void BluetoothWithoutMetadataStillReadsWell()
        {
            MediaModel m = MediaDisplay.Build(R(MediaSource.Bluetooth, Deck.Play, 0, 0, 0, 0), Lang.It, false);
            Assert.Equal(MediaScreen.Track, m.Kind, "track screen");
            Assert.Equal("Musica dal telefono", m.Title, "fallback title");
            Assert.Equal("", m.Elapsed, "no meaningless 0:00");
            Assert.Equal(-1, m.ProgressPermille, "no bar without a duration");
        }

        [Test]
        public static void CoverTintIsStableAndIndicatorAnimates()
        {
            MediaReading r = R(MediaSource.Usb, Deck.Play, 1, 4, 28, 120);
            r.Album = "R1b Test";
            MediaModel a = MediaDisplay.Build(r, Lang.It, false);
            r.Album = "  r1b test ";
            Assert.Equal(a.CoverVariant, MediaDisplay.Build(r, Lang.It, false).CoverVariant, "case and spaces do not change the tint");
            Assert.True(a.CoverVariant >= 0 && a.CoverVariant < MediaDisplay.CoverVariants, "in range");
            Assert.Equal(2166136261u, MediaDisplay.Fnv(""), "FNV offset basis");
            Assert.Equal(0xE40C292Cu, MediaDisplay.Fnv("a"), "FNV-1a reference value");
            MediaContext c = new MediaContext(); c.NowMs = 0; c.Clock = "02:35";
            HashSet<int> phases = new HashSet<int>();
            for (long t = 0; t < 4 * MediaDisplay.EqStepMs; t += MediaDisplay.EqStepMs) { c.NowMs = t; phases.Add(MediaDisplay.Build(r, c).EqPhase); }
            Assert.Equal(4, phases.Count, "four phases");
            r.Deck = Deck.Pause;
            Assert.Equal(-1, MediaDisplay.Build(r, c).EqPhase, "no indicator while paused");
            Assert.Equal("02:35", MediaDisplay.Build(r, c).Clock, "clock passed through");
        }
    }
}
