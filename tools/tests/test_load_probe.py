"""Drive steps that measure (src/Drive/Load.cs, React.cs): the arithmetic on Mono, the allowed system calls, and that they compile for the unit."""
import os
import re
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))
import vp2shot  # noqa: E402

SRC = ROOT / "src" / "Drive" / "Load.cs"
DRIVER = r"""
using System; using System.Collections; using Vp2Load;
static class T {
    static Sample S(uint id, uint owner, long ms) {
        byte[] te = new byte[36];
        BitConverter.GetBytes(36).CopyTo(te, 0); BitConverter.GetBytes(id).CopyTo(te, 8);
        BitConverter.GetBytes(owner).CopyTo(te, 12); BitConverter.GetBytes(251).CopyTo(te, 16);
        Sample s = Report.Parse(te); s.Ticks = ms < 0 ? -1 : ms * 10000; return s;
    }
    static void Main() {
        Hashtable n = new Hashtable(); n[(uint)1] = "NK.EXE"; n[(uint)2] = "hmi.exe";
        Report.Write(new Sample[] { S(10, 1, 100), S(11, 1, 5000), S(20, 2, 70), S(21, 2, 9000), S(12, 1, -1) },
                     new Sample[] { S(10, 1, 600), S(11, 1, 5000), S(20, 2, 2070), S(21, 2, 10), S(12, 1, 7), S(30, 3, 40) },
                     n, 10000, 7250, delegate(string s) { Console.WriteLine(s); });
        Report.Write(new Sample[0], new Sample[0], n, 0, 0, delegate(string s) { Console.WriteLine(s); });
    }
}
"""


class Waiting(unittest.TestCase):
    def test_the_stick_stays_until_the_steps_are_done(self):
        """2026-12-25: a 75 s list was pulled after the default 60 s, with Drive.exe still running."""
        steps = ("wait:6000 key:0A wait:3500 touch:265,185 wait:9000 shot load:10000 key:06 wait:5000 shot load:10000 key:0A wait:3500 "
                 "touch:130,185 load:12000 shot load:10000").split()
        self.assertGreaterEqual(vp2shot.least_wait(steps, 60), 69 + 30)
        self.assertEqual(vp2shot.least_wait(["shot"], 60), 60)
        self.assertEqual(vp2shot.least_wait(["shot"], 400), 400)
        self.assertGreaterEqual(vp2shot.least_wait(["react:06"] * 10, 60), 90 + 30)
        self.assertGreaterEqual(vp2shot.least_wait(["listen:audio:20", "evmeta:3:30", "watch:40"], 60), 90 + 30)


