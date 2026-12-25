// Controls (docs/59 §10): hit areas, key meanings, taps, the queue's refusals. Everything off unless a test turns it on.
using System;
using System.Collections.Generic;
using Media.Core;
using NavLink.Core;

namespace NavLink.Tests
{
    public static class ControlTests
    {
        static ScreenFrame Media(Deck deck, int kinds)
        {
            MediaReading r = new MediaReading();
            r.Source = MediaSource.Usb; r.Deck = deck; r.TrackNo = 2; r.TrackCount = 9; r.PositionS = 5; r.DurationS = 100;
            return new ScreenFrame(MediaDisplay.Build(r, Ctx(kinds)), null);
        }

        static MediaContext Ctx(int kinds)
        {
            MediaContext c = new MediaContext();
            c.ControlsEnabled = kinds != CommandKind.None; c.CommandKinds = kinds;
            return c;
        }

        static ScreenFrame Radio(int kinds)
        {
            RadioReading r = RadioTests.Readings()[0];              // FM, four presets
            r.Presets[2] = new Preset();                            // the third slot is empty
            return new ScreenFrame(MediaDisplay.Build(null, Ctx(kinds)), RadioDisplay.Build(r, Ctx(kinds)));
        }

        static string Tap(ScreenFrame f, int x, int y) { return ControlMap.Tap(f, x, y).ToString(); }

        [Test]
        public static void EverythingIsOffByDefault()
        {
            Assert.Equal(CommandKind.None, new MediaContext().Allowed, "a new context allows nothing");
            foreach (ScreenFrame f in new ScreenFrame[] { Media(Deck.Play, 0), Radio(0) })
            {
                for (int x = 0; x < 400; x += 7) for (int y = 0; y < 240; y += 7) Assert.Equal("None", Tap(f, x, y), x + "," + y);
                for (int k = 0; k < 256; k++) Assert.Equal(AppCommand.None, ControlMap.Key(f, k).What, "key " + k);
            }
        }

        /// <summary>Every image of an enabled button must react over its whole area, with the command it shows.</summary>
        [Test]
        public static void ButtonsReactWhereTheyAreDrawn()
        {
            UnitFont meas = new UnitFont();
            Dictionary<string, string> want = new Dictionary<string, string>();
            want["cf_btn_prev"] = "Previous"; want["cf_btn_pause"] = "Pause"; want["cf_btn_play"] = "Play"; want["cf_btn_next"] = "Next";
            want["btn_seekdn"] = "SeekDown"; want["btn_seekup"] = "SeekUp";
            int seen = 0;
            foreach (ScreenFrame f in new ScreenFrame[] { Media(Deck.Play, CommandKind.All), Media(Deck.Pause, CommandKind.All), Radio(CommandKind.All) })
                foreach (DrawOp o in f.Radio != null ? RadioLayout.Render(f.Radio, meas) : CofanoLayout.Render(f.Media, meas))
                    foreach (string b in want.Keys)
                        if (o.Kind == DrawKind.Image && o.Image.StartsWith(b))
                        {
                            seen++;
                            Assert.False(o.Image.IndexOf("_off") > 0, "drawn enabled: " + o.Image);
                            for (int x = o.X; x < o.X + o.W; x++)
                                for (int y = o.Y; y < o.Y + o.H; y += 5) Assert.Equal(want[b], Tap(f, x, y), o.Image + " at " + x + "," + y);
                        }
            Assert.Equal(8, seen, "three buttons twice, two on the radio");
        }

        [Test]
        public static void PresetTapsMatchTheirLabelsAndEmptySlotsDoNothing()
        {
            ScreenFrame f = Radio(CommandKind.All);
            string got = "";
            for (int i = 0; i < 4; i++) got += Tap(f, RadioLayout.PresetX + i * RadioLayout.PresetW + 35, 210) + ",";
            Assert.Equal("Preset 1,Preset 2,None,Preset 4,", got, "slots");
            Assert.Equal("None", Tap(f, 200, 100), "above the bar");
        }

        [Test]
        public static void EachKindIsAllowedByItself()
        {
            ScreenFrame f = Media(Deck.Play, CommandKind.PlayPause);
            Assert.Equal("Pause/None/None", Tap(f, 200, 213) + "/" + Tap(f, 100, 213) + "/" + Tap(f, 300, 213), "only play/pause");
            List<string> images = new List<string>();
            foreach (DrawOp o in CofanoLayout.Render(f.Media, new UnitFont())) if (o.Kind == DrawKind.Image) images.Add(o.Image);
            Assert.True(images.Contains("cf_btn_pause_normal_n") && images.Contains("cf_btn_prev_off_n") && images.Contains("cf_btn_next_off_n"), "and drawn that way");
            f = Radio(CommandKind.Preset);
            Assert.Equal("Preset 1/None", Tap(f, 95, 213) + "/" + Tap(f, 20, 213), "presets without seek");
        }

