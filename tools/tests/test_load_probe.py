"""Drive step load:MS (src/Drive/Load.cs): the arithmetic on Mono, the allowed system calls, and that it compiles for the unit."""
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
        self.assertGreaterEqual(vp2shot.least_wait(["listen:audio:20", "evmeta:3:30", "watch:40"], 60), 90 + 30)


@unittest.skipUnless(shutil.which("mcs") and shutil.which("mono"), "mono/mcs not installed")
class LoadProbe(unittest.TestCase):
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
