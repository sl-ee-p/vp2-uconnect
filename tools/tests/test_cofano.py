"""The owner's Media screen design (media/cofano) against the code that draws it (media/core/CofanoLayout.cs)."""
import json
import re
import struct
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))
import build_media_app  # noqa: E402

COFANO = ROOT / "media" / "cofano"
PLACES = json.loads((COFANO / "positions.json").read_text())


class Cofano(unittest.TestCase):
    def test_every_image_is_there_in_both_themes_opaque_and_of_its_size(self):
        for theme in ("night", "day"):
            files = {p.stem: p.read_bytes() for p in (COFANO / theme).glob("*.png")}
            self.assertEqual(set(files), set(PLACES) - {"logo_empty"}, theme)
            for stem, data in files.items():
                self.assertEqual(struct.unpack(">II", data[16:24]), tuple(PLACES[stem][2:]), f"{theme} {stem}")
                self.assertEqual((data[24], data[25]), (8, 2), f"{theme} {stem}: 8-bit RGB, no alpha")

    def test_images_are_drawn_where_they_were_cut(self):
        with tempfile.TemporaryDirectory() as tmp:
            subprocess.run([str(ROOT / "media" / "build.sh"), tmp + "/out"], check=True, capture_output=True)
            subprocess.run(["mono", tmp + "/out/Media.Harness.exe", tmp + "/draw"], check=True, capture_output=True)
            seen = set()
            for name in json.loads(Path(tmp, "draw", "index.json").read_text()):
                ops = json.loads(Path(tmp, "draw", name + ".json").read_text())["ops"]
                ring = []
                for op in ops:
                    if op["k"] == "image" and op["src"].startswith("cf_"):
                        stem = op["src"][3:-2]
                        self.assertEqual([op["x"], op["y"], op["w"], op["h"]], PLACES[stem], f"{name}: {stem}")
                        seen.add(stem)
                        if stem.startswith("progress_"):
                            ring.append(int(stem[-2:]))
                self.assertEqual(ring, list(range(1, len(ring) + 1)), f"{name}: each step is cut on top of the one before")
        self.assertGreater(len(seen), 40)

    def test_the_ring_table_is_the_designs(self):
        src = (ROOT / "media" / "core" / "CofanoLayout.cs").read_text()
        ring = [int(n) for n in re.findall(r"\d+", re.search(r"int\[\] Ring = \{([^}]*)\}", src).group(1))]
        self.assertEqual(ring, [n for i in range(1, 41) for n in PLACES[f"progress_{i:02d}"]])

    def test_the_badge_stays_out_of_the_repo_and_gets_into_the_app(self):
        with tempfile.TemporaryDirectory() as tmp:
            self.assertEqual(build_media_app.screen_icons(Path(tmp)), 2 * (len(PLACES) - 1))
            for theme in ("night", "day"):
                badge = build_media_app.BADGE / f"logo_{theme}.png"
                want = badge if badge.exists() else COFANO / theme / "logo.png"
                self.assertEqual((Path(tmp) / "ICONS" / f"cf_logo_{theme[0]}.png").read_bytes(), want.read_bytes())
                if badge.exists():
                    self.assertNotEqual(badge.read_bytes(), (COFANO / theme / "logo.png").read_bytes(), "the public copy is the plain one")
                    self.assertEqual(struct.unpack(">II", badge.read_bytes()[16:24]), (56, 56))


if __name__ == "__main__":
    unittest.main()
