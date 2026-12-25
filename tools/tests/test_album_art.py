"""docs/59 §9: real cover files through the app's own decoder (src/MediaApp/ArtImages.cs, System.Drawing) and composer, onto
the rendered background. Needs Mono with System.Drawing + libgdiplus and ffmpeg. On the unit the decoder is .NET CF's
(IMAGING.DLL): what is proven here is our code around it, not that decoder."""
import shutil
import struct
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]

ICONS = ROOT / "media" / "mockup" / "out" / "icons"
DRIVER = r'''
using System;
using System.Drawing;
using System.IO;
using Media.Core;
namespace Vp2Media
{
    // ArtDriver OUT.png BACKGROUND.png COVER: as MediaWidget.Cover does it on the unit
    public static class ArtDriver
    {
        public static int Main(string[] a)
        {
            byte[] data = File.ReadAllBytes(a[2]);
            int w, h;
            if (!ArtFile.Size(data, out w, out h)) { Console.WriteLine("no size"); return 3; }
            if (!ArtFile.Usable(data)) { Console.WriteLine("refused " + w + "x" + h); return 4; }
            Pixels p;
            try { p = new ArtImages().Decode(data); }
            catch (Exception ex) { Console.WriteLine("undecodable " + ex.GetType().Name); return 5; }
            if (p.W != w || p.H != h) { Console.WriteLine("header says " + w + "x" + h + ", decoded " + p.W + "x" + p.H); return 6; }
            Pixels art = ArtImage.Square(p, MediaLayout.CoverPx);
            using (Bitmap bg = new Bitmap(a[1]))
                ArtImages.ToBitmap(ArtImage.Compose(art, ArtImages.Read(bg, new Rectangle(MediaLayout.CoverX, MediaLayout.CoverY, art.W, art.H)))).Save(a[0]);
            Console.WriteLine("ok " + w + "x" + h);
            return 0;
        }
    }
}'''


def have_drawing():
    if not all(shutil.which(x) for x in ("mono", "mcs", "ffmpeg")):
        return False
    with tempfile.TemporaryDirectory() as tmp:
        src = Path(tmp) / "g.cs"
        src.write_text("class G{static int Main(){return new System.Drawing.Bitmap(2,2).Width==2?0:1;}}")
        exe = Path(tmp) / "g.exe"
        if subprocess.run(["mcs", "-r:System.Drawing.dll", f"-out:{exe}", str(src)], capture_output=True).returncode:
            return False
        return subprocess.run(["mono", str(exe)], capture_output=True).returncode == 0


@unittest.skipUnless(have_drawing(), "mono with System.Drawing/libgdiplus or ffmpeg missing")
class AlbumArt(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.tmp = Path(tempfile.mkdtemp(prefix="art-"))
        (cls.tmp / "Driver.cs").write_text(DRIVER)
        core = sorted((ROOT / "navlink" / "core").glob("*.cs")) + sorted((ROOT / "media" / "core").glob("*.cs"))
        r = subprocess.run(["mcs", "-r:System.Drawing.dll", f"-out:{cls.tmp / 'Art.exe'}", str(cls.tmp / "Driver.cs"),
                            str(ROOT / "src" / "MediaApp" / "ArtImages.cs"), *map(str, core)], capture_output=True, text=True)
        if r.returncode:
            raise AssertionError(r.stdout + r.stderr)

    @classmethod
    def tearDownClass(cls):
        shutil.rmtree(cls.tmp, ignore_errors=True)

    def cover(self, name, size, *extra, colours="red:blue"):
        """A cover whose left half is one colour and right half another."""
        left, right = colours.split(":")
        w, h = size
        out = self.tmp / name
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "lavfi", "-i", f"color=c={left}:s={w}x{h}:d=1", "-vf",
                        f"drawbox=x={w // 2}:y=0:w={w - w // 2}:h={h}:color={right}:t=fill", "-frames:v", "1", *extra, str(out)], check=True)
        return out

    def run_art(self, cover, bg="bg_track_v3_n"):
        out = self.tmp / "out.png"
        out.unlink(missing_ok=True)
        r = subprocess.run(["mono", str(self.tmp / "Art.exe"), str(out), str(ICONS / f"{bg}.png"), str(cover)], capture_output=True, text=True)
        return r.returncode, r.stdout.strip() + r.stderr, out

    def rgba(self, png):
        w, h = struct.unpack(">II", png.read_bytes()[16:24])
        r = subprocess.run(["ffmpeg", "-v", "error", "-i", str(png), "-f", "rawvideo", "-pix_fmt", "rgba", "-"], capture_output=True, check=True)
        return w, h, r.stdout

    def pixel(self, img, x, y):
        w, _, data = img
        return tuple(data[(y * w + x) * 4:(y * w + x) * 4 + 4])

    def near(self, a, b, tol, what):
        self.assertTrue(all(abs(i - j) <= tol for i, j in zip(a[:3], b[:3])), f"{what}: {a} is not {b}")

    def test_real_covers_land_on_the_background(self):
        for bg in ("bg_track_v3_n", "bg_track_d"):
            back = self.rgba(ICONS / f"{bg}.png")
            for name, size in (("square.jpg", (300, 300)), ("wide.jpg", (640, 360)), ("tall.png", (200, 333)), ("small.png", (64, 64)), ("big.jpg", (1200, 1200))):
                with self.subTest(f"{name} on {bg}"):
                    rc, text, out = self.run_art(self.cover(name, size, *(["-pix_fmt", "rgb24"] if name.endswith("png") else ["-q:v", "2"])), bg)
                    self.assertEqual((rc, text), (0, f"ok {size[0]}x{size[1]}"))
                    img = self.rgba(out)
                    self.assertEqual(img[:2], (140, 140))
                    self.assertTrue(all(img[2][i] == 255 for i in range(3, len(img[2]), 4)), "opaque")
                    self.near(self.pixel(img, 30, 70), (255, 0, 0), 12, "left half red (channels in the right order)")
                    self.near(self.pixel(img, 110, 70), (0, 0, 255), 12, "right half blue")
                    for x, y in ((0, 0), (139, 0), (0, 139), (139, 139)):
                        self.near(self.pixel(img, x, y), self.pixel(back, 14 + x, 30 + y), 0, f"corner {x},{y} is the background")

    def test_damaged_and_oversized_files_are_refused_or_survived(self):
        good = self.cover("good.jpg", (300, 300), "-q:v", "2").read_bytes()
        cut = self.tmp / "cut.jpg"
        for n in (3, 40, 300, len(good) // 2, len(good) - 2):
            cut.write_bytes(good[:n])
            rc, text, _ = self.run_art(cut)
            self.assertIn(rc, (0, 3, 5), f"{n} bytes: {text}")   # a decoder may fill in the missing part; it must not hang or crash
        rc, text, _ = self.run_art(self.cover("huge.png", (3000, 3000), "-pix_fmt", "rgb24"))
        self.assertEqual((rc, text), (4, "refused 3000x3000"))

    def test_the_test_tracks_cover(self):
        """The covers of our own test MP3s (tools/make_test_music.py), as run 3b should bring them back (docs/61)."""
        sys.path.insert(0, str(ROOT / "tools"))
        import make_test_music
        out = self.tmp / "music"
        make_test_music.make(out, seconds=1)
        jpg = self.tmp / "embedded.jpg"
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", str(sorted(out.glob("*.mp3"))[0]), "-map", "0:v", "-c", "copy", "-f", "image2", str(jpg)], check=True)
        rc, text, _ = self.run_art(jpg)
        self.assertEqual((rc, text), (0, "ok 300x300"))


if __name__ == "__main__":
    unittest.main()
