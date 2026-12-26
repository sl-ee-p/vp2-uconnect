// Fb: read the CAFE frame buffers of the factory HMI (Windows CE 6.0, .NET CF 3.5). Read-only.
//
//   Fb.exe OUT_DIR
//
// The factory HMI (HS_VP2HMI.DLL in hs_vp2HSServices.exe) draws through its built-in CAFE layer. Every shared buffer
// (surfaces, command lists) comes from eCLIB_AllocShared (12.00.24.01 RVA 0x25ce5c): DSPLink pool 0, mapped into the
// HMI process, each block behind a 0x80-byte header {size, virt, phys, 0x900DF00D} with virt = header + 0x80.
// This program finds hs_vp2hmi.dll (Toolhelp; CE6 needs TH32CS_GETALLMODS and a 0x434-byte MODULEENTRY32), checks its
// code against the analysed build, reads the DLL's .data with ReadProcessMemory and keeps every pointer whose target
// carries a valid header, then scans the HMI's whole user address space (64 KB probes) for headers, and writes the
// blocks of surface size as BLK_<virt>_<size>.RAW, plus FB_BLOCKS.TXT. It also saves the vpss display struct.
// It never writes to another process and makes no DSPLink, ECS1: or HMI1: call.
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Vp2Fb
{
    public static class Fb
    {
        const string HOST = "hs_vp2HSServices.exe", DLL = "hs_vp2hmi.dll";
        const int STRUCT_RVA = 0x6de124;
        const int DATA_RVA = 0x44c000, DATA_SIZE = 0x2b6450;
        const uint MAGIC = 0x900DF00D;
        const int MIN_DUMP = 90000, MAX_DUMP = 1000000, MAX_BLOCKS = 24;
        const int CHECK_RVA = 0x2602d8;          // show_buffer
        static readonly byte[] CHECK = { 0x30, 0x40, 0x2d, 0xe9, 0x00, 0x40, 0xa0, 0xe1, 0x58, 0x50, 0x9f, 0xe5 };
        const uint TH32CS_SNAPPROCESS = 2, TH32CS_SNAPMODULE = 8, TH32CS_SNAPNOHEAPS = 0x40000000, TH32CS_GETALLMODS = 0x80000000;
        const int PE_SIZE = 564, ME_SIZE = 0x434;   // CE6 toolhelp rejects MODULEENTRY32 smaller than 0x434 (Module32First @ +0x13ec)

        [DllImport("toolhelp.dll")] static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint pid);
        [DllImport("toolhelp.dll")] static extern bool CloseToolhelp32Snapshot(IntPtr h);
        [DllImport("toolhelp.dll")] static extern bool Process32First(IntPtr h, byte[] pe);
        [DllImport("toolhelp.dll")] static extern bool Process32Next(IntPtr h, byte[] pe);
        [DllImport("toolhelp.dll")] static extern bool Module32First(IntPtr h, byte[] me);
        [DllImport("toolhelp.dll")] static extern bool Module32Next(IntPtr h, byte[] me);
        [DllImport("coredll.dll")] static extern IntPtr OpenProcess(int access, bool inherit, uint pid);
        [DllImport("coredll.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("coredll.dll")]
        static extern bool ReadProcessMemory(IntPtr proc, IntPtr addr, byte[] buf, int size, out int read);

        public static string logPath;

        public static void Log(string s)
        {
            try
            {
                using (StreamWriter w = new StreamWriter(logPath, true))
                    w.WriteLine(DateTime.Now.ToString("yyMMdd HH:mm:ss.fff") + " " + s);
            }
            catch (Exception) { }
        }

        public static string WStr(byte[] b, int off, int maxChars)
        {
            int n = 0;
            while (n < maxChars && (b[off + 2 * n] != 0 || b[off + 2 * n + 1] != 0)) n++;
            return Encoding.Unicode.GetString(b, off, 2 * n);
        }

        static uint FindPid(string name)
        {
            IntPtr s = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS | TH32CS_SNAPNOHEAPS, 0);
            if (s == new IntPtr(-1)) throw new InvalidOperationException("process snapshot failed");
            try
            {
                byte[] pe = new byte[PE_SIZE];
                BitConverter.GetBytes(PE_SIZE).CopyTo(pe, 0);
                for (bool ok = Process32First(s, pe); ok; ok = Process32Next(s, pe))
                {
                    if (string.Compare(WStr(pe, 36, 260), name, true) == 0) return BitConverter.ToUInt32(pe, 8);
                    BitConverter.GetBytes(PE_SIZE).CopyTo(pe, 0);
                }
            }
            finally { CloseToolhelp32Snapshot(s); }
            return 0;
        }

        static uint FindModule(uint pid, string name, out uint size, bool logAll)
        {
            size = 0;
            IntPtr s = CreateToolhelp32Snapshot(TH32CS_SNAPMODULE | TH32CS_SNAPNOHEAPS | TH32CS_GETALLMODS, pid);
            if (s == new IntPtr(-1)) { Log(string.Format("module snapshot of {0:X8} failed, error {1}", pid, Marshal.GetLastWin32Error())); return 0; }
            try
            {
                byte[] me = new byte[ME_SIZE];
                BitConverter.GetBytes(ME_SIZE).CopyTo(me, 0);
                bool first = Module32First(s, me);
                if (!first && logAll) Log("Module32First failed, error " + Marshal.GetLastWin32Error());
                for (bool ok = first; ok; ok = Module32Next(s, me))
                {
                    string n = WStr(me, 32, 256);
                    if (logAll) Log(string.Format("  mod {0:X8} {1,7:X} pid {3:X8} {2}", BitConverter.ToUInt32(me, 20), BitConverter.ToUInt32(me, 24), n, BitConverter.ToUInt32(me, 8)));
                    if (string.Compare(n, name, true) == 0)
                    {
                        size = BitConverter.ToUInt32(me, 24);
                        return BitConverter.ToUInt32(me, 20);
                    }
                    BitConverter.GetBytes(ME_SIZE).CopyTo(me, 0);
                }
            }
            finally { CloseToolhelp32Snapshot(s); }
            return 0;
        }

        public static byte[] Read(IntPtr proc, uint addr, int n)
        {
            byte[] b = new byte[n];
            int got;
            if (!ReadProcessMemory(proc, new IntPtr(unchecked((int)addr)), b, n, out got) || got != n)
                throw new IOException(string.Format("ReadProcessMemory {0:X8}+{1} failed (got {2}, error {3})",
                                                    addr, n, got, Marshal.GetLastWin32Error()));
            return b;
        }

        public static int Main(string[] args)
        {
            if (args.Length < 1) return 2;
            logPath = Path.Combine(args[0], "FB_LOG.TXT");
            Log("start");
            Vp2Common.Watchdog.Arm(240, Log);
            int rc;
            try { rc = Grab(args[0]); }
            catch (Exception e) { Log("ERROR " + e.GetType().Name + ": " + e.Message); rc = 1; }
            Log("end rc=" + rc);
            return rc;
        }

        public static bool TryRead(IntPtr proc, uint addr, byte[] b, int n)
        {
            int got;
            return ReadProcessMemory(proc, new IntPtr(unchecked((int)addr)), b, n, out got) && got == n;
        }

        // header at virt-0x80: {size, virt, phys, MAGIC}
        static bool Header(IntPtr h, uint virt, out uint size, out uint phys)
        {
            size = phys = 0;
            byte[] b = new byte[16];
            if (virt < 0x80 || !TryRead(h, virt - 0x80, b, 16)) return false;
            if (BitConverter.ToUInt32(b, 12) != MAGIC || BitConverter.ToUInt32(b, 4) != virt) return false;
            size = BitConverter.ToUInt32(b, 0);
            phys = BitConverter.ToUInt32(b, 8);
            return size > 0 && size < 0x1000000;
        }

        /// <summary>Opens the HMI process and finds all pool blocks. Returns 0 and the handle (caller closes it) or an rc.</summary>
        public static int FindBlocks(out IntPtr hproc, out System.Collections.Hashtable blocksOut)
        {
            hproc = IntPtr.Zero;
            blocksOut = null;
            uint pid = FindPid(HOST);
            if (pid == 0) { Log("ABORT: " + HOST + " not running"); return 3; }
            uint msize;
            uint mbase = FindModule(pid, DLL, out msize, false);
            Log(string.Format("{0} pid {1:X8}; {2} base {3:X8} size {4:X}", HOST, pid, DLL, mbase, msize));
            if (mbase == 0) { Log("ABORT: module not found"); return 3; }
            IntPtr h = OpenProcess(0, false, pid);
            if (h == IntPtr.Zero) { Log("ABORT: OpenProcess failed"); return 3; }
            bool keep = false;
            try
            {
                byte[] code = Read(h, mbase + CHECK_RVA, CHECK.Length);
                for (int i = 0; i < CHECK.Length; i++)
                    if (code[i] != CHECK[i]) { Log("ABORT: code at show_buffer differs from the analysed build: " + Hex(code)); return 4; }
                Log("vpss struct " + Hex(Read(h, mbase + STRUCT_RVA, 0x28)));

                // 1. pointers in .data whose target has a valid header
                System.Collections.Hashtable blocks = new System.Collections.Hashtable();
                byte[] chunk = new byte[0x10000];
                uint lo = uint.MaxValue, hi = 0;
                int unread = 0;
                for (int off = 0; off < DATA_SIZE; off += chunk.Length)
                {
                    int n = Math.Min(chunk.Length, DATA_SIZE - off);
                    if (!TryRead(h, (uint)(mbase + DATA_RVA + off), chunk, n)) { unread++; continue; }
                    for (int k = 0; k + 4 <= n; k += 4)
                    {
                        uint v = BitConverter.ToUInt32(chunk, k);
                        if (v < 0x10000 || (v & 3) != 0 || blocks.ContainsKey(v)) continue;
                        uint sz, ph;
                        if (!Header(h, v, out sz, out ph)) continue;
                        blocks[v] = new uint[] { sz, ph };
                        if (v < lo) lo = v;
                        if (v + sz > hi) hi = v + sz;
                    }
                }
                Log(string.Format("from .data: {0} blocks, range {1:X8}..{2:X8}, unreadable chunks {3}", blocks.Count, lo, hi, unread));

                // 2. scan the whole user address space of the HMI process for further headers
                int found = 0, mapped = 0;
                uint runStart = 0, runEnd = 0;
                byte[] probe = new byte[4], page = new byte[0x1000];
                int[] words = new int[chunk.Length / 4];
                for (uint a = 0x10000; a < 0x80000000u; a += (uint)chunk.Length)
                {
                    if (!TryRead(h, a, probe, 4)) continue;
                    if (a != runEnd) { if (runEnd != 0) Log(string.Format("mapped {0:X8}..{1:X8}", runStart, runEnd)); runStart = a; }
                    runEnd = a + (uint)chunk.Length;
                    mapped++;
                    bool whole = TryRead(h, a, chunk, chunk.Length);
                    for (int pg = 0; pg < chunk.Length; pg += page.Length)
                    {
                        if (!whole)
                        {
                            if (!TryRead(h, (uint)(a + pg), page, page.Length)) continue;
                            Buffer.BlockCopy(page, 0, chunk, pg, page.Length);
                        }
                    }
                    Buffer.BlockCopy(chunk, 0, words, 0, chunk.Length);
                    for (int k = 3; k < words.Length; k++)
                    {
                        if (words[k] != unchecked((int)MAGIC)) continue;
                        uint hdr = a + (uint)(k - 3) * 4, v = hdr + 0x80;
                        if ((uint)words[k - 2] != v || blocks.ContainsKey(v)) continue;
                        uint sz = (uint)words[k - 3];
                        if (sz == 0 || sz >= 0x1000000) continue;
                        blocks[v] = new uint[] { sz, (uint)words[k - 1] };
                        found++;
                    }
                }
                if (runEnd != 0) Log(string.Format("mapped {0:X8}..{1:X8}", runStart, runEnd));
                Log(string.Format("full scan: {0} mapped 64 KB chunks, {1} more blocks", mapped, found));
                if (blocks.Count == 0) { Log("ABORT: no shared blocks found"); return 6; }

                hproc = h;
                blocksOut = blocks;
                keep = true;
                return 0;
            }
            finally { if (!keep) CloseHandle(h); }
        }

        /// <summary>Virtual addresses of the 400x240 RGB565 surfaces (192000-byte blocks), ascending.</summary>
        public static uint[] Surfaces(System.Collections.Hashtable blocks)
        {
            System.Collections.ArrayList l = new System.Collections.ArrayList();
            foreach (uint v in blocks.Keys) if (((uint[])blocks[v])[0] == 192000) l.Add(v);
            uint[] r = (uint[])l.ToArray(typeof(uint));
            Array.Sort(r);
            return r;
        }

        public static void Close(IntPtr h) { CloseHandle(h); }

        // Surface addresses seen on every boot (12.00.24.01 + LIVE 5.18.2). The sixth, the background, was elsewhere on 2026-12-26.
        static readonly uint[] KNOWN = { 0x004F11C0, 0x00538900, 0x00580040, 0x005C7780, 0x0060EEC0 };

        /// <summary>Fast path: validate the known surfaces by their 16-byte headers only (no scan). Null if one of the five differs.</summary>
        public static uint[] KnownSurfaces(out IntPtr hproc)
        {
            hproc = IntPtr.Zero;
            uint pid = FindPid(HOST);
            if (pid == 0) { Log("fast path: " + HOST + " not running"); return null; }
            IntPtr h = OpenProcess(0, false, pid);
            if (h == IntPtr.Zero) return null;
            foreach (uint v in KNOWN)
            {
                uint sz, ph;
                if (!Header(h, v, out sz, out ph) || sz != 192000)
                {
                    Log(string.Format("fast path: no surface header at {0:X8}", v));
                    CloseHandle(h);
                    return null;
                }
            }
            hproc = h;
            return KNOWN;
        }

        static int Grab(string dir)
        {
            IntPtr h;
            System.Collections.Hashtable blocks;
            int frc = FindBlocks(out h, out blocks);
            if (frc != 0) return frc;
            try
            {
                // 3. list and dump
                uint[] keys = new uint[blocks.Count];
                blocks.Keys.CopyTo(keys, 0);
                Array.Sort(keys);
                int dumped = 0;
                using (StreamWriter bw = new StreamWriter(Path.Combine(dir, "FB_BLOCKS.TXT"), false))
                    foreach (uint v in keys)
                    {
                        uint[] e = (uint[])blocks[v];
                        bool dump = e[0] >= MIN_DUMP && e[0] <= MAX_DUMP && dumped < MAX_BLOCKS;
                        bw.WriteLine(string.Format("virt={0:X8} size={1} phys={2:X8}{3}", v, e[0], e[1], dump ? " dumped" : ""));
                        if (!dump) continue;
                        byte[] px = Read(h, v, (int)e[0]);
                        using (FileStream fs = new FileStream(Path.Combine(dir, string.Format("BLK_{0:X8}_{1}.RAW", v, e[0])), FileMode.Create))
                            fs.Write(px, 0, px.Length);
                        dumped++;
                    }
                Log(string.Format("{0} blocks listed, {1} dumped", keys.Length, dumped));
                return 0;
            }
            finally { CloseHandle(h); }
        }

        static string Hex(byte[] b)
        {
            StringBuilder s = new StringBuilder();
            foreach (byte x in b) s.Append(x.ToString("x2"));
            return s.ToString();
        }
    }
}
