"""VP2Media rehearsed off-car with every pending switch on (docs/01 rule 9): the app's own Wiring, FactoryReader, pending
readers and MediaEngine against the scripted fake unit on a virtual clock (src/MediaApp/rehearsal/, src/SvcProbe/fake/).
The IL tests keep the pending calls out of the shipped app and check their signatures against the unit's assemblies."""
import re
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))
sys.path.insert(0, str(ROOT / "tools" / "tests"))
import build_media_app as app  # noqa: E402
from test_media_app import FAKE, HAVE_MONO, HAVE_REFS, PROVEN, mcs  # noqa: E402

# What each switch may add to the EXE. Nothing else, and nothing at all without the switch.
PENDING_CALLS = {
    "VP2_EVENTS": {"RegisterAudioClient", "UnregisterAudioClient", "RegisterMediaPlayerClient", "UnregisterMediaPlayerClient",
                   "GetBrowsingControl", "BrowseCurrentPlaylist", "GetCurrentPlaylistInfo", "GetCurrentPlaylist"},
    "VP2_ART": {"GetAlbumArt", "GetAlbumArtData"},
    "VP2_MEDIA_COMMANDS": {"SetDeckStatus", "SetTrackPosition"},
    "VP2_RADIO_COMMANDS": {"'.ctor'", "Seek", "SetPreset"},
    "VP2_RADIO": {"'.ctor'", "get_AmFmTunerState", "GetStationInfo", "GetSignalInfo", "GetRdsRadioText", "GetAmPresetListSize",
                  "GetFmPresetListSize", "GetAmPresetList", "GetFmPresetList"},
}


@unittest.skipUnless(HAVE_MONO, "mono/mcs not installed")
class Rehearsal(unittest.TestCase):
    def run_rehearsal(self, switches, only=None):
        with tempfile.TemporaryDirectory(prefix="rehearsal-") as tmp:
            t = Path(tmp)
            win = "-r:" + str(t / "FakeWin.dll")
            mcs("-target:library", "-out:" + str(t / "FakeWin.dll"), str(FAKE / "FakeWin.cs"))
            mcs("-target:library", win, "-out:" + str(t / "Continental.Media.dll"), str(FAKE / "FakeMedia.cs"))
            for name in ("Audio", "Broadcast"):
                mcs("-target:library", win, f"-define:FAKE_{name.upper()}", "-out:" + str(t / f"Continental.{name}.dll"),
                    str(FAKE / "FakeAudioBroadcast.cs"))
            files = [f for f in app.sources(switches) if Path(f).name not in ("MediaApp.cs", "ArtImages.cs", "Watchdog.cs")]
            files += [str(p) for p in sorted((ROOT / "src" / "MediaApp" / "rehearsal").glob("*.cs"))]
            files.append(str(ROOT / "navlink" / "tests" / "TestFramework.cs"))
            mcs("-out:" + str(t / "Rehearsal.exe"), win, *[f"-define:{s}" for s in switches],
                *["-r:" + str(t / f"Continental.{n}.dll") for n in ("Media", "Audio", "Broadcast")], *files)
            r = subprocess.run(["mono", str(t / "Rehearsal.exe"), "."] + ([only] if only else []), capture_output=True, text=True,
                               timeout=900, cwd=tmp)
        bad = [l for l in r.stdout.splitlines() if not l.startswith("PASS ")]
        self.assertEqual(r.returncode, 0, "\n".join(bad) + r.stderr)
        print("\n".join(l for l in bad if l.startswith(("seed ", "double skip"))))
        return r.stdout

    def test_every_scenario_with_all_switches(self):
        self.assertGreater(self.run_rehearsal(list(app.PENDING)).count("PASS "), 20)

    def test_soak_and_worker_as_shipped(self):
        """The same drives with no switch: polling only, no titles, as the app is installed."""
        for only in ("Soak", "Worker"):
            self.assertGreater(self.run_rehearsal([], only).count("PASS "), 3)


@unittest.skipUnless(HAVE_REFS and HAVE_MONO, "reference assemblies or mcs missing")
class PendingSwitches(unittest.TestCase):
    def calls(self, switches):
        with tempfile.TemporaryDirectory() as tmp:
            exe = Path(tmp) / "x.exe"
            app.compile_exe(exe, switches)
            return app.factory_calls(exe)

    def test_each_switch_compiles_against_the_units_assemblies_and_adds_only_its_calls(self):
        self.assertEqual(set(app.PENDING), set(PENDING_CALLS))
        for switch, allowed in PENDING_CALLS.items():
            il, called = self.calls([switch])
            self.assertEqual(called - PROVEN, allowed, switch)

    def test_half_a_disassembly_is_refused(self):
        """monodis dies on a type it cannot load and leaves a dump that looks fine: that must never count as "no other calls"."""
        with tempfile.TemporaryDirectory() as tmp:
            exe = Path(tmp) / "x.exe"
            app.compile_exe(exe)
            with self.assertRaises(RuntimeError):
                app.disassemble(exe)          # without the reference assemblies next to it

    def test_the_shipped_build_has_none_of_them(self):
        il, called = self.calls([])
        for switch, names in PENDING_CALLS.items():
            self.assertEqual(called & names, set(), switch)
        src = (ROOT / "tools" / "build_media_app.py").read_text()
        body = src[src.index("def build("):]
        self.assertIsNone(re.search(r"switches|PENDING", body), "build() must not know the switches")
        wiring = (ROOT / "src" / "MediaApp" / "Wiring.cs").read_text()
        self.assertIn("public const bool ControlsEnabled = false;", wiring, "commands need the owner's go on the car (docs/57 R2)")
        for cs in (ROOT / "src" / "MediaApp").glob("*.cs"):
            self.assertNotRegex(cs.read_text(), r"(?m)^\s*#define", cs.name)


if __name__ == "__main__":
    unittest.main()
