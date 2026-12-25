using System.Collections.Generic;
using NavLink.Core;

namespace Media.Core
{
    /// <summary>Text widths of the unit's own fonts (UnitFontWidths.cs). The estimate of ApproxMeasurer was up to a fifth too wide,
    /// which pushed centred text up to 26 px to the left on the unit (2026-12-25). It still serves sizes and characters not in the table.</summary>
    public sealed class UnitFont : ITextMeasurer
    {
        private readonly ApproxMeasurer estimate = new ApproxMeasurer();
        private readonly Dictionary<int, byte[]> tables = new Dictionary<int, byte[]>();

        public int Width(string text, int px)
        {
            byte[] t = Table(px);
            if (t == null) return estimate.Width(text, px);
            int w = 0;
            for (int i = 0; i < text.Length; i++)
            {
                int at = Index(text[i]);
                int a = at < 0 ? 0 : t[at];
                w += a > 0 ? a : estimate.Width(text.Substring(i, 1), px);
            }
            return w;
        }

        private static int Index(int c)
        {
            int start = 0;
            int[] r = UnitFontWidths.Ranges;
            for (int i = 0; i < r.Length; i += 2)
            {
                if (c >= r[i] && c <= r[i + 1]) return start + c - r[i];
                start += r[i + 1] - r[i] + 1;
            }
            return -1;
        }

        private byte[] Table(int px)
        {
            byte[] t;
            if (tables.TryGetValue(px, out t)) return t;
            string hex = UnitFontWidths.Of(px);
            if (hex != null)
            {
                t = new byte[hex.Length / 2];
                for (int i = 0; i < t.Length; i++) t[i] = (byte)(Digit(hex[2 * i]) * 16 + Digit(hex[2 * i + 1]));
            }
            tables[px] = t;
            return t;
        }

        private static int Digit(char c) { return c <= '9' ? c - '0' : c - 'a' + 10; }
    }
}
