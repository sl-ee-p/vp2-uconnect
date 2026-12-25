"""media/mockup/review.py finds nothing on the current mock-ups, and does find each kind of fault when one is put in."""
import json
import re
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "media" / "mockup"))
import review  # noqa: E402

OUT = ROOT / "media" / "mockup" / "out"


@unittest.skipUnless(shutil.which("ffmpeg") and shutil.which("mono") and shutil.which("mcs"), "ffmpeg or mono missing")
class Review(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.tmp = Path(tempfile.mkdtemp(prefix="review-"))
        subprocess.run([str(ROOT / "media" / "build.sh"), str(cls.tmp / "out")], check=True, capture_output=True)
        subprocess.run(["mono", str(cls.tmp / "out" / "Media.Harness.exe"), str(cls.tmp / "draw")], check=True, capture_output=True)

    @classmethod
    def tearDownClass(cls):
        shutil.rmtree(cls.tmp, ignore_errors=True)

    def check(self, name, change=None):
        d = self.tmp / "one"
        shutil.rmtree(d, ignore_errors=True)
        d.mkdir()
        j = json.loads((self.tmp / "draw" / f"{name}.json").read_text())
        if change:
            change(j["ops"])
        (d / f"{name}.json").write_text(json.dumps(j))
        (d / "index.json").write_text(json.dumps([name]))
        return review.review(OUT, d)

    def test_the_committed_mockups_are_current(self):
        names = set(json.loads((self.tmp / "draw" / "index.json").read_text()))
        self.assertEqual(names, {p.stem for p in (OUT / "screens").glob("*.png")}, "run media/build_mockups.sh and commit the result")

    def test_a_sample_of_screens_is_clean(self):
        for name in ("track_6_it_day", "track_3_it_night", "track_it_night", "radio_station_it_day", "noservice_it_day", "radio_station_ctl_en_night"):
            self.assertEqual(self.check(name), [], name)

    def test_accent_text_reads_on_every_colour(self):
        """The samples show three tints; the programme type is drawn in all nine, on that tint's own glow."""
        src = (ROOT / "media" / "core" / "Palette.cs").read_text()
        for sfx in ("n", "d"):
            block = src[src.index(f'p.Suffix = "_{sfx}"'):]
            fg = re.search(r"p\.Fg = 0xFF([0-9A-F]{6})", block).group(1)
            accents = re.findall(r"0xFF([0-9A-F]{6})", re.search(r"Accents = new uint\[\] \{([^}]*)\}", block).group(1))
            self.assertEqual(len(accents), 9)
            for i, a in enumerate(accents):
                img = review.rgb(OUT / "icons" / f"bg_track{f'_v{i - 1}' if i else ''}_{sfx}.png")
                a3, f3 = bytes.fromhex(a), bytes.fromhex(fg)
                text = tuple(x + int((y - x) * 250 / 1000) for x, y in zip(a3, f3))        # Motion.Mix
                for x in range(170, 386, 24):
                    p = (162 * 400 + x) * 3
                    self.assertGreaterEqual(review.contrast(text, tuple(img[p:p + 3])), 4.5, f"accent {i} {sfx} at x={x}")

    def test_flat_images_match_the_flat_palette(self):
        """MediaLayout.Flat draws Palette.Bg/.Bar; design.py must cut the images from the same colours."""
        import design
        src = (ROOT / "media" / "core" / "Palette.cs").read_text()
        for t in design.THEMES:
            block = src[src.index(f'p.Suffix = "_{t.sfx}"'):]
            got = tuple("#" + re.search(rf"p\.{n} = 0xFF([0-9A-F]{{6}})", block).group(1).lower() for n in ("Bg", "Bar"))
            self.assertEqual(got, t.flat, t.sfx)

    def test_the_dials_unlit_dots_are_in_the_image_where_the_lit_ones_are_drawn(self):
        import design
        lit = [(o["x"], o["y"]) for o in json.loads((self.tmp / "draw" / "track_7_it_night.json").read_text())["ops"] if o["k"] == "rect" and (o["w"], o["h"]) == (4, 4)]
        self.assertGreater(len(lit), 20, "the sample is at 85 % of the song")
        self.assertEqual(lit, design.dial_dots()[:len(lit)], "layout and design.py agree")
        for theme in ("n", "d"):
            r = subprocess.run(["ffmpeg", "-v", "error", "-i", str(OUT / "icons" / f"dial_none_{theme}.png"), "-f", "rawvideo", "-pix_fmt", "rgb24", "-"], capture_output=True, check=True)
            for x, y in design.dial_dots():
                p = ((y - 30 + 1) * 140 + x - 14 + 1) * 3
                self.assertEqual("#" + r.stdout[p:p + 3].hex(), design.DIAL_OFF, f"dot at {x},{y}")

    def test_faults_are_found(self):
        def text(ops, t):
            return next(o for o in ops if o["k"] == "text" and o["t"] == t)

        pale = self.check("track_6_it_day", lambda ops: text(ops, "Domenico Modugno").update(c="#c0c0c8"))
        self.assertTrue(len(pale) == 1 and "contrast" in pale[0], pale)
        over = self.check("track_6_it_day", lambda ops: text(ops, "Domenico Modugno").update(y=text(ops, "Volare")["y"] + 8))
        self.assertTrue(any("overlaps" in f for f in over), over)
        covered = self.check("track_6_it_day", lambda ops: ops.append({"k": "rect", "x": 170, "y": 60, "w": 60, "h": 30, "c": "#000000"}))
        self.assertTrue(any("painted over" in f for f in covered), covered)


if __name__ == "__main__":
    unittest.main()
