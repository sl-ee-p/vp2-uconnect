"""Off-car verification of Rule-9-gated pending modules (Tracks 1B, 2.3, 3.2, 3.3, 3.4, 5.2):
verifies every state machine, safety guard, failsafe backlight controller, FCA DEM DTC decoder, and C vtable shim off-car,
and confirms none of them are included in the shipped VP2Drive or VP2Media builds."""
import re
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))
import build_drive_app  # noqa: E402
import build_media_app  # noqa: E402

PENDING_COMMON = ROOT / "src" / "Common" / "pending"
PENDING_MEDIA = ROOT / "src" / "MediaApp" / "pending"

CS_DRIVER = r"""
using System;
using System.Collections.Generic;
using Vp2Pending;

static class TestPending
{
    sealed class FakeFocus : IFocusHost
    {
        public int Ctx = HmiContext.Radio, Req, Rel;
        public int ActiveContext() { return Ctx; }
        public bool RequestPrio3() { Req++; return true; }
        public void ReleaseFocus() { Rel++; }
    }
    sealed class FakeVol : IVolumeHost
    {
        public int Vol = 20;
        public int GetVolume() { return Vol; }
        public void SetVolume(int v) { Vol = v; }
    }
    sealed class FakeChime : IChimeHost
    {
        public bool Call;
        public int Played;
        public string Mp3 = "";
        public bool IsCallActive() { return Call; }
        public bool PlaySystemJingle(int jt) { Played = jt; return true; }
        public bool PlayMp3Jingle(string path) { Mp3 = path; return true; }
    }
    sealed class FakeIllum : IIllumHost
    {
        public bool Night = true, Backlight = true;
        public int Dim = 65;
        public bool ReadHeadlightNight() { return Night; }
        public int ReadDimmingPct() { return Dim; }
        public bool SetDimmingPct(int pct) { Dim = pct; return true; }
        public bool SetBacklight(bool on) { Backlight = on; return true; }
    }
    static void Check(bool cond, string msg) { if (!cond) throw new Exception("FAIL: " + msg); }

    static int Main()
    {
        // Track 1B: Mandatory Phone-Call Safety Guard for APP_PRIO3
        FakeFocus ff = new FakeFocus();
        FocusGuard fg = new FocusGuard(ff);
        ff.Ctx = HmiContext.Phone;
        Check(!fg.TryAcquire() && ff.Req == 0, "never pop over phone call");
        ff.Ctx = HmiContext.System;
        Check(!fg.TryAcquire() && ff.Req == 0, "never pop over system");
        ff.Ctx = HmiContext.Radio;
        Check(fg.TryAcquire() && fg.Holding && ff.Req == 1, "pops over radio");
        fg.OnFocusLostReason(HmiContext.FlrPopupQueued);
        Check(!fg.Holding && ff.Rel == 1, "releases immediately on FLR_POPUP_QUEUED");
        Check(fg.TryAcquire() && fg.Holding, "re-acquires over radio");
        fg.OnContextChanged(HmiContext.Phone);
        Check(!fg.Holding && ff.Rel == 2, "releases immediately if context becomes phone");

        // Track 2.3: PopupPlayer.Back(tick, clearCache) 0 s re-warm focus tracker
        FocusCacheTracker fc = new FocusCacheTracker();
        fc.OnFocusedAppChanged(HmiContext.Radio);
        fc.OnFocusedAppChanged(HmiContext.Phone);
        Check(!fc.TakeMustClear(), "radio/phone leave CAFE cache intact");
        fc.OnFocusedAppChanged(HmiContext.ThirdParty);
        Check(fc.TakeMustClear() && !fc.TakeMustClear(), "3rd party clears once");

        // Track 1B: Reverse Volume Auto-Ducking
        FakeVol fv = new FakeVol();
        ReverseDucking rd = new ReverseDucking(fv);
        rd.EnterReverse();
        Check(rd.Ducked && fv.Vol == 13, "ducks 20 by 35% -> 13");
        rd.ExitReverse();
        Check(!rd.Ducked && fv.Vol == 20, "restores exact prior volume");
        rd.EnterReverse();
        fv.Vol = 16; // user turned the volume knob manually
        rd.ExitReverse();
        Check(fv.Vol == 16, "respects manual knob adjustment");

        // Track 2.3: ILM1: Saab Black Panel & Notte Pura failsafe backlight controller
        FakeIllum il = new FakeIllum();
        BlackPanelController bp = new BlackPanelController(il);
        Check(bp.Enter(NightPanelMode.SaabBlackPanel) && il.Dim == BlackPanelController.MinSafeDimmingPct && il.Backlight, "Saab Black Panel keeps non-zero dimming");
        Check(bp.Enter(NightPanelMode.NottePura) && !il.Backlight && bp.BacklightOff, "Notte Pura switches backlight off");
        bp.WakeOnEvent(10000);
        Check(il.Backlight && !bp.BacklightOff, "real event wakes display immediately");
        bp.Tick(14999);
        Check(il.Backlight, "stays awake during 5 s window");
        bp.Tick(15000);
        Check(!il.Backlight && bp.BacklightOff, "returns dark after 5 s");
        bp.Restore();
        Check(il.Backlight && il.Dim == 65 && bp.Mode == NightPanelMode.Off, "Restore() ALWAYS restores backlight ON and exact prior dimming");

        // Track 3.2: Non-Spoken DSP Chimes (JT 1..7 & JT 17 MP3, call-muted & debounced)
        FakeChime ch = new FakeChime();
        ChimePlayer cp = new ChimePlayer(ch);
        ch.Call = true;
        Check(!cp.Play(SystemChime.Conf1, 1000), "silent during call");
        ch.Call = false;
        Check(cp.Play(SystemChime.Conf2, 1000) && ch.Played == 2, "plays JT 2");
        Check(!cp.Play(SystemChime.Alert1, 1500), "debounced within MinGapMs");
        Check(cp.Play(SystemChime.Alert1, 2500) && ch.Played == 4, "plays after gap");
        Check(!cp.PlayMp3(new string('a', 255), 5000), "rejects >= 255 char MP3 path");
        Check(cp.PlayMp3("\\Applications\\VP2Drive\\warm.mp3", 5000) && ch.Mp3.EndsWith("warm.mp3"), "plays valid MP3 chime");

        // Track 3.3: FM2 widest-gap quietest frequency, Italian TA pill, RDS clock drift & docs/58 bounds
        List<FmStation> st = new List<FmStation>();
        FmStation a = new FmStation(); a.Khz = 87900; a.FieldStrength = 90; a.Name = "RAI1"; st.Add(a);
        FmStation b = new FmStation(); b.Khz = 103300; b.FieldStrength = 80; b.Name = "ISORADIO"; b.TaActive = true; st.Add(b);
        int quiet = Fm2Advisor.QuietestFrequencyKhz(st);
        Check(quiet >= 95000 && quiet <= 96200, "picks center of widest empty FM gap between 87.9 and 103.3: " + quiet);
        Check(Fm2Advisor.ActiveTrafficStation(st) == "ISORADIO", "TA traffic pill");
        Check(Fm2Advisor.ClockDrifted(new DateTime(2026, 12, 28, 12, 0, 0), new DateTime(2026, 12, 28, 12, 2, 0)), "drift > 90s");
        byte[] coding = new byte[13]; coding[4] = 2;
        Check(Fm2Advisor.HasSecondTuner(coding), "double tuner decoded from +0x04");
        Check(Fm2Advisor.SafeReadCount(45, 20, 60) == 5 && Fm2Advisor.SafeReadCount(-1, 5, 10) == 0, "docs/58 bounds clamped <= 50");

        // Track 5.2: Verified FGA AUTOSAR DEM 24-bit UDS DTCs + ISO-14229 FTB + SLS0 telemetry
        Check(DtcDecoder.Format24Bit(0xC15987) == "U0159-87", "PAM DTC");
        Check(DtcDecoder.Describe(0xC15987).Contains("PAM") && DtcDecoder.Describe(0xC15987).Contains("messaggio assente"), "PAM + FTB");
        Check(DtcDecoder.Describe(0xC01988).Contains("B-CAN") && DtcDecoder.Describe(0xC01988).Contains("bus off"), "B-CAN Bus Off");
        Check(DtcDecoder.Describe(0x940413).Contains("Altoparlante") && DtcDecoder.Describe(0x940413).Contains("circuito aperto"), "B1404-13 speaker open");
        Check(DtcDecoder.Describe(0x940811).Contains("Altoparlante") && DtcDecoder.Describe(0x940811).Contains("corto a massa"), "B1408-11 speaker short GND");
        Check(DtcDecoder.Describe(0x942A4B).Contains("sovratemperatura"), "B142A-4B over-temp");
        Check(DtcDecoder.Describe(0x957019).Contains("USB") && DtcDecoder.Describe(0x957019).Contains("sovracorrente"), "B1570-19 USB OC");
        Check(DtcDecoder.Describe(0x956213).Contains("FM1"), "B1562-13 FM1 antenna");
        Check(DtcDecoder.Describe(0x956B13).Contains("Microfono"), "B156B-13 microphone");
        Check(DtcDecoder.Describe(0xA10A16).Contains("tensione bassa"), "B210A-16 low voltage");
        SlsTelemetry sls = new SlsTelemetry();
        sls.BatteryMv = 12650; sls.ThermistorsC[0] = 82; sls.WakeupReason = 6;
        Check(Math.Abs(sls.BatteryVolts - 12.65) < 0.001 && sls.OverTemp && sls.WakeupLabel == "B-CAN", "SLS telemetry");

        Console.WriteLine("ALL PENDING TRACKS PASSED");
        return 0;
    }
}
"""

