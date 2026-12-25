// Runtime colours of the night and day themes (docs/59 §5). The images carry the same colours by their suffix; both sides are
// compared in tools/tests/test_media_app.py. C# 2.0.
using System;

namespace Media.Core
{
    /// <summary>Runtime colours of one theme (0xAARRGGBB); images carry the same theme by their suffix (_n / _d).</summary>
    public sealed class Palette
    {
        public string Suffix;
        public uint Bg, Bar, BarLine, Fg, Fg2, Dim, Track, Note;
        /// <summary>Text on the station tile, which is dark enough for light text in both themes.</summary>
        public uint TileFg, TileFg2;
        /// <summary>Accent per variant: [0] neutral (Rosso Alfa), [1 + v] cover tint v. Must equal
        /// media/mockup/design.py `accents` (tested).</summary>
        public uint[] Accents;

        public static readonly Palette Night = MakeNight();
        public static readonly Palette Day = MakeDay();

        public static Palette For(bool night) { return night ? Night : Day; }

        public uint AccentFor(int variant) { return variant >= 0 && variant + 1 < Accents.Length ? Accents[variant + 1] : Accents[0]; }

        public uint ToneColor(string tone)
        {
            return tone == "blue" ? Accents[2] : tone == "teal" ? Accents[3] : tone == "amber" ? Accents[4] : Accents[0];
        }

        static Palette MakeNight()
        {
            Palette p = new Palette();
            p.Suffix = "_n";
            p.Bg = 0xFF0E0F12; p.Bar = 0xFF0C0D10; p.BarLine = 0xFF23262C; p.Fg = 0xFFF3F4F6; p.Fg2 = 0xFFB9BDC7;
            p.Dim = 0xFF8F95A3; p.Track = 0xFF2A2D34; p.Note = 0xFFFFB547; p.TileFg = 0xFFF3F4F6; p.TileFg2 = 0xFFE1E4EA;
            p.Accents = new uint[] { 0xFFE32636, 0xFF9B6BFF, 0xFF4A95FF, 0xFF2EC4A6, 0xFFF5A524, 0xFFFF5A6E, 0xFF6F86FF, 0xFF8CC63F, 0xFFD466C9 };
            return p;
        }

        static Palette MakeDay()
        {
            Palette p = new Palette();
            p.Suffix = "_d";
            p.Bg = 0xFFEEF0F3; p.Bar = 0xFFF5F6F8; p.BarLine = 0xFFC3C8D1; p.Fg = 0xFF14161A; p.Fg2 = 0xFF434853;
            p.Dim = 0xFF5D6370; p.Track = 0xFFC6CBD4; p.Note = 0xFF8A5200; p.TileFg = 0xFFFFFFFF; p.TileFg2 = 0xFFF1F3F6;
            p.Accents = new uint[] { 0xFFC42434, 0xFF6A3FD0, 0xFF1B62C4, 0xFF08705F, 0xFF8A5200, 0xFFBE2742, 0xFF4456C8, 0xFF44700F, 0xFFA03493 };
            return p;
        }
    }

    public static class MediaColors
    {
        /// <summary>Status-screen tone by its icon: Bluetooth blue, radio teal, errors amber, USB/media red. The tone names
        /// the background (bg_msg_TONE_*) the icon is composited on; must match media/mockup/design.py STATUS (tested).</summary>
        public static string ToneOf(string icon)
        {
            if (icon.StartsWith("st_bt")) return "blue";
            if (icon == "st_radio") return "teal";
            if (icon == "st_error") return "amber";
            return "red";
        }
    }
}
