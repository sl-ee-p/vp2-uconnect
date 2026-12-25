// Day or night theme from the unit's own clock (docs/59 §5). The unit offers apps no day/night, brightness or light-sensor
// API (docs/34, docs/36) and the headlight state is vehicle data (docs/01 rule 1), so the sun is calculated instead: sunrise
// and sunset for central Italy, good to a few minutes there and to about half an hour anywhere in the country.
// Pure logic, C# 2.0.
using System;

namespace Media.Core
{
    public static class SunClock
    {
        const double LatitudeDeg = 42.0, LongitudeDeg = 12.5;

        /// <summary>Before this year the unit's clock has not been set: fixed hours instead of a season-dependent sun.</summary>
        const int FirstValidYear = 2024;
        const int FixedSunrise = 7 * 60, FixedSunset = 19 * 60;

        public static bool IsNight(DateTime local)
        {
            int rise, set;
            Sun(local, out rise, out set);
            int now = local.Hour * 60 + local.Minute;
            return now < rise || now >= set;
        }

        /// <summary>Sunrise and sunset in minutes after local midnight (Italian time, summer time included).</summary>
        public static void Sun(DateTime local, out int rise, out int set)
        {
            if (local.Year < FirstValidYear) { rise = FixedSunrise; set = FixedSunset; return; }
            double b = 2 * Math.PI * (local.DayOfYear - 81) / 364;
            double declination = 23.44 * Math.PI / 180 * Math.Sin(b);
            double equationOfTime = 9.87 * Math.Sin(2 * b) - 7.53 * Math.Cos(b) - 1.5 * Math.Sin(b);   // minutes
            double lat = LatitudeDeg * Math.PI / 180, horizon = -0.833 * Math.PI / 180;   // refraction and the sun's radius
            double cos = (Math.Sin(horizon) - Math.Sin(lat) * Math.Sin(declination)) / (Math.Cos(lat) * Math.Cos(declination));
            double half = Math.Acos(cos) * 180 / Math.PI * 4;                              // 4 minutes per degree
            double noon = 12 * 60 + (15 - LongitudeDeg) * 4 - equationOfTime + (SummerTime(local) ? 60 : 0);
            rise = (int)Math.Round(noon - half);
            set = (int)Math.Round(noon + half);
        }

        /// <summary>EU rule by date: from the last Sunday of March up to the last Sunday of October (the hour does not matter here).</summary>
        static bool SummerTime(DateTime d)
        {
            return d.Date >= LastSunday(d.Year, 3) && d.Date < LastSunday(d.Year, 10);
        }

        static DateTime LastSunday(int year, int month)
        {
            DateTime d = new DateTime(year, month, 31);
            return d.AddDays(-(int)d.DayOfWeek);
        }
    }
}
