// Commands through the app's own chain against the fakes (docs/59 §10). Runs with every switch on, and with every kind allowed,
// also those the app does not allow yet.
using System;
using System.Collections.Generic;
using Media.Core;
using NavLink.Tests;
using Vp2Fake;
using Vp2Media;

namespace Rehearsal
{
    public static class CommandRehearsal
    {
        static Rig New(bool on)
        {
            Rig.Fresh();
            World.Presets.Add(new object[] { "Deejay", 99700 });
            World.Presets.Add(new object[] { "RTL102.5", 102500 });
            Rig r = new Rig();
            Assert.Equal(CommandKind.PlayPause | CommandKind.Skip | CommandKind.Source, r.Engine.Context.Allowed, "as the app is built: no radio commands");
            r.Engine.Context.ControlsEnabled = on;
            r.Engine.Context.CommandKinds = CommandKind.All;
            return r;
        }

        static bool Give(Rig r, Command c)
        {
            ScreenFrame f = r.Session.Frame;
            return r.Session.Commands.Post(c, f.Radio != null ? MediaSource.Radio : f.Media.Source, FakeClock.Now);
        }

        static bool Tap(Rig r, int x) { return Give(r, ControlMap.Tap(r.Session.Frame, x, 213)); }

        static string Sent() { return string.Join(", ", World.Commands.ToArray()); }

        [Test]
        public static void CommandsAreNeverSentWhileTheControlsAreOff()
        {
            Rig r = New(false);
            r.PlayUsb(Rig.Album(4), 1);
            r.Run(3000);
            for (int x = 0; x < 400; x += 20) Assert.False(Tap(r, x), "tap refused at " + x);
            foreach (AppCommand c in new AppCommand[] { AppCommand.Play, AppCommand.Next }) Give(r, new Command(c, 0));   // even if one got this far
            r.Run(3000);
            Assert.Equal("", Sent(), "nothing reached the unit");
        }

        [Test]
        public static void CommandNextSkipsAndTheScreenFollowsAtOnce()
        {
            Rig r = New(true);
            r.After = delegate(Rig x) { x.NoStaleTitle(); };
            List<Song> l = Rig.Album(4);
            r.PlayUsb(l, 1);
            r.Run(5000);
            World.OnCommand = delegate(string c) { if (c.EndsWith("NEXT")) r.PlayUsb(l, World.TrackNo + 1); if (c.EndsWith("PREVIOUS")) r.PlayUsb(l, World.TrackNo - 1); };
            int t0 = FakeClock.Now;
            Assert.True(Tap(r, 300), "next");
            while (r.Model.Counter != "2 di 4") r.Step();
            Assert.True(FakeClock.Now - t0 <= 260, "read right after the command, no message needed: " + (FakeClock.Now - t0));
            r.Run(1000);
            Give(r, ControlMap.Key(r.Session.Frame, HardKey.SeekDown));
            r.Run(1000);
            Assert.Equal("1 di 4", r.Model.Counter, "and back with the key");
            Assert.Equal("USB_MTP_IPOD SetTrackPosition NEXT, USB_MTP_IPOD SetTrackPosition PREVIOUS", Sent(), "exactly these");
        }

        [Test]
        public static void CommandPlayAndPauseFollowTheDeck()
        {
            Rig r = New(true);
            r.PlayBt(Rig.Album(1)[0], 0);
            r.Run(3000);
            World.OnCommand = delegate(string c) { World.Deck = c.EndsWith("PAUSE") ? "PAUSE" : "PLAY"; };
            Tap(r, 200); r.Run(600);
            Assert.False(r.Model.Playing, "paused");
            Tap(r, 200); r.Run(600);
            Assert.True(r.Model.Playing, "playing");
            Assert.Equal("BT_MEDIA SetDeckStatus PAUSE, BT_MEDIA SetDeckStatus PLAY", Sent(), "on the Bluetooth player");
        }

        [Test]
        public static void CommandRadioSeekAndPresets()
        {
            Rig r = New(true);
            World.Source = Rig.Fm;
            r.Run(3000);
            Tap(r, 370); r.Run(300);
            Tap(r, 20); r.Run(300);
            Tap(r, 95); r.Run(300);
            Give(r, ControlMap.Key(r.Session.Frame, HardKey.PresetUp)); r.Run(300);
            Assert.False(Tap(r, 270), "an empty slot");
            Assert.Equal("Seek SeekUp, Seek SeekDown, SetPreset Position 0, SetPreset NextPreset 0", Sent(), "exactly these");
        }

        [Test]
        public static void CommandForASourceThatHasGoneIsDropped()
        {
            Rig r = New(true);
            r.PlayUsb(Rig.Album(4), 1);
            r.Run(3000);
            Tap(r, 300);
            World.Source = Rig.Fm;                                      // the driver pressed RADIO at the same moment
            r.Step();
            Assert.True(World.Commands.Count <= 1 && !Sent().Contains("Seek"), "never a command to the other source: " + Sent());
            r.Run(3000);
            World.Commands.Clear();
            Assert.True(r.Radio != null, "radio");
            Command late = new Command(AppCommand.Next, 0);
            r.Session.Commands.Post(late, MediaSource.Usb, FakeClock.Now);
            r.Run(1000);
            Assert.Equal("", Sent(), "a skip meant for USB does not reach the radio");
        }

