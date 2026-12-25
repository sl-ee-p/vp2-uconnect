// Branches the scenario tests do not reach (found with tools/cs_coverage.py), and one thing coverage cannot see: that the repaint
// key holds every field the layouts draw.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using Media.Core;
using NavLink.Core;

namespace NavLink.Tests
{
    public static class EdgeTests
    {
        static readonly ApproxMeasurer Meas = new ApproxMeasurer();

        static string Dump(List<DrawOp> ops)
        {
            StringBuilder b = new StringBuilder();
            foreach (DrawOp o in ops) b.Append(o.Kind).Append(o.X).Append(',').Append(o.Y).Append(',').Append(o.W).Append(',').Append(o.H).Append(o.Color).Append(o.Image).Append(o.Font).Append(o.Text).Append(';');
            return b.ToString();
        }

        delegate string Of(object model);

        /// <summary>Changes one field after the other; whatever changes the picture must change the key.</summary>
        static string Missing(object model, Of picture, Of key)
        {
            string missing = "";
            string p0 = picture(model), k0 = key(model);
            foreach (FieldInfo f in model.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                object old = f.GetValue(model);
                object[] tries;
                if (f.FieldType == typeof(string)) tries = new object[] { "", "Altro" };
                else if (f.FieldType == typeof(bool)) tries = new object[] { !(bool)old };
                else if (f.FieldType == typeof(int)) tries = new object[] { -1, 0, 1, 2, 500 };
                else if (f.FieldType == typeof(string[])) tries = new object[] { new string[] { "Uno", "Due", "—", "4" } };
                else if (f.FieldType.IsEnum) { Array a = Enum.GetValues(f.FieldType); tries = new object[a.Length]; for (int i = 0; i < a.Length; i++) tries[i] = a.GetValue(i); }
                else throw new Exception("a field type this test does not know: " + f.Name);
                foreach (object v in tries)
                {
                    f.SetValue(model, v);
                    string p;
                    try { p = picture(model); } catch (Exception) { continue; }    // a combination that cannot occur
                    if (p != p0 && key(model) == k0 && missing.IndexOf(f.Name) < 0) missing += f.Name + " ";
                }
                f.SetValue(model, old);
            }
            return missing.Trim();
        }

        static string Merge(string all, string more)
        {
            string s = "";
            foreach (string f in more.Split(' ')) if (f.Length > 0 && (" " + all).IndexOf(" " + f + " ") < 0) s += f + " ";
            return s;
        }

        static string MediaPicture(object m) { return Dump(MediaLayout.Render((MediaModel)m, Meas)); }
        static string MediaKey(object m) { return MediaDisplay.Key((MediaModel)m); }
        static string RadioPicture(object m) { return Dump(RadioLayout.Render((RadioModel)m, Meas)); }
        static string RadioKey(object m) { return RadioDisplay.Key((RadioModel)m); }

        [Test]
        public static void EveryDrawnFieldIsInTheRepaintKey()
        {
            string all = "";
            foreach (MediaReading r in MediaTests.Readings())
                all += Merge(all, Missing(MediaDisplay.Build(r, MediaTests.Context(Lang.It, true)), MediaPicture, MediaKey));
            Assert.Equal("", all, "Media fields that would not repaint");
            foreach (RadioReading r in RadioTests.Readings())
            {
                MediaContext c = RadioTests.Ctx(Lang.It); c.ControlsEnabled = true;
                all += Merge(all, Missing(RadioDisplay.Build(r, c), RadioPicture, RadioKey));
            }
            Assert.Equal("", all, "Radio fields that would not repaint");
        }

        [Test]
        public static void StoppedAndLoadingTracksSaySo()
        {
            MediaReading r = new MediaReading();
            r.Source = MediaSource.Usb; r.TrackNo = 2; r.TrackCount = 9; r.PositionS = 3; r.DurationS = 90;
            r.Deck = Deck.Stop;
            Assert.Equal("Fermo", MediaDisplay.Build(r, Lang.It, false).StateNote, "stopped");
            Assert.False(MediaDisplay.Build(r, Lang.It, false).Playing, "stopped is not playing");
            r.Deck = Deck.Loading;
            Assert.Equal("Loading…", MediaDisplay.Build(r, Lang.En, false).StateNote, "loading a track");
            r.Deck = Deck.Seeking;
            Assert.True(MediaDisplay.Build(r, Lang.It, false).Playing, "fast forward counts as playing");
            r.Deck = Deck.Unknown;
            Assert.Equal("", MediaDisplay.Build(r, Lang.It, false).StateNote, "unknown says nothing");
        }

        [Test]
        public static void FlatModeDrawsNoBackgroundImage()
        {
            MediaLayout.Flat = true;
            try
            {
                MediaContext c = MediaTests.Context(Lang.It, false);
                foreach (MediaReading r in MediaTests.Readings()) CheckFlat(MediaLayout.Render(MediaDisplay.Build(r, c), Meas));
                foreach (RadioReading r in RadioTests.Readings()) CheckFlat(RadioLayout.Render(RadioDisplay.Build(r, c), Meas));
            }
            finally { MediaLayout.Flat = false; }
        }

