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
                PopupKind kind = (PopupKind)(int)m;
                Assert.Equal(1000L + DnaPopup.Length(kind), t, m + " length");
                Assert.True(DnaPopup.Length(kind) >= 2300 && DnaPopup.Length(kind) <= 3000, m + ": long enough to read, too short to be in the way: " + DnaPopup.Length(kind));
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

        // ---- the engine's (docs/70 §6) ----

        static string Said(List<DrawOp> ops)
        {
            string t = "";
            foreach (DrawOp o in ops) if (o.Kind == DrawKind.Text) t += (t.Length > 0 ? "|" : "") + o.Text;
            return t;
        }

        [Test]
        public static void AnEventWaitsForItsPicturesAndForThePopUpThatPlays()
        {
            DnaPopup p = Turned(DnaMode.Dynamic);
            p.Warm();
            Assert.Equal(PopupKind.Warm, p.Wanted, "wanted");
            Assert.True(p.Ahead().Contains("ev_warm_00") && !p.Ahead().Contains("dna_natural_00"), "its pictures are sent instead");
            p.Begin(1500);
            Assert.Equal(PopupKind.Dynamic, p.Shown, "Dynamic goes on");
            long t = 1000 + DnaPopup.Length(PopupKind.Dynamic);
            Assert.True(p.Over(page, t) == page, "over");
            p.Begin(t);
            Assert.True(p.Shown == PopupKind.Warm && p.Wanted == PopupKind.None, "now");
            Assert.True(p.Ahead().Contains("dna_natural_00"), "and then again those of the switch");
            Assert.Equal("", Said(p.Over(null, t + 200)), "ice, no words yet");
            DnaFilm f = DnaPopup.Film(PopupKind.Warm);
            Assert.Equal("Motore in temperatura", Said(p.Over(null, t + f.Length - 1)), "it says so");
            int words = 0;
            for (long k = t; k < t + f.Length; k += 10) if (Said(p.Over(null, k)).Length > 0) words += 10;
            Assert.True(words >= 1300 && f.Length <= 3000, "long enough to be read: " + words + " of " + f.Length);
            p.Feed(DnaMode.Natural, t + 300);
            Assert.Equal(PopupKind.Natural, p.Shown, "the switch comes first");
            Assert.True(p.Over(page, t + 60000) == page, "and it does not come back");
        }

        [Test]
        public static void TheTurboCountsDownAndPalesUntilItIsCool()
        {
            foreach (Lang lang in new Lang[] { Lang.It, Lang.En })
            {
                DnaPopup p = new DnaPopup(lang);
                p.Cool(-1, 0);
                Assert.Equal(PopupKind.None, p.Wanted, "nothing to say");
                p.Cool(40, 1000);
                p.Begin(2000);
                int glow = 0;
                for (int s = 40; s > 0; s--)
                {
                    long t = 2000 + (40 - s) * 1000;
                    p.Cool(s, t);
                    Dictionary<int, bool> turns = new Dictionary<int, bool>();
                    for (int ms = 0; ms < 1000; ms += 50)
                    {
                        int i = p.Picture(t + ms);
                        turns[i % DnaPopup.Turns] = true;
                        Assert.True(i / DnaPopup.Turns >= glow && i / DnaPopup.Turns < DnaPopup.Glows - 1, "paler and paler, but not cold yet: " + s + " s, " + i);
                        glow = i / DnaPopup.Turns;
                    }
                    Assert.Equal(DnaPopup.Turns, turns.Count, "the wheel turns");
                    Assert.True(Said(p.Over(null, t)).EndsWith("|" + s), Said(p.Over(null, t)));
                }
                Assert.Equal(DnaPopup.Glows - 2, glow, "all steps seen");
                p.Cool(0, 42000);
                Assert.Equal(lang == Lang.It ? "Ora puoi|spegnere" : "You can now|switch off", Said(p.Over(null, 42000)), "cool");
                Assert.Equal(DnaPopup.Glows - 1, p.Picture(45000) / DnaPopup.Turns, "dark iron");
                p.Cool(0, 45500);
                Assert.True(p.Over(page, 42000 + DnaPopup.DoneMs + 400) == page, "then it goes, although the car still stands there");
                p.Cool(0, 60000);
                Assert.Equal(PopupKind.None, p.Wanted, "and does not come back");
            }
        }

        [Test]
        public static void TheTurboGoesWhenTheCarDrivesOffAndStaysAwayAfterATouch()
        {
            DnaPopup p = new DnaPopup();
            p.Cool(30, 0);
            p.Cool(-1, 500);
            Assert.Equal(PopupKind.None, p.Wanted, "gone before it came");
            p.Cool(30, 1000);
            p.Begin(1000);
            p.Cool(-1, 5000);
            Assert.False(p.Covers(5000), "falls at once");
            Assert.True(p.Over(page, 5300) == page, "and is gone");
            p.Cool(25, 60000);
            p.Begin(60000);
            p.Close();
            p.Cool(24, 61000);
            Assert.True(p.Wanted == PopupKind.None && p.Shown == PopupKind.None, "touched: not again");
            p.Cool(0, 90000);
            p.Cool(-1, 100000);
            p.Cool(33, 200000);
            Assert.Equal(PopupKind.Turbo, p.Wanted, "at the next stop it may");
            p.Begin(200000);
            p.Cool(0, 230000);
            p.Cool(-1, 230500);
            Assert.True(p.Over(page, 230900) == page, "driven off while it said that all is well");
            p.Warm();
            p.GiveUp();
            Assert.Equal(PopupKind.None, p.Wanted, "no pictures");
        }

        [Test]
        public static void TheEnginesFilmsFitIntoTheUnitAndTheirWordsOntoThePictures()
        {
            UnitFont meas = new UnitFont();
            foreach (PopupKind k in new PopupKind[] { PopupKind.Warm, PopupKind.Turbo })
            {
                DnaFilm f = DnaPopup.Film(k);
                int bytes = 400 * 240 * 4, number = 0;
                for (int i = 0; i < f.Pictures; i++) for (int n = 0; n < f.Parts(i); n++, number++) bytes += f.Place(i, n).W * f.Place(i, n).H * 4;
                Assert.True(number + 11 <= 50 && bytes <= 0x500000 * 97L / 100, k + ": " + number + " images, " + bytes + " bytes");
                foreach (Lang lang in new Lang[] { Lang.It, Lang.En })
                {
                    DnaPopup p = new DnaPopup(lang);
                    if (k == PopupKind.Warm) p.Warm(); else p.Cool(60, 0);
                    p.Begin(0);
                    for (int t = 0; t < 70000; t += 50)
                    {
                        if (k == PopupKind.Turbo && t % 1000 == 0) p.Cool(60 - t / 1000 > 0 ? 60 - t / 1000 : 0, t);
                        foreach (DrawOp o in p.Over(page, t))
                        {
                            if (o.Kind != DrawKind.Text) continue;
                            Assert.True(meas.Width(o.Text, o.FontPx) <= o.W, "too wide: " + o.Text + " " + meas.Width(o.Text, o.FontPx));
                            Assert.True(o.X >= 0 && o.X + o.W <= 400 && o.Y + o.FontPx * 3 / 2 <= 240, "on the screen: " + o.Text);
                            if (k == PopupKind.Turbo) Assert.True(o.X + o.W <= f.Place(1, 0).X, "left of the wheel");
                        }
                    }
                }
            }
        }

        [Test]
        public static void TheTurbosTableIsAsThePlayerCounts()
        {
            DnaFilm f = DnaPopup.Film(PopupKind.Turbo);
            Assert.Equal(DnaPopup.Glows * DnaPopup.Turns, f.Pictures, "pictures");
            for (int i = 1; i < f.Pictures; i++) Assert.Equal(i % DnaPopup.Turns == 0 ? 0 : i - i % DnaPopup.Turns, f.On(i), "picture " + i + " lies on");
        }

        [Test]
        public static void PicturesTimesAndPlanAgree()
        {
            JsonValue plan = JsonReader.Parse(File.ReadAllText(Path.Combine(Folder, "frames.json")), 8, 3000);
            Assert.Equal(5, plan.Keys.Count, "films");
            int files = 0;
            for (PopupKind m = PopupKind.Natural; m <= PopupKind.Turbo; m++)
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
