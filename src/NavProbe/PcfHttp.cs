// PcfHttp: one HTTP/1.0 GET to the phone over the PCF link (Windows CE 6.0, .NET CF 3.5). Shared by NavProbe.exe and the
// HelloNav plugin. A new TCP connection per request; the body is read until the phone closes, bounded by a deadline and
// by NavLink's body limit. Contacts only the endpoint it is given (192.168.1.1:80 on the unit).
using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Vp2Nav
{
    public static class PcfHttp
    {
        public static readonly IPEndPoint Phone = new IPEndPoint(IPAddress.Parse("192.168.1.1"), 80);

        /// <summary>Returns null on success (status and body set), else a short transport error.</summary>
        public static string Get(IPEndPoint ep, string pathAndQuery, int timeoutMs, int maxBody, out int status, out byte[] body)
        {
            status = -1;
            body = null;
            int start = Environment.TickCount;
            Socket s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            try
            {
                s.Connect(ep);
                s.Send(Encoding.ASCII.GetBytes("GET " + pathAndQuery + " HTTP/1.0\r\nHost: 192.168.1.1\r\nConnection: close\r\n\r\n"));
                MemoryStream got = new MemoryStream();
                byte[] buf = new byte[2048];
                bool closed = false;
                while (Environment.TickCount - start < timeoutMs && got.Length <= maxBody + 1024)
                {
                    if (!s.Poll(100 * 1000, SelectMode.SelectRead)) continue;
                    int n = s.Receive(buf, 0, buf.Length, SocketFlags.None);
                    if (n <= 0) { closed = true; break; }
                    got.Write(buf, 0, n);
                }
                if (!closed) return "timeout";
                byte[] all = got.ToArray();
                int he = HeaderEnd(all);
                if (he <= 0) return "bad response";
                string[] parts = Encoding.ASCII.GetString(all, 0, he).Split('\r')[0].Split(' ');
                if (parts.Length < 2) return "bad status line";
                try { status = int.Parse(parts[1]); } catch (FormatException) { return "bad status"; }
                body = new byte[all.Length - he - 4];
                Array.Copy(all, he + 4, body, 0, body.Length);
                return null;
            }
            catch (SocketException e) { return "socket " + e.ErrorCode; }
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
