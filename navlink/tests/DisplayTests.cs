// Display model and 400x240 layout.
using System;
using System.Collections.Generic;
using NavLink.Core;

namespace NavLink.Tests
{
    public static class DisplayTests
    {
        static ClientSnapshot Snap(LinkState link, StateMessage st, long age)
        {
            ClientSnapshot s = new ClientSnapshot();
            s.Link = link; s.State = st; s.DataAgeMs = st == null ? -1 : age;
            s.Freshness = st == null ? Freshness.None : age > 10000 ? Freshness.Expired : age > 3000 ? Freshness.Aging : Freshness.Fresh;
            return s;
        }

        static StateMessage Guide(int man, int dist, string road)
        {
            StateMessage m = new StateMessage();
            m.Status = RouteStatus.Guiding; m.HasGuidance = true; m.Maneuver = man; m.DistM = dist; m.Road = road;
            m.RemDistM = 12400; m.RemTimeS = 1290; m.EtaMin = 17 * 60 + 42;
            return m;
        }

        static StateMessage Status(int st) { StateMessage m = new StateMessage(); m.Status = st; return m; }

        [Test]
        public static void DistanceFormatting()
        {
            string v, u;
            DisplayBuilder.FormatDistance(0, Lang.En, out v, out u); Assert.Equal("0 m", v + " " + u, "0");
            DisplayBuilder.FormatDistance(44, Lang.En, out v, out u); Assert.Equal("40", v, "44");
            DisplayBuilder.FormatDistance(45, Lang.En, out v, out u); Assert.Equal("50", v, "45");
            DisplayBuilder.FormatDistance(349, Lang.En, out v, out u); Assert.Equal("350", v, "349");
            DisplayBuilder.FormatDistance(974, Lang.En, out v, out u); Assert.Equal("950 m", v + " " + u, "974");
            DisplayBuilder.FormatDistance(975, Lang.En, out v, out u); Assert.Equal("1.0 km", v + " " + u, "975");
            DisplayBuilder.FormatDistance(1250, Lang.En, out v, out u); Assert.Equal("1.3", v, "1250");
            DisplayBuilder.FormatDistance(1250, Lang.It, out v, out u); Assert.Equal("1,3", v, "1250 it");
            DisplayBuilder.FormatDistance(9949, Lang.En, out v, out u); Assert.Equal("9.9", v, "9949");
            DisplayBuilder.FormatDistance(9950, Lang.En, out v, out u); Assert.Equal("10", v, "9950");
            DisplayBuilder.FormatDistance(123456, Lang.En, out v, out u); Assert.Equal("123 km", v + " " + u, "123 km");
        }

        [Test]
        public static void TimeAndEtaFormatting()
        {
            Assert.Equal("0 min", DisplayBuilder.FormatDuration(0, Lang.En), "0");
            Assert.Equal("1 min", DisplayBuilder.FormatDuration(10, Lang.En), "10 s rounds up to 1");
        }

        [Test]
        public static void TimeFormattingCases()
        {
            Assert.Equal("22 min", DisplayBuilder.FormatDuration(1290, Lang.En), "1290 s");
            Assert.Equal("59 min", DisplayBuilder.FormatDuration(3569, Lang.En), "3569 s");
            Assert.Equal("1 h 00 min", DisplayBuilder.FormatDuration(3570, Lang.En), "3570 s");
            Assert.Equal("2 h 05 min", DisplayBuilder.FormatDuration(7500, Lang.It), "7500 s");
            Assert.Equal("00:00", DisplayBuilder.FormatEta(0), "midnight");
            Assert.Equal("17:42", DisplayBuilder.FormatEta(1062), "17:42");
            Assert.Equal("23:59", DisplayBuilder.FormatEta(1439), "23:59");
            Assert.Equal("00:05 +1", DisplayBuilder.FormatEta(1445), "next day");
        }

