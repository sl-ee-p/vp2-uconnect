"""Tests for the VP2Media standalone app (docs/59): build layout, icons, IL allowlist, and FactoryReader rehearsed under
Mono against the fake SDK (docs/01 rule 9: every factory call the app makes must be proven on the unit AND rehearsed)."""
import json
import os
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

FAKE = ROOT / "src" / "SvcProbe" / "fake"
HAVE_REFS = build_media_app.REFS.is_dir() and all((build_media_app.REFS / f).exists() for f in build_media_app.REF_FILES)
HAVE_MONO = bool(shutil.which("mono") and shutil.which("mcs"))

# Factory calls PROVEN on the unit (docs/03 2026-12-25) and used by FactoryReader. Nothing else may appear.
PROVEN = {"getAudioCoreInterface", "get_CurrentEntertainmentAudioSource", "createInstance", "GetDeckStatus", "GetMediaEvent",
          "GetTrackInformation", "GetTimeInformation", "GetTimePosition", "GetRandomMode", "GetRepeatMode"}


def png_size(data):
    assert data[:8] == b"\x89PNG\r\n\x1a\n"
    return struct.unpack(">II", data[16:24])


def mcs(*args):
    r = subprocess.run(["mcs"] + list(args), capture_output=True, text=True)
    if r.returncode:
        raise AssertionError("mcs failed:\n" + r.stdout + r.stderr)


