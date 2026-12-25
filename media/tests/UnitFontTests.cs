using Media.Core;
using NavLink.Tests;

namespace Media.Tests
{
    public static class UnitFontTests
    {
        [Test]
        public static void WidthsMatchTheUnitsScreen()
        {
            // Ink widths measured on the unit's frame buffer, 2026-12-25 (docs/assets/media-unit-2026-12-25).
            Close("Nessun file multimediale", 26, 257);
            Close("trovato", 26, 73);
            Close("È attiva la radio", 26, 162);
            Close("Premi MEDIA per USB o Bluetooth", 18, 273);
            Close("Copia la musica sulla chiavetta USB", 18, 286);
            Close("14:08", 16, 37);
        }

        static void Close(string s, int px, int ink)
        {
            int w = new UnitFont().Width(s, px);
            Assert.True(w >= ink && w <= ink + 4, s + ": " + w + ", on the unit " + ink);
        }

        [Test]
        public static void UnknownSizesAndCharactersAreEstimated()
        {
            UnitFont f = new UnitFont();
            Assert.True(f.Width("abc", 17) > 0, "size without a table");
            Assert.True(f.Width("音楽", 26) >= 26, "characters outside the table");
            Assert.Equal(0, f.Width("", 26), "empty");
        }
    }
}