        [Test]
        public static void ScreenSelection()
        {
            DisplayConfig c = new DisplayConfig();
            Assert.Equal(ScreenKind.Connecting, DisplayBuilder.Build(Snap(LinkState.Connecting, null, 0), c).Kind, "connecting");
            Assert.Equal(ScreenKind.Connecting, DisplayBuilder.Build(Snap(LinkState.Connected, null, 0), c).Kind, "connected, no data yet");
            Assert.Equal(ScreenKind.Guidance, DisplayBuilder.Build(Snap(LinkState.Connected, Guide(7, 500, "Via Roma"), 100), c).Kind, "guidance");
            Assert.Equal(ScreenKind.Recalculating, DisplayBuilder.Build(Snap(LinkState.Connected, Status(2), 100), c).Kind, "recalc");
            Assert.Equal(ScreenKind.NoRoute, DisplayBuilder.Build(Snap(LinkState.Connected, Status(0), 100), c).Kind, "no route");
            Assert.Equal(ScreenKind.Arrived, DisplayBuilder.Build(Snap(LinkState.Connected, Status(3), 100), c).Kind, "arrived");
            Assert.Equal(ScreenKind.NoPosition, DisplayBuilder.Build(Snap(LinkState.Connected, Status(4), 100), c).Kind, "no gps");
            Assert.Equal(ScreenKind.Disconnected, DisplayBuilder.Build(Snap(LinkState.Lost, null, 0), c).Kind, "lost no data");
            Assert.Equal(ScreenKind.Disconnected, DisplayBuilder.Build(Snap(LinkState.Lost, Guide(7, 500, ""), 12000), c).Kind, "lost + expired");
            Assert.Equal(ScreenKind.DataStale, DisplayBuilder.Build(Snap(LinkState.Connected, Guide(7, 500, ""), 12000), c).Kind, "alive + expired");
            Assert.Equal(ScreenKind.Incompatible, DisplayBuilder.Build(Snap(LinkState.Incompatible, Guide(7, 500, ""), 0), c).Kind, "incompatible wins");
        }

        [Test]
        public static void ApproachingAndProximity()
        {
            DisplayConfig c = new DisplayConfig();
            DisplayModel far = DisplayBuilder.Build(Snap(LinkState.Connected, Guide(7, 201, ""), 0), c);
            Assert.False(far.Approaching, "201 m not approaching");
            DisplayModel near = DisplayBuilder.Build(Snap(LinkState.Connected, Guide(7, 50, ""), 0), c);
            Assert.True(near.Approaching, "50 m approaching");
            Assert.Equal(750, near.ProximityPermille, "proximity");
        }

        [Test]
        public static void NightSelection()
        {
            DisplayConfig c = new DisplayConfig();
            StateMessage g = Guide(7, 500, "");
            g.DayNight = DayNight.Night;
            Assert.True(DisplayBuilder.Build(Snap(LinkState.Connected, g, 0), c).Night, "dn=2");
            g.DayNight = DayNight.Auto;
            Assert.False(DisplayBuilder.Build(Snap(LinkState.Connected, g, 0), c).Night, "auto, no hint");
            c.UnitNightHint = true;
            Assert.True(DisplayBuilder.Build(Snap(LinkState.Connected, g, 0), c).Night, "auto + unit hint");
            g.DayNight = DayNight.Day;
            Assert.False(DisplayBuilder.Build(Snap(LinkState.Connected, g, 0), c).Night, "dn=1 overrides hint");
        }

        [Test]
        public static void StringsCompleteInBothLanguages()
        {
            for (int i = 0; i < Strings.Count; i++)
            {
                string k = Strings.KeyAt(i);
                Assert.True(Strings.Get(k, Lang.En).Length > 0, "en " + k);
                Assert.True(Strings.Get(k, Lang.It).Length > 0, "it " + k);
            }
            Assert.Equal("Dati di 7 s fa", string.Format(Strings.Get(Strings.NoUpdate, Lang.It), 7), "format");
        }

