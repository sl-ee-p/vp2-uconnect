// Commands through the app's own chain against the fakes (docs/59 §10). Runs with every switch on; the master switch is turned on
// by hand in each test, since the app's own is off.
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
            Assert.False(r.Engine.Context.ControlsEnabled, "off as the app is built");
            r.Engine.Context.ControlsEnabled = on;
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
    }
}
