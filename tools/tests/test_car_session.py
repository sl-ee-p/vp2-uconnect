"""The session in the car (tools/car_session.py), rehearsed from end to end: its own sticks, run by a stand-in of the AutoLauncher on the stand-in unit of tools/fake_registry.py,
with a phone that is only a folder."""
import contextlib
import io
import re
import shutil
import subprocess
import sys
import tempfile
import types
import unittest
from pathlib import Path
from unittest import mock

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))
sys.path.insert(0, str(ROOT / "tools" / "s2"))
import autolaunch  # noqa: E402
import build_media_app  # noqa: E402
import car_session  # noqa: E402
import fake_registry  # noqa: E402
import make_release  # noqa: E402
import vp2lock  # noqa: E402
import vp2shot  # noqa: E402
import vp2stick  # noqa: E402


class Car:
    """Phone, radio and AutoLauncher. A minute of the session passes in no time; the launcher works when the phone is looked at."""

    def __init__(self, bin_, folder):
        self.bin, self.home = bin_, Path(folder)
        self.unit = fake_registry.FakeUnit(self.home / "unit")
        self.image, self.inside, self.time, self.turn = self.home / "image", False, 0, 0
        self.power, self.env, self.dies, self.comes_back = True, {}, None, True
        self.key_out, self.radio_on = False, True

    def sleep(self, s):
        self.time += s

    def launch(self, **env):
        """Every line of Autolaunch.txt, the EXEs replaced by their rehearsal builds. True: the unit restarts."""
        log = self.image / "AutoLaunch" / "LOG" / "FINISH_LOG.TXT"
        before = log.read_text(encoding="utf-8-sig") if log.exists() else ""
        for line in (self.image / "AutoLaunch" / "Autolaunch.txt").read_text().splitlines():
            exe, args = line.split("|")[2:]
            exe = exe.split("\\")[-1]
            if exe == self.dies:
                (self.image / "AutoLaunch" / "LOG" / "MEDIA" / "APPREG_LOG.TXT").write_text("261228 10:00:00.000 start AppReg out\n")
                return False
            if exe == "Drive.exe":
                self.drive(args, "FAKE_UPTIME_MS" in env)
                continue
            if self.key_out and not self.radio_on:
                return False                                     # off after 107 s; the installer waits until 180
            args = [str(self.image / a.replace("\\Hard Disk", "").replace("\\", "/").strip("/")) if a.startswith("\\") else a for a in re.findall(r'"([^"]*)"|(\S+)', args) for a in a if a]
            self.unit.run(self.bin / exe, *args, **self.env, **env)
        if log.exists():
            log.write_text(log.read_text(encoding="utf-8-sig").replace("restart: rehearsed", "restart: accepted"), encoding="utf-8")
        return log.exists() and log.read_text(encoding="utf-8").count("restart: accepted") > before.count("restart: accepted")

    def drive(self, args, starting):
        """What Drive.exe writes with this list; the program itself: test_load_probe.py."""
        assert args == r'"\Hard Disk\AutoLaunch\LOG\POWERON" boot wait:40000 poweron', args
        said = "boot: up for 4000 s, not a start of the unit; the rest is left"
        if starting:
            said = "poweron: screen has content; nothing pressed" if self.radio_on else "poweron: screen is black (standby) -> ON/OFF\n140101 00:00:51.051 key 03: press ok (0), release ok (0)"
            self.radio_on = True
        with open(self.image / "AutoLaunch" / "LOG" / "POWERON" / "DRIVE_LOG.TXT", "a") as f:
            f.write(f"140101 00:00:50.894 {said}\n140101 00:00:51.200 end rc=0\n")

    # ---- the phone's side (tools/vp2stick.py)

    def build(self, serial, src, label, size):
        shutil.rmtree(self.image, ignore_errors=True)
        shutil.copytree(src, self.image)

    def cycle(self, *args):
        if args[0] == "cycle":
            self.build(None, args[1], "", 0)
            self.inside, self.turn = True, 0
        else:
            self.inside = False
            shutil.copytree(self.image, args[1])
            with contextlib.redirect_stderr(io.StringIO()):
                vp2lock.check(args[1])

    def peek(self, serial, out):
        if self.inside:
            self.turn += 1
            if self.turn == 2:                                   # the first look finds nothing yet
                self.restarting = self.launch()
            elif self.turn == 4 and self.restarting and self.comes_back:
                self.unit.restart()
                self.radio_on = not self.key_out
                self.launch(FAKE_UPTIME_MS="40000")
        shutil.copytree(self.image / "AutoLaunch" / "LOG", Path(out) / "AutoLaunch" / "LOG", dirs_exist_ok=True)
        return True


