"""Off-car rehearsal of src/SvcProbe/Svc.cs against fake Continental SDK assemblies under Mono (docs/58 §5).

The fakes (src/SvcProbe/fake/) copy what the unit did on 2026-12-25: the native media player is reused per type, the
playlist fills asynchronously, and reading it before it is filled ends the process at once. A new factory-service call
goes to the car only after it has run here (docs/01 hard rule 9).
"""
import os
import re
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))
import vp2lock  # noqa: E402

SVC = ROOT / "src" / "SvcProbe" / "Svc.cs"
WATCHDOG = ROOT / "src" / "Common" / "Watchdog.cs"
FAKE = ROOT / "src" / "SvcProbe" / "fake"
REFS = Path.home() / "research" / "vp2" / "phaseZ" / "refs"
HAVE_MONO = shutil.which("mono") and shutil.which("mcs")

# Every factory member Svc may call. Anything else in its IL (Set*, Seek, Register*, PlaySelectedBrowsedItem, ...)
# fails test_il_calls_only_allowed_members.
ALLOWED = {
    "'.ctor'", "createInstance", "getAudioCoreInterface", "BrowseCurrentPlaylist",
    "GetCurrentPlaylist", "GetCurrentPlaylistInfo", "GetBrowsingCapabilities", "GetBrowsingControl",
    "GetAlbumArt", "GetAlbumArtData",
    "GetDeviceInfo", "GetDeckStatus", "GetDeckEvent", "GetMediaEvent", "GetTrackInformation", "GetTrackPosition",
    "GetTimeInformation", "GetTimePosition", "GetRandomMode", "GetRepeatMode",
    "GetEntertainmentSourceAvailability", "get_CurrentEntertainmentAudioSource", "get_CurrentEntertainmentSourceState",
    "get_CurrentInformationAudioSource", "get_CurrentInformationSourceState", "get_CurrentMuteState",
    "get_CurrentVolume", "get_MaxVolume", "get_MaxVolumeForApps",
    "get_AmFmTunerState", "GetStationInfo", "GetSignalInfo", "GetRdsRadioText", "GetRdsDateTime",
    "GetAmPresetListSize", "GetFmPresetListSize", "GetFmStationListSize", "GetAmPresetList", "GetFmPresetList",
    "GetFmStationList",
    # R1c listen: only inside listen:, always undone in finally (tested below)
    "RegisterAudioClient", "UnregisterAudioClient", "RegisterMediaPlayerClient", "UnregisterMediaPlayerClient",
}

# What crashed the unit on 2026-12-25: rows count from 1, and the probe read from row 0 (docs/58 §8).
ROW_ONE = "req.Start = 1; req.NumberOfResults = Math.Min("
ROW_ZERO = "req.Start = 0; req.NumberOfResults = Math.Min("
GUARD = "if (info.NumberOfResults == 0) {"


def mcs(*args):
    r = subprocess.run(["mcs"] + list(args), capture_output=True, text=True)
    if r.returncode:
        raise AssertionError("mcs failed:\n" + r.stdout + r.stderr)


