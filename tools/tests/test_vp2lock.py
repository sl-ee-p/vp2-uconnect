"""Tests for the stick crash lock (tools/vp2lock.py) and its use in tools/vp2stick.py (docs/58)."""
import io
import os
import sys
import tempfile
import unittest
from contextlib import redirect_stderr, redirect_stdout
from pathlib import Path
from unittest import mock

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))
import vp2lock   # noqa: E402
import vp2stick  # noqa: E402

POWERED = "Current Battery Service state:\n  AC powered: false\n  USB powered: true\n"
UNPOWERED = POWERED.replace("USB powered: true", "USB powered: false")


def readback(root, name, text):
    s = Path(root) / "AutoLaunch" / "S"
    s.mkdir(parents=True, exist_ok=True)
    (s / name).write_text(text)
    return root


class LockFile(unittest.TestCase):
    def setUp(self):
        self.dir = tempfile.TemporaryDirectory()
        self.patch = mock.patch.object(vp2lock, "LOCK", Path(self.dir.name) / "STICK_LOCK.TXT")
        self.patch.start()

    def tearDown(self):
        self.patch.stop()
        self.dir.cleanup()

    def tree(self, name, text):
        return readback(tempfile.mkdtemp(dir=self.dir.name), name, text)


class Problems(LockFile):
    def test_clean_runs_pass(self):
        for name, end in (("SVC_LOG.TXT", "end fails=1"), ("DRIVE_LOG.TXT", "end rc=0"), ("SHOT_LOG.TXT", "end rc=0")):
            t = self.tree(name, f"261225 02:33:28.381 start\n261225 02:33:29.399 {end}\n")
            self.assertEqual(vp2lock.problems(t), [], name)

    def test_the_2026_12_25_svc_log_locks(self):
        t = self.tree("SVC_LOG.TXT", "261225 02:52:40.220 start Svc (read-only) wait:25000 meta:USB_MTP_IPOD\n"
                                     "261225 02:53:05.867 playlist info after 16 ms\n")
        found = vp2lock.problems(t)
        self.assertEqual(len(found), 1)
        self.assertIn("no end line", found[0])
        self.assertIn("playlist info after 16 ms", found[0])

    def test_uptime_abort_means_the_unit_rebooted(self):
        t = self.tree("DRIVE_LOG.TXT", "140101 00:00:10.472 start x\n"
                                       "140101 00:00:10.671 ABORT: uptime 12 s < 180 s (boot re-run of the stick); nothing done\n")
        self.assertEqual(vp2lock.problems(t), ["DRIVE_LOG.TXT: the unit had just rebooted (uptime ABORT)"])

    def test_watchdog_kill_locks(self):
        t = self.tree("SVC_LOG.TXT", "start\nWATCHDOG: deadline 120 s reached, terminating self\n")
        self.assertTrue(any("watchdog" in p for p in vp2lock.problems(t)))

    def test_logs_without_an_end_line_by_design_are_ignored(self):
        self.assertEqual(vp2lock.problems(self.tree("NAV_LOG.TXT", "request 1\n")), [])

    def test_check_sets_the_lock(self):
        t = self.tree("SVC_LOG.TXT", "start\n")
        with redirect_stderr(io.StringIO()) as err:
            vp2lock.check(t)
        self.assertIn("STICK LOCK SET", err.getvalue())
        self.assertIn("no end line", vp2lock.locked())


class Stick(LockFile):
    def sh(self, battery):
        def fake(serial, script, check=True):
            if script == "dumpsys battery":
                return battery() if callable(battery) else battery
            if "lun.0/file" in script and script.startswith("cat"):
                return ""
            if script.startswith("test -s"):
                return "ok"
            if script.startswith("grep -c"):
                return "0"
            return ""
        return fake

    def test_attach_refuses_while_locked(self):
        vp2lock.lock("test reason")
        with mock.patch.object(vp2stick, "sh", self.sh(POWERED)) as sh, self.assertRaises(SystemExit) as e:
            vp2stick.attach(None)
        self.assertIn("STICK LOCK", str(e.exception.code))
        self.assertIn("test reason", str(e.exception.code))

    def test_attach_refuses_without_usb_power(self):
        calls = []
        fake = self.sh(UNPOWERED)
        with mock.patch.object(vp2stick, "sh", lambda s, sc, check=True: calls.append(sc) or fake(s, sc, check)), \
                self.assertRaises(SystemExit) as e:
            vp2stick.attach(None)
        self.assertIn("unit is off", str(e.exception.code))
        self.assertFalse(any("mass_storage.0/lun.0/file;" in c for c in calls), "nothing may be attached")

    def test_attach_goes_ahead_when_clear_and_powered(self):
        calls = []
        fake = self.sh(POWERED)
        with mock.patch.object(vp2stick, "sh", lambda s, sc, check=True: calls.append(sc) or fake(s, sc, check)):
            vp2stick.attach(None)
        self.assertTrue(any("ln -s" in c and "mass_storage.0" in c for c in calls))

    def test_unlock_needs_unbroken_power(self):
        vp2lock.lock("crash")
        seq = iter([POWERED, POWERED, UNPOWERED] + [POWERED] * 50)
        with mock.patch.object(vp2stick, "sh", self.sh(lambda: next(seq))), redirect_stdout(io.StringIO()) as out:
            self.assertFalse(vp2stick.unlock(None, 1, poll=10, sleep=lambda s: None))
        self.assertIn("lock kept", out.getvalue())
        self.assertIsNotNone(vp2lock.locked())

    def test_unlock_clears_after_the_full_watch(self):
        vp2lock.lock("crash")
        n = []
        with mock.patch.object(vp2stick, "sh", self.sh(lambda: n.append(1) or POWERED)), redirect_stdout(io.StringIO()):
            self.assertTrue(vp2stick.unlock(None, 5, poll=10, sleep=lambda s: None))
        self.assertEqual(len(n), 30, "5 min at 10 s")
        self.assertIsNone(vp2lock.locked())


if __name__ == "__main__":
    unittest.main()