@unittest.skipUnless(shutil.which("mcs") and vp2shot.MSCORLIB.exists() and (build_media_app.ICON_SRC / "app_VP2Media.png").exists(), "references or icons missing")
class Session(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.t = Path(tempfile.mkdtemp(prefix="session-"))
        cls.bin = cls.t / "bin"
        cls.bin.mkdir()
        fake_registry.compile_exe(cls.bin / "UnitMedia.exe")
        fake_registry.compile_exe(cls.bin / "UnitDrive.exe", "VP2DRIVE")
        subprocess.run(["mcs", "-define:REHEARSAL", f"-out:{cls.bin / 'Finish.exe'}", str(ROOT / "src" / "Finish" / "Finish.cs"), str(vp2shot.WATCHDOG)], check=True, capture_output=True)
        make_release.main(cls.t / "release")
        with mock.patch.object(car_session, "HOME", cls.t / "sticks"):
            car_session.prepare(cls.t / "release")

    @classmethod
    def tearDownClass(cls):
        shutil.rmtree(cls.t, ignore_errors=True)

    def setUp(self):
        t = Path(tempfile.mkdtemp(dir=self.t))
        shutil.copytree(self.t / "sticks", t / "session")
        self.car = Car(self.bin, t)
        for what, name, new in ((car_session, "HOME", t / "session"), (vp2shot, "RESEARCH", t), (vp2lock, "LOCK", t / "LOCK"), (car_session, "redmi", lambda: "redmi"), (vp2shot, "stick", self.car.cycle),
                                (vp2stick, "peek", self.car.peek), (vp2stick, "build", self.car.build), (vp2stick, "attached", lambda s: self.car.inside),
                                (vp2stick, "usb_powered", lambda s: self.car.power),
                                (car_session, "time", types.SimpleNamespace(sleep=self.car.sleep, time=lambda: self.car.time))):
            p = mock.patch.object(what, name, new)
            p.start()
            self.addCleanup(p.stop)
        env = mock.patch.dict("os.environ")
        env.start()
        self.addCleanup(env.stop)
        # the unit as it is today: both apps on it, the older DRIVE among them
        for app, exe in (("VP2Media", "UnitMedia"), ("VP2Drive", "UnitDrive")):
            old = t / "old" / app
            shutil.copytree(car_session.HOME / "own" / "AutoLaunch" / app, old)
            (old / f"{app}.exe").write_bytes(b"older")
            (t / "old" / (app + "-log")).mkdir()
            self.assertEqual(self.car.unit.run(self.bin / f"{exe}.exe", t / "old" / (app + "-log"), "install", old), 0)
        self.car.unit.restart()

    def next(self, **how):
        """What `next` prints; the text of the stop in capitals first."""
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            try:
                car_session.step_next(**how)
            except SystemExit as e:
                return f"STOPPED {e}"
        return out.getvalue()

    def on_the_unit(self, app, name):
        f = self.car.unit.apps / app / "PROG" / name
        return f.read_bytes() if f.exists() else None

    def test_the_whole_session(self):
        self.assertIn("'phone' passed (1 of 5)", self.next())
        self.assertGreaterEqual(self.car.time, 200)
        self.assertEqual(self.on_the_unit("VP2Drive", "VP2Drive.exe"), b"older", "nothing has gone to the unit")
        self.assertIn("'look' passed", self.next())
        self.assertEqual(self.on_the_unit("VP2Drive", "VP2Drive.exe"), b"older")
        said = self.next()
        self.assertIn("first run: REMOVED, REMOVED", said)
        self.assertIn("'remove' passed", said)
        self.assertEqual(self.car.unit.subkeys("Applications"), ["uconnectapp"])
        self.assertIn("'install' passed", self.next())
        self.assertEqual(self.car.unit.subkeys("Applications"), ["uconnectapp", "vp2drive", "vp2media"])
        public = self.on_the_unit("VP2Media", "ICONS/cf_sheet_n.png")
        self.assertIn("the phone can be unplugged", self.next())
        self.assertNotEqual(self.on_the_unit("VP2Media", "ICONS/cf_sheet_n.png"), public, "the owner's own MEDIA")
        self.assertIn("everything passed", self.next())

    def to(self, step):
        car_session.state({"due": step, "stopped": ""})

    def test_nobody_in_the_car(self):
        """With the key out the unit comes back in standby: the stick switches the radio on by itself."""
        self.car.key_out = True
        for step in car_session.ORDER:
            said = self.next(out=True)
            self.assertIn(f"'{step}' passed", said)
            self.assertEqual((self.car.image / "AutoLaunch" / "Drive.exe").exists(), step in ("remove", "install"))
        self.assertEqual(self.car.unit.subkeys("Applications"), ["uconnectapp", "vp2drive", "vp2media"])

    def test_the_key_out_changes_no_file_of_the_public_stick(self):
        for step in ("remove", "install"):
            made, public = car_session.key_out(step, self.car.home / step), car_session.HOME / step
            files = {str(p.relative_to(public)) for p in public.rglob("*") if p.is_file()}
            self.assertEqual({str(p.relative_to(made)) for p in made.rglob("*") if p.is_file()} - files, {"AutoLaunch/Drive.exe", "AutoLaunch/LOG/POWERON/README.TXT"})
            for f in files - {"AutoLaunch/Autolaunch.txt"}:
                self.assertEqual((made / f).read_bytes(), (public / f).read_bytes(), f)
            first, rest = (made / "AutoLaunch" / "Autolaunch.txt").read_bytes().split(b"\r\n", 1)
            self.assertEqual(rest, (public / "AutoLaunch" / "Autolaunch.txt").read_bytes())
            self.assertEqual(first.split(b"|")[0].decode(), autolaunch.digest((made / "AutoLaunch" / "Drive.exe").read_bytes()))

    def test_the_key_out_and_the_plain_stick(self):
        self.to("remove")
        self.car.key_out = True
        self.assertIn("run 2 of the stick did not end within", self.next())

    def test_the_key_was_in_after_all(self):
        self.to("remove")
        self.assertIn("did not switch the radio on: poweron: screen has content; nothing pressed", self.next(out=True))

    def test_it_stops_and_stays_stopped(self):
        self.to("remove")
        self.car.env = {"FAKE_STAYS_OPEN": "1"}
        self.assertRegex(self.next(), r"(?s)STOPPED STOP at 'remove'.*REFUSED VP2Media does not close")
        self.assertIn("understood? then: again", self.next())
        self.assertIsNotNone(self.on_the_unit("VP2Media", "VP2Media.exe"))

    def test_a_unit_that_does_not_come_back(self):
        self.to("remove")
        self.car.comes_back = False
        self.assertIn("run 2 of the stick did not end within", self.next())
        self.assertFalse(self.car.inside, "the stick is taken out")

    def test_a_program_that_dies_sets_the_crash_lock(self):
        self.to("remove")
        self.car.dies = "UnitMedia.exe"
        self.assertIn("crash lock set", self.next())
        car_session.state({"due": "remove", "stopped": ""})
        self.assertIn("STICK LOCK set", self.next())

    def test_no_power_no_step(self):
        self.car.power = False
        self.assertIn("no USB power after 0 s", self.next())

    def test_the_sticks_are_the_ones_to_publish(self):
        for step in ("install", "remove"):
            zipped = {i.filename: i.CRC for i in car_session.zipfile.ZipFile(self.t / "release" / f"vp2-usb-{step}.zip").infolist()}
            here = {str(p.relative_to(car_session.HOME / step)): car_session.zipfile.crc32(p.read_bytes()) for p in (car_session.HOME / step).rglob("*") if p.is_file()}
            self.assertEqual(here, zipped)


if __name__ == "__main__":
    unittest.main()
