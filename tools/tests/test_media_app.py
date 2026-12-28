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

READS = {"'.ctor'", "InitCanNetwork", "GetActualCANNetworkID", "GetDirectCanSigValueBySigId"}

FAKE = ROOT / "src" / "SvcProbe" / "fake"
HAVE_REFS = build_media_app.REFS.is_dir() and all((build_media_app.REFS / f).exists() for f in build_media_app.REF_FILES)
HAVE_MONO = bool(shutil.which("mono") and shutil.which("mcs"))

# Factory calls PROVEN on the unit (docs/03 2026-12-25) and used by FactoryReader, EventClient and MetadataReader. Nothing else may appear.
PROVEN = {"getAudioCoreInterface", "get_CurrentEntertainmentAudioSource", "createInstance", "GetDeckStatus", "GetMediaEvent",
          "GetTrackInformation", "GetTimeInformation", "GetTimePosition", "GetRandomMode", "GetRepeatMode",
          "RegisterAudioClient", "UnregisterAudioClient", "RegisterMediaPlayerClient", "UnregisterMediaPlayerClient",
          "SetDeckStatus", "SetTrackPosition", "SetEntertainmentSource",       # commands (docs/57 R2)
          "GetBrowsingControl", "BrowseCurrentPlaylist", "GetCurrentPlaylistInfo", "GetCurrentPlaylist"}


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
        for f in (f"{app}.png", f"{app}_SC.png", f"{app}_SCD.png"):
            data = (self.prog / f).read_bytes()
            self.assertEqual((data[24], data[25]), (8, 6), f"{f}: 8-bit RGBA like the factory icons (docs/25 §2.2)")

    def test_every_icon_the_layout_draws_is_shipped(self):
        out = self.tmp / "media-out"
        subprocess.run([str(ROOT / "media" / "build.sh"), str(out)], check=True, capture_output=True)
        draw = self.tmp / "draw"
        subprocess.run(["mono", str(out / "Media.Harness.exe"), str(draw)], check=True, capture_output=True)
        stems = set()
        for name in json.loads((draw / "index.json").read_text()):
            for op in json.loads((draw / f"{name}.json").read_text())["ops"]:
                if op["k"] == "image" and not name.startswith("radio_"):       # the Radio screen is not in the app yet
                    stems.add(op["src"])
        self.assertTrue(stems)
        self.assertEqual(stems - set(build_media_app.shipped_images(self.prog / "ICONS")), set())

    def test_images_are_looked_for_beside_the_exe(self):
        """A2 on 2026-12-25: the stick probe looked for them in its log folder and drew none."""
        src = (ROOT / "src" / "MediaApp" / "MediaApp.cs").read_text()
        self.assertEqual(re.findall(r"Pictures\.LoadAhead\((.+)\);", src), ['Path.Combine(AppDir(), "ICONS")'])

    def test_images_go_through_the_factory_cache(self):
        """GraphicsContext.DrawImage copies every pixel at every paint: 300 ms a frame on the unit (A2, 2026-12-25)."""
        src = (ROOT / "src" / "MediaApp" / "MediaApp.cs").read_text()
        self.assertNotIn("gfx.DrawImage", src)
        self.assertNotIn("replaceNativeImage", src)
        self.assertEqual(re.findall(r"\.Draw\(gfx, [^;]*;", src), [".Draw(gfx, op)) break;", ".Draw(gfx, op.X, op.Y);"],
                         "whole images only: the unit ignores the source position of a cached one (0.16.0 on the unit, 2026-12-25)")

    def test_getting_ready_unseen_leaves_the_image_cache_alone(self):
        """ImageResourceCache reads its size once, on first use, and files a refused upload under number 0: without the focus either would
        spoil every picture of the process (docs/59 §12, STATIC)."""
        src = (ROOT / "src" / "MediaApp" / "MediaApp.cs").read_text()
        body = src[src.index("private void Warm("):src.index("/// <summary>Worker thread: show the new picture now")]
        self.assertEqual(re.findall(r"\w*\.?Draw\([^;]*;", body), ["Draw(null, nothing);"], "an empty text: returns before it draws")
        self.assertIn('nothing.Text = "";', body)
        self.assertNotRegex(body, r"GraphicsContext|InvalidateWidget|ImageResourceCache|\bgfx\b")
        self.assertIn("if (op.Text.Length == 0) break;", src)
        self.assertIn("if (worker.Unseen && ", src, "only while the app waits")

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

    def test_status_icons_sit_on_their_tone_background(self):
        """Each status icon is cut from bg_msg_TONE_n: drawn on any other background (or theme) its square would show."""
        tones = json.loads((ROOT / "media" / "mockup" / "out" / "design_manifest.json").read_text())["status_tones"]
        out = self.tmp / "media-out3"
        subprocess.run([str(ROOT / "media" / "build.sh"), str(out)], check=True, capture_output=True)
        draw = self.tmp / "draw3"
        subprocess.run(["mono", str(out / "Media.Harness.exe"), str(draw)], check=True, capture_output=True)
        seen = 0
        for name in json.loads((draw / "index.json").read_text()):
            srcs = [op["src"] for op in json.loads((draw / f"{name}.json").read_text())["ops"] if op["k"] == "image"]
            for src in srcs:
                if src in tones:
                    self.assertEqual(srcs[0], f"bg_msg_{tones[src]}_{src[-1]}", f"{name}: {src}")
                    seen += 1
        self.assertGreater(seen, 6)

    def test_accents_match_the_design(self):
        """The runtime accent (progress, meter) must be the colour the images were drawn with, in both themes."""
        themes = json.loads((ROOT / "media" / "mockup" / "out" / "design_manifest.json").read_text())["themes"]
        src = (ROOT / "media" / "core" / "Palette.cs").read_text()
        for sfx in ("n", "d"):
            block = re.search(r'p\.Suffix = "_%s";.*?Accents = new uint\[\] \{([^}]*)\}' % sfx, src, re.S).group(1)
            cs = ["#" + h[4:].lower() for h in re.findall(r"0x[0-9A-Fa-f]{8}", block)]
            self.assertEqual(cs, themes[sfx]["accents"], sfx)

    def test_text_on_images_is_readable(self):
        """WCAG AA (4.5:1) in sunlight: accents as text on the background, white text and artwork on tiles and buttons."""
        def lum(h):
            ch = [int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)]
            r, g, b = [c / 12.92 if c <= 0.03928 else ((c + 0.055) / 1.055) ** 2.4 for c in ch]
            return 0.2126 * r + 0.7152 * g + 0.0722 * b

        def contrast(a, b):
            hi, lo = sorted((lum(a), lum(b)), reverse=True)
            return (hi + 0.05) / (lo + 0.05)

        day = json.loads((ROOT / "media" / "mockup" / "out" / "design_manifest.json").read_text())["themes"]["d"]
        for accent in day["accents"]:
            for bg in day["bg"]:
                self.assertGreaterEqual(contrast(accent, bg), 4.5, f"{accent} on {bg}")
        for top, _ in day["tiles"]:
            self.assertGreaterEqual(contrast("#ffffff", top), 4.5, f"white on tile {top}")
        night = json.loads((ROOT / "media" / "mockup" / "out" / "design_manifest.json").read_text())["themes"]["n"]
        for top, _ in night["tiles"]:
            self.assertGreaterEqual(contrast("#e1e4ea", top), 4.5, f"TileFg2 on night tile {top}")

    def test_both_themes_have_the_same_images(self):
        shipped = set(build_media_app.shipped_images(self.prog / "ICONS")) - {"cf_sheet_n", "cf_sheet_d"}
        shipped = {s for s in shipped if not s.startswith(("dna_", "pk_"))}
        night = {s[:-2] for s in shipped if s.endswith("_n")}
        self.assertEqual(night, {s[:-2] for s in shipped if s.endswith("_d")})
        self.assertEqual(len(night), 58 + 8, "the design's, and eight ready-made parts of the ring")

    def test_the_pictures_of_the_dna_popups_and_parking_radar_are_shipped(self):
        self.assertEqual({p.name for p in (self.prog / "ICONS").glob("dna_*.png")}, {p.name for p in build_media_app.DNA.glob("dna_*.png")})
        self.assertGreater(len(list(build_media_app.DNA.glob("dna_*.png"))), 40)
        self.assertEqual({p.name for p in (self.prog / "ICONS").glob("pk_*.png")}, {p.name for p in build_media_app.PARKING.glob("pk_*.png")})
        self.assertEqual(len(list(build_media_app.PARKING.glob("pk_*.png"))), 24)
        self.assertEqual(list((self.prog / "ICONS").glob("ev_*.png")), [], "the engine's pop-ups are DRIVE's")

    def test_of_the_car_it_only_reads_and_the_stick_test_not_even_that(self):
        """docs/01 rule 1: the same three calls as DRIVE's (src/Common/CarReader.cs)."""
        il, _ = build_media_app.factory_calls(self.prog / f"{build_media_app.APP}.exe")
        self.assertEqual(set(re.findall(r"(?:call|callvirt|newobj|ldftn) +.*\[Continental\.VehicleBus\][\w./]+::([\w.']+)\(", il)), READS)
        src = (ROOT / "src" / "MediaApp" / "MediaApp.cs").read_text()
        self.assertEqual(re.findall(r"car = (.+);", src)[0], "probe ? MadeUpCar() : RealCar()")
        self.assertEqual((src.count("new SimulatedCar()"), src.count("new CarReader(")), (1, 1))

    def test_il_calls_only_proven_factory_members(self):
        il, called = build_media_app.factory_calls(self.prog / f"{build_media_app.APP}.exe")
        self.assertIn("GetTimePosition", called, "IL parse broke")
        self.assertEqual(called - PROVEN, set())
        self.assertFalse(re.search(r"Continental\.(Media|Audio)\][^:]*::(SetVolume|SetMute|SetTime|SetRandom|SetRepeat|SetSource|Seek|BrowseFolder|BrowseMeta|GetAlbumArt|PlaySelected)", il))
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

    def test_radio_only_asks_whether_a_phone_is_there(self):
        lines, calls = self.poll(FAKE_SOURCE="ENTERTAINMENT_TUNER_AM")
        self.assertIn("src=Radio deck=Unknown", lines[0])
        self.assertEqual(set(calls), {"Media.createInstance(BT_MEDIA,True)", "Media.GetDeckStatus"})

    def test_bluetooth_uses_the_browsing_player(self):
        lines, calls = self.poll(FAKE_SOURCE="ENTERTAINMENT_BT", FAKE_DECK="LOAD_CONNECT", FAKE_TRACKS="0")
        self.assertIn("src=Bluetooth deck=Loading", lines[0])
        self.assertIn("Media.createInstance(BT_MEDIA,True)", calls, "titles need a player created with browsing (docs/58 §9)")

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


