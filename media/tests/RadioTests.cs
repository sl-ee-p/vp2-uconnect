// Radio screen tests (docs/60): display model, frequency units, presets, StationTracker, layout bounds.
using System;
using System.Collections.Generic;
using Media.Core;
using NavLink.Core;

namespace NavLink.Tests
{
    public static class RadioTests
    {
        static readonly string[] Fonts = { "FONT_16R", "FONT_18R", "FONT_24R", "FONT_26R", "FONT_30R", "FONT_36R", "FONT_44R" };

        static Preset P(string name, int f)
        {
            Preset p = new Preset(); p.Name = name; p.Frequency = f; p.Empty = false; return p;
        }

        static RadioReading Fm(int f, string ps, string rt)
        {
            RadioReading r = new RadioReading();
            r.Band = Band.FM; r.Frequency = f; r.Ps = ps; r.RadioText = rt; r.Signal = 80;
            return r;
        }

        public static MediaContext Ctx(Lang L)
        {
            MediaContext c = new MediaContext(); c.Language = L; c.Clock = "02:35"; c.NowMs = MediaDisplay.EqStepMs * 2; return c;
        }

        [Test]
        public static void TheUnitsOwnAmStation()
        {
            // unit 2026-12-25: AM 576 kHz, three empty presets, no RDS on AM
            RadioReading r = new RadioReading();
            r.Band = Band.AM; r.Frequency = 576;
            for (int i = 0; i < 3; i++) r.Presets.Add(new Preset());
            RadioModel m = RadioDisplay.Build(r, Ctx(Lang.It));
            Assert.Equal(RadioScreen.Station, m.Kind, "station screen");
            Assert.Equal("576", m.FreqValue, "kHz value");
            Assert.Equal("kHz", m.FreqUnit, "unit");
            Assert.True(m.NameIsFallback, "no RDS on AM");
            Assert.Equal("Nessuna preselezione memorizzata", m.PresetsNote, "empty presets");
        }

        [Test]
        public static void FmFrequencyInAnyUnit()
        {
            foreach (int f in new int[] { 102500, 10250, 1025, 102 })
            {
                string v, u;
                RadioDisplay.Frequency(Band.FM, f, out v, out u);
                Assert.Equal(f == 102 ? "102.0" : "102.5", v, "value for " + f);
                Assert.Equal("MHz", u, "unit for " + f);
            }
            string a, b;
            RadioDisplay.Frequency(Band.FM, 87500, out a, out b);
            Assert.Equal("87.5", a, "band start");
            RadioDisplay.Frequency(Band.FM, 10800, out a, out b);
            Assert.Equal("108.0", a, "band end");
        }

        [Test]
        public static void RdsAndPresets()
        {
            RadioReading r = Fm(102500, "RTL102.5", "Ora in onda: Vasco Rossi - Albachiara");
            r.Pty = 10;
            r.Presets.Add(P("Deejay", 99700)); r.Presets.Add(P("RTL102.5", 102500)); r.Presets.Add(P(null, 104500)); r.Presets.Add(new Preset());
            RadioModel m = RadioDisplay.Build(r, Ctx(Lang.It));
            Assert.Equal("RTL102.5", m.Name, "PS");
            Assert.Equal("Musica pop", m.PtyLabel, "PTY in Italian");
            Assert.Equal(1, m.PresetSelected, "the preset on this frequency");
            Assert.Equal("104.5", m.PresetLabels[2], "nameless preset shows its frequency");
            Assert.Equal("—", m.PresetLabels[3], "empty slot");
            Assert.Equal(3, m.SignalBars, "signal 80 -> 3 bars");
            Assert.True(m.Variant >= 0, "tinted by the station name");
        }

