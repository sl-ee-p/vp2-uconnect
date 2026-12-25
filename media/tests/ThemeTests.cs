// Day/night theme tests (docs/59 §5): the calculated sun, and one theme per screen.
using System;
using System.Collections.Generic;
using Media.Core;
using NavLink.Core;

namespace NavLink.Tests
{
    public static class ThemeTests
    {
        static void Near(int h, int m, int actual, string what)
        {
            Assert.True(Math.Abs(h * 60 + m - actual) <= 6, what + ": expected about " + h + ":" + m.ToString("00") + ", got " + actual / 60 + ":" + (actual % 60).ToString("00"));
        }

        [Test]
        public static void SunMatchesTheAlmanacForRome()
        {
            int rise, set;
            SunClock.Sun(new DateTime(2026, 12, 25), out rise, out set);
            Near(7, 36, rise, "Christmas sunrise"); Near(16, 44, set, "Christmas sunset");
            SunClock.Sun(new DateTime(2026, 6, 21), out rise, out set);
            Near(5, 35, rise, "midsummer sunrise"); Near(20, 49, set, "midsummer sunset (summer time)");
        }

        [Test]
        public static void SummerTimeStartsAndEndsOnTheLastSunday()
        {
            int r0, r1, s;
            SunClock.Sun(new DateTime(2026, 3, 28), out r0, out s);
            SunClock.Sun(new DateTime(2026, 3, 29), out r1, out s);
            Assert.True(r1 - r0 > 50 && r1 - r0 < 65, "one hour later on 29 March 2026: " + (r1 - r0));
            SunClock.Sun(new DateTime(2026, 10, 24), out r0, out s);
            SunClock.Sun(new DateTime(2026, 10, 25), out r1, out s);
            Assert.True(r0 - r1 > 50 && r0 - r1 < 65, "one hour earlier on 25 October 2026: " + (r0 - r1));
        }

        [Test]
        public static void NightAndDayByTheClock()
        {
            Assert.True(SunClock.IsNight(new DateTime(2026, 12, 25, 2, 35, 0)), "02:35");
            Assert.False(SunClock.IsNight(new DateTime(2026, 12, 25, 12, 0, 0)), "noon");
            Assert.True(SunClock.IsNight(new DateTime(2026, 12, 25, 18, 0, 0)), "18:00 in December");
            Assert.False(SunClock.IsNight(new DateTime(2026, 6, 21, 18, 0, 0)), "18:00 in June");
            Assert.False(SunClock.IsNight(new DateTime(2006, 1, 1, 18, 0, 0)), "clock never set: fixed 7 to 19");
            Assert.True(SunClock.IsNight(new DateTime(2006, 1, 1, 19, 0, 0)), "clock never set: night from 19");
        }

        [Test]
        public static void EveryImageOnAScreenIsOfItsTheme()
        {
            ApproxMeasurer meas = new ApproxMeasurer();
            foreach (bool night in new bool[] { true, false })
            {
                string sfx = night ? "_n" : "_d";
                MediaContext c = MediaTests.Context(Lang.It, true);
                c.Night = night;
                List<DrawOp> ops = new List<DrawOp>();
                foreach (MediaReading r in MediaTests.Readings()) ops.AddRange(MediaLayout.Render(MediaDisplay.Build(r, c), meas));
                foreach (RadioReading r in RadioTests.Readings()) ops.AddRange(RadioLayout.Render(RadioDisplay.Build(r, c), meas));
                foreach (DrawOp o in ops) if (o.Kind == DrawKind.Image) Assert.True(o.Image.EndsWith(sfx), o.Image + " on a " + sfx + " screen");
            }
        }

        [Test]
        public static void AThemeChangeRepaints()
        {
            MediaContext c = MediaTests.Context(Lang.It, false);
            MediaReading r = MediaTests.Readings()[1];
            RadioReading f = RadioTests.Readings()[0];
            string media = MediaDisplay.Key(MediaDisplay.Build(r, c)), radio = RadioDisplay.Key(RadioDisplay.Build(f, c));
            c.Night = false;
            Assert.False(media == MediaDisplay.Key(MediaDisplay.Build(r, c)), "media key");
            Assert.False(radio == RadioDisplay.Key(RadioDisplay.Build(f, c)), "radio key");
        }

        static double Luminance(uint c)
        {
            double sum = 0;
            double[] weight = { 0.0722, 0.7152, 0.2126 };
            for (int i = 0; i < 3; i++)
            {
                double v = ((c >> (8 * i)) & 0xFF) / 255.0;
                sum += weight[i] * (v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4));
            }
            return sum;
        }

        [Test]
        public static void DayTextIsReadable()
        {
            Palette p = Palette.Day;
            foreach (uint c in new uint[] { p.Fg, p.Fg2, p.Dim, p.Note })
                Assert.True((Luminance(0xFFE2E5EA) + 0.05) / (Luminance(c) + 0.05) >= 4.5, "4.5:1 on the darkest background: " + c.ToString("X"));
        }
    }
}
