"""Rehearsal of src/AppReg (docs/61 §4): install, update and remove VP2Media in a registry like the unit's (A1, 2026-12-25), with faults and
sudden deaths in between. Whatever happens, UConnectApp stays as it was and readable by AppManager's own way of reading."""
import re
import shutil
import sys
import tempfile
import unittest
from unittest import mock
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))
import fake_registry  # noqa: E402
import vp2app  # noqa: E402
import vp2lock  # noqa: E402
import vp2shot  # noqa: E402
from fake_registry import LIVE, MANIFEST  # noqa: E402



@unittest.skipUnless(shutil.which("mcs") and shutil.which("mono"), "mono/mcs not installed")
class AppReg(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.bin = Path(tempfile.mkdtemp(prefix="appreg-"))
        fake_registry.compile_exe(cls.bin / "AppReg.exe")

    @classmethod
    def tearDownClass(cls):
        shutil.rmtree(cls.bin, ignore_errors=True)

    def setUp(self):
        self.t = Path(tempfile.mkdtemp(dir=self.bin))
        self.unit = fake_registry.FakeUnit(self.t)
        self.hklm, self.apps, self.key, self.values, self.subkeys = self.unit.hklm, self.unit.apps, self.unit.key, self.unit.values, self.unit.subkeys
        self.saved = (self.apps / "AppsRegSave_2.reg").read_bytes()
        self.payload = self.t / "PAYLOAD"
        (self.payload / "ICONS").mkdir(parents=True)
        for f in ("VP2Media.exe", "VP2Media.png", "VP2Media_SC.png", "VP2Media_SCD.png", "ICONS/a_d.png", "ICONS/a_n.png"):
            (self.payload / f).write_bytes(f.encode() * 50)

    def run_reg(self, *args, **env):
        out = Path(tempfile.mkdtemp(dir=self.t))
        rc = self.unit.run(self.bin / "AppReg.exe", out, *args, **env)
        return rc, (out / "APPREG_LOG.TXT").read_text(encoding="utf-8-sig"), out

    def live_is_safe(self, where):
        """AppManager counts Applications and reads that many manifests: with more manifests than applications LIVE could be left out."""
        self.assertEqual(self.values(MANIFEST), LIVE, where)
        self.assertIn("uconnectapp", self.subkeys("Applications"), where)
        self.assertLessEqual(len(self.subkeys("Application_Manifests")), len(self.subkeys("Applications")), where)
        self.assertEqual((self.apps / "UConnectApp" / "PROG" / "UConnectApp.exe").read_bytes(), b"live", where)
        # and it would still be there after a restart from exactly here, whichever way the keys are enumerated
        for backwards in (False, True):
            for step in ("restart", "boot"):                     # an orderly shutdown, or the power just gone
                copy = Path(tempfile.mkdtemp(dir=self.bin))
                shutil.copytree(self.t / "reg", copy / "reg")
                shutil.copytree(self.apps, copy / "Applications")
                twin = object.__new__(fake_registry.FakeUnit)
                twin.home, twin.hklm, twin.apps = copy, copy / "reg" / "LocalMachine", copy / "Applications"
                self.assertEqual(getattr(twin, step)(backwards).get("uconnectapp"), LIVE, f"{where}: {step}, backwards={backwards}")

    def nothing_of_ours(self, where):
        self.assertEqual(self.subkeys("Applications"), ["uconnectapp"], where)
        self.assertEqual(self.subkeys("Application_Manifests"), ["uconnectapp"], where)
        self.assertFalse((self.apps / "VP2Media").exists(), where)
        self.assertEqual((self.apps / "AppsRegSave_2.reg").read_bytes(), self.saved, where + ": the factory's file, byte for byte")
        self.assertEqual(sorted(p.name for p in self.apps.iterdir()), ["AppsRegSave_1.reg", "AppsRegSave_2.reg", "UConnectApp"], where)

    def test_install_then_remove_leaves_the_unit_as_it_was(self):
        rc, log, out = self.run_reg("install", self.payload)
        self.assertEqual(rc, 0, log)
        self.assertTrue(log.rstrip().endswith("end rc=0"))
        self.assertEqual(vp2lock.problems(out), [])
        m = self.values("Applications/VP2Media/APP_MANIFEST")
        self.assertEqual(set(m), set(LIVE), "the same 28 values as the factory's app")
        self.assertEqual({k: type(v) for k, v in m.items()}, {k: type(v) for k, v in LIVE.items()})
        for k in ("AppSWI", "AppBIPID", "ConflictingApps"):
            self.assertEqual(len(m[k]), len(LIVE[k]), k)
        self.assertEqual(m["AppLabel"], b"\x01\x63" + "VP2 Media\0".encode("utf-16-le"))
        self.assertEqual(m["AppSCLabel"], LIVE["AppSCLabel"])
        self.assertEqual((m["AppSCPosition"], m["AutoStart"], m["RunstateOnShutdown"], m["ExtendedInit"]), (2, 0, 0, 0))
        self.assertEqual(self.subkeys("Applications/VP2Media"), ["app_manifest", "app_prog_entries", "app_user_entries"])
        self.assertEqual((self.apps / "AppsRegSave_2.reg").read_bytes(), self.saved, "installing writes no factory file")
        self.assertEqual((self.apps / "VP2Media" / "PROG" / "ICONS" / "a_n.png").read_bytes(), (self.payload / "ICONS" / "a_n.png").read_bytes())
        self.live_is_safe("installed")
        (self.apps / "VP2Media" / "PROG" / "MediaTrace.txt").write_text("the app's own log")
        (self.apps / "VP2Media" / "PROG" / "LastSong.txt").write_text("the song it opens with")
        rc, log, out = self.run_reg("remove")
        self.assertEqual(rc, 0, log)
        self.live_is_safe("removed")
        self.nothing_of_ours("removed")

    def test_a_restart_keeps_the_app_and_removal_undoes_that_too(self):
        self.assertEqual(self.run_reg("install", self.payload)[0], 0)
        ours = self.values("Applications/VP2Media/APP_MANIFEST")
        for _ in range(3):
            self.assertEqual(self.unit.restart(), {"uconnectapp": LIVE, "vp2media": ours})
        self.assertNotEqual((self.apps / "AppsRegSave_2.reg").read_bytes(), self.saved, "AppManager has saved our manifest")
        self.live_is_safe("restarted")
        for die in ("file", "undo", None):
            rc, log, out = self.run_reg("remove", **({"FAKE_DIE": die} if die else {}))
            self.live_is_safe(f"removing, died at {die}")
        self.assertEqual(rc, 0, log)
        self.nothing_of_ours("removed after restarts")
        self.assertEqual(self.unit.restart(), {"uconnectapp": LIVE})
        self.nothing_of_ours("and restarted")

    def test_removal_keeps_the_original_file_on_the_stick(self):
        self.run_reg("install", self.payload)
        self.unit.restart()
        before = (self.apps / "AppsRegSave_2.reg").read_bytes()
        rc, log, out = self.run_reg("remove")
        self.assertEqual((out / "AppsRegSave_2.reg").read_bytes(), before)
        self.assertIn("our section taken out", log)

    def test_a_half_written_work_file_does_not_block_the_removal(self):
        self.run_reg("install", self.payload)
        self.unit.restart()
        (self.apps / "VP2Media" / "AppsRegSave_2.v2m").write_bytes(self.saved[:300])     # died before the factory's file was touched
        self.live_is_safe("died while writing the work file")
        self.assertEqual(self.run_reg("remove")[0], 0)
        self.nothing_of_ours("removed")

    def test_an_unknown_saved_file_is_left_alone(self):
        self.run_reg("install", self.payload)
        self.unit.restart()
        f = self.apps / "AppsRegSave_2.reg"
        f.write_bytes(f.read_bytes()[:-20])
        rc, log, _ = self.run_reg("remove")
        self.assertEqual(rc, 2)
        self.assertIn("left alone", log)
        self.assertIn("vp2media", self.subkeys("Applications"), "nothing was removed")

    def test_what_the_first_install_left_on_the_unit_can_be_removed(self):
        """2026-12-25: the manifest went straight into Application_Manifests and was lost at the restart; key and folder stayed."""
        for k in ("", "/APP_PROG_ENTRIES", "/APP_USER_ENTRIES"):
            self.key("Applications/VP2Media" + k, {})
        (self.apps / "VP2Media" / "PROG" / "ICONS").mkdir(parents=True)
        self.live_is_safe("as it is on the unit now")
        self.assertEqual(self.run_reg("remove")[0], 0)
        self.nothing_of_ours("cleaned")
        self.assertEqual(self.run_reg("install", self.payload)[0], 0)
        self.assertIn("vp2media", self.unit.restart())

    REAL = Path.home() / "research/vp2/readback/20261225-102029-regs/AutoLaunch/T"

    @unittest.skipUnless(REAL.is_dir(), "the readback of A1 is not here")
    def test_the_fake_files_are_the_units_files(self):
        for n in (1, 2):
            self.assertEqual((self.apps / f"AppsRegSave_{n}.reg").read_bytes(), (self.REAL / f"AppsRegSave_{n}.reg").read_bytes())

    def test_a_fault_anywhere_is_undone(self):
        for where in ("copy", "between", "values"):
            rc, log, _ = self.run_reg("install", self.payload, FAKE_FAULT=where)
            self.assertEqual(rc, 1, where)
            self.live_is_safe(where)
            self.nothing_of_ours(where)

    def test_a_death_anywhere_leaves_live_readable_and_remove_cleans_up(self):
        for where in ("copy", "between", "values"):
            rc, log, out = self.run_reg("install", self.payload, FAKE_DIE=where)
            self.assertEqual(rc, 9)
            self.assertTrue(vp2lock.problems(out), "no end line: the lock must notice")
            self.live_is_safe(where)
            rc, log, _ = self.run_reg("remove")
            self.assertEqual(rc, 0, where + log)
            self.live_is_safe(where)
            self.nothing_of_ours(where)
        self.run_reg("install", self.payload)
        self.run_reg("remove", FAKE_DIE="undo")
        self.live_is_safe("died while removing")
        self.assertEqual(self.run_reg("remove")[0], 0)
        self.nothing_of_ours("second remove")

    def test_install_refuses_a_unit_it_does_not_know(self):
        def refused(why, prepare, undo):
            prepare()
            rc, log, out = self.run_reg("install", self.payload)
            self.assertEqual(rc, 2, why + log)
            self.assertIn(why, log)
            self.assertFalse((self.apps / "VP2Media" / "PROG").exists(), why)
            self.assertEqual(vp2lock.problems(out), [], "a refusal is a clean end")
            undo()
        refused("slot 2 is taken", lambda: self.key(MANIFEST, dict(LIVE, AppSCPosition=2)), lambda: self.key(MANIFEST, LIVE))
        refused("another type", lambda: self.key(MANIFEST, dict(LIVE, AppID="0")), lambda: self.key(MANIFEST, LIVE))
        refused("has 29 values", lambda: self.key(MANIFEST, dict(LIVE, New=1)), lambda: self.key(MANIFEST, LIVE))
        refused("exists", lambda: (self.apps / "VP2Media").mkdir(), lambda: (self.apps / "VP2Media").rmdir())
        extra = self.hklm / "applications" / "other"
        refused("has no manifest", lambda: self.key("Applications/Other", {}), lambda: shutil.rmtree(extra))
        self.live_is_safe("refusals")
        self.assertEqual(self.run_reg("install", self.payload)[0], 0)
        rc, log, _ = self.run_reg("install", self.payload)
        self.assertEqual(rc, 2)
        self.assertIn("already registered", log)

    def test_update_replaces_files_only(self):
        self.assertEqual(self.run_reg("update", self.payload)[0], 2, "not installed")
        self.run_reg("install", self.payload)
        self.unit.restart()
        before = self.values("Application_Manifests/VP2Media/APP_MANIFEST")
        self.assertTrue(before)
        (self.payload / "VP2Media.exe").write_bytes(b"new")
        (self.payload / "ICONS" / "a_d.png").unlink()
        (self.apps / "VP2Media" / "PROG" / "LastSong.txt").write_text("the song it opens with")
        rc, log, _ = self.run_reg("update", self.payload)
        self.assertEqual(rc, 0, log)
        self.assertEqual((self.apps / "VP2Media" / "PROG" / "LastSong.txt").read_text(), "the song it opens with", "kept")
        self.assertEqual((self.apps / "VP2Media" / "PROG" / "VP2Media.exe").read_bytes(), b"new")
        self.assertEqual({p.name for p in (self.apps / "VP2Media" / "PROG" / "ICONS").iterdir()}, {"a_n.png"}, "an image that the new version has not is removed")
        self.assertEqual(self.values("Application_Manifests/VP2Media/APP_MANIFEST"), before)

    def test_live_stays_off_at_start_up_and_back(self):
        """One digit of the factory's file and one live value; everything else, ours included, as it was."""
        self.assertEqual(self.run_reg("install", self.payload)[0], 0)
        ours = self.unit.restart()["vp2media"]
        file = self.apps / "AppsRegSave_2.reg"
        before = file.read_bytes()
        for die in ("live", None):                               # died between the file and the live value: the next run completes it
            rc, log, out = self.run_reg("live-manual", **({"FAKE_DIE": die} if die else {}))
            after = file.read_bytes()
            self.assertEqual(len(after), len(before))
            self.assertEqual([(before[i], after[i]) for i in range(len(before)) if before[i] != after[i]], [(ord("1"), ord("0"))])
        self.assertEqual(rc, 0, log)
        self.assertEqual(vp2lock.problems(out), [])
        manual = dict(LIVE, AutoStart=0)
        self.assertEqual(self.values(MANIFEST), manual)
        for backwards in (False, True, False):
            self.assertEqual(self.unit.restart(backwards), {"uconnectapp": manual, "vp2media": ours})
        self.assertEqual(self.unit.boot(), {"uconnectapp": manual, "vp2media": ours}, "the power just gone")
        self.assertEqual(self.run_reg("update", self.payload)[0], 0, "updates go on working")
        rc, log, out = self.run_reg("live-auto")
        self.assertEqual(rc, 0, log)
        self.assertEqual(file.read_bytes(), before, "back: byte for byte")
        self.assertEqual(self.unit.restart(), {"uconnectapp": LIVE, "vp2media": ours})
        self.live_is_safe("back")

    def test_live_stays_off_without_our_app(self):
        self.assertEqual(self.run_reg("live-manual")[0], 0)
        self.assertEqual(self.unit.restart(), {"uconnectapp": dict(LIVE, AutoStart=0)})
        self.assertEqual(self.run_reg("live-auto")[0], 0)
        self.nothing_of_ours("back")

    def test_live_manual_keeps_the_original_and_refuses_a_file_it_does_not_know(self):
        file = self.apps / "AppsRegSave_2.reg"
        rc, log, out = self.run_reg("live-manual")
        self.assertEqual((out / "AppsRegSave_2.reg").read_bytes(), self.saved, "the original goes to the stick first")
        text = self.saved.decode("utf-16-le")
        for broken in (text[:-20], text.replace('"AutoStart"=dword:00000001\n', ""), text.replace('"AutoStart"=dword:00000001', '"AutoStart"=dword:00000012')):
            self.key(MANIFEST, LIVE)
            file.write_bytes(broken.encode("utf-16-le"))
            rc, log, _ = self.run_reg("live-manual")
            self.assertEqual(rc, 2, log)
            self.assertEqual(file.read_bytes(), broken.encode("utf-16-le"))
            self.assertEqual(self.values(MANIFEST), LIVE)

    def test_read_writes_nothing(self):
        def state():
            return {str(p.relative_to(self.t)): p.read_bytes() for d in (self.hklm, self.apps) for p in d.rglob("*") if p.is_file()}
        before = state()
        rc, log, _ = self.run_reg("read")
        self.assertEqual(rc, 0, log)
        self.assertEqual(state(), before)
        self.assertIn("ConflictingApps = bin 320: all 00", log)
        self.assertRegex(log, r"(?i)\[Application_Manifests\\UConnectApp\\APP_MANIFEST\]")

    def test_read_brings_the_apps_own_log(self):
        self.run_reg("install", self.payload)
        (self.apps / "VP2Media" / "PROG" / "MediaTrace.txt").write_text("start VP2Media")
        (self.apps / "VP2Media" / "PROG" / "MediaTrace.txt.prev").write_text("the half before")
        (self.apps / "VP2Media" / "PROG" / "SavedTracks.txt").write_text("2026-12-28 14:22 | Mina — Se telefonando", encoding="utf-8")
        _, _, out = self.run_reg("read")
        self.assertEqual((out / "SavedTracks.txt").read_text(encoding="utf-8"), "2026-12-28 14:22 | Mina — Se telefonando")
        self.assertEqual((out / "MediaTrace.txt").read_text(), "start VP2Media")
        self.assertEqual((out / "MediaTrace.txt.prev").read_text(), "the half before")

    def test_a_booting_unit_is_left_alone(self):
        rc, log, _ = self.run_reg("install", self.payload, FAKE_UPTIME_MS="20000")
        self.assertEqual(rc, 3)
        self.nothing_of_ours("boot")


@unittest.skipUnless(shutil.which("mcs") and shutil.which("mono"), "mono/mcs not installed")
class DriveBesideMedia(unittest.TestCase):
    """VP2Drive (docs/65 D6c) goes in and out of a unit that has VP2Media, as the owner's has: neither Media nor LIVE may notice."""
    @classmethod
    def setUpClass(cls):
        cls.bin = Path(tempfile.mkdtemp(prefix="appreg2-"))
        fake_registry.compile_exe(cls.bin / "Media.exe")
        fake_registry.compile_exe(cls.bin / "Drive.exe", "VP2DRIVE")

    @classmethod
    def tearDownClass(cls):
        shutil.rmtree(cls.bin, ignore_errors=True)

    def setUp(self):
        self.t = Path(tempfile.mkdtemp(dir=self.bin))
        self.unit = fake_registry.FakeUnit(self.t)
        for app in ("Media", "Drive"):
            (self.t / app / "ICONS").mkdir(parents=True)
            for f in (f"VP2{app}.exe", f"VP2{app}.png", "ICONS/a_n.png"):
                (self.t / app / f).write_bytes((app + f).encode() * 20)
        self.assertEqual(self.reg("Media", "install", self.t / "Media")[0], 0)
        self.media = self.unit.restart()["vp2media"]
        self.before = self.files()

    def reg(self, app, *args, **env):
        out = Path(tempfile.mkdtemp(dir=self.t))
        rc = self.unit.run(self.bin / f"{app}.exe", out, *args, **env)
        return rc, (out / "APPREG_LOG.TXT").read_text(encoding="utf-8-sig"), out

    def files(self):
        return {str(p.relative_to(self.unit.apps)): p.read_bytes() for p in self.unit.apps.rglob("*") if p.is_file() and p.name != "AppsRegSave_1.reg"}

    def others_are_safe(self, where, *also):
        """Now, and after a restart from exactly here, in either order of enumeration."""
        self.assertEqual(self.unit.values("Application_Manifests/VP2Media/APP_MANIFEST"), self.media, where)
        self.assertLessEqual(len(self.unit.subkeys("Application_Manifests")), len(self.unit.subkeys("Applications")), where)
        for backwards in (False, True):
            for step in ("restart", "boot"):
                copy = Path(tempfile.mkdtemp(dir=self.bin))
                shutil.copytree(self.t / "reg", copy / "reg")
                shutil.copytree(self.unit.apps, copy / "Applications")
                twin = object.__new__(fake_registry.FakeUnit)
                twin.home, twin.hklm, twin.apps = copy, copy / "reg" / "LocalMachine", copy / "Applications"
                apps = getattr(twin, step)(backwards)
                self.assertEqual((apps.get("uconnectapp"), apps.get("vp2media")), (LIVE, self.media), f"{where}: {step}, backwards={backwards}")

    def test_in_and_out_leaves_media_and_live_byte_for_byte(self):
        rc, log, out = self.reg("Drive", "install", self.t / "Drive")
        self.assertEqual(rc, 0, log)
        self.assertEqual(vp2lock.problems(out), [])
        m = self.unit.values("Applications/VP2Drive/APP_MANIFEST")
        self.assertEqual({k: type(v) for k, v in m.items()}, {k: type(v) for k, v in LIVE.items()})
        self.assertEqual((m["AppSCPosition"], m["AppSWI"], m["CategoryID"], m["AutoStart"]), (3, b"v2d", 2, 0))
        self.assertEqual(m["AppLabel"], b"\x01\x63" + "VP2 Drive\0".encode("utf-16-le"))
        self.assertEqual({k: v for k, v in self.files().items() if not k.startswith("VP2Drive")}, self.before)
        self.others_are_safe("installed")
        self.assertEqual(self.reg("Media", "update", self.t / "Media")[0], 0, "Media can be updated before the restart too")
        self.assertEqual(self.unit.restart(), {"uconnectapp": LIVE, "vp2media": self.media, "vp2drive": m})
        self.others_are_safe("restarted")
        (self.t / "Drive" / "VP2Drive.exe").write_bytes(b"new")
        self.assertEqual(self.reg("Drive", "update", self.t / "Drive")[0], 0)
        (self.unit.apps / "VP2Drive" / "PROG" / "DriveTrace.txt").write_text("start VP2Drive")
        self.assertEqual((self.reg("Drive", "read")[2] / "DriveTrace.txt").read_text(), "start VP2Drive")
        for die in ("file", "undo", None):
            rc, log, _ = self.reg("Drive", "remove", **({"FAKE_DIE": die} if die else {}))
            self.others_are_safe(f"removing, died at {die}")
        self.assertEqual(rc, 0, log)
        self.assertEqual(self.unit.restart(), {"uconnectapp": LIVE, "vp2media": self.media})
        self.assertEqual(self.files(), self.before)

    def test_a_fault_or_a_death_while_installing_harms_nobody(self):
        for where in ("copy", "between", "values"):
            rc, log, _ = self.reg("Drive", "install", self.t / "Drive", FAKE_FAULT=where)
            self.assertEqual(rc, 1, log)
            self.others_are_safe(where)
            self.assertEqual(self.files(), self.before, where)
            self.assertEqual(self.reg("Drive", "install", self.t / "Drive", FAKE_DIE=where)[0], 9)
            self.others_are_safe("died at " + where)
            self.assertEqual(self.reg("Drive", "remove")[0], 0)
            self.assertEqual(self.files(), self.before, "cleaned after " + where)

    def test_media_can_leave_first(self):
        self.reg("Drive", "install", self.t / "Drive")
        drive = self.unit.restart()["vp2drive"]
        rc, log, _ = self.reg("Media", "remove")
        self.assertEqual(rc, 0, log)
        self.assertEqual(self.unit.restart(), {"uconnectapp": LIVE, "vp2drive": drive})

    def test_a_taken_slot_is_refused(self):
        self.unit.key(MANIFEST, dict(LIVE, AppSCPosition=3))
        rc, log, _ = self.reg("Drive", "install", self.t / "Drive")
        self.assertEqual(rc, 2)
        self.assertIn("slot 3 is taken", log)


class Tool(unittest.TestCase):
    def test_vp2drive_needs_its_own_lift_and_has_no_say_over_live(self):
        self.assertIsNone(vp2app.DRIVE_LIFT.search("*Lifted by the owner on 2026-12-26 for the app **VP2Media** only"))
        self.assertIsNotNone(vp2app.DRIVE_LIFT.search("*Lifted by the owner on 2026-12-26 for the app **VP2Drive** too"))
        self.assertFalse(vp2app.lifted("live-manual", drive=True))
        self.assertFalse(vp2app.lifted("live-auto", drive=True))

    def test_an_update_of_vp2drive_closes_it_first_and_gives_up_if_it_stays(self):
        with tempfile.TemporaryDirectory() as t:
            s = Path(t) / "AutoLaunch" / "S"
            s.mkdir(parents=True)
            for end, goes_on in (("end rc=0", True), ("end rc=3", False)):
                (s / "PROC_LOG.TXT").write_text(end)
                with mock.patch.object(vp2shot, "proc", return_value=Path(t)) as proc, mock.patch.object(vp2app, "lifted", return_value=True), \
                        mock.patch.object(vp2app, "tree", side_effect=KeyError("built")):
                    with self.assertRaises(KeyError if goes_on else SystemExit):
                        vp2app.run("update", drive=True)
                    proc.assert_called_once_with("stop-drive", 0)

    def test_only_our_own_app_is_asked_to_close_and_never_forced(self):
        src = (ROOT / "src" / "ProcTool" / "Proc.cs").read_text()
        body = src[src.index("public static bool Stop("):src.index("static int RestartLive(")]
        self.assertIn('if (exe != "VP2Drive.exe" && exe != "VP2Media.exe") throw', body)
        self.assertEqual(re.findall(r'Find\((.*?)\)', body), ["exe"])
        self.assertNotIn("TerminateProcess", body)

    @unittest.skipUnless(shutil.which("mcs") and vp2shot.MSCORLIB.exists() and vp2shot.CMD_EXE.exists(), "references missing")
    def test_the_drive_stick_carries_the_drive_app(self):
        with tempfile.TemporaryDirectory() as t:
            a = vp2app.tree("install", Path(t) / "stick", drive=True) / "AutoLaunch"
            self.assertTrue((a / "PAYLOAD" / "VP2Drive.exe").exists())
            exe = (a / "AppReg.exe").read_bytes()
            self.assertIn("DriveTrace.txt".encode("utf-16-le"), exe)
            self.assertNotIn("MediaTrace.txt".encode("utf-16-le"), exe)

    def test_writing_needs_the_owners_lift_in_docs_01(self):
        text = vp2app.RULES.read_text()
        self.assertIsNone(vp2app.LIFT.search("Lifted by the owner on [date] for the app **VP2Media**"))
        self.assertIsNotNone(vp2app.LIFT.search("*Lifted by the owner on 2026-12-26 for the app **VP2Media** only"))
        if not vp2app.EXTENDED.search(text):
            for mode in ("install", "update", "remove"):
                with self.assertRaises(SystemExit):
                    vp2app.run(mode)

    def test_the_start_of_live_needs_its_own_lift(self):
        self.assertIsNone(vp2app.LIVE_LIFT.search("*Lifted by the owner on [date] for the **start of Uconnect LIVE**"))
        self.assertIsNotNone(vp2app.LIVE_LIFT.search("*Lifted by the owner on 2026-12-26 for the **start of Uconnect LIVE** only"))
        if not vp2app.LIVE_LIFT.search(vp2app.RULES.read_text()):
            for mode in ("live-manual", "live-auto"):
                with self.assertRaises(SystemExit):
                    vp2app.run(mode)

    def test_source_never_writes_the_factorys_places(self):
        src = vp2app.SRC.read_text()
        self.assertEqual(re.findall(r"OpenSubKey\(([^;]*?), true\)", src), ['Manifests + "\\\\" + Live + "\\\\" + Manifest'], "opened for writing: once")
        self.assertEqual(src.count('k.SetValue("AutoStart"'), 1)
        self.assertNotIn("DeleteSubKeyTree", src)
        self.assertNotRegex(src, r"Delete\([^)]*, *true\)")
        self.assertEqual(len(re.findall(r"CreateSubKey\((?!s\))", src)), 2)
        self.assertNotIn("CreateSubKey(Manifests", src)
        for call in re.findall(r"CreateSubKey\((?!s\))([^;]*?)\)\)", src):
            self.assertIn('"\\\\" + App', call)

    @unittest.skipUnless(shutil.which("mcs") and vp2shot.MSCORLIB.exists() and vp2shot.CMD_EXE.exists(), "references missing")
    def test_builds_against_the_units_library(self):
        with tempfile.TemporaryDirectory() as t:
            tree = vp2app.tree("remove", Path(t) / "stick")
            self.assertIn('AppReg.exe" "\\Hard Disk\\AutoLaunch\\S" remove', (tree / "AutoLaunch" / "run.cmd").read_text())


if __name__ == "__main__":
    unittest.main()
