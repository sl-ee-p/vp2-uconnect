"""The public USB sticks (tools/make_release.py): what is on them, and what they do to a unit like the owner's, rehearsed with the stand-in of
test_app_reg.py: first installation, the same stick again, a new version, a unit without Uconnect LIVE, runs that die, and out again."""
import re
import shutil
import subprocess
import sys
import tempfile
import unittest
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))
sys.path.insert(0, str(ROOT / "tools" / "s2"))
import autolaunch  # noqa: E402
import build_media_app  # noqa: E402
import fake_registry  # noqa: E402
import make_release  # noqa: E402
import vp2shot  # noqa: E402
from fake_registry import LIVE  # noqa: E402

APPS = {"MEDIA": "VP2Media", "DRIVE": "VP2Drive"}


@unittest.skipUnless(shutil.which("mcs") and shutil.which("mono"), "mono/mcs not installed")
class OnAUnit(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.bin = Path(tempfile.mkdtemp(prefix="release-"))
        fake_registry.compile_exe(cls.bin / "MEDIA.exe")
        fake_registry.compile_exe(cls.bin / "DRIVE.exe", "VP2DRIVE")
        subprocess.run(["mcs", "-define:REHEARSAL", f"-out:{cls.bin / 'Finish.exe'}", str(ROOT / "src" / "Finish" / "Finish.cs"), str(vp2shot.WATCHDOG)], check=True, capture_output=True)

    @classmethod
    def tearDownClass(cls):
        shutil.rmtree(cls.bin, ignore_errors=True)

    def setUp(self):
        self.t = Path(tempfile.mkdtemp(dir=self.bin))
        self.unit = fake_registry.FakeUnit(self.t)
        self.saved = (self.unit.apps / "AppsRegSave_2.reg").read_bytes()
        self.stick = self.new_stick("1")

    def new_stick(self, version):
        s = Path(tempfile.mkdtemp(dir=self.t))
        for log, app in APPS.items():
            (s / "LOG" / log).mkdir(parents=True)
            (s / app / "ICONS").mkdir(parents=True)
            for f in (f"{app}.exe", f"{app}.png", "ICONS/a.png"):
                (s / app / f).write_text(app + f + version)
        return s

    def plug_in(self, mode="setup", **env):
        """What the AutoLauncher does with the three lines. Returns the two results, the text for the user, and whether the unit restarts."""
        for log, app in APPS.items():
            self.unit.run(self.bin / f"{log}.exe", self.stick / "LOG" / log, mode, *([self.stick / app] if mode == "setup" else []), **env)
        subprocess.run(["mono", str(self.bin / "Finish.exe"), str(self.stick / "LOG"), str(self.stick)], check=False, capture_output=True, timeout=60)
        results = [(self.stick / "LOG" / log / "RESULT.TXT").read_text(encoding="utf-8-sig").strip() for log in APPS]
        said = (self.stick / "RESULT.txt").read_text(encoding="utf-8-sig")
        log = (self.stick / "LOG" / "FINISH_LOG.TXT")
        restarts = "restart: rehearsed" in log.read_text(encoding="utf-8-sig")
        log.unlink()
        return results, said, restarts

    def test_in_again_new_version_and_out(self):
        self.assertEqual(self.plug_in()[::2], (["INSTALLED"] * 2, True))
        apps = self.unit.restart()
        self.assertEqual(sorted(apps), ["uconnectapp", "vp2drive", "vp2media"])
        self.assertEqual(apps["uconnectapp"], LIVE)
        self.assertEqual([apps[a.lower()]["CategoryID"] for a in APPS.values()], [1, 2], "as they are proved on the owner's unit")
        results, said, restarts = self.plug_in()                  # the stick was left in
        self.assertEqual((results, restarts), (["SAME"] * 2, False), "no second restart, or the unit would never come to rest")
        self.stick = self.new_stick("2")
        self.assertEqual(self.plug_in()[::2], (["UPDATED"] * 2, False))
        self.assertTrue((self.unit.apps / "VP2Drive" / "PROG" / "VP2Drive.exe").read_text().endswith("2"))
        self.assertEqual(self.plug_in("out")[::2], (["REMOVED"] * 2, True))
        self.assertEqual(self.unit.restart(), {"uconnectapp": LIVE})
        self.assertEqual((self.unit.apps / "AppsRegSave_2.reg").read_bytes(), self.saved, "the factory's file, byte for byte")
        self.assertEqual(self.plug_in("out")[::2], (["ABSENT"] * 2, False))

    def test_the_saved_songs_come_along(self):
        self.assertNotIn("songs", self.plug_in()[1], "none yet")
        self.assertFalse((self.stick / "SONGS - BRANI.txt").exists())
        self.unit.restart()
        songs = "2026-12-29 04:34 | VP2 Probe — Prova Uno\r\n".encode()
        (self.unit.apps / "VP2Media" / "PROG" / "SavedTracks.txt").write_bytes(songs)
        results, said, _ = self.plug_in()
        self.assertEqual(results, ["SAME"] * 2)
        self.assertEqual((self.stick / "SONGS - BRANI.txt").read_bytes(), songs)
        self.assertIn("The songs you saved in MEDIA are on this stick: SONGS - BRANI.txt", said)
        self.assertIn("I brani salvati in MEDIA sono su questa chiavetta: SONGS - BRANI.txt", said)
        self.stick = self.new_stick("2")
        self.assertEqual(self.plug_in()[0], ["UPDATED"] * 2)
        self.assertEqual((self.unit.apps / "VP2Media" / "PROG" / "SavedTracks.txt").read_bytes(), songs, "an update keeps them on the unit too")
        self.stick = self.new_stick("2")
        self.assertEqual(self.plug_in("out")[0], ["REMOVED"] * 2)
        self.assertEqual((self.stick / "SONGS - BRANI.txt").read_bytes(), songs, "taken out with the app, but not lost")
        self.unit.restart()
        results, said, _ = self.plug_in("out")
        self.assertEqual(results, ["ABSENT"] * 2)
        self.assertEqual((self.stick / "SONGS - BRANI.txt").read_bytes(), songs, "nor by the run after the restart")
        self.assertIn("The songs you saved in MEDIA are on this stick", said, "that run writes the text people read")
        self.assertEqual([p for p in (self.stick / "LOG").rglob("*") if p.is_file() and b"Prova Uno" in p.read_bytes()], [], "LOG goes into bug reports (docs/install.md)")

    def test_a_unit_without_live_is_told_so_and_left_alone(self):
        shutil.rmtree(self.unit.hklm / "applications" / "uconnectapp")
        shutil.rmtree(self.unit.hklm / "application_manifests" / "uconnectapp")
        results, said, restarts = self.plug_in()
        self.assertEqual((results, restarts), (["REFUSED UConnectApp is not registered"] * 2, False))
        self.assertIn("MEDIA: NOT installed: this unit has no Uconnect LIVE, which is needed.", said)
        self.assertIn("DRIVE: NON installata: su questa autoradio manca Uconnect LIVE, che serve.", said)
        self.assertFalse((self.unit.apps / "VP2Media").exists())

    def test_an_app_that_does_not_close_keeps_its_files(self):
        self.plug_in()
        self.unit.restart()
        self.stick = self.new_stick("2")
        results, said, restarts = self.plug_in(FAKE_STAYS_OPEN="1")
        self.assertEqual((results, restarts), (["REFUSED VP2Media does not close", "REFUSED VP2Drive does not close"], False))
        self.assertIn("Switch the unit off and on, and try again.", said)
        self.assertTrue((self.unit.apps / "VP2Media" / "PROG" / "VP2Media.exe").read_text().endswith("1"))

    def test_a_run_that_was_cut_off_is_cleaned_up_by_the_next(self):
        for where in ("copy", "between", "values"):
            with self.subTest(where):
                self.setUp()
                self.unit.run(self.bin / "MEDIA.exe", self.stick / "LOG" / "MEDIA", "setup", self.stick / "VP2Media", FAKE_DIE=where)
                self.assertTrue((self.unit.apps / "VP2Media").exists())
                self.assertEqual(self.plug_in()[::2], (["INSTALLED"] * 2, True))
                apps = self.unit.restart()
                self.assertEqual({a: len(m) for a, m in apps.items()}, {"uconnectapp": 28, "vp2drive": 28, "vp2media": 28})

    def test_no_third_try_after_two_that_died(self):
        for _ in range(2):
            self.unit.run(self.bin / "MEDIA.exe", self.stick / "LOG" / "MEDIA", "setup", self.stick / "VP2Media", FAKE_DIE="copy")
        for _ in range(2):
            results, said, _ = self.plug_in()
            self.assertEqual(results[0], "REFUSED two earlier runs did not finish")
        self.assertIn("open an issue", said)

    def test_a_fault_is_undone_and_told(self):
        results, said, restarts = self.plug_in(FAKE_FAULT="values")
        self.assertEqual((results, restarts), (["FAILED IOException: rehearsed fault: values"] * 2, False))
        self.assertFalse((self.unit.apps / "VP2Media").exists())
        self.assertIn("something went wrong", said)


@unittest.skipUnless(shutil.which("mcs") and vp2shot.MSCORLIB.exists() and (build_media_app.ICON_SRC / "app_VP2Media.png").exists(), "references or icons missing")
class TheSticks(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.t = Path(tempfile.mkdtemp(prefix="sticks-"))
        cls.trees = {kind: make_release.tree(kind, cls.t / kind) for kind in make_release.KINDS}

    @classmethod
    def tearDownClass(cls):
        shutil.rmtree(cls.t, ignore_errors=True)

    def test_the_launcher_will_accept_every_line(self):
        for kind, tree in self.trees.items():
            lines = (tree / "AutoLaunch" / "Autolaunch.txt").read_bytes().decode("ascii").split("\r\n")
            self.assertEqual((len(lines), lines[-1]), (4, ""), kind)
            for line in lines[:-1]:
                digest, wait, exe, args = line.split("|")
                on_stick = lambda p: tree / p[len("\\Hard Disk\\"):].replace("\\", "/")
                self.assertEqual(digest, autolaunch.digest(on_stick(exe).read_bytes()))
                self.assertLessEqual(len(args), make_release.MOST_ARGS)
                for path in re.findall(r'"(\\Hard Disk\\[^"]+)"', args):
                    self.assertTrue(on_stick(path).is_dir(), path)

    def test_nothing_on_them_is_somebody_elses(self):
        badges = [p.read_bytes() for p in build_media_app.BADGE.glob("logo_*.png")]
        refs = {p.read_bytes() for p in build_media_app.REFS.glob("*.DLL")}
        ours = {"VP2Media.exe", "VP2Drive.exe", "UnitMedia.exe", "UnitDrive.exe", "Finish.exe"}
        for tree in self.trees.values():
            for f in (p for p in tree.rglob("*") if p.is_file()):
                self.assertIn(f.suffix.lower(), (".png", ".txt", ".exe"), f)
                if f.suffix == ".exe":
                    self.assertIn(f.name, ours)
                self.assertNotIn(f.read_bytes(), refs)
        if badges:
            for theme in ("night", "day"):
                public = build_media_app.theme_images(theme, public=True)["logo"]
                self.assertNotIn(public, badges)
                self.assertNotEqual(public, build_media_app.theme_images(theme)["logo"])
                sheet = (self.trees["install"] / "AutoLaunch" / "VP2Media" / "ICONS" / f"cf_sheet_{theme[0]}.png").read_bytes()
                w, _, raw = build_media_app.rgb(sheet)
                x, y, lw, lh = next(tuple(map(int, l.split(" ")[1:])) for l in (self.trees["install"] / "AutoLaunch" / "VP2Media" / "ICONS" / "cf_sheet.txt").read_text().splitlines() if l.startswith("logo "))
                part = b"".join(raw[((y + r) * w + x) * 3:((y + r) * w + x + lw) * 3] for r in range(lh))
                self.assertEqual(part, build_media_app.rgb(public)[2], "in the sheet that is shipped: background")

    def test_the_zip_has_the_launcher_folder_at_its_top_and_is_the_same_every_time(self):
        a, b = (make_release.pack(self.trees["remove"], self.t / n) for n in ("a.zip", "b.zip"))
        self.assertEqual(a.read_bytes(), b.read_bytes())
        names = zipfile.ZipFile(a).namelist()
        self.assertIn("AutoLaunch/Autolaunch.txt", names)
        self.assertIn("AutoLaunch/LOG/MEDIA/README.TXT", names, "an empty folder would get lost")
        self.assertIn("LICENSE.txt", names)


if __name__ == "__main__":
    unittest.main()
