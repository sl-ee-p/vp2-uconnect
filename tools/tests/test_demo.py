"""docs/59 §11: the demo page is complete, loads nothing from elsewhere and is the one the current code produces."""
import re
import shutil
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))
import make_demo  # noqa: E402


@unittest.skipUnless(shutil.which("mono") and shutil.which("mcs"), "mono/mcs not installed")
class Demo(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.demo = make_demo.record()

    def texts(self, lang):
        return {o[7] for f in self.demo[lang] for o in f[2] if o[0] == 2}

    def test_it_shows_the_whole_app_in_both_languages_and_themes(self):
        for lang in ("it", "en"):
            screens = {f[1] for f in self.demo[lang]}
            self.assertLessEqual({"Track", "Loading", "NoMedia", "BtIdle", "Disconnected", "NoService", "RadioStation", "RadioTuning"}, screens, lang)
            images = {o[5] for f in self.demo[lang] for o in f[2] if o[0] == 1}
            self.assertTrue(any(i.endswith("_d") for i in images) and any(i.endswith("_n") for i in images), "day and night")
            self.assertTrue({"cf_progress_10", "cf_btn_play", "cf_btn_pause", "cf_src_bt"} <= {re.sub("(_normal|_off)?_[nd]$", "", i) for i in images}, "time passing, paused, Bluetooth")
        self.assertIn("In pausa", self.texts("it"))
        self.assertIn("Paused", self.texts("en"))
        self.assertNotIn("In pausa", self.texts("en"))
        self.assertEqual(len(self.demo["chapters"]), 6)

    def test_covers_and_images_it_names_are_in_it(self):
        ids = {o[5].split(":")[1] for lang in ("it", "en") for f in self.demo[lang] for o in f[2] if o[0] == 1 and o[5].startswith("art:")}
        self.assertLessEqual(ids, set(self.demo["covers"]))
        make_demo.images(self.demo)          # raises for a missing file

    def test_the_committed_page_is_current_and_self_contained(self):
        page = make_demo.OUT.read_text()
        self.assertEqual(page, make_demo.page(self.demo), "run tools/make_demo.py and commit the result")
        player = (ROOT / "media" / "demo" / "player.html").read_text()
        self.assertIsNone(re.search(r"https?://|@import|<link|src=\"(?!data:)", player))
        self.assertLess(len(page), 3_000_000)
        for key in ("play", "pause", "lang", "seek", "screen", "note"):
            self.assertEqual(len(re.findall(rf"\b{key}:'", player)), 2, f"{key} in Italian and English")


if __name__ == "__main__":
    unittest.main()