        [Test]
        public static void WrapAndFit()
        {
            ITextMeasurer m = new ApproxMeasurer();
            string[] one = Layout.Wrap("Via Roma", 28, 224, 2, m);
            Assert.Equal(1, one.Length, "short road one line");
            string[] two = Layout.Wrap("Strada Statale 36 del Lago di Como e dello Spluga", 28, 224, 2, m);
            Assert.Equal(2, two.Length, "two lines");
            Assert.True(two[1].EndsWith("…"), "ellipsis on last line");
            foreach (string l in two) Assert.True(m.Width(l, 28) <= 224, "line fits: " + l);
            string longWord = Layout.Fit("Aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", 28, 100, m);
            Assert.True(m.Width(longWord, 28) <= 100, "fit long word");
            string pair = Layout.Fit("abc🚗🚗🚗🚗", 28, 60, m);
            Assert.False(pair.Length >= 2 && char.IsHighSurrogate(pair[pair.Length - 2]) && pair[pair.Length - 1] == '…', "never splits a surrogate pair");
            Assert.Equal(0, Layout.Wrap("", 28, 224, 2, m).Length, "empty road");
        }

        [Test]
        public static void LayoutStaysOnScreenForAllStates()
        {
            ITextMeasurer m = new ApproxMeasurer();
            List<ClientSnapshot> snaps = new List<ClientSnapshot>();
            snaps.Add(Snap(LinkState.Connected, Guide(7, 350, "Via Roma"), 100));
            snaps.Add(Snap(LinkState.Connected, Guide(33, 40, "Viale dell'Unità d'Italia e della Repubblica Italiana"), 100));
            StateMessage withCur = Guide(2, 123456, "");
            withCur.CurRoad = "Viale Brianza (Monza) uscita 12 direzione Lecco centro e Valsassina";
            snaps.Add(Snap(LinkState.Connected, withCur, 5000));
            snaps.Add(Snap(LinkState.Lost, Guide(9, 8888, "X"), 7000));
            LinkState[] links = { LinkState.Connecting, LinkState.Lost, LinkState.Incompatible, LinkState.NoService };
            foreach (LinkState l in links) snaps.Add(Snap(l, null, 0));
            for (int st = 0; st <= 4; st++) if (st != 1) snaps.Add(Snap(LinkState.Connected, Status(st), 4000));
            foreach (Lang lang in new Lang[] { Lang.En, Lang.It })
                foreach (bool night in new bool[] { false, true })
                    foreach (ClientSnapshot s in snaps)
                    {
                        DisplayConfig c = new DisplayConfig(); c.Language = lang; c.UnitNightHint = night;
                        DisplayModel d = DisplayBuilder.Build(s, c);
                        foreach (DrawOp o in Layout.Render(d, m))
                        {
                            string what = d.Kind + "/" + lang + ": " + o.Kind + " '" + o.Text + o.Image + "'";
                            if (o.Kind == DrawKind.Line) continue;
                            Assert.True(o.X >= 0 && o.Y >= 0 && o.X + o.W <= Layout.Width && o.Y + o.H <= Layout.Height, "inside screen " + what);
                            if (o.Kind == DrawKind.Text)
                            {
                                bool roadLine = d.Kind == ScreenKind.Guidance && (o.FontPx == 28 || o.FontPx == 18);
                                bool verbatim = o.Text == d.Title || o.Text == d.Subtitle || o.Text == d.StaleNote;
                                Assert.True(!o.Text.EndsWith("\u2026") || verbatim || roadLine, "only road names may be truncated: " + what);
                                Assert.True(m.Width(o.Text, o.FontPx) <= o.W, "text fits its box " + what);
                                Assert.True(o.Font.StartsWith("FONT_") && o.Font.EndsWith("R"), "font name " + what);
                            }
                        }
                    }
        }

        [Test]
        public static void FontsAreFromThe12xList()
        {
            Assert.Equal("FONT_76R", Layout.FontFor(76), "76");
            Assert.Equal("FONT_62R", Layout.FontFor(70), "70 -> 62");
            Assert.Equal("FONT_14R", Layout.FontFor(10), "below min");
            Assert.Equal("FONT_40R", Layout.FontFor(42), "42 -> 40");
        }
    }
}
