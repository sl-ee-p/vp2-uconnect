// Fixed mock-up states for docs/22, emitted as draw lists from the real core
// (DisplayBuilder + Layout). The renderer (mockup/render.js) only rasterises them.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NavLink.Core;

namespace NavLink.Harness
{
    public static class Mockups
    {
        sealed class Case
        {
            public string Name;
            public ClientSnapshot Snap;
            public Case(string n, ClientSnapshot s) { Name = n; Snap = s; }
        }

        static ClientSnapshot S(LinkState link, StateMessage st, long age, Freshness f)
        {
            ClientSnapshot s = new ClientSnapshot();
            s.Link = link; s.State = st; s.DataAgeMs = age; s.Freshness = f;
            return s;
        }

        static StateMessage G(int man, int dist, string road, int rd, int rt, int eta, int lim)
        {
            StateMessage m = new StateMessage();
            m.Status = RouteStatus.Guiding; m.HasGuidance = true;
            m.Maneuver = man; m.DistM = dist; m.Road = road; m.RemDistM = rd; m.RemTimeS = rt; m.EtaMin = eta; m.LimitKmh = lim;
            return m;
        }

        static StateMessage Cur(StateMessage m, string cur) { m.CurRoad = cur; return m; }

        static StateMessage St(int st, string road) { StateMessage m = new StateMessage(); m.Status = st; m.Road = road; return m; }

        static List<Case> Cases()
        {
            List<Case> c = new List<Case>();
            c.Add(new Case("01_normal", S(LinkState.Connected, Cur(G(Maneuvers.Right, 350, "Via Roma", 12400, 1290, 17 * 60 + 42, 50), "Corso Italia"), 300, Freshness.Fresh)));
            c.Add(new Case("02_approaching", S(LinkState.Connected, Cur(G(Maneuvers.RbExit1 + 1, 80, "Viale dell’Unità d’Italia", 11650, 1200, 17 * 60 + 42, 50), "Via Roma"), 200, Freshness.Fresh)));
            c.Add(new Case("03_recalculating", S(LinkState.Connected, St(RouteStatus.Recalculating, ""), 400, Freshness.Fresh)));
            c.Add(new Case("04_no_route", S(LinkState.Connected, St(RouteStatus.None, ""), 300, Freshness.Fresh)));
            c.Add(new Case("05_disconnected", S(LinkState.Lost, G(Maneuvers.Left, 900, "Via Garibaldi", 5000, 600, 18 * 60 + 5, -1), 14000, Freshness.Expired)));
            c.Add(new Case("06_stale", S(LinkState.Connected, G(Maneuvers.Left, 900, "Via Garibaldi", 5000, 600, 18 * 60 + 5, -1), 15000, Freshness.Expired)));
            c.Add(new Case("07_aging", S(LinkState.Connected, Cur(G(Maneuvers.KeepRight, 1800, "A4 Torino-Trieste", 98300, 3900, 19 * 60 + 2, 130), "Tangenziale Est"), 5400, Freshness.Aging)));
            c.Add(new Case("08_long_road", S(LinkState.Connected, Cur(G(Maneuvers.SlightLeft, 2400, "Strada Statale 36 del Lago di Como e dello Spluga", 41200, 2460, 23 * 60 + 50, 90), "Viale Brianza (Monza) – uscita 12 direzione Lecco centro"), 250, Freshness.Fresh)));
            c.Add(new Case("09_arrived", S(LinkState.Connected, St(RouteStatus.Arrived, "Via Garibaldi 12"), 300, Freshness.Fresh)));
            c.Add(new Case("10_incompatible", S(LinkState.Incompatible, null, -1, Freshness.None)));
            c.Add(new Case("11_connecting", S(LinkState.Connecting, null, -1, Freshness.None)));
            c.Add(new Case("12_no_gps", S(LinkState.Connected, St(RouteStatus.NoPosition, ""), 300, Freshness.Fresh)));
            return c;
        }

        public static int Write(string outDir)
        {
            Directory.CreateDirectory(outDir);
            ITextMeasurer meas = new ApproxMeasurer();
            int n = 0;
            StringBuilder index = new StringBuilder("[");
            foreach (Case k in Cases())
                foreach (Lang lang in new Lang[] { Lang.En, Lang.It })
                    foreach (bool night in new bool[] { false, true })
                    {
                        DisplayConfig dc = new DisplayConfig();
                        dc.Language = lang;
                        dc.UnitNightHint = night;
                        DisplayModel d = DisplayBuilder.Build(k.Snap, dc);
                        string name = k.Name + "_" + (lang == Lang.En ? "en" : "it") + "_" + (night ? "night" : "day");
                        File.WriteAllText(Path.Combine(outDir, name + ".json"), Json(name, d, Layout.Render(d, meas)), new UTF8Encoding(false));
                        if (n > 0) index.Append(',');
                        index.Append('"').Append(name).Append('"');
                        n++;
                    }
            index.Append(']');
            File.WriteAllText(Path.Combine(outDir, "index.json"), index.ToString());
            Console.WriteLine("wrote " + n + " draw lists to " + outDir);
            return 0;
        }

        static string Json(string name, DisplayModel d, List<DrawOp> ops)
        {
            StringBuilder b = new StringBuilder();
            b.Append("{\"name\":").Append(Q(name)).Append(",\"w\":400,\"h\":240,\"screen\":").Append(Q(d.Kind.ToString()));
            b.Append(",\"ops\":[");
            for (int i = 0; i < ops.Count; i++)
            {
                DrawOp o = ops[i];
                if (i > 0) b.Append(",\n");
                b.Append("{\"k\":").Append(Q(o.Kind.ToString().ToLowerInvariant()));
                b.Append(",\"x\":").Append(o.X).Append(",\"y\":").Append(o.Y).Append(",\"w\":").Append(o.W).Append(",\"h\":").Append(o.H);
                if (o.Kind != DrawKind.Image) b.Append(",\"c\":\"#").Append((o.Color & 0xFFFFFF).ToString("x6")).Append('"');
                if (o.Kind == DrawKind.Image) b.Append(",\"src\":").Append(Q(o.Image));
                if (o.Kind == DrawKind.Text)
                    b.Append(",\"font\":").Append(Q(o.Font)).Append(",\"px\":").Append(o.FontPx)
                     .Append(",\"t\":").Append(Q(o.Text)).Append(",\"a\":").Append(Q(o.Align.ToString().ToLowerInvariant()));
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