RADIO_PENDING = {"'.ctor'", "get_AmFmTunerState", "GetStationInfo", "GetSignalInfo", "GetRdsRadioText", "GetAmPresetListSize",
                 "GetFmPresetListSize", "GetAmPresetList", "GetFmPresetList"}


@unittest.skipUnless(HAVE_REFS and HAVE_MONO, "reference assemblies or mcs missing")
class RadioReaderPending(unittest.TestCase):
    """docs/60: the radio reader is written and rehearsed, but stays out of the app until its reads are proven."""

    def test_compiles_against_the_units_broadcast_assembly_and_calls_only_reads(self):
        with tempfile.TemporaryDirectory() as tmp:
            dll = Path(tmp) / "RadioReader.dll"
            refs = [build_media_app.REFS / f for f in ("GAC_MSCORLIB_V3_5_0_0_CNEUTRAL_1.DLL", "GAC_SYSTEM_V3_5_0_0_CNEUTRAL_1.DLL",
                                                 "GAC_CONTINENTAL.BROADCAST_V1_0_0_0_CNEUTRAL_1.DLL")]
            core = sorted(str(p) for p in (ROOT / "navlink" / "core").glob("*.cs")) + sorted(str(p) for p in (ROOT / "media" / "core").glob("*.cs"))
            mcs("-noconfig", "-nostdlib+", "-target:library", "-langversion:ISO-2", "-out:" + str(dll), *["-r:" + str(r) for r in refs],
                str(ROOT / "src" / "MediaApp" / "pending" / "RadioReader.cs"), *core)
            shutil.copy(dll, Path(tmp) / "x")
            build_media_app.stage_refs(tmp)
            il = build_media_app.disassemble(dll)
        called = set(re.findall(r"(?:call|callvirt|newobj) +.*\[Continental\.Broadcast\]Continental\.[\w./]+::([A-Za-z_.']+)\(", il))
        self.assertIn("GetStationInfo", called, "IL parse broke")
        self.assertEqual(called - RADIO_PENDING, set())

    def test_the_app_does_not_contain_it_yet(self):
        self.assertNotIn(str(ROOT / "src" / "MediaApp" / "pending" / "RadioReader.cs"), build_media_app.sources())
        with tempfile.TemporaryDirectory() as tmp:
            prog = build_media_app.build(tmp)
            il, _ = build_media_app.factory_calls(prog / f"{build_media_app.APP}.exe")
        self.assertNotIn("[Continental.Broadcast]", il)