        [Test]
        public static void TuningShowsNoRdsAndMessagesShowAtOnce()
        {
            RadioReading r = Fm(10170, "OLD", "old text"); r.Tuning = true;
            RadioModel m = RadioDisplay.Build(r, Ctx(Lang.It));
            Assert.Equal(RadioScreen.Tuning, m.Kind, "tuning");
            Assert.Equal("Sintonizzazione…", m.Name, "tuning note as the name");
            Assert.Equal("", m.Text, "no RT while tuning");
            r = new RadioReading(); r.RadioActive = false;
            Assert.Equal(RadioScreen.NotActive, RadioDisplay.Build(r, Ctx(Lang.It)).Kind, "another source");
            r = new RadioReading(); r.ServiceOk = false;
            Assert.Equal(RadioScreen.NoService, RadioDisplay.Build(r, Ctx(Lang.It)).Kind, "dead service");
            Assert.Equal(RadioScreen.Waiting, RadioDisplay.Build(null, Ctx(Lang.It)).Kind, "nothing read yet");
        }

        [Test]
        public static void NewStationDropsTheOldRdsAtOnce()
        {
            StationTracker t = new StationTracker();
            Assert.Equal("RTL102.5", t.Apply(Fm(102500, "RTL102.5", "Vasco"), 0).Ps, "A");
            RadioReading b = t.Apply(Fm(99700, "RTL102.5", "Vasco"), 500);   // tuner still holds A's RDS
            Assert.Null(b.Ps, "stale PS hidden on the new frequency");
            Assert.Null(b.RadioText, "stale RT hidden");
            b = t.Apply(Fm(99700, "DEEJAY", "Vasco"), 1500);
            Assert.Equal("DEEJAY", b.Ps, "the real PS shows at once");
            Assert.Null(b.RadioText, "RT still the old one: hidden");
            Assert.Equal("Linus", t.Apply(Fm(99700, "DEEJAY", "Linus"), 2000).RadioText, "new RT shows");
        }

        [Test]
        public static void AStationLeftBeforeItsNameCameLendsItToNobody()
        {
            StationTracker t = new StationTracker();
            t.Apply(Fm(102500, "RTL102.5", null), 0);
            Assert.Null(t.Apply(Fm(99700, null, null), 6000).Ps, "B: no name yet");
            Assert.Null(t.Apply(Fm(104500, "RTL102.5", null), 7000).Ps, "C: A's name is not forgotten");
            Assert.Null(t.Apply(Fm(104500, "DEEJAY", null), 8000).Ps, "C: this may be B's");
            Assert.Equal("Virgin", t.Apply(Fm(104500, "Virgin", null), 7000 + StationTracker.StaleHoldMs).Ps, "4 s after the change: C's");
            Assert.Equal("RAI R1", t.Apply(Fm(89300, "RAI R1", null), 20000).Ps, "after a quiet station: at once");
        }

        [Test]
        public static void ANameThatWasHeldBackIsStillThePreviousOne()
        {
            StationTracker t = new StationTracker();
            t.Apply(Fm(99700, "DEEJAY", null), 0);
            t.Apply(Fm(94500, null, null), 6000);
            Assert.Null(t.Apply(Fm(102500, "RTL102.5", null), 7000).Ps, "held: B left too early");
            Assert.Null(t.Apply(Fm(102500, "RTL102.5", null), 10900).Ps, "still held");
            Assert.Null(t.Apply(Fm(107900, "RTL102.5", null), 11000).Ps, "a station without a name must not take it over");
        }

        [Test]
        public static void TheProgrammeTypeOfTheOldStationGoesWithItsName()
        {
            StationTracker t = new StationTracker();
            RadioReading a = Fm(102500, "RTL102.5", null); a.Pty = 10;
            Assert.Equal(10, t.Apply(a, 0).Pty, "with its name");
            RadioReading b = Fm(104500, null, null); b.Pty = 10;               // no name yet, the decoder still says "pop music"
            Assert.Equal(-1, t.Apply(b, 6000).Pty, "not the new station's");
            Assert.Equal(10, t.Apply(b, 6000 + StationTracker.StaleHoldMs).Pty, "a station without a name keeps its own type");
            RadioReading c = Fm(99700, "DEEJAY", null); c.Pty = 11;
            Assert.Equal(11, t.Apply(c, 20000).Pty, "at once with a new name");
        }

