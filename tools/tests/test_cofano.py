"""The owner's Media screen design (media/cofano) against the code that draws it (media/core/CofanoLayout.cs)."""
import json
import re
import shutil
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
                        place = build_media_app.ring_place(PLACES, int(stem[-2:])) if stem.startswith("ring_") else PLACES[stem]
                        self.assertEqual([op["x"], op["y"], op["w"], op["h"]], list(place), f"{name}: {stem}")
                        seen.add(stem)
                        if stem.startswith("ring_"):
                            ring += range(1, int(stem[-2:]) + 1)
                        if stem.startswith("progress_"):
                            ring.append(int(stem[-2:]))
                self.assertEqual(ring, list(range(1, len(ring) + 1)), f"{name}: each step is cut on top of the one before")
        self.assertGreater(len(seen), 18)

    def test_a_ready_made_ring_looks_like_its_single_steps(self):
        """docs/64 O2: at every step, both themes, all 96,000 pixels as when each step was an image of its own (0.18.0)."""
        def draw(screen, place, image):
            x, y, w, h = place
            for r in range(h):
                at = ((y + r) * 400 + x) * 3
                screen[at:at + w * 3] = image[2][r * w * 3:(r + 1) * w * 3]

        for theme in ("night", "day"):
            images = {name: build_media_app.rgb(data) for name, data in build_media_app.theme_images(theme).items()}
            ready = build_media_app.rings(images)
            self.assertEqual(sorted(ready), [f"ring_{i:02d}" for i in range(5, 41, 5)])
            before = bytearray(images["background"][2])
            for step in range(1, 41):
                draw(before, PLACES[f"progress_{step:02d}"], images[f"progress_{step:02d}"])
                now, full = bytearray(images["background"][2]), step // 5 * 5
                if full:
                    self.assertEqual(ready[f"ring_{full:02d}"][:2], build_media_app.ring_place(PLACES, full)[2:])
                    draw(now, build_media_app.ring_place(PLACES, full), ready[f"ring_{full:02d}"])
                for i in range(full + 1, step + 1):
                    draw(now, PLACES[f"progress_{i:02d}"], images[f"progress_{i:02d}"])
                self.assertEqual(now, before, f"{theme}, step {step}")

    def test_the_ring_table_is_the_designs(self):
        src = (ROOT / "media" / "core" / "CofanoLayout.cs").read_text()
        ring = [int(n) for n in re.findall(r"\d+", re.search(r"int\[\] Ring = \{([^}]*)\}", src).group(1))]
        self.assertEqual(ring, [n for i in range(1, 41) for n in PLACES[f"progress_{i:02d}"]])

    def test_the_sheet_holds_every_image_pixel_by_pixel(self):
        with tempfile.TemporaryDirectory() as tmp:
            build_media_app.screen_icons(Path(tmp))
            shipped = build_media_app.shipped_images(Path(tmp) / "ICONS")
            self.assertEqual({n[3:-2] for n in shipped if n.startswith("cf_")} - {"sheet"}, (set(PLACES) - {"logo_empty"}) | {f"ring_{i:02d}" for i in range(5, 41, 5)})
            for theme in ("night", "day"):
                sheet_w, sheet_h, sheet = build_media_app.rgb((Path(tmp) / "ICONS" / f"cf_sheet_{theme[0]}.png").read_bytes())
                self.assertLessEqual((sheet_w, sheet_h), (400, 240), "no larger than the background, which the unit is known to take")
                for name, data in build_media_app.theme_images(theme).items():
                    w, h, raw = build_media_app.rgb(data)
                    file, x, y, pw, ph = shipped[f"cf_{name}_{theme[0]}"]
                    if pw == 0:
                        self.assertEqual(build_media_app.rgb(file.read_bytes()), (w, h, raw), name)
                        continue
                    self.assertEqual((pw, ph), (w, h), name)
                    part = b"".join(sheet[((y + r) * sheet_w + x) * 3:((y + r) * sheet_w + x + w) * 3] for r in range(h))
                    self.assertEqual(part, raw, name)

    CUT = r"""
using System; using System.Drawing; using System.IO;
namespace Vp2Media
{
    internal static class AppTrace { public static void Write(string s) { } public static void Fail(string w, Exception e) { Console.WriteLine(w + e); } }
    static class CutTest
    {
        static int Main(string[] a)
        {
            Pictures.LoadAhead(a[0]);
            int n = 0;
            foreach (string f in Directory.GetFiles(a[1], "*.png"))
            {
                string stem = Path.GetFileNameWithoutExtension(f);
                if (stem.StartsWith("cf_")) stem = stem.Substring(3, stem.Length - 5);           // a ready-made ring
                if (!f.EndsWith("_" + a[2] + ".png") && Path.GetFileName(f).StartsWith("cf_")) continue;
                if (stem == "logo") continue;                                   // the badge, if it is there
                Bitmap want = new Bitmap(f), got = (Bitmap)Pictures.Get("cf_" + stem + "_" + a[2]);
                if (got == null || got.Size != want.Size) { Console.WriteLine("size " + stem); return 1; }
                for (int y = 0; y < want.Height; y++)
                    for (int x = 0; x < want.Width; x++)
                        if ((want.GetPixel(x, y).ToArgb() & 0xffffff) != (got.GetPixel(x, y).ToArgb() & 0xffffff)) { Console.WriteLine("pixel " + stem); return 1; }
                n++;
            }
            Console.WriteLine(n);
            return 0;
        }
    }
}"""

    @unittest.skipUnless(shutil.which("mono") and shutil.which("mcs"), "mono/mcs not installed")
    def test_the_app_cuts_every_image_out_of_the_sheet(self):
        """0.16.0 drew parts of the cached sheet: the unit ignored where they start and showed the badge everywhere (2026-12-25)."""
        with tempfile.TemporaryDirectory() as tmp:
            build_media_app.screen_icons(Path(tmp))
            (Path(tmp) / "cut.cs").write_text(self.CUT)
            subprocess.run(["mcs", f"-out:{tmp}/cut.exe", "-r:System.Drawing", f"{tmp}/cut.cs", str(ROOT / "src" / "MediaApp" / "Pictures.cs"),
                            str(ROOT / "media" / "core" / "SunClock.cs")], check=True, capture_output=True)
            (Path(tmp) / "rings").mkdir()
            build_media_app.ring_files(Path(tmp) / "rings")
            for theme in ("night", "day"):
                for folder, n in ((COFANO / theme, len(PLACES) - 2), (f"{tmp}/rings", 8)):
                    r = subprocess.run(["mono", f"{tmp}/cut.exe", f"{tmp}/ICONS", str(folder), theme[0]], capture_output=True, text=True)
                    self.assertEqual((r.returncode, r.stdout.strip()), (0, str(n)), f"{theme} {folder}")

    def test_the_badge_stays_out_of_the_repo_and_gets_into_the_app(self):
        with tempfile.TemporaryDirectory() as tmp:
            self.assertEqual(build_media_app.screen_icons(Path(tmp)), 2 * (len(PLACES) - 1 + 8))
            for theme in ("night", "day"):
                badge = build_media_app.BADGE / f"logo_{theme}.png"
                want = badge if badge.exists() else COFANO / theme / "logo.png"
                self.assertEqual(build_media_app.theme_images(theme)["logo"], want.read_bytes())
                if badge.exists():
                    self.assertNotEqual(badge.read_bytes(), (COFANO / theme / "logo.png").read_bytes(), "the public copy is the plain one")
                    self.assertEqual(struct.unpack(">II", badge.read_bytes()[16:24]), (56, 56))


if __name__ == "__main__":
    unittest.main()