@unittest.skipUnless(shutil.which("mcs") and shutil.which("mono"), "mono/mcs not installed")
class LoadProbe(unittest.TestCase):
    @unittest.skipUnless(shutil.which("gcc") and vp2shot.MSCORLIB.exists(), "gcc or references missing")
    def test_the_boot_step(self):
        """The program of the stick itself, the unit's coredll replaced: `boot` ends the list at any other time than a start, and nothing but the clock is asked."""
        with tempfile.TemporaryDirectory() as tmp:
            t = Path(tmp)
            (t / "c.c").write_text("#include <stdlib.h>\nint GetTickCount(void) { return atoi(getenv(\"UP\")); }\n")
            subprocess.run(["gcc", "-shared", "-fPIC", "-o", str(t / "libcore.so"), str(t / "c.c")], check=True, capture_output=True)
            vp2shot.build_exe(t / "Drive.exe", vp2shot.DRIVE_SRCS)
            (t / "Drive.exe.config").write_text(f'<configuration><dllmap dll="coredll.dll" target="{t / "libcore.so"}"/></configuration>')

            def run(up, *steps):
                log = t / "DRIVE_LOG.TXT"
                log.unlink(missing_ok=True)
                rc = subprocess.run(["mono", str(t / "Drive.exe"), str(t), *steps], env={**os.environ, "UP": str(up)}, capture_output=True, text=True, timeout=60).returncode
                return rc, [line.split(" ", 2)[2] for line in log.read_text().splitlines()][1:]

            self.assertEqual(run(4000000, "boot", "wait:40000", "poweron"), (0, ["boot: up for 4000 s, not a start of the unit; the rest is left", "end rc=0"]))
            rc, said = run(12000, "boot", "wait:10", "poweron")
            self.assertEqual(said[0], "boot continuation after restart: uptime 12 s, running steps 2..3")
            self.assertEqual((rc, len(said)), (1, 3), "it went on to the screen, which this stand-in has not got")
            self.assertEqual(run(12000, "wait:10", "poweron")[0], 7)
            self.assertEqual(run(12000, "wait:99999", "restart", "wait:10"), (0, ["boot continuation after restart: uptime 12 s, running steps 3..3", "end rc=0"]))

    def test_shares(self):
        with tempfile.TemporaryDirectory() as tmp:
            t = Path(tmp)
            (t / "T.cs").write_text(DRIVER)
            subprocess.run(["mcs", "-langversion:ISO-2", "-main:T", f"-out:{t / 'T.exe'}", str(t / "T.cs"), str(SRC)], check=True, capture_output=True)
            out = subprocess.run(["mono", str(t / "T.exe")], capture_output=True, text=True, check=True).stdout.splitlines()
        self.assertEqual(out[0], "load: 10000 ms, threads  25.5 %, idle  72.5 %, 6 threads, 1 new, 1 not readable")
        self.assertEqual(out[1:4], ["load: process  20.1 %  hmi.exe (2 threads)", "load: process   5.0 %  NK.EXE (3 threads)", "load: process   0.4 %  00000003 (1 threads)"])
        self.assertEqual(out[4], "load: thread   20.0 %  prio 251  00000014  hmi.exe")
        self.assertIn("load: 0 ms", out[-1], "no division by zero")

    STARTS = r"""
using System; using System.Collections; using Vp2Load;
static class T {
    static Sample S(uint id, uint owner, double at, long ms) {
        Sample s = new Sample(); s.Id = id; s.Owner = owner; s.Priority = 251; s.Ticks = ms < 0 ? -1 : ms * 10000;
        s.Created = at < 0 ? 0 : new DateTime(2014, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(at).ToFileTimeUtc(); return s;
    }
    static void Main() {
        Hashtable n = new Hashtable(); n[(uint)1] = "NK.EXE"; n[(uint)2] = "cvtoDAM.exe"; n[(uint)3] = "VP2Media.exe";
        Report.Starts(new Sample[] { S(31, 3, 31.4, 6000), S(21, 2, 11.2, 40), S(10, 1, 0.5, 900), S(22, 2, 31.3, 5), S(11, 1, -1, -1) }, n,
            new DateTime(2026, 12, 26, 14, 0, 0, DateTimeKind.Utc), 90000, delegate(string s) { Console.WriteLine(s); }, delegate(string s) { Console.WriteLine("list " + s); });
    }
}
"""

    def run_mono(self, driver, *sources):
        with tempfile.TemporaryDirectory() as tmp:
            t = Path(tmp)
            (t / "T.cs").write_text(driver)
            subprocess.run(["mcs", "-main:T", f"-out:{t / 'T.exe'}", str(t / "T.cs"), *map(str, sources)], check=True, capture_output=True)
            return subprocess.run(["mono", str(t / "T.exe")], capture_output=True, text=True, check=True).stdout.splitlines()

    def test_threads_in_the_order_they_were_made(self):
        """docs/64 E1: a gap of 20.0 s between the app manager and the first app would show here."""
        out = self.run_mono(self.STARTS, SRC)
        self.assertEqual([l for l in out if l.startswith("threads:")], [
            "threads: now 261226 14:00:00.000, on for 90000 ms, 5 threads",
            "threads: ? NK.EXE: 2 threads, the last 140101 00:00:00.500, used 900 ms",
            "threads: 140101 00:00:11.200 cvtoDAM.exe: 2 threads, the last 140101 00:00:31.300, used 45 ms",
            "threads: 140101 00:00:31.400 VP2Media.exe: 1 threads, the last 140101 00:00:31.400, used 6000 ms"])
        self.assertEqual(out[1], "list ? 0000000B prio 251 used ? ms NK.EXE")
        self.assertEqual(len([l for l in out if l.startswith("list ")]), 5)

    REACT = r"""
using System; using Vp2React;
static class T {
    static int[] L(params int[] changed) { int[] l = new int[120]; foreach (int c in changed) l[c]++; return l; }
    static int[] Screen(int look) { int[] l = new int[120]; for (int i = 30; i < 50; i++) l[i] = look; return l; }
    static void Main() {
        Timeline t = new Timeline(30);
        t.Add(-1, L(), 0); t.Add(-1, L(3), 0);                                   // a clock before the press
        t.Add(10, L(3), 9); t.Add(180, L(3, 4), 12); t.Add(400, Screen(1), 11); t.Add(620, Screen(2), 9);
        Console.WriteLine(t.Done(700) + " " + t.Done(1550) + " " + t.Done(1620));
        int[] tick = Screen(2); tick[90] = 7;
        t.Add(1000, tick, 8);
        Console.WriteLine(t.Done(1620) + " " + t.Done(2000));
        t.Write("05", 2000, delegate(string s) { Console.WriteLine(s); });
        t = new Timeline(30);
        for (int i = 0; i < 200; i++) t.Add(i * 40, L(), 5);
        Console.WriteLine(t.Done(7960) + " " + t.Done(8000));
        t.Write("0A", 8000, delegate(string s) { Console.WriteLine(s); });
        Console.WriteLine(Timeline.Hash(new int[] { 1, 2 }) != Timeline.Hash(new int[] { 2, 1 }));
        foreach (string a in new string[] { "06", "130,185", "03", "3", "22" })
            try { byte[][] m = Vp2Drive.Drive.Pair(a); Console.WriteLine(a + " " + BitConverter.ToString(m[0]).Replace("-", "") + " " + BitConverter.ToString(m[1]).Replace("-", "")); }
            catch (ArgumentException) { Console.WriteLine(a + " refused"); }
    }
}
"""

    def test_react_tells_a_new_screen_from_a_clock(self):
        out = self.run_mono(self.REACT, *vp2shot.DRIVE_SRCS, vp2shot.WATCHDOG)
        self.assertEqual(out[0], "False False True", "quiet for a second, and never before 1.5 s")
        self.assertEqual(out[1], "False True")
        self.assertEqual(out[2], "react 05: first change 180 ms, screen 620 ms, last change 1000 ms; 4 changes, 5 looks, every 400 ms, longest 12 ms; before the press 1 changes in 500 ms")
        self.assertEqual(out[3], "react 05: ms:lines 180:1 400:20 620:20 1000:1")
        self.assertEqual(out[4], "False True", "a key that does nothing ends after 8 s")
        self.assertIn("react 0A: first change none, screen none", out[5])
        self.assertEqual(out[6], "True")
        self.assertEqual(out[7], "06 0001FF060000000000000000 0000FF060000000000000000")
        self.assertEqual(out[8], "130,185 52008200B900000000000000 12008200B900000000000000")
        self.assertEqual(out[9:], ["03 refused", "3 refused", "22 refused"], "never ON/OFF, no key that is not on the front")

    def test_react_and_files_only_read(self):
        src = (ROOT / "src" / "Drive" / "React.cs").read_text()
        self.assertNotIn("DllImport", src)
        self.assertEqual(re.findall(r"FileMode\.\w+, FileAccess\.\w+", src), ["FileMode.Open, FileAccess.Read"])
        self.assertFalse(re.search(r"File\.(Delete|Move|Copy|Write|Create)|StreamWriter|Directory\.", src))

    @unittest.skipUnless(vp2shot.MSCORLIB.exists(), "reference assemblies missing")
    def test_the_bench_app_calls_no_new_factory_member(self):
        import build_media_app
        with tempfile.TemporaryDirectory() as tmp:
            calls = [build_media_app.factory_calls(build_media_app.compile_exe(Path(tmp) / f"{n}.exe", s))[1] for n, s in (("app", []), ("bench", [build_media_app.BENCH]))]
        self.assertTrue(calls[0])
        self.assertEqual(calls[0], calls[1])

    def test_only_reads(self):
        calls = set(re.findall(r"static extern \w+ (\w+)\(", SRC.read_text()))
        self.assertEqual(calls, {"CreateToolhelp32Snapshot", "CloseToolhelp32Snapshot", "Process32First", "Process32Next", "Thread32First", "Thread32Next",
                                 "OpenThread", "GetThreadTimes", "CloseHandle", "GetIdleTime", "GetTickCount", "GlobalMemoryStatus"})

    @unittest.skipUnless(vp2shot.MSCORLIB.exists(), "reference assemblies missing")
    def test_drive_compiles_for_the_unit(self):
        with tempfile.TemporaryDirectory() as tmp:
            vp2shot.build_exe(Path(tmp) / "Drive.exe", vp2shot.DRIVE_SRCS)
            self.assertTrue((Path(tmp) / "Drive.exe").exists())


if __name__ == "__main__":
    unittest.main()