@unittest.skipUnless(HAVE_MONO, "mono/mcs not installed")
class RadioOrMedia(unittest.TestCase):
    """docs/60 §5: the app's own wiring picks the screen by the entertainment source; the tuner comes from FAKE_FM etc."""
    DRIVER = r'''
using System;
using Media.Core;
public static class Driver
{
    public static int Main(string[] a)
    {
        Vp2Media.MediaSession s = new Vp2Media.MediaSession(new Vp2Media.Wiring(IntPtr.Zero, delegate(string l) { }, null), delegate(string l) { });
        s.Open();
        bool changed;
        for (int i = 0; i < 3; i++) { s.Turn(i * 6000, new DateTime(2026, 12, 25, 12, 0, 0), out changed); }
        RadioModel r = s.Frame.Radio;
        Console.WriteLine(s.Frame.Name + (r == null ? " " + s.Frame.Media.Message + s.Frame.Media.Counter : " " + r.BandLabel + " " + r.FreqValue + " " + r.Name));
        return 0;
    }
}'''

    def screens(self, switches, envs):
        with tempfile.TemporaryDirectory() as tmp:
            t = Path(tmp)
            win = "-r:" + str(t / "FakeWin.dll")
            mcs("-target:library", "-out:" + str(t / "FakeWin.dll"), str(FAKE / "FakeWin.cs"))
            mcs("-target:library", win, "-out:" + str(t / "Continental.Media.dll"), str(FAKE / "FakeMedia.cs"))
            for n in ("Audio", "Broadcast"):
                mcs("-target:library", win, f"-define:FAKE_{n.upper()}", "-out:" + str(t / f"Continental.{n}.dll"), str(FAKE / "FakeAudioBroadcast.cs"))
            (t / "Driver.cs").write_text(self.DRIVER)
            files = build_media_app.off_car(switches)
            mcs("-out:" + str(t / "Driver.exe"), *[f"-define:{s}" for s in switches],
                *["-r:" + str(t / f"Continental.{n}.dll") for n in ("Media", "Audio", "Broadcast")], str(t / "Driver.cs"), *files)
            out = []
            for env in envs:
                r = subprocess.run(["mono", str(t / "Driver.exe")], env=dict(os.environ, **env), capture_output=True, text=True, timeout=60)
                self.assertEqual(r.returncode, 0, r.stderr)
                out.append(r.stdout.strip())
            return out

    FM = {"FAKE_SOURCE": "ENTERTAINMENT_TUNER_FM", "FAKE_FM": "1"}
    AM = {"FAKE_SOURCE": "ENTERTAINMENT_TUNER_AM"}
    USB = {"FAKE_SOURCE": "ENTERTAINMENT_USB"}

    def test_with_the_radio_switch(self):
        self.assertEqual(self.screens(["VP2_RADIO"], [self.FM, dict(self.FM, FAKE_TUNING="1"), self.AM, self.USB]),
                         ["RadioStation FM 102.5 RTL102.5", "RadioTuning FM 102.5 Sintonizzazione…", "RadioStation AM 576 Nessun nome stazione",
                          "Track 1 di 4"])

    def test_as_shipped_the_radio_is_only_named(self):
        self.assertEqual(self.screens([], [self.FM, self.USB]), ["OtherSource È attiva la radio", "Track 1 di 4"])