        [Test]
        public static void BackOnAnotherStationTheDecoderIsNotTrustedAtOnce()
        {
            StationTracker t = new StationTracker();
            t.Apply(Fm(102500, "RTL102.5", null), 0);
            t.Away();
            Assert.Equal("RTL102.5", t.Apply(Fm(102500, "RTL102.5", null), 60000).Ps, "same station: at once");
            t.Away();
            Assert.Null(t.Apply(Fm(99700, "Virgin", null), 90000).Ps, "a name from a station we never saw");
            Assert.Equal("DEEJAY", t.Apply(Fm(99700, "DEEJAY", null), 90000 + StationTracker.StaleHoldMs).Ps, "after the hold");
        }

        [Test]
        public static void SameNetworkNameIsAcceptedAfterTheHold()
        {
            StationTracker t = new StationTracker();
            t.Apply(Fm(102500, "RAI R1", null), 0);
            Assert.Null(t.Apply(Fm(89300, "RAI R1", null), 100).Ps, "held");
            Assert.Equal("RAI R1", t.Apply(Fm(89300, "RAI R1", null), 100 + StationTracker.StaleHoldMs).Ps, "same name, other transmitter: shown");
            Assert.Equal(2, t.Generation, "two stations");
        }

        [Test]
        public static void TouchZones()
        {
            RadioReading r = Fm(102500, "RTL102.5", null);
            MediaContext c = Ctx(Lang.It); c.ControlsEnabled = true;
            RadioModel m = RadioDisplay.Build(r, c);
            int p;
            Assert.Equal(RadioButton.SeekDown, RadioLayout.Hit(m, 10, 220, out p), "seek down");
            Assert.Equal(RadioButton.SeekUp, RadioLayout.Hit(m, 395, 220, out p), "seek up");
            Assert.Equal(RadioButton.Preset, RadioLayout.Hit(m, 200, 220, out p), "preset");
            Assert.Equal(2, p, "third slot");
            c.ControlsEnabled = false;
            Assert.Equal(RadioButton.None, RadioLayout.Hit(RadioDisplay.Build(r, c), 200, 220, out p), "disabled until R2");
        }

        [Test]
        public static void LongPresetNameShowsItsFrequency()
        {
            RadioReading r = Fm(99700, "DEEJAY", null);
            r.Presets.Add(P("RTL102.5", 102500)); r.Presets.Add(P("Virgin", 104500));
            List<string> texts = new List<string>();
            foreach (DrawOp o in RadioLayout.Render(RadioDisplay.Build(r, Ctx(Lang.It)), new ApproxMeasurer()))
                if (o.Kind == DrawKind.Text) texts.Add(o.Text);
            Assert.True(texts.Contains("102.5"), "RTL102.5 does not fit 70 px: its frequency instead");
            Assert.True(texts.Contains("Virgin"), "a name that fits stays");
        }

        [Test]
        public static void TuningAndWaitingAnimate()
        {
            MediaContext c = Ctx(Lang.It);
            RadioReading r = Fm(10170, null, null); r.Tuning = true;
            List<int> phases = new List<int>();
            for (long t = 0; t < 3 * MediaDisplay.EqStepMs; t += MediaDisplay.EqStepMs) { c.NowMs = t; phases.Add(RadioDisplay.Build(r, c).BusyPhase); }
            Assert.Equal("0,1,2", string.Join(",", phases.ConvertAll<string>(delegate(int i) { return i.ToString(); }).ToArray()), "dots move");
            Assert.Equal(0, RadioDisplay.Build(null, c).BusyPhase >= 0 ? 0 : 1, "waiting animates");
            Assert.Equal(-1, RadioDisplay.Build(Fm(102500, "RTL102.5", null), c).BusyPhase, "a tuned station does not");
        }

