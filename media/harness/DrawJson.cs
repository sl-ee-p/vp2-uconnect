// A draw list as the JSON that navlink/mockup/render.js rasterises. Used by the Media mock-ups and those of media/drive.
using System.Collections.Generic;
using System.Text;
using Media.Core;
using NavLink.Core;

namespace Media.Harness
{
    internal static class DrawJson
    {
        static readonly UnitFont unitFont = new UnitFont();   // tw: the width on the unit; render.js draws the stand-in font that wide

        public static string Of(string name, string screen, List<DrawOp> ops)
        {
            StringBuilder b = new StringBuilder();
            b.Append("{\"name\":").Append(Q(name)).Append(",\"w\":400,\"h\":240,\"screen\":").Append(Q(screen));
            b.Append(",\"ops\":[");
            for (int i = 0; i < ops.Count; i++)
            {
                DrawOp o = ops[i];
                if (i > 0) b.Append(",\n");
                b.Append("{\"k\":").Append(Q(o.Kind.ToString().ToLowerInvariant()));
                b.Append(",\"x\":").Append(o.X).Append(",\"y\":").Append(o.Y).Append(",\"w\":").Append(o.W).Append(",\"h\":").Append(o.H);
                if (o.Kind != DrawKind.Image) b.Append(",\"c\":\"#").Append((o.Color & 0xFFFFFF).ToString("x6")).Append('"');
                if (o.LineW > 1) b.Append(",\"lw\":").Append(o.LineW);
                if (o.Kind == DrawKind.Image) b.Append(",\"src\":").Append(Q(o.Image));
                if (o.Kind == DrawKind.Text)
                    b.Append(",\"font\":").Append(Q(o.Font)).Append(",\"px\":").Append(o.FontPx)
                     .Append(",\"t\":").Append(Q(o.Text)).Append(",\"a\":").Append(Q(o.Align.ToString().ToLowerInvariant()))
                     .Append(",\"tw\":").Append(unitFont.Width(o.Text, o.FontPx));
                b.Append('}');
            }
            b.Append("]}");
            return b.ToString();
        }

        static string Q(string s)
        {
            StringBuilder b = new StringBuilder("\"");
            foreach (char c in s)
            {
                if (c == '"' || c == '\\') b.Append('\\').Append(c);
                else if (c < 0x20) b.Append("\\u").Append(((int)c).ToString("x4"));
                else b.Append(c);
            }
            return b.Append('"').ToString();
        }
    }
}
