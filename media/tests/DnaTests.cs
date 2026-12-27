// The DNA pop-ups (docs/70): when one comes, which picture stands, when it goes.
using System;
using System.Collections.Generic;
using System.IO;
using Media.Core;
using NavLink.Core;

namespace NavLink.Tests
{
    public static class DnaTests
    {
        static readonly DnaMode[] all = { DnaMode.Natural, DnaMode.Dynamic, DnaMode.AllWeather };
        static string Folder { get { return Path.Combine(Path.Combine(Runner.SpecDir, "../.."), "media/dna"); } }

        /// <summary>Turned from another mode at 1000.</summary>
        static DnaPopup Turned(DnaMode to)
        {
            DnaPopup p = new DnaPopup();
            p.Feed(to == DnaMode.Natural ? DnaMode.Dynamic : DnaMode.Natural, 0);
            p.Feed(to, 1000);
            return p;
        }

        [Test]
        public static void TheCarsValues()
        {
            Assert.Equal(DnaMode.Natural, DnaPopup.Of(0), "0");
            Assert.Equal(DnaMode.Dynamic, DnaPopup.Of(2), "2");
            Assert.Equal(DnaMode.AllWeather, DnaPopup.Of(3), "3");
            foreach (ulong raw in new ulong[] { 1, 4, 7, 15 }) Assert.Equal(DnaMode.None, DnaPopup.Of(raw), raw.ToString());
        }

        [Test]
        public static void OnlyATurnOfTheSwitchShowsOne()
        {
            DnaPopup p = new DnaPopup();
            p.Feed(DnaMode.None, 0);
            p.Feed(DnaMode.Dynamic, 100);
            Assert.Null(p.Render(150), "the first mode after the start");
            p.Feed(DnaMode.None, 200);
            p.Feed(DnaMode.Dynamic, 300);
            Assert.Null(p.Render(350), "the same one after a gap in the readings");
            p.Feed(DnaMode.Natural, 400);
            Assert.Equal("dna_natural_00", p.Render(400)[0].Image, "at once");
        }

        [Test]
        public static void EveryPictureInItsTurnThenItGoes()
        {
            foreach (DnaMode m in all)
            {
                DnaPopup p = Turned(m);
                List<string> seen = new List<string>();
                long t = 1000;
                for (List<DrawOp> ops; (ops = p.Render(t)) != null; t += 10)
                    if (seen.Count == 0 || seen[seen.Count - 1] != ops[0].Image) seen.Add(ops[0].Image);
                Assert.Equal(DnaPopup.Stands(m).Length, seen.Count, m + " pictures");
                for (int i = 0; i < seen.Count; i++) Assert.Equal(DnaPopup.Image(m, i), seen[i], "order");
                Assert.Equal(1000L + DnaPopup.Length(m), t, m + " length");
                Assert.True(DnaPopup.Length(m) >= 2300 && DnaPopup.Length(m) <= 2800, m + ": long enough to read, too short to be in the way");
                Assert.Null(p.Render(t + 60000), "and stays away");
            }
        }

        [Test]
        public static void ASlowPaintSkipsPictures()
        {
            DnaPopup p = Turned(DnaMode.Dynamic);
            Assert.Equal("dna_dynamic_00", p.Render(1000)[0].Image, "first");
            Assert.Equal("dna_dynamic_03", p.Render(1350)[0].Image, "350 ms later");
        }

        [Test]
        public static void AnotherTurnOrATouchEndsIt()
        {
            DnaPopup p = Turned(DnaMode.Dynamic);
            p.Feed(DnaMode.AllWeather, 1500);
            Assert.Equal("dna_weather_00", p.Render(1500)[0].Image, "the new mode at once, from its start");
            p.Close();
            Assert.Null(p.Render(1510), "touched");
            p.Feed(DnaMode.AllWeather, 1600);
            Assert.Null(p.Render(1600), "and it does not come back by itself");
        }

        [Test]
        public static void TheOtherTwoModesAreMadeReady()
        {
            DnaPopup p = Turned(DnaMode.Dynamic);
            List<string> l = p.Ahead();
            Assert.Equal(DnaPopup.Stands(DnaMode.Natural).Length + DnaPopup.Stands(DnaMode.AllWeather).Length, l.Count, "number");
            foreach (string s in l) Assert.False(s.IndexOf("dynamic") >= 0, "the mode that is on");
            // The HMI keeps 50 images and 5 MB of an app (docs/64 F11), two bytes a pixel; the app's own screen needs up to 11 images and three backgrounds.
            Assert.True(l.Count + 11 <= 50, "places");
            Assert.True((l.Count + 3) * 400 * 240 * 2 <= 0x500000, "memory");
        }

        [Test]
        public static void PicturesTimesAndPlanAgree()
        {
            JsonValue plan = JsonReader.Parse(File.ReadAllText(Path.Combine(Folder, "frames.json")), 5, 100);
            Assert.Equal(all.Length, plan.Keys.Count, "modes");
            int files = 0;
            foreach (DnaMode m in all)
            {
                List<JsonValue> frames = plan.Get(DnaPopup.Name(m)).Items;
                int[] ms = DnaPopup.Stands(m);
                Assert.Equal(frames.Count, ms.Length, m + " pictures");
                for (int i = 0; i < ms.Length; i++, files++)
                {
                    Assert.Equal(frames[i].Get("ms").Int, (long)ms[i], m + " " + i);
                    byte[] png = File.ReadAllBytes(Path.Combine(Path.Combine(Folder, "images"), DnaPopup.Image(m, i) + ".png"));
                    Assert.Equal("400 240 8 2", (png[18] * 256 + png[19]) + " " + (png[22] * 256 + png[23]) + " " + png[24] + " " + png[25], m + " " + i + ": 400 x 240, opaque");
                }
            }
            Assert.Equal(files, Directory.GetFiles(Path.Combine(Folder, "images"), "*.png").Length, "no picture without a use");
        }

        [Test]
        public static void SnowFallsOnlyInTheFinishedWinterPicture()
        {
            foreach (DnaMode m in all)
            {
                DnaPopup p = Turned(m);
                int last = DnaPopup.Length(m) - DnaPopup.Stands(m)[DnaPopup.Stands(m).Length - 1];
                Assert.Equal(1, p.Render(1000 + last - 1).Count, m + " moving");
                List<DrawOp> a = p.Render(1000 + last), b = p.Render(1000 + last + DnaPopup.FlakeMs);
                Assert.Equal(m == DnaMode.AllWeather, a.Count > 1, m + " finished");
                for (int i = 1; i < a.Count; i++)
                {
                    Assert.False(a[i].X == b[i].X && a[i].Y == b[i].Y, "flake " + i + " falls");
                    Assert.True(a[i].X >= 0 && a[i].X + a[i].W <= 400 && a[i].Y >= 0 && a[i].Y + a[i].H < 196, "flake " + i + " above the bonnet and the name");
                }
            }
        }
    }
}