@unittest.skipUnless(HAVE_MONO, "mono/mcs not installed")
class SvcAgainstFakes(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.tmp = Path(tempfile.mkdtemp(prefix="svcfake-"))
        win = "-r:" + str(cls.tmp / "FakeWin.dll")
        mcs("-target:library", "-out:" + str(cls.tmp / "FakeWin.dll"), str(FAKE / "FakeWin.cs"))
        mcs("-target:library", win, "-out:" + str(cls.tmp / "Continental.Media.dll"), str(FAKE / "FakeMedia.cs"))
        for name, define in (("Audio", "FAKE_AUDIO"), ("Broadcast", "FAKE_BROADCAST")):
            mcs("-target:library", win, "-define:" + define, "-out:" + str(cls.tmp / f"Continental.{name}.dll"),
                str(FAKE / "FakeAudioBroadcast.cs"))
        cls.build(SVC.read_text(), "Svc.exe")

    @classmethod
    def tearDownClass(cls):
        shutil.rmtree(cls.tmp, ignore_errors=True)

    @classmethod
    def build(cls, source, exe):
        src = cls.tmp / (exe + ".cs")
        src.write_text(source)
        mcs("-define:FAKE_WIN", "-out:" + str(cls.tmp / exe), "-r:" + str(cls.tmp / "FakeWin.dll"),
            *["-r:" + str(cls.tmp / f"Continental.{n}.dll") for n in ("Media", "Audio", "Broadcast")], str(src), str(WATCHDOG))

    def run_svc(self, *steps, exe="Svc.exe", **env):
        out = Path(tempfile.mkdtemp(dir=self.tmp))
        calls = out / "calls.txt"
        e = dict(os.environ, FAKE_CALLS=str(calls), FAKE_FILL_MS="300", FAKE_ART_MS="300")
        e.update(env)
        r = subprocess.run(["mono", str(self.tmp / exe), str(out)] + list(steps), env=e, capture_output=True,
                           text=True, timeout=90)
        log = (out / "SVC_LOG.TXT").read_text(encoding="utf-8", errors="replace")
        made = calls.read_text().split() if calls.exists() else []
        return r, log, made, out

    def test_meta_waits_for_the_list_then_reads_titles_and_cover(self):
        r, log, calls, out = self.run_svc("meta:USB_MTP_IPOD")
        self.assertEqual(r.returncode, 0, log)
        self.assertIn("end fails=0", log)
        for title in ("Prova Uno", "Prova Due è", "Prova Tre", "Prova Quattro"):
            self.assertIn(f'TitleName="{title}"', log)
        self.assertEqual(calls.count("Media.GetCurrentPlaylist"), 1)
        self.assertEqual(calls.count("Media.BrowseCurrentPlaylist"), 1)
        self.assertEqual(calls.count("Media.GetAlbumArt"), 1, "one album art request per run (docs/58 §5)")
        art = out / "ART_USB_MTP_IPOD.BIN"
        self.assertEqual(art.stat().st_size, 3091)
        self.assertEqual(art.read_bytes()[:2], b"\xff\xd8")
        self.assertEqual(vp2lock.problems(out), [])

    def test_list_that_never_fills_is_never_read(self):
        r, log, calls, out = self.run_svc("meta:USB_MTP_IPOD", FAKE_NEVER_FILL="1")
        self.assertIn("playlist not ready: GetCurrentPlaylist skipped", log)
        self.assertNotIn("Media.GetCurrentPlaylist", calls)
        self.assertIn("end fails=1", log)
        self.assertEqual(vp2lock.problems(out), [], "a clean end, even with a fail, must not lock")

    def test_browsing_after_a_plain_player_in_the_same_process_fails_safely(self):
        r, log, calls, out = self.run_svc("media:USB_MTP_IPOD", "meta:USB_MTP_IPOD")
        self.assertIn('BrowseCurrentPlaylist (', log)
        self.assertIn('"GENERAL_ERROR handle=0"', log)
        self.assertNotIn("Media.GetCurrentPlaylist", calls)
        self.assertIn("end fails=0", log)

    def test_reading_row_zero_or_an_empty_list_dies_and_locks(self):
        """The 2026-12-25 crash (row 0), and a read with no rows stored: the fake must kill both, and the lock must notice."""
        src = SVC.read_text()
        self.assertEqual(src.count(ROW_ONE), 2)
        self.assertEqual(src.count(GUARD), 2)
        self.build(src.replace(ROW_ONE, ROW_ZERO), "SvcRow0.exe")
        self.build(src.replace(GUARD, "if (false) {"), "SvcEmpty.exe")
        self.dies("SvcRow0.exe", "meta:USB_MTP_IPOD:list")
        self.dies("SvcRow0.exe", "evmeta:USB_MTP_IPOD:5:list")
        self.dies("SvcEmpty.exe", "meta:USB_MTP_IPOD:list", FAKE_NEVER_FILL="1")

    def dies(self, exe, step, **env):
        r, log, calls, out = self.run_svc(step, exe=exe, **env)
        self.assertNotEqual(r.returncode, 0)
        self.assertNotIn("end fails=", log)
        self.assertTrue(log.rstrip().endswith("> GetCurrentPlaylist"), "the pre-call line must name the fatal call")
        found = vp2lock.problems(out)
        self.assertEqual(len(found), 1)
        self.assertIn("no end line", found[0])

    def test_listen_media_logs_notifications_and_always_unregisters(self):
        r, log, calls, out = self.run_svc("listen:USB_MTP_IPOD:3")
        self.assertEqual(r.returncode, 0, log)
        self.assertIn("msg WM_MEDIA_CTRL_DECK_STATUS w=0x0", log)
        self.assertGreaterEqual(log.count("msg WM_MEDIA_CTRL_TIME_POSITION"), 2)
        self.assertIn("createInstance(USB_MTP_IPOD,True)", calls[0])
        self.assertEqual(calls[-1], "Media.UnregisterMediaPlayerClient")
        self.assertIn("end fails=0", log)
        self.assertEqual(vp2lock.problems(out), [])

    def test_listen_audio(self):
        r, log, calls, out = self.run_svc("listen:audio:1")
        self.assertIn("msg WM_AUDIO_ENT_SRC_STATE_CHANGED w=0x3", log)
        self.assertIn("UnregisterAudioClient (", log)
        self.assertIn("end fails=0", log)

    def test_listen_then_meta_in_one_process_sees_the_ready_messages(self):
        """The browsing player made by listen is reused by meta (native cache), so meta works after it."""
        r, log, calls, out = self.run_svc("listen:USB_MTP_IPOD:1", "meta:USB_MTP_IPOD")
        self.assertIn('BrowseCurrentPlaylist (', log)
        self.assertIn('"NO_ERROR handle=64201"', log)
        self.assertIn('TitleName="Prova Quattro"', log)

    def test_evmeta_reads_only_after_the_messages(self):
        """docs/57 run 4: playlist and cover are read once each, after their own message, and the client is unregistered."""
        r, log, calls, out = self.run_svc("evmeta:USB_MTP_IPOD:5")
        self.assertEqual(r.returncode, 0, log)
        self.assertIn('TitleName="Prova Due è"', log)
        self.assertEqual((out / "ART_USB_MTP_IPOD.BIN").stat().st_size, 3091)
        self.assertLess(log.index("msg WM_MEDIA_BROWSE_CURRENT_PLAYLIST"), log.index("> GetCurrentPlaylistInfo"))
        self.assertLess(log.index("msg WM_MEDIA_CTRL_ALBUM_ART"), log.index("> GetAlbumArtData"))
        for once in ("BrowseCurrentPlaylist", "GetCurrentPlaylistInfo", "GetCurrentPlaylist", "GetAlbumArt", "GetAlbumArtData"):
            self.assertEqual(calls.count("Media." + once), 1, once)
        self.assertEqual(calls[-1], "Media.UnregisterMediaPlayerClient")
        self.assertEqual(vp2lock.problems(out), [])

    def test_evmeta_without_messages_reads_nothing(self):
        r, log, calls, out = self.run_svc("evmeta:USB_MTP_IPOD:1", FAKE_NEVER_FILL="1", FAKE_ART_MS="5000")
        self.assertIn("no ready message: GetCurrentPlaylist skipped", log)
        self.assertIn("no art message: GetAlbumArtData skipped", log)
        self.assertNotIn("Media.GetCurrentPlaylist", calls)
        self.assertNotIn("Media.GetAlbumArtData", calls)
        self.assertEqual(calls[-1], "Media.UnregisterMediaPlayerClient")
        self.assertIn("end fails=2", log)
        self.assertEqual(vp2lock.problems(out), [], "a clean end must not lock")

    def test_bluetooth_asks_for_one_row_and_gets_all_three_texts(self):
        for step in ("meta:BT_MEDIA:list", "evmeta:BT_MEDIA:5:list"):
            r, log, calls, out = self.run_svc(step, FAKE_TRACKS="12")
            self.assertEqual(r.returncode, 0, log)
            self.assertIn('AlbumName="R1b Test", ArtistName="VP2 Probe"', log)
            self.assertIn('TitleName="Prova Uno"', log)
            self.assertNotIn("Prova Due", log)
        self.build(SVC.read_text().replace("if (type == MediaPlayerTypes.MediaType.BT_MEDIA) return 1;", ""), "SvcRows.exe")
        self.dies("SvcRows.exe", "meta:BT_MEDIA:list", FAKE_TRACKS="12")

    def test_usb_asks_for_the_title_only(self):
        r, log, calls, out = self.run_svc("meta:USB_MTP_IPOD:list")
        self.assertIn('AlbumName=null, ArtistName=null', log)

    def test_one_half_of_meta_makes_only_its_own_calls(self):
        for step in ("meta:USB_MTP_IPOD", "evmeta:USB_MTP_IPOD:5"):
            r, log, calls, out = self.run_svc(step + ":list")
            self.assertIn('TitleName="Prova Uno"', log)
            self.assertFalse([c for c in calls if "AlbumArt" in c], step)
            r, log, calls, out = self.run_svc(step + ":art")
            self.assertTrue((out / "ART_USB_MTP_IPOD.BIN").exists(), log)
            self.assertFalse([c for c in calls if "Playlist" in c or "Brows" in c], step)

    def test_a_booting_unit_is_left_alone_and_locks(self):
        """A reset re-runs the attached stick at boot: no factory call before 3 minutes of uptime."""
        r, log, calls, out = self.run_svc("meta:USB_MTP_IPOD", FAKE_UPTIME_MS="20000")
        self.assertEqual(calls, [])
        self.assertIn("ABORT: uptime 20 s", log)
        self.assertTrue(vp2lock.problems(out))

    def test_every_call_is_announced_before_it_runs(self):
        r, log, calls, out = self.run_svc("audio", "media:USB_MTP_IPOD")
        names = re.findall(r" > (.+)$", log, re.M)
        done = re.findall(r"\d \d\d:\d\d:\d\d\.\d{3} (?!> |== |start |end )(.+?) \(\d+ ms\)", log)
        self.assertGreater(len(names), 20)
        self.assertEqual(names, done)


@unittest.skipUnless(shutil.which("monodis") and shutil.which("mcs") and REFS.is_dir(), "monodis or the reference assemblies missing")
class SvcIlAgainstRealRefs(unittest.TestCase):
    def test_il_calls_only_allowed_members(self):
        sys.path.insert(0, str(ROOT / "tools"))
        import vp2shot
        with tempfile.TemporaryDirectory() as tmp:
            exe = Path(tmp) / "Svc.exe"
            vp2shot.build_exe(exe, vp2shot.SVC_SRC, vp2shot.SVC_REFS)
            for ref in vp2shot.SVC_REFS:
                shutil.copy(ref, tmp)
                name = re.search(r"CONTINENTAL\.(\w+)_V", ref.name).group(1).capitalize()
                shutil.copy(ref, Path(tmp) / f"Continental.{name}.dll")
            import build_media_app
            il = build_media_app.disassemble(exe)
        called = set(re.findall(r"(?:call|callvirt|newobj|ldftn) +.*\[Continental\.\w+\]Continental\.[\w./]+::([A-Za-z_.']+)\(", il))
        self.assertTrue(called, "no factory calls found: IL parse broke")
        self.assertEqual(called - ALLOWED, set())
        self.assertNotIn("InitializeArray", il)


if __name__ == "__main__":
    unittest.main()