C_DRIVER = r"""
#include <assert.h>
#include <stdio.h>
#include <string.h>
#include "audio_mood_shim.c"

static int got[5], calls;
static void *got_self;
static int COFANO_CALL set_bass(void *s, int v) { got_self = s; got[0] = v; calls++; return 0; }
static int COFANO_CALL set_mid(void *s, int v)  { got_self = s; got[1] = v; calls++; return 0; }
static int COFANO_CALL set_treb(void *s, int v) { got_self = s; got[2] = v; calls++; return 0; }
static int COFANO_CALL set_loud(void *s, int v) { got_self = s; got[3] = v; calls++; return 0; }
static int COFANO_CALL set_scv(void *s, int v)  { got_self = s; got[4] = v; calls++; return 0; }
static int COFANO_CALL set_fail(void *s, int v) { (void)s; (void)v; return -7; }

int main(void) {
    void *vt[8] = { 0, (void*)set_bass, (void*)set_mid, (void*)set_treb, (void*)set_loud, (void*)set_scv, (void*)set_fail, 0 };
    struct { void **vptr; } fake_obj = { vt };
    CofanoAudioSlots slots = { 1, 2, 3, 4, 5 };

    assert(cofano_mood_count() == 3);
    assert(strcmp(cofano_mood_name(0), "Autostrada") == 0);
    assert(strcmp(cofano_mood_name(1), "Notte") == 0);
    assert(strcmp(cofano_mood_name(2), "Voce") == 0);

    assert(cofano_apply_mood(&fake_obj, &slots, 0) == 0);
    assert(got_self == &fake_obj && calls == 5);
    assert(got[0] == 2 && got[1] == 1 && got[2] == 2 && got[3] == 1 && got[4] == 3);

    /* Unverified slot (-1) is skipped cleanly without invoking NULL */
    CofanoAudioSlots partial = { 1, -1, 3, -1, 5 };
    calls = 0; got[1] = 99;
    assert(cofano_apply_mood(&fake_obj, &partial, 1) == 0);
    assert(calls == 3 && got[0] == 3 && got[1] == 99 && got[2] == -2 && got[4] == 1);

    /* Setter error stops immediately and propagates return code */
    CofanoAudioSlots failing = { 1, 6, 3, 4, 5 };
    assert(cofano_apply_mood(&fake_obj, &failing, 2) == -7);
    assert(cofano_apply_mood(&fake_obj, &slots, 9) == -1);
    puts("C SHIM OK");
    return 0;
}
"""


