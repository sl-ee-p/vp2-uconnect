// NavLink off-device harness for the portable core. Not part of the core and never
// meant for the unit. Modes:
//   pipe            line protocol on stdin/stdout; the Python simulator drives a
//                   virtual clock and plays the phone (deterministic co-simulation)
//   live URL SECS   poll a real HTTP NavLink server (the Python simulator) in real time
//   mockup OUTDIR   write draw lists (JSON) for the fixed mock-up states
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using NavLink.Core;

namespace NavLink.Harness
{
    public static class Program
    {
        public static int Main(string[] args)
        {
            if (args.Length >= 1 && args[0] == "pipe") return Pipe(args);
            if (args.Length >= 3 && args[0] == "live") return Live(args[1], int.Parse(args[2]), args);
            if (args.Length >= 2 && args[0] == "mockup") return Mockups.Write(args[1]);
            Console.Error.WriteLine("usage: harness pipe [cfg k=v ...] | live URL SECONDS [k=v ...] | mockup OUTDIR");
            return 2;
        }

        /// <summary>Optional overrides "Name=value" for ClientConfig integer fields.</summary>
        static ClientConfig Config(string[] args, int from)
        {
            ClientConfig c = new ClientConfig();
            for (int i = from; i < args.Length; i++)
            {
                string[] kv = args[i].Split('=');
                if (kv.Length != 2) continue;
                if (kv[0] == "BackoffMs")
                {
                    string[] p = kv[1].Split(',');
                    c.BackoffMs = new int[p.Length];
                    for (int j = 0; j < p.Length; j++) c.BackoffMs[j] = int.Parse(p[j]);
                    continue;
                }
                System.Reflection.FieldInfo f = typeof(ClientConfig).GetField(kv[0]);
                if (f == null) throw new ArgumentException("unknown config field " + kv[0]);
                f.SetValue(c, int.Parse(kv[1]));
            }
            return c;
        }

        // ---------------- pipe mode ----------------
        // in:  TICK <now> | RESP <id> <now> <status> <base64|-> | TERR <id> <now> <reason> | DOWN <now> | QUIT
        // out: REQ <id> <hello|state> <path>   (zero or one per TICK), then SNAP <json>, then END
        static int Pipe(string[] args)
        {
            NavLinkClient client = new NavLinkClient(Config(args, 1));
            client.Start(0);
            DisplayConfig dc = new DisplayConfig();
            string line;
            TextWriter o = Console.Out;
            while ((line = Console.In.ReadLine()) != null)
            {
                string[] p = line.Split(new char[] { ' ' }, 6);
                if (p[0] == "QUIT") break;
                long now = 0;
                if (p[0] == "TICK")
                {
                    now = long.Parse(p[1]);
                    Request r = client.Tick(now);
                    if (r != null) o.WriteLine("REQ " + r.Id + " " + (r.IsHello ? "hello" : "state") + " " + r.PathAndQuery);
                }
                else if (p[0] == "RESP")
                {
                    now = long.Parse(p[2]);
                    byte[] body = p[4] == "-" ? null : Convert.FromBase64String(p[4]);
                    client.OnResponse(int.Parse(p[1]), now, int.Parse(p[3]), body);
                }
                else if (p[0] == "TERR")
                {
                    now = long.Parse(p[2]);
                    client.OnTransportError(int.Parse(p[1]), now, p.Length > 3 ? p[3] : "error");
                }
                else if (p[0] == "DOWN")
                {
                    now = long.Parse(p[1]);
                    client.OnLinkDown(now);
                }
                o.WriteLine("SNAP " + SnapJson(client, now, dc));
                o.WriteLine("END");
                o.Flush();
            }
            return 0;
        }

