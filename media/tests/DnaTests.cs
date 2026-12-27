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
        static readonly List<DrawOp> page = new List<DrawOp>(new DrawOp[] { Rect(0, 0, 400, 240, 0xFF123456), Rect(5, 5, 9, 9, 0xFFFFFFFF) });

        static DrawOp Rect(int x, int y, int w, int h, uint color)
        {
            DrawOp o = new DrawOp();
            o.Kind = DrawKind.Rect; o.X = x; o.Y = y; o.W = w; o.H = h; o.Color = color;
            return o;
        }

        static DrawOp Img(string name, int x, int y, int w, int h)
        {
            DrawOp o = Rect(x, y, w, h, 0);
            o.Kind = DrawKind.Image; o.Image = name;
            return o;
        }

        /// <summary>Turned from another mode at 1000.</summary>
        static DnaPopup Turned(DnaMode to)
        {
            DnaPopup p = new DnaPopup();
            p.Feed(to == DnaMode.Natural ? DnaMode.Dynamic : DnaMode.Natural, 0);
            p.Feed(to, 1000);
            return p;
        }

        static string Last(DnaPopup p, long ms) { List<DrawOp> l = p.Over(page, ms); return l[l.Count - 1].Image; }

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
            Assert.True(p.Over(page, 150) == page, "the first mode after the start");
            p.Feed(DnaMode.None, 200);
            p.Feed(DnaMode.Dynamic, 300);
            Assert.True(p.Over(page, 350) == page, "the same one after a gap in the readings");
            p.Feed(DnaMode.Natural, 400);
            Assert.Equal("dna_natural_00", Last(p, 400), "at once");
            p.Forget();
            Assert.True(p.Over(page, 410) == page, "another screen in front");
            p.Feed(DnaMode.AllWeather, 420);
            Assert.True(p.Over(page, 430) == page, "turned meanwhile: nothing is shown afterwards");
        }

        [Test]
        public static void EveryPictureInItsTurnThenItFallsAndThePageIsBack()
        {
            foreach (DnaMode m in all)
            {
                DnaPopup p = Turned(m);
                DnaFilm f = DnaPopup.Film(m);
                List<int> seen = new List<int>();
                long t = 1000;
                for (; t < 1000 + f.Length; t += 10)
                {
                    int i = p.Picture(t);
                    Assert.True(p.Covers(t), m + " covers the screen at " + t);
                    if (seen.Count == 0 || seen[seen.Count - 1] != i) seen.Add(i);
                }
                Assert.Equal(f.Loop + f.Times * (f.Pictures - f.Loop), seen.Count, m + " pictures");
                for (int i = 0; i < seen.Count; i++) Assert.Equal(i < f.Loop ? i : f.Loop + (i - f.Loop) % (f.Pictures - f.Loop), seen[i], "order");

                int down = 0;
                for (; !(p.Over(page, t) == page); t += 10)
                {
                    List<DrawOp> ops = p.Over(page, t);
                    Assert.False(p.Covers(t), m + " leaves");
                    Assert.True(ops[0] == page[0] && ops[1] == page[1], "the page lies behind");
                    Assert.True(ops[2].W == 400 && ops[2].H == 240 && ops[2].Image.StartsWith("dna_" + f.Name), "the whole picture first");
                    Assert.True(ops[2].Y >= down && ops[2].Y > 0 && ops[2].Y < 240, "it only falls");
                    down = ops[2].Y;
                }
                Assert.Equal(1000L + DnaPopup.Length(m), t, m + " length");
                Assert.True(DnaPopup.Length(m) >= 2300 && DnaPopup.Length(m) <= 3000, m + ": long enough to read, too short to be in the way: " + DnaPopup.Length(m));
                Assert.True(p.Over(page, t + 60000) == page, "and stays away");
            }
        }

        [Test]
        public static void PatchesLieOnAWholePictureAndChangeOnlyTheirPlace()
        {
            foreach (DnaMode m in all)
            {
                DnaPopup p = Turned(m);
                DnaFilm f = DnaPopup.Film(m);
                List<DrawOp> before = null;
                int last = -1, loops = 0;
                for (long t = 1000; t < 1000 + f.Length; t += 10)
                {
                    int i = p.Picture(t);
                    List<DrawOp> ops = p.Over(null, t);
                    Assert.True(ops[0].W == 400 && ops[0].H == 240, "a whole picture below");
                    if (last >= f.Loop && i != last)
                    {
                        loops++;
                        Assert.Equal(f.Place(i, 0).ToString(), Dirty.Between(before, ops).ToString(), "repainted");
                    }
                    else if (last >= 0 && i != last && f.On(i) == last)
                    {
                        Area a = new Area();
                        for (int k = 0; k < f.Parts(i); k++) a = a.With(f.Place(i, k));
                        Assert.Equal(a.ToString(), Dirty.Between(before, ops).ToString(), m + " " + i + ": repainted");
                    }
                    before = ops;
                    last = i;
                }
                Assert.True(loops >= 4 || f.Loop == f.Pictures, m + " goes on moving at the end");
                for (int i = 0; i < f.Pictures; i++)
                {
                    int under = i;
                    for (int n = 0; f.On(under) >= 0; n++) { Assert.True(n < f.Pictures, m + " " + i + " lies on itself"); under = f.On(under); }
                    Assert.True(f.Parts(i) > 0, m + " " + i);
                    for (int k = 0; k < f.Parts(i); k++) Assert.Equal(f.Place(i, k).ToString(), f.Place(i, k).Cut(Area.Whole).ToString(), m + " " + i + " on the screen");
                }
            }
        }

        [Test]
        public static void WhatIsCoveredIsNotPainted()
        {
            DnaPopup p = Turned(DnaMode.AllWeather);
            DnaFilm f = DnaPopup.Film(DnaMode.AllWeather);
            Canvas c = new Canvas();
            c.Show(p.Over(null, 1000 + f.Length - 10), 0);
            Assert.Equal(1, c.Paint(f.Place(f.Pictures - 1, 0)).Count, "only the snow of the last picture");
            Assert.Equal(c.Ops.Count, c.Paint(Area.Whole).Count, "all of it");
            List<DrawOp> two = new List<DrawOp>(page);
            two.Add(Img("a", 0, 0, 400, 240));
            two.Add(Rect(1, 1, 5, 5, 0xFF000000));
            c.Show(two, 0);
            Assert.Equal(2, c.Paint(new Area(0, 0, 9, 9)).Count, "an image that fills the clip, and what lies on it");
        }

        [Test]
        public static void ASlowPaintSkipsPictures()
        {
            DnaPopup p = Turned(DnaMode.Dynamic);
            Assert.Equal("dna_dynamic_00", Last(p, 1000), "first");
            Assert.Equal("dna_dynamic_03", Last(p, 1350), "350 ms later");
        }

        [Test]
        public static void AnotherTurnOrATouchEndsIt()
        {
            DnaPopup p = Turned(DnaMode.Dynamic);
            p.Feed(DnaMode.AllWeather, 1500);
            Assert.Equal("dna_weather_00", Last(p, 1500), "the new mode at once, from its start");
            p.Close();
            Assert.True(p.Over(page, 1510) == page, "touched");
            p.Feed(DnaMode.AllWeather, 1600);
            Assert.True(p.Over(page, 1600) == page, "and it does not come back by itself");
        }

        /// <summary>The HMI keeps 50 images and 5 MB of an app (docs/64 F11) and counts four bytes a pixel (DEVICE, docs/70 §3). The app's own page needs up to 11 images, one of them whole.</summary>
        [Test]
        public static void WhatIsSentAheadFitsIntoTheUnit()
        {
            Assert.Equal(0, new DnaPopup().Ahead().Count, "nothing known, nothing sent");
            foreach (DnaMode to in all)
            {
                DnaPopup p = Turned(to);
                List<string> l = p.Ahead();
                int bytes = 400 * 240 * 4, number = 0;
                foreach (DnaMode m in to == DnaMode.Natural ? new DnaMode[] { DnaMode.Dynamic, DnaMode.AllWeather } : new DnaMode[] { DnaMode.Natural })
                {
                    DnaFilm f = DnaPopup.Film(m);
                    foreach (string s in f.Images()) Assert.True(l.Contains(s), s);
                    for (int i = 0; i < f.Pictures; i++) for (int k = 0; k < f.Parts(i); k++, number++) bytes += f.Place(i, k).W * f.Place(i, k).H * 4;
                }
                Assert.Equal(number, l.Count, "nothing else, nothing twice");
                Assert.True(l.Count + 11 <= 50, to + ": places " + l.Count);
                Assert.True(bytes <= 0x500000 * 97L / 100, to + ": memory " + bytes);
            }
            DnaPopup back = Turned(DnaMode.Natural);              // from Dynamic
            Assert.Equal("dna_weather_00", back.Ahead()[0], "what may still be there first");
            back.Feed(DnaMode.AllWeather, 2000);
            back.Feed(DnaMode.Natural, 3000);
            Assert.Equal("dna_dynamic_00", back.Ahead()[0], "from All Weather");
        }

        [Test]
        public static void PicturesTimesAndPlanAgree()
        {
            JsonValue plan = JsonReader.Parse(File.ReadAllText(Path.Combine(Folder, "frames.json")), 8, 3000);
            Assert.Equal(all.Length, plan.Keys.Count, "modes");
            int files = 0;
            foreach (DnaMode m in all)
            {
                DnaFilm f = DnaPopup.Film(m);
                List<JsonValue> frames = plan.Get(f.Name).Get("pictures").Items;
                Assert.Equal(frames.Count, f.Pictures, m + " pictures");
                for (int i = 0; i < f.Pictures; i++)
                {
                    Assert.Equal(frames[i].Get("ms").Int, (long)f.Ms(i), m + " " + i);
                    for (int k = 0; k < f.Parts(i); k++, files++)
                    {
                        byte[] png = File.ReadAllBytes(Path.Combine(Path.Combine(Folder, "images"), f.Image(i, k) + ".png"));
                        Assert.Equal(f.Place(i, k).W + " " + f.Place(i, k).H + " 8 2", (png[18] * 256 + png[19]) + " " + (png[22] * 256 + png[23]) + " " + png[24] + " " + png[25], f.Image(i, k) + ": its size, opaque");
                    }
                }
            }
            Assert.Equal(files, Directory.GetFiles(Path.Combine(Folder, "images"), "*.png").Length, "no picture without a use");
        }
    }
}
