"""Off-car rehearsal of src/CarProbe/Car.cs, the read-only probe of the car's signals (docs/65 D1), against a stand-in for
Continental.VehicleBus, and the proof that the compiled program holds no call that sends to the car."""
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
import time
import unittest
from pathlib import Path
from unittest import mock

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))
import build_media_app  # noqa: E402
import car_signals  # noqa: E402
import vp2lock  # noqa: E402
import vp2shot  # noqa: E402

FAKE = ROOT / "src" / "CarProbe" / "fake" / "FakeVehicleBus.cs"
HAVE_MONO = shutil.which("mono") and shutil.which("mcs")
READS = {"'.ctor'", "InitCanNetwork", "GetActualCANNetworkID", "GetDirectCanSigValueBySigId"}


@unittest.skipUnless(HAVE_MONO, "mono/mcs not installed")
class CarAgainstFake(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.tmp = Path(tempfile.mkdtemp(prefix="carfake-"))
        lib = cls.tmp / "Continental.VehicleBus.dll"
        subprocess.run(["mcs", "-unsafe", "-target:library", f"-out:{lib}", str(FAKE)], check=True, capture_output=True)
        subprocess.run(["mcs", "-define:FAKE_WIN", f"-out:{cls.tmp / 'Car.exe'}", f"-r:{lib}", str(vp2shot.CAR_SRC), str(vp2shot.WATCHDOG)],
                       check=True, capture_output=True)

    @classmethod
    def tearDownClass(cls):
        shutil.rmtree(cls.tmp, ignore_errors=True)

    def car(self, *steps, locks=False, **env):
        out = Path(tempfile.mkdtemp(dir=self.tmp))
        (out / "CAR.TXT").write_text("\r\n".join(steps) + "\r\n")
        calls = out / "calls.txt"
        r = subprocess.run(["mono", str(self.tmp / "Car.exe"), str(out), "@CAR.TXT"], env=dict(os.environ, FAKE_CALLS=str(calls), **env),
                           timeout=60, capture_output=True, text=True)
        self.assertEqual(vp2lock.problems(out) != [], locks)
        made = calls.read_text().splitlines() if calls.exists() else []
        self.assertEqual([c for c in made if c.startswith("SENT")], [])
        return r.returncode, (out / "CAR_LOG.TXT").read_text(), made, out

    def test_net_alone_reads_no_signal(self):
        rc, log, calls, _ = self.car("net")
        self.assertEqual((rc, calls), (0, ["InitCanNetwork", "GetActualCANNetworkID"]))
        self.assertIn("network = NetIdFgaClassB (2)", log)
        self.assertIn("end fails=0", log)

    def test_read_gives_values_and_says_which_are_missing(self):
        rc, log, calls, out = self.car("net", "read:341,214", FAKE_MISSING="214")
        self.assertEqual(rc, 0, "a signal the car does not send is a result, not a failure")
        self.assertEqual(calls[2:], ["Read 341", "Read 214"])
        self.assertEqual(car_signals.values(log), {341: 3410, 214: None})
        self.assertIn("341 VehicleSpeed               3410 = 216.637 km/h", car_signals.report(out)[0])
        self.assertTrue(car_signals.report(out)[1].endswith("none"))

    def test_every_call_is_announced_before_it_runs(self):
        rc, log, _, _ = self.car("net", "read:341,271", locks=True, FAKE_DIE="271")
        self.assertEqual(rc, 5)
        self.assertTrue(log.rstrip().endswith("> signal 271"), log)

    def test_nothing_is_read_on_another_network_or_without_net(self):
        for steps, env in ((("net", "read:341", "rec:1:100:341"), {"FAKE_NETWORK": "4"}), (("read:341",), {})):
            rc, log, calls, _ = self.car(*steps, **env)
            self.assertEqual(rc, 1)
            self.assertFalse([c for c in calls if c.startswith("Read")], log)
            self.assertIn("nothing read", log)

    def test_only_receive_signals_are_accepted(self):
        for bad in ("370", "20000", "-1", "x"):
            rc, log, calls, _ = self.car("net", "read:341," + bad)
            self.assertEqual(rc, 1, bad)
            self.assertFalse([c for c in calls if c.startswith("Read")], "a list with a wrong number is not started")

    def test_a_recording_is_written_and_read_back(self):
        rc, log, _, out = self.car("net", "rec:3:100:341,280,271", FAKE_MISSING="280")
        self.assertEqual(rc, 0, log)
        rec = car_signals.recording((out / "CAR_REC.TXT").read_text())
        self.assertEqual(list(rec), [341, 280, 271])
        self.assertGreaterEqual(len(rec[341]), 24)
        self.assertLessEqual(len(rec[341]), 31)
        self.assertTrue(all(3410 <= v <= 3414 for _, v in rec[341]))
        self.assertTrue(all(v is None for _, v in rec[280]))
        lines = car_signals.report(out)
        self.assertIn("changes/s", lines[0])
        self.assertTrue(lines[1].endswith("none"))

    def test_the_full_scan_runs(self):
        everything = ",".join(map(str, car_signals.catalogue()))
        rc, log, calls, out = self.car("net", "read:" + everything, "rec:2:500:" + everything)
        self.assertEqual(rc, 0, log[-300:])
        self.assertEqual(len(car_signals.values(log)), 358)
        rec = car_signals.recording((out / "CAR_REC.TXT").read_text())
        self.assertEqual(len(rec), 358)
        self.assertGreaterEqual(len(rec[369]), 3)

    def test_wrong_recordings_are_refused(self):
        for bad in ("rec:0:100:341", "rec:5401:100:341", "rec:1:10:341", "rec:1:100"):
            rc, log, calls, out = self.car("net", bad)
            self.assertEqual(rc, 1, bad)
            self.assertFalse((out / "CAR_REC.TXT").exists())

    def test_a_booting_unit_is_left_alone_and_locks(self):
        rc, log, calls, _ = self.car("net", "read:341", locks=True, FAKE_UPTIME_MS="20000")
        self.assertEqual((rc, calls), (3, []))


class Tools(unittest.TestCase):
    def test_a_line_cut_off_by_a_power_loss_is_left_out(self):
        rec = car_signals.recording("ms 341 271\r\n0 16 25\r\n100 32 -\r\n200 4")
        self.assertEqual(rec, {341: [(0, 16), (100, 32)], 271: [(0, 25), (100, None)]})

    def test_the_full_scan_is_accepted_and_every_signal_is_in_the_document(self):
        names = car_signals.catalogue()
        self.assertEqual((len(names), max(names)), (358, 369), "receive signals only, as Car.cs accepts")
        for n, s in car_signals.SIGNALS.items():
            self.assertEqual(names[n], s[0])
        everything = ",".join(map(str, names))
        vp2shot.check_car(["net", f"read:{everything}", f"rec:300:500:{everything}"])
        doc = car_signals.DOC.read_text()
        for n, name in names.items():
            self.assertIn(f"| {n} | `{name}` |", doc)

    def test_the_document_shows_ranges_and_keeps_mileage_out(self):
        with tempfile.TemporaryDirectory() as t:
            (Path(t) / "CAR_REC.TXT").write_text("ms 341 311 130\r\n0 16 81234 0\r\n500 48 81235 0\r\n")
            lines = car_signals.table([("run", t)]).splitlines()
        row = lambda n: next(l for l in lines if l.startswith(f"| {n} |"))
        self.assertIn("| **16–48** |", row(341))
        self.assertIn("| 0 |", row(130))
        self.assertIn("| withheld |", row(311))
        self.assertNotIn("8123", "".join(lines))

    def test_changes_come_in_order_of_time_and_busy_signals_are_only_counted(self):
        with tempfile.TemporaryDirectory() as t:
            rows = "".join(f"{i * 500} {i} {int(i > 60)} {int(i > 50)}\r\n" for i in range(100))
            (Path(t) / "CAR_REC.TXT").write_text("ms 341 144 189\r\n" + rows)
            lines = car_signals.changes(t)
        self.assertEqual([" ".join(l.split()) for l in lines],
                         ["341 VehicleSpeed 99 changes, 0 .. 99", "25.5 s 189 HandBrakeSts 0 -> 1", "30.5 s 144 BrakePedalSwitchNOSts 0 -> 1"])

    def test_scaling(self):
        self.assertEqual(car_signals.shown(341, 1600), "1600 = 101.648 km/h")
        self.assertEqual(car_signals.shown(271, 25), "25 = 800 rpm")
        self.assertEqual(car_signals.shown(99, 94), "94 = 7 °C")
        self.assertEqual(car_signals.shown(143, 7), "7")

    def test_one_new_call_per_run(self):
        def refused(proven, *steps):
            old, vp2shot.CAR_PROVEN = vp2shot.CAR_PROVEN, set(proven)
            try:
                vp2shot.check_car(list(steps))
            except SystemExit:
                return True
            finally:
                vp2shot.CAR_PROVEN = old
            return False
        self.assertFalse(refused((), "wait:3000", "net"))
        self.assertTrue(refused((), "net", "read:341"))
        self.assertFalse(refused(("net",), "net", "read:341"))
        self.assertTrue(refused(("net",), "net", "read:341,271"))
        self.assertTrue(refused(("net",), "net", "rec:10:100:341"))
        self.assertTrue(refused(("net",), "net", "read:341", "read:271"))
        self.assertFalse(refused(("net", "read"), "net", "read:341,271", "rec:10:100:341,271"))
        self.assertTrue(refused(("net", "read"), "read:341"), "net comes first")
        self.assertTrue(refused(("net", "read"), "net", "send:341"))

    def test_the_stick_stays_as_long_as_a_recording(self):
        self.assertGreaterEqual(vp2shot.least_wait(["net", "rec:600:100:341"], 60), 630)

    def test_a_drive_is_left_alone_until_its_recording_is_over(self):
        calls = []
        with tempfile.TemporaryDirectory() as t, mock.patch.multiple(
                vp2shot, RESEARCH=Path(t), PENDING=Path(t) / "PENDING.json", tree=self.fake_tree,
                build_exe=lambda *a, **k: None, collect=lambda out, up: calls.append("collect") or out, car_report=lambda out: out), \
                mock.patch.object(vp2shot.subprocess, "run", lambda cmd, **k: calls.append(cmd[2])):
            steps = ["net", "rec:600:1000:341"]
            before = time.time()
            out = vp2shot.car(steps, 60, ["wait:6000"], leave=True)
            self.assertEqual(calls, ["cycle"], "attached, not pulled")
            self.assertGreaterEqual(json.loads(vp2shot.PENDING.read_text())["not_before"], before + 636)
            for refused in (lambda: vp2shot.car(steps, 60, leave=True), lambda: vp2shot.car(steps, 60), lambda: vp2shot.car_fetch(before + 600)):
                self.assertRaises(SystemExit, refused)
            self.assertEqual(calls, ["cycle"], "nothing touched the stick")
            self.assertEqual(vp2shot.car_fetch(before + 700), out)
            self.assertEqual(calls, ["cycle", "collect"])
            self.assertRaises(SystemExit, vp2shot.car_fetch)

    @staticmethod
    def fake_tree(out, *a, **k):
        (out / "AutoLaunch" / "S").mkdir(parents=True, exist_ok=True)
        (out / "AutoLaunch" / "run.cmd").write_bytes(b"@echo off\r\nECHO\r\nrun\r\n")
        return out


@unittest.skipUnless(HAVE_MONO and shutil.which("monodis") and vp2shot.CAR_REFS[0].exists(), "monodis or the reference assembly missing")
class CarIlAgainstRealLibrary(unittest.TestCase):
    def test_the_program_can_only_read(self):
        with tempfile.TemporaryDirectory() as tmp:
            exe = Path(tmp) / "Car.exe"
            vp2shot.build_exe(exe, vp2shot.CAR_SRC, vp2shot.CAR_REFS)
            for ref, name in ((vp2shot.CAR_REFS[0], "Continental.VehicleBus.dll"), (vp2shot.MSCORLIB, "mscorlib.dll")):
                shutil.copy(ref, Path(tmp) / name)
            il = build_media_app.disassemble(exe)
        called = set(re.findall(r"(?:call|callvirt|newobj|ldftn) +.*\[Continental\.\w+\]Continental\.[\w./]+::([A-Za-z_.']+)\(", il))
        self.assertEqual(called, READS)
        for word in ("SetSignalValue", "ConfirmSignalGroup", "NativeSendSignal", "RegisterSignal", "InvokeMember", "GetMethod", "Activator",
                     "CreateFile", "DeviceIoControl", "DCAN1", "VAC1"):
            self.assertNotIn(word, il)
        self.assertEqual(re.findall(r'pinvokeimpl \("([^"]+)" as "([^"]+)"', il), [("coredll.dll", "TerminateProcess")], "the watchdog's only")


if __name__ == "__main__":
    unittest.main()