        public static string SnapJson(NavLinkClient c, long now, DisplayConfig dc)
        {
            ClientSnapshot s = c.Snapshot(now);
            DisplayModel d = DisplayBuilder.Build(s, dc);
            ClientCounters k = c.Counters;
            StringBuilder b = new StringBuilder();
            b.Append("{\"now\":").Append(now);
            b.Append(",\"link\":\"").Append(s.Link).Append('"');
            b.Append(",\"fresh\":\"").Append(s.Freshness).Append('"');
            b.Append(",\"age\":").Append(s.DataAgeMs);
            b.Append(",\"sid\":").Append(s.Sid == null ? "null" : "\"" + s.Sid + "\"");
            b.Append(",\"ssid\":").Append(s.State == null ? "null" : "\"" + s.State.Sid + "\"");
            b.Append(",\"seq\":").Append(s.State == null ? 0 : s.State.Seq);
            b.Append(",\"st\":").Append(s.State == null ? -1 : s.State.Status);
            b.Append(",\"man\":").Append(s.State == null ? -1 : s.State.Maneuver);
            b.Append(",\"dist\":").Append(s.State == null ? -1 : s.State.DistM);
            b.Append(",\"screen\":\"").Append(d.Kind).Append('"');
            b.Append(",\"dim\":").Append(d.Dimmed ? "true" : "false");
            b.Append(",\"ind\":\"").Append(d.Indicator).Append('"');
            b.Append(",\"c\":{\"req\":").Append(k.Requests).Append(",\"acc\":").Append(k.Accepted)
             .Append(",\"dup\":").Append(k.Duplicates).Append(",\"ooo\":").Append(k.OutOfOrder)
             .Append(",\"inv\":").Append(k.Invalid).Append(",\"terr\":").Append(k.TransportErrors)
             .Append(",\"tmo\":").Append(k.Timeouts).Append(",\"sess\":").Append(k.SessionsStarted)
             .Append(",\"serr\":").Append(k.SessionErrors).Append(",\"verr\":").Append(k.VersionErrors)
             .Append(",\"late\":").Append(k.LateResponses).Append("}}");
            return b.ToString();
        }

        // ---------------- live mode ----------------
        static int Live(string baseUrl, int seconds, string[] args)
        {
            NavLinkClient client = new NavLinkClient(Config(args, 3));
            Stopwatch clock = Stopwatch.StartNew();
            client.Start(0);
            DisplayConfig dc = new DisplayConfig();
            long lastSnap = -1000;
            while (clock.ElapsedMilliseconds < seconds * 1000L)
            {
                long now = clock.ElapsedMilliseconds;
                Request r = client.Tick(now);
                if (r != null) Execute(client, clock, baseUrl, r);
                now = clock.ElapsedMilliseconds;
                if (now - lastSnap >= 250) { Console.WriteLine("SNAP " + SnapJson(client, now, dc)); lastSnap = now; }
                System.Threading.Thread.Sleep(20);
            }
            Console.WriteLine("SNAP " + SnapJson(client, clock.ElapsedMilliseconds, dc));
            return 0;
        }

        /// <summary>Synchronous GET (the unit adapter would use BasicPcfConnection instead).</summary>
        static void Execute(NavLinkClient client, Stopwatch clock, string baseUrl, Request r)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(baseUrl + r.PathAndQuery);
            req.Timeout = 2500;
            req.ReadWriteTimeout = 2500;
            req.KeepAlive = false;
            req.Proxy = null;
            try
            {
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                    client.OnResponse(r.Id, clock.ElapsedMilliseconds, (int)resp.StatusCode, ReadBody(resp));
            }
            catch (WebException e)
            {
                HttpWebResponse er = e.Response as HttpWebResponse;
                if (er != null)
                {
                    using (er) client.OnResponse(r.Id, clock.ElapsedMilliseconds, (int)er.StatusCode, ReadBody(er));
                }
                else client.OnTransportError(r.Id, clock.ElapsedMilliseconds, e.Status.ToString());
            }
        }

        static byte[] ReadBody(HttpWebResponse resp)
        {
            using (Stream s = resp.GetResponseStream())
            using (MemoryStream m = new MemoryStream())
            {
                byte[] buf = new byte[512];
                int n;
                // Read at most one byte past the protocol limit so oversize is detected, not buffered.
                while ((n = s.Read(buf, 0, buf.Length)) > 0)
                {
                    m.Write(buf, 0, n);
                    if (m.Length > Limits.MaxBodyBytes) break;
                }
                return m.ToArray();
            }
        }
    }
}
