"""The rounds with the key on (tools/car_key_on.py), off the car: its steps are ones the unit has run, and it judges what comes back."""
import contextlib
import io
import re
import shutil
import tempfile
import unittest
from pathlib import Path
from unittest import mock
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))
import car_key_on as k  # noqa: E402
import vp2shot  # noqa: E402
import vp2stick  # noqa: E402

PICTURE = b"\x01\x02" * 96000


class KeyOn(unittest.TestCase):
    def setUp(self):
        self.t = Path(tempfile.mkdtemp())
        self.addCleanup(shutil.rmtree, self.t, True)
        self.key, self.dark, self.said = 4, False, []
        for what, name, new in ((k, "SEEN", self.t / "KEY_ON"), (vp2shot, "car", self.car), (vp2shot, "drive", self.drive)):
            p = mock.patch.object(what, name, new)
            p.start()
            self.addCleanup(p.stop)

    def folder(self, steps):
        s = Path(tempfile.mkdtemp(dir=self.t)) / "AutoLaunch" / "S"
        s.mkdir(parents=True)
        log, n = "261230 10:00:00.000 start\n", 0
        for st in steps:
            if st == "restart":
                log, n = log + "x restart: accepted\nx boot continuation after restart: uptime 12 s\n", 0
            elif st == "shot":
                for i in range(6):
                    (s / f"SHOT_{n:02d}_{i}.RAW").write_bytes(bytes(192000) if self.dark else PICTURE)
                log += f"x shot {n} saved\n"
                n += 1
        (s / "DRIVE_LOG.TXT").write_text(log + "x end rc=0\n")
        return s

    def car(self, steps, wait, first, early):
        vp2shot.check_car(steps)
        s = self.folder(first)
        (s / "CAR_LOG.TXT").write_text(f"261230 10:00:00.000 signal 199 (1 ms) = {self.key}\n")
        return s.parents[1]

    def drive(self, steps, wait, early):
        s = self.folder(steps)
        import subprocess
        subprocess.run([sys.executable, str(ROOT / "tools" / "fb2png.py"), str(s)], check=True, capture_output=True)
        return s.parents[1]

    def run_(self, name):
        with contextlib.redirect_stdout(io.StringIO()) as out:
            try:
                k.run(name)
            except SystemExit as e:
                return f"STOPPED {e}"
        return out.getvalue()

    @unittest.skipUnless(shutil.which("ffmpeg"), "ffmpeg missing")
    def test_the_three_rounds(self):
        for name in k.ROUNDS:
            said = self.run_(name)
            self.assertIn(f"'{name}' has run", said)
            self.assertTrue(Path(re.search(r"pictures: (.+)", said).group(1)).exists())

    def test_no_restart_without_having_seen_the_key_on(self):
        self.assertIn("Nothing done", self.run_("restart"))
        self.key = 1
        for name in ("health", "media"):
            self.assertIn("the key was not on", self.run_(name))
            self.assertIn("Nothing done", self.run_("restart"))
        self.key = 4
        self.run_("media")
        self.assertIn("'restart' has run", self.run_("restart"))

    def test_a_radio_that_stays_dark(self):
        self.run_("health")
        self.dark = True
        self.assertIn("does NOT come back on by itself", self.run_("restart"))

    def test_only_steps_that_the_program_knows_and_never_the_on_off_key(self):
        known = set(re.findall(r'st(?: == |\.StartsWith\()"(\w+:?)"', (ROOT / "src" / "Drive" / "Drive.cs").read_text()))
        for steps in k.ROUNDS.values():
            for s in steps:
                self.assertTrue(s in known or s.split(":")[0] + ":" in known, s)
            self.assertNotIn("poweron", steps)
            self.assertNotIn("key:03", steps)

    def test_the_stick_comes_out_when_the_script_has_ended(self):
        now, looks = [0], []
        clock = mock.Mock(time=lambda: now[0], sleep=lambda s: now.__setitem__(0, now[0] + s))
        with mock.patch.object(vp2shot, "time", clock), mock.patch.object(vp2stick, "done", lambda s: looks.append(s) or len(looks) > 4):
            vp2shot.hold(200, True)
            self.assertLess(now[0], 20)
            vp2shot.hold(200, False)
            self.assertGreaterEqual(now[0], 200)


if __name__ == "__main__":
    unittest.main()
