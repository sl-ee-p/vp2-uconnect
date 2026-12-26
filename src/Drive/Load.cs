// Load: who uses the unit's processor and memory (Windows CE 6.0, .NET CF 3.5). Drive step "load:MS": CPU time of every thread now
// and MS later, the difference per process and for the busiest threads, idle time and free memory, to the drive log. Drive step "threads":
// when every thread was made, and the processor time it has used since (docs/64 E1).
// Read-only: Toolhelp, OpenThread (query only), GetThreadTimes, GetIdleTime, GlobalMemoryStatus. The factory's own
// ssw_PerformanceMonitor.exe measures the same way (OpenThread | 0x40 at 0x13b80, GetThreadTimes at 0x13b98, STATIC); that tool is not
// used because it writes to \Windows and the registry and opens a port.
using System;
using System.Collections;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Vp2Load
{
    public sealed class Sample
    {
        public uint Id, Owner;
        public int Priority;
        public long Ticks;              // kernel + user, 100 ns; -1: not readable
        public long Created;            // FILETIME by the unit's clock, which says 1 January until it is set; 0: not readable
    }

    public delegate void Say(string s);

    /// <summary>Arithmetic and text only: tested off the unit.</summary>
    public static class Report
    {
        const int Busiest = 14;

        /// <summary>One THREADENTRY32 of CE: size, usage, thread, owner, base priority, ...</summary>
        public static Sample Parse(byte[] te)
        {
            Sample s = new Sample();
            s.Id = BitConverter.ToUInt32(te, 8);
            s.Owner = BitConverter.ToUInt32(te, 12);
            s.Priority = BitConverter.ToInt32(te, 16);
            s.Ticks = -1;
            return s;
        }

        /// <summary>Tenths of a percent of the time between the samples.</summary>
        static long Share(long ticks, int ms) { return ms <= 0 ? 0 : ticks / 10 / ms; }

        static string Percent(long tenths) { return (tenths / 10).ToString().PadLeft(3) + "." + (tenths % 10).ToString(); }

        /// <summary>names: owner id (uint) to process name.</summary>
        public static void Write(Sample[] before, Sample[] after, Hashtable names, int ms, int idleMs, Say say)
        {
            Hashtable old = new Hashtable();
            foreach (Sample s in before) old[s.Id] = s;
            Hashtable process = new Hashtable(), threads = new Hashtable();
            ArrayList busy = new ArrayList();
            long all = 0;
            int unread = 0, begun = 0;
            foreach (Sample s in after)
            {
                threads[s.Owner] = (threads[s.Owner] == null ? 0 : (int)threads[s.Owner]) + 1;
                Sample o = (Sample)old[s.Id];
                if (s.Ticks < 0) { unread++; continue; }
                if (o == null) begun++;
                if (o != null && o.Ticks < 0) { unread++; continue; }
                long d = s.Ticks - (o == null ? 0 : o.Ticks);
                if (d < 0) d = s.Ticks;                       // the number was given to a new thread
                all += d;
                process[s.Owner] = (process[s.Owner] == null ? 0L : (long)process[s.Owner]) + d;
                if (d > 0) busy.Add(new object[] { d, s });
            }
            say("load: " + ms.ToString() + " ms, threads " + Percent(Share(all, ms)) + " %, idle " + Percent(ms <= 0 ? 0 : (long)idleMs * 1000 / ms) + " %, "
                + after.Length.ToString() + " threads, " + begun.ToString() + " new, " + unread.ToString() + " not readable");
            ArrayList p = new ArrayList();
            foreach (DictionaryEntry e in process) p.Add(new object[] { e.Value, e.Key });
            p.Sort(new Largest());
            foreach (object[] e in p)
                if (Share((long)e[0], ms) > 0) say("load: process " + Percent(Share((long)e[0], ms)) + " %  " + Name(names, (uint)e[1]) + " (" + threads[e[1]].ToString() + " threads)");
            busy.Sort(new Largest());
            for (int i = 0; i < busy.Count && i < Busiest; i++)
            {
                Sample s = (Sample)((object[])busy[i])[1];
                long d = (long)((object[])busy[i])[0];
                if (Share(d, ms) > 0) say("load: thread  " + Percent(Share(d, ms)) + " %  prio " + s.Priority.ToString().PadLeft(3) + "  " + s.Id.ToString("X8") + "  " + Name(names, s.Owner));
            }
        }

        /// <summary>One line per process, in the order of their first threads, and to `list` one per thread. A thread that has ended is missing.</summary>
        public static void Starts(Sample[] all, Hashtable names, DateTime now, int upMs, Say say, Say list)
        {
            say("threads: now " + When(now.ToFileTimeUtc()) + ", on for " + upMs.ToString() + " ms, " + all.Length.ToString() + " threads");
            Sample[] l = (Sample[])all.Clone();
            Array.Sort(l, new Eldest());
            ArrayList order = new ArrayList();
            Hashtable ticks = new Hashtable(), count = new Hashtable(), latest = new Hashtable(), first = new Hashtable();
            foreach (Sample s in l)
            {
                if (first[s.Owner] == null) { first[s.Owner] = s.Created; order.Add(s.Owner); ticks[s.Owner] = 0L; count[s.Owner] = 0; }
                ticks[s.Owner] = (long)ticks[s.Owner] + Math.Max(0, s.Ticks);
                count[s.Owner] = (int)count[s.Owner] + 1;
                latest[s.Owner] = s.Created;
                list(When(s.Created) + " " + s.Id.ToString("X8") + " prio " + s.Priority.ToString().PadLeft(3) + " used " + (s.Ticks < 0 ? "?" : (s.Ticks / 10000).ToString()) + " ms " + Name(names, s.Owner));
            }
            foreach (uint o in order)
                say("threads: " + When((long)first[o]) + " " + Name(names, o) + ": " + count[o].ToString() + " threads, the last " + When((long)latest[o]) + ", used " + ((long)ticks[o] / 10000).ToString() + " ms");
        }

        static string When(long fileTime) { return fileTime <= 0 ? "?" : DateTime.FromFileTimeUtc(fileTime).ToString("yyMMdd HH:mm:ss.fff"); }

        sealed class Eldest : IComparer
        {
            public int Compare(object a, object b)
            {
                int c = ((Sample)a).Created.CompareTo(((Sample)b).Created);
                return c != 0 ? c : ((Sample)a).Id.CompareTo(((Sample)b).Id);
            }
        }

        static string Name(Hashtable names, uint owner)
        {
            object n = names[owner];
            return n == null ? owner.ToString("X8") : (string)n;
        }

        sealed class Largest : IComparer
        {
            public int Compare(object a, object b) { return ((long)((object[])b)[0]).CompareTo((long)((object[])a)[0]); }
        }
    }

    public static class Probe
    {
        const uint TH32CS_SNAPPROCESS = 2, TH32CS_SNAPTHREAD = 4, TH32CS_SNAPNOHEAPS = 0x40000000, THREAD_QUERY_INFORMATION = 0x40;
        const int PE_SIZE = 564, TE_SIZE = 36, MaxMs = 60000;

        [DllImport("toolhelp.dll")] static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint pid);
        [DllImport("toolhelp.dll")] static extern bool CloseToolhelp32Snapshot(IntPtr h);
        [DllImport("toolhelp.dll")] static extern bool Process32First(IntPtr h, byte[] pe);
        [DllImport("toolhelp.dll")] static extern bool Process32Next(IntPtr h, byte[] pe);
        [DllImport("toolhelp.dll")] static extern bool Thread32First(IntPtr h, byte[] te);
        [DllImport("toolhelp.dll")] static extern bool Thread32Next(IntPtr h, byte[] te);
        [DllImport("coredll.dll")] static extern IntPtr OpenThread(uint access, bool inherit, uint id);
        [DllImport("coredll.dll")] static extern bool GetThreadTimes(IntPtr h, out long created, out long ended, out long kernel, out long user);
        [DllImport("coredll.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("coredll.dll")] static extern uint GetIdleTime();
        [DllImport("coredll.dll")] static extern int GetTickCount();
        [DllImport("coredll.dll")] static extern void GlobalMemoryStatus(byte[] status);

        static IntPtr Snapshot(uint what)
        {
            IntPtr h = CreateToolhelp32Snapshot(what | TH32CS_SNAPNOHEAPS, 0);
            if (h == new IntPtr(-1) || h == IntPtr.Zero) throw new InvalidOperationException("no snapshot " + what.ToString());
            return h;
        }

        static Sample[] Threads()
        {
            ArrayList l = new ArrayList();
            IntPtr snap = Snapshot(TH32CS_SNAPTHREAD);
            try
            {
                byte[] te = new byte[TE_SIZE];
                BitConverter.GetBytes(TE_SIZE).CopyTo(te, 0);
                for (bool ok = Thread32First(snap, te); ok && l.Count < 2000; ok = Thread32Next(snap, te))
                {
                    l.Add(Report.Parse(te));
                    BitConverter.GetBytes(TE_SIZE).CopyTo(te, 0);
                }
            }
            finally { CloseToolhelp32Snapshot(snap); }
            foreach (Sample s in l)
            {
                IntPtr h = OpenThread(THREAD_QUERY_INFORMATION, false, s.Id);
                if (h == IntPtr.Zero) continue;
                try
                {
                    long c, e, k, u;
                    if (GetThreadTimes(h, out c, out e, out k, out u)) { s.Ticks = k + u; s.Created = c; }
                }
                finally { CloseHandle(h); }
            }
            return (Sample[])l.ToArray(typeof(Sample));
        }

        static Hashtable Names()
        {
            Hashtable t = new Hashtable();
            IntPtr snap = Snapshot(TH32CS_SNAPPROCESS);
            try
            {
                byte[] pe = new byte[PE_SIZE];
                BitConverter.GetBytes(PE_SIZE).CopyTo(pe, 0);
                for (bool ok = Process32First(snap, pe); ok && t.Count < 200; ok = Process32Next(snap, pe))
                {
                    int n = 0;
                    while (n < 260 && (pe[36 + 2 * n] != 0 || pe[37 + 2 * n] != 0)) n++;
                    t[BitConverter.ToUInt32(pe, 8)] = Encoding.Unicode.GetString(pe, 36, 2 * n);
                    BitConverter.GetBytes(PE_SIZE).CopyTo(pe, 0);
                }
            }
            finally { CloseToolhelp32Snapshot(snap); }
            return t;
        }

        static void Memory(Say say)
        {
            byte[] m = new byte[32];                          // MEMORYSTATUS: length, load, physical total/free, page file total/free, virtual total/free
            BitConverter.GetBytes(32).CopyTo(m, 0);
            GlobalMemoryStatus(m);
            say("load: memory free " + (BitConverter.ToUInt32(m, 12) / 1024).ToString() + " KB of " + (BitConverter.ToUInt32(m, 8) / 1024).ToString() + " KB");
        }

        public static void Starts(Say say, Say list) { Report.Starts(Threads(), Names(), DateTime.UtcNow, GetTickCount(), say, list); }

        public static void Run(int ms, Say say)
        {
            ms = Math.Max(1000, Math.Min(MaxMs, ms));
            Memory(say);
            Sample[] a = Threads();
            int t0 = GetTickCount();
            uint idle = GetIdleTime();
            Thread.Sleep(ms);
            int took = unchecked(GetTickCount() - t0), idled = unchecked((int)(GetIdleTime() - idle));
            Report.Write(a, Threads(), Names(), took, idled, say);
        }
    }
}
