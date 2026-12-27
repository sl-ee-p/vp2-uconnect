"""The pop-ups' player and picture store (src/Common) as the apps use them, run off-car against stand-ins for the unit's image classes (docs/70 §3, §6)."""
import os
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))
import build_media_app as media  # noqa: E402


@unittest.skipUnless(shutil.which("mono") and shutil.which("mcs"), "mono/mcs not installed")
class Player(unittest.TestCase):
    def test_rehearsal(self):
        common = ROOT / "src" / "Common"
        with tempfile.TemporaryDirectory(prefix="player-") as tmp:
            exe = Path(tmp) / "Player.exe"
            files = [common / "PopupPlayer.cs", common / "FilmImages.cs", *sorted((common / "rehearsal").glob("*.cs")), ROOT / "navlink" / "tests" / "TestFramework.cs",
                     *sorted((ROOT / "navlink" / "core").glob("*.cs")), *sorted((ROOT / "media" / "core").glob("*.cs"))]
            r = subprocess.run(["mcs", "-nologo", "-r:System.Drawing.dll", f"-out:{exe}", *map(str, files)], capture_output=True, text=True)
            self.assertEqual(r.returncode, 0, r.stdout + r.stderr)
            r = subprocess.run(["mono", str(exe), "."], env=dict(os.environ, FILMS=str(media.DNA)), capture_output=True, text=True, timeout=300)
        self.assertEqual(r.returncode, 0, r.stdout + r.stderr)
        self.assertGreaterEqual(r.stdout.count("PASS "), 5)


if __name__ == "__main__":
    unittest.main()