@unittest.skipUnless(HAVE_REFS and HAVE_MONO, "reference assemblies or mcs missing")
class Build(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.tmp = Path(tempfile.mkdtemp(prefix="vp2media-"))
        cls.prog = build_media_app.build(cls.tmp)

    @classmethod
    def tearDownClass(cls):
        shutil.rmtree(cls.tmp, ignore_errors=True)

    def test_layout_and_menu_icons(self):
        app = build_media_app.APP
        self.assertEqual(self.prog, self.tmp / app / "PROG")
        self.assertTrue((self.prog / f"{app}.exe").stat().st_size > 10000)
        self.assertEqual(png_size((self.prog / f"{app}.png").read_bytes()), (32, 32))
        for f in (f"{app}_SC.png", f"{app}_SCD.png"):
            self.assertEqual(png_size((self.prog / f).read_bytes()), (100, 30), f)

    def test_every_icon_the_layout_draws_is_shipped(self):
        out = self.tmp / "media-out"
        subprocess.run([str(ROOT / "media" / "build.sh"), str(out)], check=True, capture_output=True)
        draw = self.tmp / "draw"
        subprocess.run(["mono", str(out / "Media.Harness.exe"), str(draw)], check=True, capture_output=True)
        stems = set()
        for name in json.loads((draw / "index.json").read_text()):
            for op in json.loads((draw / f"{name}.json").read_text())["ops"]:
                if op["k"] == "image":
                    stems.add(op["src"])
        self.assertTrue(stems)
        shipped = {p.stem for p in (self.prog / "ICONS").glob("*.png")}
        self.assertEqual(stems - shipped, set())

    def test_composited_images_are_drawn_where_they_were_composited(self):
        """The unit ignores PNG alpha: an image cut from the background must sit exactly on its patch (design.py PLACED)."""
        manifest = json.loads((ROOT / "media" / "mockup" / "out" / "design_manifest.json").read_text())["placed"]
        out = self.tmp / "media-out2"
        subprocess.run([str(ROOT / "media" / "build.sh"), str(out)], check=True, capture_output=True)
        draw = self.tmp / "draw2"
        subprocess.run(["mono", str(out / "Media.Harness.exe"), str(draw)], check=True, capture_output=True)
        seen = 0
        for name in json.loads((draw / "index.json").read_text()):
            for op in json.loads((draw / f"{name}.json").read_text())["ops"]:
                if op["k"] == "image" and op["src"] in manifest:
                    self.assertEqual([op["x"], op["y"]], manifest[op["src"]], f"{name}: {op['src']}")
                    seen += 1
        self.assertGreater(seen, 20)

    def test_accents_match_the_design(self):
        """The runtime accent (progress, meter) must be the colour the images were drawn with."""
        accents = json.loads((ROOT / "media" / "mockup" / "out" / "design_manifest.json").read_text())["accents"]
        src = (ROOT / "media" / "core" / "MediaLayout.cs").read_text()
        block = re.search(r"Accents = \{([^}]*)\}", src).group(1)
        cs = ["#" + h[4:].lower() for h in re.findall(r"0x[0-9A-Fa-f]{8}", block)]
        self.assertEqual(cs, accents)

    def test_design_images_are_opaque_before_flattening(self):
        """Flattening would hide transparency behind a guessed colour; the rendered design must not need it."""
        sys.path.insert(0, str(ROOT / "tools"))
        import png_flatten
        for p in sorted(build_media_app.ICON_SRC.glob("*_n.png")):
            data = p.read_bytes()
            if data[25] == 2:
                continue   # RGB: opaque by format
            w, h, rgba = png_flatten.decode_rgba(data)
            self.assertTrue(all(rgba[i] == 255 for i in range(3, len(rgba), 4)), p.name)

    def test_il_calls_only_proven_factory_members(self):
        il, called = build_media_app.factory_calls(self.prog / f"{build_media_app.APP}.exe")
        self.assertIn("GetTimePosition", called, "IL parse broke")
        self.assertEqual(called - PROVEN, set())
        self.assertFalse(re.search(r"Continental\.(Media|Audio)\][^:]*::(Set|Seek|Register|Browse|GetAlbumArt|PlaySelected)", il))
        # .NET CF rejects InitializeArray for enum arrays (unit, 2026-12-25); primitive arrays run (navlink/core in HelloNav).
        lines = il.splitlines()
        for i, l in enumerate(lines):
            if "InitializeArray" in l:
                elem = next((re.search(r"newarr (\S+)", x).group(1) for x in reversed(lines[max(0, i - 8):i]) if "newarr" in x), "?")
                self.assertRegex(elem, r"^\[mscorlib\]System\.(Int16|Int32|Int64|UInt16|UInt32|UInt64|Byte|SByte|Char|Double|Single|Boolean)$",
                                 f"array initializer of {elem}")


@unittest.skipUnless(HAVE_MONO, "mono/mcs not installed")
class ReaderAgainstFakes(unittest.TestCase):
    DRIVER = r'''
using System;
using Media.Core;
public static class Driver
{
    public static int Main(string[] a)
    {
        Vp2Media.FactoryReader r = new Vp2Media.FactoryReader();
        for (int i = 0; i < int.Parse(a[0]); i++)
        {
            MediaReading m = r.Poll();
            Console.WriteLine("ok=" + m.ServiceOk + " src=" + m.Source + " deck=" + m.Deck + " track=" + m.TrackNo + "/" + m.TrackCount
                + " time=" + m.PositionS + "/" + m.DurationS + " nofiles=" + m.NoFiles + " fails=" + r.Failures);
        }
        return 0;
    }
}'''

    @classmethod
    def setUpClass(cls):
        cls.tmp = Path(tempfile.mkdtemp(prefix="readerfake-"))
        t = cls.tmp
        mcs("-target:library", "-out:" + str(t / "FakeWin.dll"), str(FAKE / "FakeWin.cs"))
        mcs("-target:library", "-r:" + str(t / "FakeWin.dll"), "-out:" + str(t / "Continental.Media.dll"), str(FAKE / "FakeMedia.cs"))
        mcs("-target:library", "-r:" + str(t / "FakeWin.dll"), "-define:FAKE_AUDIO", "-out:" + str(t / "Continental.Audio.dll"),
            str(FAKE / "FakeAudioBroadcast.cs"))
        (t / "Driver.cs").write_text(cls.DRIVER)
        core = sorted(str(p) for p in (ROOT / "navlink" / "core").glob("*.cs")) + sorted(str(p) for p in (ROOT / "media" / "core").glob("*.cs"))
        mcs("-out:" + str(t / "Driver.exe"), "-r:" + str(t / "Continental.Media.dll"), "-r:" + str(t / "Continental.Audio.dll"),
            str(t / "Driver.cs"), str(ROOT / "src" / "MediaApp" / "FactoryReader.cs"), *core)

    @classmethod
    def tearDownClass(cls):
        shutil.rmtree(cls.tmp, ignore_errors=True)

    def poll(self, n=1, **env):
        calls = self.tmp / "calls.txt"
        if calls.exists():
            calls.unlink()
        e = dict(os.environ, FAKE_CALLS=str(calls))
        e.update(env)
        r = subprocess.run(["mono", str(self.tmp / "Driver.exe"), str(n)], env=e, capture_output=True, text=True, timeout=60)
        self.assertEqual(r.returncode, 0, r.stderr)
        return r.stdout.split("\n")[:n], (calls.read_text().split() if calls.exists() else [])

    def test_usb_playing_like_the_unit(self):
        lines, calls = self.poll(3)
        self.assertEqual(lines[0], "ok=True src=Usb deck=Play track=1/4 time=28/120 nofiles=False fails=0")
        self.assertEqual([c for c in calls if c.startswith("Media.createInstance")], ["Media.createInstance(USB_MTP_IPOD,True)"],
                         "one browsing player per process (docs/57)")

    def test_empty_stick(self):
        lines, _ = self.poll(FAKE_DECK="STOP", FAKE_EVENT="FILE_TRACK_NOT_FOUND", FAKE_TRACKS="0")
        self.assertIn("deck=Stop track=0/0", lines[0])
        self.assertIn("nofiles=True", lines[0])

    def test_radio_never_touches_the_media_sdk(self):
        lines, calls = self.poll(FAKE_SOURCE="ENTERTAINMENT_TUNER_AM")
        self.assertIn("src=Radio deck=Unknown", lines[0])
        self.assertEqual(calls, [])

    def test_bluetooth_uses_the_plain_player(self):
        lines, calls = self.poll(FAKE_SOURCE="ENTERTAINMENT_BT", FAKE_DECK="LOAD_CONNECT", FAKE_TRACKS="0")
        self.assertIn("src=Bluetooth deck=Loading", lines[0])
        self.assertIn("Media.createInstance(BT_MEDIA,False)", calls, "only BT_MEDIA without browsing is proven")

    def test_a_dead_service_shows_after_three_failures(self):
        lines, _ = self.poll(4, FAKE_THROW="1")
        self.assertEqual([l.split()[0] for l in lines], ["ok=True", "ok=True", "ok=False", "ok=False"])
        self.assertTrue(lines[3].endswith("fails=4"))

    def test_seek_and_unknown_states_map(self):
        for deck, want in (("FAST_FORWARD", "Seeking"), ("READ_ANALYSIS", "Loading"), ("MEDIA_TIMEOUT", "Unloaded"), ("PAUSE", "Pause")):
            lines, _ = self.poll(FAKE_DECK=deck)
            self.assertIn("deck=" + want, lines[0], deck)


@unittest.skipUnless(HAVE_MONO, "mono/mcs not installed")
class CoreTests(unittest.TestCase):
    def test_media_core_suite(self):
        r = subprocess.run([str(ROOT / "media" / "run_tests.sh")], capture_output=True, text=True, timeout=300)
        self.assertEqual(r.returncode, 0, r.stdout + r.stderr)
        self.assertIn("0 failed", r.stdout)


if __name__ == "__main__":
    unittest.main()
