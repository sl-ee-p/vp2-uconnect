// NavProbe: NavLink v1 over the car's PCF link, from a stick EXE (Windows CE 6.0, .NET CF 3.5). M4 NavLink step 1.
//
//   NavProbe.exe OUT_DIR SECONDS [en|it] [HOST:PORT]   (HOST:PORT only for off-car rehearsal; default 192.168.1.1:80)
//
// Runs the portable unit-side client (navlink/core, compiled in) against the phone at 192.168.1.1:80: GET
// /navlink/hello, then /navlink/state at the phone's poll rate, each on a new HTTP/1.0 TCP connection. Logs one
// snapshot per second (link, freshness, seq, manoeuvre, distance and what the display model would show), every link
// state change, and request latencies at the end. Contacts nothing but 192.168.1.1:80; writes only OUT_DIR\NAV_LOG.TXT.
// Arms src/Common/Watchdog.cs (SECONDS + 30 s).
using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using NavLink.Core;

namespace Vp2Nav
{
    public static class NavProbe
    {
        static IPEndPoint PHONE = new IPEndPoint(IPAddress.Parse("192.168.1.1"), 80);
        static string logPath;
        static int nReq, sumMs, maxMs, minMs = int.MaxValue;
        static int[] statusCount = new int[6];   // 0 = transport error, 1..5 = 1xx..5xx

        static void Log(string s)
        {
            try
            {
                using (StreamWriter w = new StreamWriter(logPath, true))
                    w.WriteLine(DateTime.Now.ToString("yyMMdd HH:mm:ss.fff") + " " + s);
            }
            catch (Exception) { }
        }

        public static int Main(string[] args)
        {
            if (args.Length < 2) return 2;
            logPath = Path.Combine(args[0], "NAV_LOG.TXT");
            int seconds = int.Parse(args[1]);
            Log("start NavProbe " + seconds + " s");
            Vp2Common.Watchdog.Arm(seconds + 30, Log);
            DisplayConfig dc = new DisplayConfig();
            if (args.Length > 2 && args[2] == "it") dc.Language = Lang.It;
            if (args.Length > 3) { string[] hp = args[3].Split(':'); PHONE = new IPEndPoint(IPAddress.Parse(hp[0]), int.Parse(hp[1])); Log("phone " + args[3]); }
            NavLinkClient client = new NavLinkClient(new ClientConfig());
            int t0 = Environment.TickCount;
            client.Start(0);
            long lastSnap = -1000;
            LinkState lastLink = LinkState.Stopped;
            while (Environment.TickCount - t0 < seconds * 1000)
            {
                long now = Environment.TickCount - t0;
                Request r = client.Tick(now);
                if (r != null) Execute(client, t0, r);
                now = Environment.TickCount - t0;
                ClientSnapshot s = client.Snapshot(now);
                if (s.Link != lastLink) { Log("LINK " + lastLink + " -> " + s.Link + (s.LastError.Length > 0 ? " (" + s.LastError + ")" : "")); lastLink = s.Link; }
                if (now - lastSnap >= 1000) { Log("SNAP " + Snap(client, now, dc)); lastSnap = now; }
                System.Threading.Thread.Sleep(20);
            }
            Log("SNAP " + Snap(client, Environment.TickCount - t0, dc));
            ClientCounters k = client.Counters;
            Log(string.Format("END requests={0} ms min/avg/max={1}/{2}/{3} status terr/2xx/4xx/5xx={4}/{5}/{6}/{7} accepted={8} dup={9} ooo={10} invalid={11} timeouts={12} sessions={13} sessionErr={14} versionErr={15} late={16} poll={17}ms",
                nReq, nReq > 0 ? minMs : 0, nReq > 0 ? sumMs / nReq : 0, maxMs, statusCount[0], statusCount[2], statusCount[4], statusCount[5],
                k.Accepted, k.Duplicates, k.OutOfOrder, k.Invalid, k.Timeouts, k.SessionsStarted, k.SessionErrors, k.VersionErrors, k.LateResponses, client.PollIntervalMs));
            return k.Invalid == 0 && k.Accepted > 0 ? 0 : 1;
        }

