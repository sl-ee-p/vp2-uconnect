"""docs/61 against the tools: every command of the checklist runs off-car (tools/car_dryrun.py) and shows what the "pass" column
promises; the failures the checklist describes look the way it says and lock or do not lock as it says."""
import re
import shutil
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))
import build_media_app  # noqa: E402
import car_dryrun  # noqa: E402

P = "python3 tools/vp2shot.py "
A = "python3 tools/vp2app.py "
READY = shutil.which("mono") and shutil.which("mcs") and shutil.which("ffmpeg") and build_media_app.REFS.is_dir()

# command -> what the checklist says a pass looks like (regular expressions, in this order in the output)
PASS = {
    "python3 tools/vp2stick.py status": ["adb-only"],
    "python3 tools/vp2lock.py status": ["2026-12-25"],
    "python3 tools/vp2stick.py unlock": ["USB power steady for 5 min: lock cleared"],
    P + "regs": ["R9_DONE.TXT: R_DONE", r"AppMgrSettings.reg [1-9]", r"AppsLUM.reg [1-9]", r"AppsRegSave_1.reg [1-9]", r"AppsRegSave_2.reg [1-9]"],
    P + "svc listen:audio:20": [r"RegisterAudioClient \(\d+ ms\) = True", r"listened \d+ ms, \d+ SDK messages", "UnregisterAudioClient .* = True", "end fails=0"],
    P + "svc wait:20000 listen:USB_MTP_IPOD:20 --music": ["RegisterMediaPlayerClient .* = True", "WM_MEDIA_CTRL_TIME_POSITION", "UnregisterMediaPlayerClient .* = True", "end fails=0"],
    P + "svc wait:25000 meta:USB_MTP_IPOD:list --music --wait 150": ["[ {]NumberOfResults=4", "ArtistName=null.*Prova Uno", "Prova Quattro", "end fails=0"],
    P + "svc wait:25000 meta:USB_MTP_IPOD:art --music --wait 150": ["GetAlbumArtData .* = SUCCESS", "bytes written .* = [1-9].*first bytes FF-D8", "end fails=0"],
    P + "svc wait:25000 evmeta:USB_MTP_IPOD:30:list --music --wait 150": [r"WM_MEDIA_BROWSE_CURRENT_PLAYLIST after \d+ ms", "Prova Uno", "Prova Quattro", "UnregisterMediaPlayerClient .* = True", "end fails=0"],
    P + "svc wait:3000 listen:BT_MEDIA:45": ["RegisterMediaPlayerClient .* = True", "listened", "UnregisterMediaPlayerClient .* = True", "end fails=0"],
    P + "svc wait:3000 evmeta:BT_MEDIA:20:list": [r"WM_MEDIA_BROWSE_CURRENT_PLAYLIST after \d+ ms", "NumberOfResults=1", "R1b Test.*VP2 Probe.*Prova Uno", "UnregisterMediaPlayerClient .* = True", "end fails=0"],
    P + "svc wait:25000 evmeta:USB_MTP_IPOD:30:art --music --wait 150": [r"WM_MEDIA_CTRL_ALBUM_ART after \d+ ms", "GetAlbumArtData .* = SUCCESS", "UnregisterMediaPlayerClient .* = True", "end fails=0"],
    A + "read": [r"(?i)UConnectApp\\APP_MANIFEST", "AppSCPosition = dword 00000001", "VP2Media: none", "end rc=0"],
    A + "install": ["checks passed", "files copied and compared: 120", "manifest written and read back: 28 values", "end rc=0"],
    A + "remove": ["removed", "end rc=0"],
}
# calls that have never run on the unit, and the one run of the list where each is made first
NEW_CALLS = {"RegisterAudioClient": 1, "UnregisterAudioClient": 1, "RegisterMediaPlayerClient": 2, "UnregisterMediaPlayerClient": 2,
             "GetCurrentPlaylist": 3, "GetAlbumArtData": 4}


