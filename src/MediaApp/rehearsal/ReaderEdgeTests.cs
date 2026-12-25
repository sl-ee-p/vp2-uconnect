// Errors the SDK can return and the thread hand-over (found with tools/cs_coverage.py).
using System;
using System.Collections.Generic;
using System.Threading;
using Continental.Media;
using Media.Core;
using NavLink.Tests;
using Vp2Fake;
using Vp2Media;

namespace Rehearsal
{
    public static class ReaderEdgeTests
    {
        static readonly LogLine NoLog = new LogLine(delegate(string s) { });

        [Test]
        public static void EveryDeckStatusOfTheUnitIsMapped()
        {
            string s = "";
            foreach (MediaPlayerTypes.DeckStatus d in Enum.GetValues(typeof(MediaPlayerTypes.DeckStatus)))
            {
                Deck m = FactoryReader.MapDeck(d);
                Assert.True(m != Deck.Unknown, d + " has a meaning");
                s += m + " ";
            }
            Assert.Equal("Play Stop Pause Loading Unloaded Seeking Seeking Seeking Seeking Stop Unloaded Loading ", s, "in the SDK's order");
            Assert.Equal(Deck.Unknown, FactoryReader.MapDeck((MediaPlayerTypes.DeckStatus)0x99), "a value nobody has seen");
        }

        [Test]
        public static void APlayerThatComesBackNullIsAFailure()
        {
            Rig.Fresh();
            World.CreateNulls = 1;
            FactoryReader r = new FactoryReader();
            r.Poll();
            Assert.Equal(1, r.Failures, r.LastError);
            for (int i = 0; i < 6; i++) r.Poll();
            Assert.Equal(0, r.Failures, "created at the next try");
        }

#if VP2_ART
        static ArtAnswer Ask(ArtReader a, MediaSource s) { a.Request(5, "album", s, 0); a.Hint(EventHint.ArtReady, 10); return a.Take(20); }

        [Test]
        public static void CoverErrorsAreNotCovers()
        {
            Rig.Fresh();
            FakeClock.Reset(1000);
            World.ArtMs = 0; World.Art = FakeDecoder.File(1);
            ArtReader none = new ArtReader(NoLog);
            Assert.Null(Ask(none, MediaSource.Usb), "no player yet");
            foreach (string error in new string[] { "GetAlbumArt ERROR", "GetAlbumArtData ERROR", "GetAlbumArtData NO_DATA", "GetAlbumArtData DATA_PENDING" })
            {
                World.ArtError = error;
                ArtReader a = new ArtReader(NoLog);
                a.PlayerReady(MediaPlayer.createInstance(MediaPlayerTypes.MediaType.USB_MTP_IPOD, true), MediaSource.Usb);
                ArtAnswer got = Ask(a, MediaSource.Usb);
                if (error.EndsWith("NO_DATA")) Assert.True(got != null && got.Data == null, "the SDK says there is none");
                else Assert.Null(got, error);
                if (!error.EndsWith("PENDING")) continue;
                World.ArtError = null;                                       // the message was for an older request; ours comes now
                Assert.Null(a.Take(30), "not read again without a new message");
                a.Hint(EventHint.ArtReady, 40);
                Assert.NotNull(a.Take(50), "then it is");
            }
            ArtReader r = new ArtReader(NoLog);
            r.PlayerReady(MediaPlayer.createInstance(MediaPlayerTypes.MediaType.USB_MTP_IPOD, true), MediaSource.Usb);
            World.ArtError = null;
            r.Request(5, "album", MediaSource.Usb, 0);
            r.Reset();
            r.Hint(EventHint.ArtReady, 10);
            Assert.Null(r.Take(20), "an answer from before the screen was reopened belongs to nobody");
        }
#endif

#if VP2_EVENTS
        [Test]
        public static void PlaylistErrorsGiveNoTitleAndBackOff()
        {
            foreach (string error in new string[] { "BrowseCurrentPlaylist", "GetCurrentPlaylist" })
            {
                Rig.Fresh();
                World.BrowseError = error;
                Rig r = new Rig();
                World.FillMs = 100;
                r.PlayUsb(Rig.Album(4), 2);
                r.Run(30000);
                Assert.Equal("Brano 2", r.Model.Title, error + " fails: the number stays");
                int lines = r.Log.FindAll(delegate(string s) { return s.StartsWith("metadata: " + error); }).Count;
                Assert.True(lines >= 2 && lines <= 7, "tried again, not in a loop: " + lines);
                World.BrowseError = null;
                r.Run(12000);
                Assert.Equal("Brano prova 2", r.Model.Title, "and recovers");
            }
        }