@unittest.skipUnless(HAVE_MONO, "mono/mcs not installed")
class RadioReaderAgainstFakes(unittest.TestCase):
    DRIVER = r'''
using System;
using Media.Core;
using NavLink.Core;
public static class Driver
{
    public static int Main(string[] a)
    {
        Vp2Media.RadioReader rr = new Vp2Media.RadioReader();
        RadioReading r = rr.Poll(a[0] == "on");
        MediaContext c = new MediaContext(); c.Language = Lang.It;
        RadioModel m = RadioDisplay.Build(r, c);
        string[] p = new string[r.Presets.Count];
        for (int i = 0; i < p.Length; i++) p[i] = r.Presets[i].Empty ? "-" : r.Presets[i].Name + "@" + r.Presets[i].Frequency;
        Console.WriteLine("ok=" + r.ServiceOk + " active=" + r.RadioActive + " band=" + r.Band + " f=" + r.Frequency + " tuning=" + r.Tuning
            + " ps=" + r.Ps + " rt=" + r.RadioText + " sig=" + r.Signal + " presets=" + string.Join(",", p)
            + " | screen=" + m.Kind + " freq=" + m.FreqValue + " " + m.FreqUnit + " name=" + m.Name + " sel=" + m.PresetSelected);
        return 0;
    }
}'''

    @classmethod
    def setUpClass(cls):
        cls.tmp = Path(tempfile.mkdtemp(prefix="radiofake-"))
        t = cls.tmp
        mcs("-target:library", "-out:" + str(t / "FakeWin.dll"), str(FAKE / "FakeWin.cs"))
        mcs("-target:library", "-r:" + str(t / "FakeWin.dll"), "-define:FAKE_BROADCAST", "-out:" + str(t / "Continental.Broadcast.dll"),
            str(FAKE / "FakeAudioBroadcast.cs"))
        (t / "Driver.cs").write_text(cls.DRIVER)
        core = sorted(str(p) for p in (ROOT / "navlink" / "core").glob("*.cs")) + sorted(str(p) for p in (ROOT / "media" / "core").glob("*.cs"))
        mcs("-out:" + str(t / "Driver.exe"), "-r:" + str(t / "Continental.Broadcast.dll"), str(t / "Driver.cs"),
            str(ROOT / "src" / "MediaApp" / "pending" / "RadioReader.cs"), *core)

    @classmethod
    def tearDownClass(cls):
        shutil.rmtree(cls.tmp, ignore_errors=True)

    def run_driver(self, active="on", **env):
        e = dict(os.environ)
        e.update(env)
        r = subprocess.run(["mono", str(self.tmp / "Driver.exe"), active], env=e, capture_output=True, text=True, timeout=60)
        self.assertEqual(r.returncode, 0, r.stderr)
        return r.stdout.strip()

    def test_the_units_am_station(self):
        out = self.run_driver()
        self.assertIn("band=AM f=576 tuning=False", out)
        self.assertIn("presets=-,-,-", out)
        self.assertIn("screen=Station freq=576 kHz name=Nessun nome stazione", out)

    def test_fm_with_rds_and_presets_in_every_unit(self):
        for raw in ("102500", "10250", "1025"):
            out = self.run_driver(FAKE_FM="1", FAKE_FM_KHZ=raw)
            self.assertIn(f"band=FM f={raw}", out)
            self.assertIn("ps=RTL102.5 rt=Ora in onda: Vasco Rossi sig=80", out)
            self.assertIn("freq=102.5 MHz name=RTL102.5 sel=1", out, raw)

    def test_tuning_and_inactive(self):
        self.assertIn("screen=Tuning", self.run_driver(FAKE_FM="1", FAKE_TUNING="1"))
        out = self.run_driver("off")
        self.assertIn("active=False band=Unknown f=-1", out)
        self.assertIn("screen=NotActive", out)