@unittest.skipUnless(READY, "mono, ffmpeg or the reference assemblies missing")
class DryRun(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.context = car_dryrun.session()
        run, cls.unit = cls.context.__enter__()
        cls.run_cmd = staticmethod(run)

    @classmethod
    def tearDownClass(cls):
        cls.context.__exit__(None, None, None)

    def go(self, cmd, **env):
        self.unit.env = env
        try:
            return self.run_cmd(cmd)
        finally:
            self.unit.env = {}

    def in_order(self, patterns, text, cmd):
        at = 0
        for p in patterns:
            m = re.compile(p).search(text, at)
            self.assertTrue(m, f"{cmd}\nmissing: {p}\n{text}")
            at = m.end()

    def test_every_command_passes_as_the_checklist_says(self):
        seen = {}
        svc = 0
        for cmd in car_dryrun.commands():
            if "<" in cmd:
                continue                      # a placeholder for the operator
            text = self.go(cmd)
            self.assertNotIn("[exit", text, cmd)
            self.assertNotIn("MISSING", text, cmd)
            self.assertNotIn("STICK LOCK SET", text, cmd)
            if " svc " in cmd:
                svc += 1
                for call in re.findall(r"> (?:MediaPlayer\.)?(\w+)", text):
                    seen.setdefault(call, svc)
            if cmd in PASS:
                self.in_order(PASS[cmd], text, cmd)
        self.assertEqual(set(PASS) - set(car_dryrun.commands()), set(), "commands gone from the checklist")
        self.assertEqual({c: n for c, n in seen.items() if c in NEW_CALLS}, NEW_CALLS, "one new call per run (docs/01 rule 9)")

    def test_a_list_that_never_fills_is_a_clean_end(self):
        text = self.go(P + "svc wait:25000 meta:USB_MTP_IPOD:list --music --wait 150", FAKE_NEVER_FILL="1")
        self.in_order(["playlist not ready: GetCurrentPlaylist skipped", "end fails=1"], text, "3a")
        self.assertNotIn("STICK LOCK SET", text)

    def test_messages_that_do_not_come(self):
        text = self.go(P + "svc wait:25000 evmeta:USB_MTP_IPOD:30:list --music --wait 150", FAKE_NEVER_FILL="1")
        self.in_order(["WM_MEDIA_BROWSE_CURRENT_PLAYLIST did not arrive", "UnregisterMediaPlayerClient", "end fails=1"], text, "4a")
        text = self.go(P + "svc wait:25000 meta:USB_MTP_IPOD:art --music --wait 150", FAKE_ART_MS="60000")
        self.assertEqual(text.count("GetAlbumArtData #"), 16, "8 tries, announced and answered")
        self.in_order(["= DATA_PENDING", "end fails=0"], text, "3b")
        self.assertNotIn("STICK LOCK SET", text)

    def test_a_probe_on_a_booting_unit_locks(self):
        text = self.go(P + "svc listen:audio:20", FAKE_UPTIME_MS="30000")
        self.in_order(["STICK LOCK SET", "SVC_LOG.TXT", "ABORT: uptime 30 s"], text, "too early")   # the banner comes above the log
        self.assertNotRegex(text, r"(?m)\d > \w", "no factory call was made")

    def test_what_the_app_logs_is_what_the_checklist_tells_to_look_for(self):
        """A2 cannot run off-car; at least every log text named in its section must exist in the app's sources."""
        doc = car_dryrun.DOC.read_text()
        section = doc[doc.index("## 3. A2"):doc.index("## 4. A3")]
        src = "".join(p.read_text() for p in [*(ROOT / "src" / "MediaApp").glob("*.cs"), *(ROOT / "media" / "core").glob("*.cs"), *(ROOT / "src" / "Drive").glob("*.cs")])
        for text, needle in (("`activated`", '"activated"'), ("`poll #1 source=Usb …`", '"poll #"'), ("`paint #1 … ms`", '"paint #"'), ("`worker end`", '"worker end'),
                             ("`end rc=0`", '"end rc="'), ("`worker stalled`", '"worker stalled'), ("`ABORT: uptime`", '"ABORT: uptime'), ("`tap 200,213 Pause`", '"tap "'), ("`command Pause sent`", '" sent"'),
                             ("`hard key <number> <name> on Track: … (keys are only logged)`", "(keys are only logged)"), ("`FAIL …`", '"FAIL "')):
            self.assertIn(text, section)
            self.assertIn(needle, src, text)


if __name__ == "__main__":
    unittest.main()