class PendingTracks(unittest.TestCase):
    def test_pending_modules_stay_out_of_shipped_builds(self):
        for src in build_drive_app.sources() + build_media_app.sources():
            self.assertNotIn("/pending/", src.replace("\\", "/"), f"pending file leaked into shipped build: {src}")

    def test_doctor_alfa_never_declares_mutating_errlog_exports(self):
        text = (PENDING_COMMON / "DtcDecoder.cs").read_text(encoding="utf-8")
        for forbidden in ("sswClearErrors", "sswControlStorage", "sswSyncExternalErrorStore"):
            self.assertIsNone(re.search(rf"extern\b.*{forbidden}", text), f"mutating export declared: {forbidden}")

    @unittest.skipUnless(shutil.which("mcs") and shutil.which("mono"), "mono/mcs missing")
    def test_cs_pending_modules_compile_and_pass(self):
        with tempfile.TemporaryDirectory(prefix="pending-") as tmp:
            t = Path(tmp)
            (t / "Driver.cs").write_text(CS_DRIVER)
            files = [PENDING_COMMON / "FocusGuard.cs", PENDING_COMMON / "ChimePlayer.cs",
                     PENDING_COMMON / "IllumControl.cs", PENDING_COMMON / "DtcDecoder.cs",
                     PENDING_MEDIA / "Fm2Scanner.cs", t / "Driver.cs"]
            r = subprocess.run(["mcs", "-langversion:ISO-2", "-warn:4", "-warnaserror", f"-out:{t / 'p.exe'}", *map(str, files)],
                               capture_output=True, text=True)
            self.assertEqual(r.returncode, 0, r.stdout + r.stderr)
            r = subprocess.run(["mono", str(t / "p.exe")], capture_output=True, text=True, timeout=30)
            self.assertEqual(r.returncode, 0, r.stdout + r.stderr)
            self.assertIn("ALL PENDING TRACKS PASSED", r.stdout)

    @unittest.skipUnless(shutil.which("gcc"), "gcc missing")
    def test_arm_c_shim_vtable_dispatch_on_host(self):
        with tempfile.TemporaryDirectory(prefix="cshim-") as tmp:
            t = Path(tmp)
            (t / "test.c").write_text(C_DRIVER)
            r = subprocess.run(["gcc", "-Wall", "-Wextra", "-Werror", f"-I{PENDING_COMMON}", str(t / "test.c"), "-o", str(t / "test")],
                               capture_output=True, text=True)
            self.assertEqual(r.returncode, 0, r.stdout + r.stderr)
            r = subprocess.run([str(t / "test")], capture_output=True, text=True, timeout=10)
            self.assertEqual((r.returncode, r.stdout.strip()), (0, "C SHIM OK"))


if __name__ == "__main__":
    unittest.main()