        [Test]
        public static void ARefusedRegistrationLeavesPolling()
        {
            Rig.Fresh();
            World.RefuseClients = true;
            Rig r = new Rig();
            r.PlayUsb(Rig.Album(4), 2);
            r.Run(3000);
            Assert.Equal("2 di 4", r.Model.Counter, "the screen works by polling");
            Assert.Equal(0, World.Clients, "nothing registered");
            r.Session.Close();
            Assert.Equal(0, World.Clients, "nor unregistered twice");
        }
#endif

#if VP2_MEDIA_COMMANDS && VP2_RADIO_COMMANDS
        [Test]
        public static void CommandsOutOfPlaceAreRefusedByTheSenders()
        {
            Rig.Fresh();
            MediaCommands m = new MediaCommands();
            Command c = new Command(AppCommand.Next, 0);
            c.Source = MediaSource.Usb;
            Assert.False(m.Send(c), "no player yet");
            m.PlayerReady(MediaPlayer.createInstance(MediaPlayerTypes.MediaType.USB_MTP_IPOD, true), MediaSource.Usb);
            Command seek = new Command(AppCommand.SeekUp, 0);
            seek.Source = MediaSource.Usb;
            Assert.False(m.Send(seek), "a radio command");
            RadioCommands t = new RadioCommands();
            Assert.False(t.Send(c), "a media command");
            Assert.True(t.Send(new Command(AppCommand.PresetPrevious, 0)), "previous preset");
            Assert.Equal("SetPreset PreviousPreset 0", string.Join(",", World.Commands.ToArray()), "only that one went out");
        }
#endif

#if VP2_RADIO
        [Test]
        public static void TheTunerReaderSurvivesMissingAnswers()
        {
            Rig.Fresh();
            World.Source = Rig.Fm;
            World.Presets.Add(new object[] { "Deejay", 99700 });
            RadioReader r = new RadioReader();
            Assert.Equal(0, World.TunerCalls + (r.Poll(false).RadioActive ? 1 : 0), "another source: the tuner is left alone");
            World.TunerRefuse = true;                                        // every Get... returns false
            RadioReading x = r.Poll(true);
            Assert.True(x.ServiceOk && x.Band == Band.Unknown && x.Signal == -1 && x.RadioText == null && x.Presets.Count == 0, "blank, no exception");
            World.TunerRefuse = false;
            x = r.Poll(true);
            Assert.True(x.Band == Band.FM && x.Signal == 80 && x.Presets.Count == 1, "complete again at the next poll");
            World.PresetsRefuse = true;
            Assert.Equal(0, new RadioReader().Poll(true).Presets.Count, "presets refused: an empty bar");
        }
#endif

        [Test]
        public static void WorkerTakesMessagesAndCommandsFromTheGuiThread()
        {
            Rig.Fresh();
            FakeClock.Manual = false;
            World.Tracks = 9; World.TrackNo = 1;
            MediaWorker w = new MediaWorker(FakeWin.Create(), NoLog, new FakeDecoder());
            Assert.False(w.Post(new Command(AppCommand.Next, 0)), "not running: refused");
            w.Stop("not running");                                           // harmless
            w.Start();
            w.Start();                                                       // twice is once
            int t0 = Environment.TickCount;
            while (w.Frame.Media.Kind != MediaScreen.Track && Environment.TickCount - t0 < 3000) Thread.Sleep(10);
            Assert.False(w.OnMessage(0x808), "a time message wakes nobody");
#if VP2_EVENTS
            World.TrackNo = 2;
            Assert.True(w.OnMessage(0x804), "a track message does");
#else
            Assert.False(w.OnMessage(0x804), "as shipped no message does");
#endif
            Assert.False(w.Post(new Command(AppCommand.None, 0)), "nothing to send");
            Assert.True(w.Post(new Command(AppCommand.Next, 0)), "queued ...");
            Thread.Sleep(400);
            Assert.Equal(0, World.Commands.Count, "... and dropped by the worker: the controls are off");
            Assert.False(w.Post(new Command(AppCommand.Next, 0)) && w.Post(new Command(AppCommand.Next, 0)), "a bounce");
            w.Stop("test");
            Assert.True(w.Join(2000), "ends");
        }

        [Test]
        public static void WorkerSurvivesATurnThatThrows()
        {
            Rig.Fresh();
            FakeClock.Manual = false;
            bool fail = false;
            // The log throws in the middle of a turn, on the worker's own thread.
            MediaWorker w = new MediaWorker(FakeWin.Create(), new LogLine(delegate(string s)
            {
                if (fail && s.StartsWith("poll #1")) throw new InvalidOperationException("test");
            }), new FakeDecoder());
            fail = true;
            w.Start();
            Thread.Sleep(300);
            fail = false;
            int t0 = Environment.TickCount;
            while (w.Frame.Media.Kind != MediaScreen.Track && Environment.TickCount - t0 < 6000) Thread.Sleep(20);
            Assert.Equal(MediaScreen.Track, w.Frame.Media.Kind, "the session replaced its engine by itself");
            w.Stop("test");
            Assert.True(w.Join(2000), "ends");
        }
    }
}