        static void CheckFlat(List<DrawOp> ops)
        {
            Assert.True(ops[0].Kind == DrawKind.Rect && ops[0].W == 400 && ops[0].H == 240, "a plain background first");
            foreach (DrawOp o in ops) Assert.False(o.Kind == DrawKind.Image && o.Image.StartsWith("bg_"), o.Image);
        }

        [Test]
        public static void NothingReadYetIsHandledEverywhere()
        {
            Assert.Null(new PlaybackClock().Apply(null, 0), "clock");
            Assert.Null(new Stabilizer().Apply(null, 0), "stabilizer");
            Assert.Null(new TrackTracker().Apply(null, 0), "tracker");
            Assert.Null(new StationTracker().Apply(null, 0), "stations");
            RadioStabilizer s = new RadioStabilizer();
            Assert.Null(s.Apply(null, 0), "radio stabilizer, nothing before");
            RadioReading good = RadioTests.Readings()[0];
            Assert.True(object.ReferenceEquals(good, s.Apply(good, 0)) && object.ReferenceEquals(good, s.Apply(null, 100)), "the last good one stays");
            RadioReading failed = new RadioReading();
            Assert.True(object.ReferenceEquals(good, s.Apply(failed, 1900)), "for two seconds");
            Assert.True(object.ReferenceEquals(failed, s.Apply(failed, 2100)), "not longer");
            Assert.True(object.ReferenceEquals(failed, s.Apply(null, 2200)) || s.Apply(null, 2200) == good, "and never fails");
            Assert.Equal(0, new ArtStore().Find(null), "no album");
            Assert.False(new MediaEvents().Post(0x801), "messages are ignored while events are off");
        }

        [Test]
        public static void MismatchedPicturesAreRefused()
        {
            Assert.True(Throws(delegate { new Pixels(0, 5); }), "no width");
            Assert.True(Throws(delegate { new Pixels(10, 10, new int[5]); }), "too few pixels");
            Assert.True(Throws(delegate { ArtImage.Compose(new Pixels(140, 140), new Pixels(20, 20)); }), "a background of another size");
            byte[] png = new byte[24];
            png[0] = 0x89; png[1] = (byte)'P'; png[2] = (byte)'N'; png[3] = (byte)'G'; png[16] = 1;
            int w, h;
            Assert.False(ArtFile.Size(png, out w, out h), "16 million pixels wide");
        }

        delegate void Action0();
        static bool Throws(Action0 a) { try { a(); return false; } catch (ArgumentException) { return true; } }

        [Test]
        public static void OddRadioReadings()
        {
            string v, u;
            RadioDisplay.Frequency(Band.FM, 0, out v, out u);
            Assert.Equal("/", v + "/" + u, "no frequency");
            RadioDisplay.Frequency(Band.Unknown, 1234, out v, out u);
            Assert.Equal("1234/", v + "/" + u, "an unknown band has no unit");
            RadioReading r = new RadioReading();                            // tuned, but the band is not known yet
            RadioModel m = RadioDisplay.Build(r, new MediaContext());
            Assert.Equal("//", m.BandLabel + "/" + m.BandIcon + "/" + m.FreqUnit, "blank, not wrong");
            foreach (DrawOp o in RadioLayout.Render(m, Meas)) Assert.False(o.Kind == DrawKind.Image && o.Image.StartsWith("src_"), "no chip icon");
            Assert.Equal(-1, RadioDisplay.Build(null, new MediaContext()).BusyPhase, "no animation without a clock");
        }

        [Test]
        public static void EveryKeyHasItsName()
        {
            string s = "";
            foreach (int k in new int[] { 8, 50, 68, 80, 83, 85, 99, 105, 1 }) s += HardKey.Name(k) + " ";
            Assert.Equal("Back Enter PresetDown Preset Voice PresetUp SeekDown/ScanDown SeekUp/ScanUp unknown ", s, "docs/47");
            Assert.Equal(CommandKind.None, CommandKind.Of(AppCommand.None), "no command, no kind");
            RadioReading off = new RadioReading(); off.RadioActive = false;
            ScreenFrame f = new ScreenFrame(MediaDisplay.Build(null, new MediaContext()), RadioDisplay.Build(off, new MediaContext()));
            Assert.Equal(AppCommand.None, ControlMap.KeyMeaning(f, HardKey.SeekUp), "a radio message screen has no controls");
        }

        [Test]
        public static void UnknownStringKeysShowThemselves()
        {
            Assert.Equal("no_such_key", MediaStrings.Get("no_such_key", Lang.It), "Media: visible, not a crash");
            Assert.Equal("no_such_key", RadioStrings.Get("no_such_key", Lang.En), "Radio");
        }
    }
}
