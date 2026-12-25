"""Off-car rehearsal of src/ActProbe/Act.cs, the first commands to the unit (docs/57 R2), against the fakes of test_svc_probe.py."""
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
import vp2lock  # noqa: E402
import vp2shot  # noqa: E402

FAKE = ROOT / "src" / "SvcProbe" / "fake"
HAVE_MONO = shutil.which("mono") and shutil.which("mcs")
READS = {"getAudioCoreInterface", "get_CurrentEntertainmentAudioSource", "createInstance", "GetDeckStatus", "GetTimeInformation", "GetTimePosition"}
COMMANDS = {"SetDeckStatus", "SetTrackPosition", "SetEntertainmentSource"}
SENT = {"pause": "Media.SetDeckStatus(PAUSE)", "play": "Media.SetDeckStatus(PLAY)", "next": "Media.SetTrackPosition(NEXT,1)",
        "previous": "Media.SetTrackPosition(PREVIOUS,1)", "bluetooth": "Audio.SetEntertainmentSource(ENTERTAINMENT_BT)"}


@unittest.skipUnless(HAVE_MONO, "mono/mcs not installed")
class ActAgainstFakes(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.tmp = Path(tempfile.mkdtemp(prefix="actfake-"))
        win = f"-r:{cls.tmp / 'FakeWin.dll'}"
        dll = lambda n: f"-out:{cls.tmp / n}"  # noqa: E731
        refs = [f"-r:{cls.tmp / f'Continental.{n}.dll'}" for n in ("Media", "Audio")]
        for args in ([dll("FakeWin.dll"), str(FAKE / "FakeWin.cs")], [win, dll("Continental.Media.dll"), str(FAKE / "FakeMedia.cs")],
                     [win, "-define:FAKE_AUDIO", dll("Continental.Audio.dll"), str(FAKE / "FakeAudioBroadcast.cs")]):
            subprocess.run(["mcs", "-target:library"] + args, check=True, capture_output=True)
        subprocess.run(["mcs", "-define:FAKE_WIN", dll("Act.exe"), win] + refs + [str(vp2shot.ACT_SRC), str(vp2shot.WATCHDOG)], check=True, capture_output=True)

    @classmethod
    def tearDownClass(cls):
        shutil.rmtree(cls.tmp, ignore_errors=True)

    def act(self, *steps, **env):
        out = Path(tempfile.mkdtemp(dir=self.tmp))
        (out / "ACT.TXT").write_text("\r\n".join(steps) + "\r\n")
        calls = out / "calls.txt"
        e = dict(os.environ, FAKE_CALLS=str(calls), FAKE_SOURCE="ENTERTAINMENT_BT")
        e.update(env)
        r = subprocess.run(["mono", str(self.tmp / "Act.exe"), str(out), "@ACT.TXT"], env=e, timeout=60, capture_output=True, text=True)
        self.assertEqual(vp2lock.problems(out) == [], "FAKE_UPTIME_MS" not in env)
        made = calls.read_text().split() if calls.exists() else []
        return r.returncode, (out / "ACT_LOG.TXT").read_text(), [c for c in made if "Set" in c]

    def test_each_command_sends_exactly_its_call(self):
        for name, call in SENT.items():
            rc, log, sent = self.act("state", name, "watch:1")
            self.assertEqual((rc, sent), (0, [call]), log)
            self.assertIn(f"> {name}", log)
            self.assertIn("end fails=0", log)

    def test_player_commands_need_bluetooth_as_the_source(self):
        for name in ("pause", "play", "next", "previous"):
            rc, log, sent = self.act(name, FAKE_SOURCE="ENTERTAINMENT_TUNER_FM")
            self.assertEqual((rc, sent), (1, []), log)
        self.assertEqual(self.act("bluetooth", FAKE_SOURCE="ENTERTAINMENT_TUNER_FM")[2], [SENT["bluetooth"]])

    def test_nothing_is_called_on_a_booting_unit(self):
        rc, log, sent = self.act("pause", FAKE_UPTIME_MS="30000")
        self.assertEqual((rc, sent), (3, []), log)


class StepList(unittest.TestCase):
    def refused(self, proven, *steps):
        old, vp2shot.ACT_PROVEN = vp2shot.ACT_PROVEN, set(proven)
        try:
            vp2shot.check_act(steps)
            return False
        except SystemExit:
            return True
        finally:
            vp2shot.ACT_PROVEN = old

    def test_one_new_command_per_run_and_last(self):
        self.assertFalse(self.refused([], "state", "pause", "watch:5"))
        self.assertTrue(self.refused([], "pause", "wait:1000", "play"))
        self.assertFalse(self.refused(["pause"], "pause", "wait:1000", "play", "watch:5"))
        self.assertTrue(self.refused(["pause"], "play", "pause"))
        self.assertTrue(self.refused([], "stop"))
        self.assertTrue(self.refused([], "wait"))


@unittest.skipUnless(shutil.which("monodis") and shutil.which("mcs") and all(r.exists() for r in vp2shot.SVC_REFS), "monodis or the reference assemblies missing")
class ActIl(unittest.TestCase):
    def test_il_calls_only_proven_reads_and_the_three_commands(self):
        import build_media_app
        with tempfile.TemporaryDirectory() as tmp:
            exe = Path(tmp) / "Act.exe"
            vp2shot.build_exe(exe, vp2shot.ACT_SRC, vp2shot.SVC_REFS)
            for ref in vp2shot.SVC_REFS:
                name = re.search(r"CONTINENTAL\.(\w+)_V", ref.name).group(1).capitalize()
                shutil.copy(ref, Path(tmp) / f"Continental.{name}.dll")
            il = build_media_app.disassemble(exe)
        called = set(re.findall(r"(?:call|callvirt|newobj|ldftn) +.*\[Continental\.\w+\]Continental\.[\w./]+::([A-Za-z_.']+)\(", il))
        self.assertEqual(called, READS | COMMANDS)


if __name__ == "__main__":
    unittest.main()
