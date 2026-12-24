// Net: HTTP probe from the VP2 unit to the phone over PCF (Windows CE 6.0, .NET CF 3.5). M4 throughput (docs/56 §7).
//
//   Net.exe OUT_DIR STEP...   or   Net.exe OUT_DIR @FILE   (one step per line in OUT_DIR\FILE; CE passes <= 256 chars)
//
// Steps: ips (local addresses) | get:PATH (GET http://192.168.1.1PATH, timed) | bench:N (GET /bench?n=N and check the
// 'a'..'z' pattern) | wait:MS. Every request is HTTP/1.0 on a new TCP connection to 192.168.1.1:80 only; nothing else
// is contacted and nothing on the unit is written except OUT_DIR\NET_LOG.TXT. Arms src/Common/Watchdog.cs.
using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Vp2Net
{
    public static class Net
    {
        static readonly IPEndPoint PHONE = new IPEndPoint(IPAddress.Parse("192.168.1.1"), 80);
        const int IDLE_MS = 15000;
        static string logPath;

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
            logPath = Path.Combine(args[0], "NET_LOG.TXT");
            string[] steps = args;
            int first = 1;
            if (args[1].StartsWith("@"))
            {
                string text;
                using (StreamReader r = new StreamReader(Path.Combine(args[0], args[1].Substring(1)))) text = r.ReadToEnd();
                string[] lines = text.Split('\n');
                steps = new string[lines.Length + 1];
                for (int i = 0; i < lines.Length; i++) steps[i + 1] = lines[i].Trim();
            }
            Log("start " + string.Join(" ", steps, first, steps.Length - first));
            Vp2Common.Watchdog.Arm(170, Log);
            int fails = 0;
            for (int i = first; i < steps.Length; i++)
            {
                string st = steps[i];
                if (st == null || st.Length == 0) continue;
                try
                {
                    if (st == "ips") Ips();
                    else if (st.StartsWith("get:")) { if (!Get(st.Substring(4), -1)) fails++; }
                    else if (st.StartsWith("bench:")) { int n = int.Parse(st.Substring(6)); if (!Get("/bench?n=" + n, n)) fails++; }
                    else if (st.StartsWith("wait:")) System.Threading.Thread.Sleep(int.Parse(st.Substring(5)));
                    else { Log("unknown step " + st); fails++; }
                }
                catch (Exception e) { Log(st + ": ERROR " + e.GetType().Name + ": " + e.Message); fails++; }
            }
            Log("end fails=" + fails);
            return fails == 0 ? 0 : 1;
        }

        static void Ips()
        {
            string host = Dns.GetHostName();
            // The unit's host name is its Bluetooth name, which carries the VIN: never logged.
            StringBuilder sb = new StringBuilder("ips (host name withheld, " + host.Length + " chars):");
            foreach (IPAddress a in Dns.GetHostEntry(host).AddressList) sb.Append(' ').Append(a.ToString());
            Log(sb.ToString());
        }

        /** One timed GET. expect >= 0: body must be that many pattern bytes. */
        static bool Get(string path, int expect)
        {
            int t0 = Environment.TickCount;
            Socket s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            try
            {
                s.Connect(PHONE);
                int tConn = Environment.TickCount - t0;
                byte[] req = Encoding.ASCII.GetBytes("GET " + path + " HTTP/1.0\r\nHost: 192.168.1.1\r\nConnection: close\r\n\r\n");
                s.Send(req);
                MemoryStream got = new MemoryStream();
                byte[] buf = new byte[8192];
                int tFirst = -1;
                bool closed = false;
                while (true)
                {
                    if (!s.Poll(IDLE_MS * 1000, SelectMode.SelectRead)) break;
                    int r = s.Receive(buf, 0, buf.Length, SocketFlags.None);
                    if (r <= 0) { closed = true; break; }
                    if (tFirst < 0) tFirst = Environment.TickCount - t0;
                    got.Write(buf, 0, r);
                }
                int tAll = Environment.TickCount - t0;
                byte[] all = got.ToArray();
                int hdrEnd = IndexOf(all, new byte[] { 13, 10, 13, 10 });
                string head = hdrEnd < 0 ? "" : Encoding.ASCII.GetString(all, 0, hdrEnd);
                string status = head.Length == 0 ? "(no header)" : head.Split('\r')[0];
                int body = hdrEnd < 0 ? 0 : all.Length - hdrEnd - 4;
                bool ok = status.IndexOf(" 200 ") > 0 && closed;
                if (expect >= 0)
                {
                    ok = ok && body == expect;
                    for (int i = 0; ok && i < body; i++) if (all[hdrEnd + 4 + i] != (byte)('a' + i % 26)) { ok = false; Log("pattern mismatch at " + i); }
                }
                int xfer = tAll - (tFirst < 0 ? tAll : tFirst);
                string rate = body > 0 && tAll > 0 ? ((body * 1000L / tAll) / 1024.0).ToString("F1") + " KB/s overall" : "-";
                Log(string.Format("GET {0}: {1} total={2}B body={3}B connect={4}ms first={5}ms all={6}ms xfer={7}ms {8} closed={9} {10}",
                                  path, status, all.Length, body, tConn, tFirst, tAll, xfer, rate, closed, ok ? "OK" : "FAIL"));
                if (expect < 0 && body > 0)
                    Log("  body: " + Encoding.UTF8.GetString(all, hdrEnd + 4, Math.Min(body, 300)).Replace("\r", "\\r").Replace("\n", "\\n"));
                return ok;
            }
            catch (SocketException e)
            {
                Log(string.Format("GET {0}: SocketException {1} ({2}) after {3}ms", path, e.ErrorCode, e.Message, Environment.TickCount - t0));
                return false;
            }
            finally { s.Close(); }
        }

        static int IndexOf(byte[] a, byte[] pat)
        {
            for (int i = 0; i + pat.Length <= a.Length; i++)
            {
                int j = 0;
                while (j < pat.Length && a[i + j] == pat[j]) j++;
                if (j == pat.Length) return i;
            }
            return -1;
        }
    }
}
