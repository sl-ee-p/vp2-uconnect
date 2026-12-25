// One app, Radio or Media by the entertainment source (docs/60 §5), against the scripted tuner.
using System;
using System.Collections.Generic;
using Media.Core;
using NavLink.Tests;
using Vp2Fake;

namespace Rehearsal
{
    public static class RadioSwitchTests
    {
        static Rig New()
        {
            Rig.Fresh();
            World.Presets.Add(new object[] { "Deejay", 99700 });
            World.Presets.Add(new object[] { "RTL102.5", 102500 });
            World.Presets.Add(new object[] { "", 0 });
            return new Rig();
        }

        static void Tune(string source, int frequency, string ps, string text)
        {
            World.Source = source; World.Frequency = frequency; World.Ps = ps; World.RadioText = text;
        }

        [Test]
        public static void TheScreenFollowsTheSource()
        {
            Rig r = New();
            List<Song> l = Rig.Album(4);
            r.PlayUsb(l, 2);
            r.Run(5000);
            Assert.True(r.Radio == null && r.Model.Title == l[1].Title, "USB: Media screen");
            Assert.Equal(0, World.TunerCalls, "the tuner is not touched while USB plays");
            Tune(Rig.Fm, 102500, "RTL102.5", "Ora in onda: Vasco Rossi");
            r.Run(600);
            Assert.NotNull(r.Radio, "within one poll: Radio screen");
            r.Run(5000);
            Assert.Equal(RadioScreen.Station, r.Radio.Kind, "station");
            Assert.Equal("RTL102.5", r.Radio.Name, "name");
            Assert.Equal("102.5", r.Radio.FreqValue, "frequency");
            Assert.Equal(1, r.Radio.PresetSelected, "preset 2 is this station");
            r.PlayUsb(l, 3);
            r.Run(600);
            Assert.True(r.Radio == null, "back to Media at once");
            Assert.Equal("3 di 4", r.Model.Counter, "with the track that plays now");
        }

        [Test]
        public static void TheUnitsAmStation()
        {
            Rig r = New();
            World.Presets.Clear();
            for (int i = 0; i < 3; i++) World.Presets.Add(new object[] { "", 0 });
            Tune(Rig.Am, 576, "", null);
            r.Run(6000);
            Assert.Equal("576 kHz AM", r.Radio.FreqValue + " " + r.Radio.FreqUnit + " " + r.Radio.BandLabel, "as on 2026-12-25");
            Assert.Equal("Nessun nome stazione", r.Radio.Name, "no RDS on AM");
            Assert.Equal("Nessuna preselezione memorizzata", r.Radio.PresetsNote, "empty presets");
        }

        [Test]
        public static void OtherTunersKeepTheMessageScreen()
        {
            Rig r = New();
            World.Source = "ENTERTAINMENT_DAB";
            r.Run(2000);
            Assert.True(r.Radio == null && r.Model.Kind == MediaScreen.OtherSource, "DAB has no screen of ours");
            Assert.Equal(0, World.TunerCalls, "nor an AM/FM read");
        }

        [Test]
        public static void AFailingTunerSaysSoAndMediaStillWorks()
        {
            Rig r = New();
            Tune(Rig.Fm, 102500, "RTL102.5", null);
            r.Run(6000);
            World.TunerThrow = true;
            r.Run(900);
            Assert.Equal("RTL102.5", r.Radio.Name, "one or two failed reads do not blink");
            r.Run(3000);
            Assert.Equal(RadioScreen.NoService, r.Radio.Kind, "then it says so");
            r.PlayUsb(Rig.Album(4), 1);
            r.Run(700);
            Assert.True(r.Radio == null && r.Model.Kind == MediaScreen.Track, "USB is not affected");
            World.TunerThrow = false;
            Tune(Rig.Fm, 102500, "RTL102.5", null);
            r.Run(1200);
            Assert.Equal(RadioScreen.Station, r.Radio.Kind, "and the tuner is asked again");
        }

        [Test]
        public static void AMomentWithoutASourceKeepsTheStation()
        {
            Rig r = New();
            Tune(Rig.Fm, 102500, "RTL102.5", null);
            r.Run(6000);
            World.Source = "UNKNOWN";
            r.Run(1500);
            Assert.True(r.Radio != null && r.Radio.Name == "RTL102.5", "source switches read UNKNOWN for a moment");
        }

        [Test]
        public static void SeekingNeverShowsTheOldStationsNameOrText()
        {
            Rig r = New();
            Tune(Rig.Fm, 102500, "RTL102.5", "Vasco");
            r.Run(6000);
            World.Tuning = true;
            for (int f = 102600; f <= 104500; f += 100)
            {
                World.Frequency = f;
                r.Run(130);
                if (r.Radio.FreqValue == "102.5") continue;             // not read yet
                Assert.True(r.Radio.Name != "RTL102.5" && r.Radio.Text != "Vasco", "gone while seeking, at " + f);
            }
            World.Tuning = false;
            r.Run(1000);
            Assert.True(r.Radio.Name != "RTL102.5" && r.Radio.Text != "Vasco", "the decoder still says RTL102.5: hidden");
            World.Ps = "Virgin"; World.RadioText = "Queen";
            r.Run(600);
            Assert.Equal("Virgin/Queen", r.Radio.Name + "/" + r.Radio.Text, "the new station's own, at once: seeking does not make it unsure");
        }

        [Test]
        public static void PresetsAreNotReadOnEveryPoll()
        {
            Rig r = New();
            Tune(Rig.Fm, 102500, "RTL102.5", null);
            r.Run(2000);
            int calls = World.TunerCalls;
            r.Run(10000);
            Assert.True(World.TunerCalls - calls <= 4 * 21 + 4, "about four calls a poll: " + (World.TunerCalls - calls));
            World.Presets[2] = new object[] { "Capital", 95500 };
            r.Run(11000);
            Assert.Equal("Capital", r.Radio.PresetLabels[2], "a preset saved meanwhile appears within 10 s");
        }
    }
}