        static string Snap(NavLinkClient c, long now, DisplayConfig dc)
        {
            ClientSnapshot s = c.Snapshot(now);
            DisplayModel d = DisplayBuilder.Build(s, dc);
            StringBuilder b = new StringBuilder();
            b.Append("t=").Append(now).Append(" link=").Append(s.Link).Append(" fresh=").Append(s.Freshness).Append(" age=").Append(s.DataAgeMs);
            if (s.State != null)
                b.Append(" seq=").Append(s.State.Seq).Append(" st=").Append(s.State.Status).Append(" man=").Append(s.State.Maneuver).Append(" dist=").Append(s.State.DistM);
            b.Append(" | screen=").Append(d.Kind).Append(" icon=").Append(d.IconKey).Append(" \"").Append(d.DistValue).Append(' ').Append(d.DistUnit)
             .Append("\" road=\"").Append(d.Road).Append("\" title=\"").Append(d.Title).Append("\" eta=\"").Append(d.Eta).Append("\" ind=").Append(d.Indicator);
            if (d.StaleNote.Length > 0) b.Append(" stale=\"").Append(d.StaleNote).Append('"');
            return b.ToString();
        }

        /** One GET on a new connection, bounded by the client's request timeout (2.5 s). */
        static void Execute(NavLinkClient client, int t0, Request r)
        {
            int start = Environment.TickCount;
            Socket s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            try
            {
                s.Connect(PHONE);
                s.Send(Encoding.ASCII.GetBytes("GET " + r.PathAndQuery + " HTTP/1.0\r\nHost: 192.168.1.1\r\nConnection: close\r\n\r\n"));
                MemoryStream got = new MemoryStream();
                byte[] buf = new byte[2048];
                bool closed = false;
                while (Environment.TickCount - start < 2500 && got.Length <= Limits.MaxBodyBytes + 1024)
                {
                    if (!s.Poll(100 * 1000, SelectMode.SelectRead)) continue;
                    int n = s.Receive(buf, 0, buf.Length, SocketFlags.None);
                    if (n <= 0) { closed = true; break; }
                    got.Write(buf, 0, n);
                }
                int ms = Environment.TickCount - start;
                byte[] all = got.ToArray();
                int he = HeaderEnd(all);
                int status = -1;
                if (he > 0)
                {
                    string line = Encoding.ASCII.GetString(all, 0, he).Split('\r')[0];
                    string[] parts = line.Split(' ');
                    if (parts.Length >= 2) try { status = int.Parse(parts[1]); } catch (FormatException) { }
                }
                long now = Environment.TickCount - t0;
                if (!closed || status < 0)
                {
                    statusCount[0]++;
                    client.OnTransportError(r.Id, now, closed ? "bad response" : "timeout");
                    Log("REQ " + r.PathAndQuery + " transport " + (closed ? "bad response" : "timeout") + " " + ms + "ms");
                    return;
                }
                byte[] body = new byte[all.Length - he - 4];
                Array.Copy(all, he + 4, body, 0, body.Length);
                nReq++; sumMs += ms; if (ms > maxMs) maxMs = ms; if (ms < minMs) minMs = ms;
                if (status / 100 < statusCount.Length) statusCount[status / 100]++;
                if (r.IsHello || status != 200) Log("REQ " + r.PathAndQuery + " -> " + status + " " + ms + "ms " + Encoding.UTF8.GetString(body, 0, Math.Min(body.Length, 200)));
                client.OnResponse(r.Id, now, status, body);
            }
            catch (SocketException e)
            {
                statusCount[0]++;
                Log("REQ " + r.PathAndQuery + " SocketException " + e.ErrorCode + " after " + (Environment.TickCount - start) + "ms");
                client.OnTransportError(r.Id, Environment.TickCount - t0, "socket " + e.ErrorCode);
            }
            finally { s.Close(); }
        }

        static int HeaderEnd(byte[] a)
        {
            for (int i = 0; i + 3 < a.Length; i++)
                if (a[i] == 13 && a[i + 1] == 10 && a[i + 2] == 13 && a[i + 3] == 10) return i;
            return -1;
        }
    }
}