        [Test]
        public static void StatusTextsAreNeverCut()
        {
            ApproxMeasurer meas = new ApproxMeasurer();
            foreach (Lang L in new Lang[] { Lang.It, Lang.En })
            {
                foreach (RadioReading r in Readings())
                {
                    RadioModel m = RadioDisplay.Build(r, Ctx(L));
                    if (m.Message.Length > 0) Assert.True(HasText(RadioLayout.Render(m, meas), m.MessageSub), "radio hint whole: " + m.MessageSub);
                }
                foreach (MediaReading r in MediaTests.Readings())
                {
                    MediaModel m = MediaDisplay.Build(r, MediaTests.Context(L, false));
                    if (m.Message.Length > 0) Assert.True(HasText(MediaLayout.Render(m, meas), m.MessageSub), "media hint whole: " + m.MessageSub);
                }
            }
        }

        static bool HasText(List<DrawOp> ops, string t)
        {
            if (t.Length == 0) return true;
            foreach (DrawOp o in ops) if (o.Kind == DrawKind.Text && o.Text == t) return true;
            return false;
        }

        [Test]
        public static void StringsComplete()
        {
            Dictionary<string, bool> seen = new Dictionary<string, bool>();
            for (int i = 0; i < RadioStrings.Count; i++)
            {
                Assert.False(seen.ContainsKey(RadioStrings.KeyAt(i)), "duplicate " + RadioStrings.KeyAt(i));
                seen[RadioStrings.KeyAt(i)] = true;
                Assert.True(RadioStrings.English(i).Length > 0 && RadioStrings.Italian(i).Length > 0, RadioStrings.KeyAt(i));
            }
            for (int code = 1; code <= 31; code++)
                Assert.True(RadioStrings.Pty(code, Lang.It).Length > 0 && RadioStrings.Pty(code, Lang.En).Length > 0, "PTY " + code);
        }

        [Test]
        public static void EveryRadioScreenStaysInside()
        {
            ApproxMeasurer meas = new ApproxMeasurer();
            foreach (Lang L in new Lang[] { Lang.It, Lang.En })
                foreach (RadioReading r in Readings())
                    foreach (DrawOp o in RadioLayout.Render(RadioDisplay.Build(r, Ctx(L)), meas))
                    {
                        string what = o.Kind + " '" + o.Text + o.Image + "'";
                        if (o.Kind == DrawKind.Line) { Assert.True(o.X >= 0 && o.W < 400 && o.Y >= 0 && o.H < 240, "line: " + what); continue; }
                        Assert.True(o.X >= 0 && o.Y >= 0 && o.X + o.W <= 400 && o.Y + o.H <= 240, "inside: " + what);
                        if (o.Kind == DrawKind.Text)
                        {
                            Assert.True(Array.IndexOf(Fonts, o.Font) >= 0, "unit font: " + what);
                            Assert.True(meas.Width(o.Text, o.FontPx) <= o.W + 1, "fits: " + what);
                        }
                    }
        }

        /// <summary>Sample readings for the tests and the mock-up harness.</summary>
        public static List<RadioReading> Readings()
        {
            List<RadioReading> l = new List<RadioReading>();
            RadioReading r = Fm(102500, "RTL102.5", "Ora in onda: Vasco Rossi - Albachiara, dal vivo a San Siro"); r.Pty = 10;
            r.Presets.Add(P("Deejay", 99700)); r.Presets.Add(P("RTL102.5", 102500)); r.Presets.Add(P("Virgin", 104500)); r.Presets.Add(P(null, 89300));
            l.Add(r);
            r = new RadioReading(); r.Band = Band.AM; r.Frequency = 576; for (int i = 0; i < 3; i++) r.Presets.Add(new Preset()); l.Add(r);
            r = Fm(10170, null, null); r.Tuning = true; r.Signal = 30; r.Presets.Add(P("Deejay", 99700)); l.Add(r);
            r = Fm(94500, "RAI R3", null); r.Pty = 14; r.Signal = 20;
            r.Presets.Add(P("RAI R3", 94500)); r.Presets.Add(new Preset()); r.Presets.Add(P("Capital", 95500)); l.Add(r);
            r = new RadioReading(); r.RadioActive = false; l.Add(r);
            r = new RadioReading(); r.ServiceOk = false; l.Add(r);
            return l;
        }
    }
}