        [Test]
        public static void KeysMeanWhatTheScreenShows()
        {
            ScreenFrame m = Media(Deck.Play, CommandKind.All), r = Radio(CommandKind.All);
            Assert.Equal("Next,Previous,Next,Previous,Pause", Keys(m), "Media");
            Assert.Equal("SeekUp,SeekDown,PresetNext,PresetPrevious,None", Keys(r), "Radio");
            foreach (int left in new int[] { HardKey.Back, HardKey.Voice, HardKey.Preset, 0, 999 })
                Assert.True(ControlMap.Key(m, left).What == AppCommand.None && ControlMap.Key(r, left).What == AppCommand.None, "left to the unit: " + left);
            MediaReading radio = new MediaReading(); radio.Source = MediaSource.Radio;
            Assert.Equal("None,None,None,None,None", Keys(new ScreenFrame(MediaDisplay.Build(radio, Ctx(CommandKind.All)), null)), "a message screen has no controls");
        }

        static string Keys(ScreenFrame f)
        {
            string s = "";
            foreach (int k in new int[] { HardKey.SeekUp, HardKey.SeekDown, HardKey.PresetUp, HardKey.PresetDown, HardKey.Enter })
                s += (s.Length > 0 ? "," : "") + ControlMap.Key(f, k).What;
            return s;
        }

        [Test]
        public static void TheLogNamesTheKey()
        {
            Assert.Equal("hard key 105 SeekUp/ScanUp on Track: Next (not sent: controls off)", ControlMap.Describe(Media(Deck.Play, 0), 105), "as shipped");
            Assert.Equal("hard key 105 SeekUp/ScanUp on Track: Next", ControlMap.Describe(Media(Deck.Play, CommandKind.All), 105), "allowed");
            Assert.Equal("hard key 8 Back on RadioStation: no command", ControlMap.Describe(Radio(0), 8), "no command");
            Assert.Equal("hard key 77 unknown on Track: no command", ControlMap.Describe(Media(Deck.Play, 0), 77), "a key nobody has seen yet");
        }

        [Test]
        public static void SlidingOffAButtonCancelsTheTap()
        {
            ScreenFrame f = Media(Deck.Play, CommandKind.All);
            TapTracker t = new TapTracker();
            t.Press(f, 100, 213);
            Assert.Equal("Previous", t.Release(f, 105, 220).ToString(), "a small slip is still a tap");
            t.Press(f, 100, 213);
            Assert.Equal("None", t.Release(f, 300, 213).ToString(), "released on another button");
            Assert.Equal("None", t.Release(f, 300, 213).ToString(), "a release without a press");
            t.Press(f, 200, 213);
            Assert.Equal("None", t.Release(Media(Deck.Pause, CommandKind.All), 200, 213).ToString(), "it turned from pause to play under the finger");
        }

        static Command C(AppCommand c) { return new Command(c, 0); }

        [Test]
        public static void TheQueueRefusesBouncesAndOldOrMisplacedCommands()
        {
            CommandQueue q = new CommandQueue();
            int t = int.MaxValue - 100;                                    // across the tick wrap
            Assert.True(q.Post(C(AppCommand.Next), MediaSource.Usb, t), "first");
            Assert.False(q.Post(C(AppCommand.Next), MediaSource.Usb, unchecked(t + 200)), "bounce");
            Assert.True(q.Post(C(AppCommand.Next), MediaSource.Usb, unchecked(t + 300)), "a second, wanted skip");
            Assert.True(q.Post(C(AppCommand.Pause), MediaSource.Usb, unchecked(t + 310)), "another button at once");
            Assert.Equal("Next", q.Take(MediaSource.Usb, CommandKind.All, unchecked(t + 400)).ToString(), "in order");
            Assert.Null(q.Take(MediaSource.Bluetooth, CommandKind.All, unchecked(t + 400)), "the source has changed: all dropped");
            Assert.False(q.Post(C(AppCommand.None), MediaSource.Usb, 0), "nothing is not a command");
            q.Post(C(AppCommand.Play), MediaSource.Usb, 10000);
            Assert.Null(q.Take(MediaSource.Usb, CommandKind.All, 10001 + CommandQueue.ExpireMs), "too old: the worker was stuck");
            q.Post(C(AppCommand.Play), MediaSource.Usb, 20000);
            Assert.Null(q.Take(MediaSource.Usb, CommandKind.None, 20000), "controls off");
            for (int i = 0; i < 20; i++) q.Post(C(i % 2 == 0 ? AppCommand.Next : AppCommand.Previous), MediaSource.Usb, 30000 + i);
            int n = 0;
            while (q.Take(MediaSource.Usb, CommandKind.All, 30100) != null) n++;
            Assert.Equal(CommandQueue.MaxWaiting, n, "a drummed button does not pile up");
        }
    }
}