        [Test]
        public static void CommandThatFailsIsLoggedAndHarmless()
        {
            Rig r = New(true);
            r.PlayUsb(Rig.Album(4), 1);
            r.Run(3000);
            World.Refuse = true;
            Tap(r, 300); r.Run(500);
            Assert.True(r.Log.Exists(delegate(string s) { return s.StartsWith("command Next refused"); }), "refused by the unit");
            World.Throw = true;
            Tap(r, 200); r.Run(300);
            World.Throw = false;
            Assert.True(r.Log.Exists(delegate(string s) { return s.StartsWith("command Pause refused InvalidOperationException"); }), "an exception");
            r.Run(3000);
            Assert.Equal(MediaScreen.Track, r.Model.Kind, "the screen goes on");
        }

        const string ToBluetooth = "SetEntertainmentSource ENTERTAINMENT_BT";

        /// <summary>Opened while `source` plays, with a unit that follows after `delay` ms (never if below 0).</summary>
        static Rig Opened(string source, int delay)
        {
            Rig.Fresh();
            World.FillMs = 130;                                     // titles as fast as on the unit (docs/03)
            World.Source = source;
            Rig r = new Rig();
            Song song = Rig.Album(1)[0];
            World.OnCommand = delegate(string c) { if (c == ToBluetooth && delay >= 0) FakeClock.After(delay, delegate { r.PlayBt(song, 0); }); };
            r.Session.BluetoothFirst = true;
            r.Reopen();
            return r;
        }

        [Test]
        public static void CommandOpeningGoesToBluetoothByItself()
        {
            foreach (string source in new string[] { Rig.Fm, Rig.Am, "ENTERTAINMENT_AUXIN" })
            {
                Rig r = Opened(source, 500);
                r.After = delegate(Rig x) { Assert.True(x.Radio != null || x.Model.Kind == MediaScreen.Waiting || x.Model.Kind == MediaScreen.Track, "no message in between: " + x.Model.Kind); };
                r.Run(1500);
                Assert.Equal(MediaSource.Bluetooth, r.Model.Source, "from " + source);
                Assert.Equal(MediaScreen.Track, r.Model.Kind, "and the track is there");
                World.Source = Rig.Fm;                              // the driver goes back to the radio
                r.After = null;
                r.Run(20000);
                Assert.Equal(ToBluetooth, Sent(), "asked once, and never against the driver");
            }
        }

        /// <summary>Seen on the unit with a paused phone: the source at once, LOAD_CONNECT for 3 s, then the music.</summary>
        [Test]
        public static void CommandOpeningWaitsForAPausedPhone()
        {
            Rig r = Opened(Rig.Fm, -1);
            Song song = Rig.Album(1)[0];
            World.OnCommand = delegate(string c)
            {
                World.Source = Rig.Bt; World.Deck = "LOAD_CONNECT"; World.Tracks = World.TrackNo = World.DurationS = World.PositionS = 0;
                FakeClock.After(3100, delegate { r.PlayBt(song, 0); });
            };
            r.After = delegate(Rig x) { Assert.True(x.Radio != null || x.Model.Kind == MediaScreen.Waiting || x.Model.Kind == MediaScreen.Track, "no advice in between: " + x.Model.Kind); };
            r.Run(5000);
            Assert.Equal(MediaScreen.Track, r.Model.Kind, "playing");
            Assert.Equal(ToBluetooth, Sent(), "no play command needed");
        }

        /// <summary>The app opened before the phone has connected: the radio goes on, then Bluetooth comes by itself.</summary>
        [Test]
        public static void CommandOpeningWaitsForThePhone()
        {
            Rig r = Opened("ENTERTAINMENT_AUXIN", 500);
            World.Phone = false;
            r.Run(25000);
            Assert.Equal("", Sent(), "no phone: nothing is interrupted");
            Assert.Equal("Collega il telefono per il Bluetooth", r.Model.MessageSub, "and the screen says what to do");
            Assert.False(Tap(r, 200), "a tap cannot help");
            World.Phone = true;
            r.Run(1500);
            Assert.Equal(ToBluetooth, Sent(), "the phone is there");
            Assert.Equal(MediaScreen.Track, r.Model.Kind, "and plays");
        }

        [Test]
        public static void CommandOpeningLeavesMusicAlone()
        {
            Rig r = Opened(Rig.Usb, 0);
            r.PlayUsb(Rig.Album(4), 2);
            r.Run(10000);
            Assert.Equal("", Sent(), "a USB track is playing");
            r = Opened(Rig.Bt, 0);
            r.PlayBt(Rig.Album(1)[0], 0);
            r.Run(10000);
            Assert.Equal("", Sent(), "already Bluetooth");
        }

        [Test]
        public static void CommandOpeningGivesUpAndATapAsksAgain()
        {
            Rig r = Opened("ENTERTAINMENT_AUXIN", -1);
            r.Run(30000);
            Assert.Equal(ToBluetooth + ", " + ToBluetooth, Sent(), "asked twice, then no more");
            Assert.Equal(MediaScreen.OtherSource, r.Model.Kind, "and says so");
            Assert.True(Give(r, ControlMap.Tap(r.Session.Frame, 30, 90)), "a tap anywhere");
            r.Run(300);
            Assert.Equal(MediaScreen.Waiting, r.Model.Kind, "the tap is answered at once");
            Assert.Equal(3, World.Commands.Count, "asked again");
            r.Reopen();
            r.Run(1000);
            Assert.Equal(4, World.Commands.Count, "and so does opening the app again");
        }
    }
}
