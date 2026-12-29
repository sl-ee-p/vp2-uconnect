"""VP2Drive, the live driving data screen (docs/65 D6), off-car: its own tests, the compiled app against the unit's assemblies, the reader
against the stand-in for Continental.VehicleBus, and the stick of the demo."""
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
sys.path.insert(0, str(ROOT / "tools" / "tests"))
import build_drive_app as app  # noqa: E402
import build_media_app as media  # noqa: E402
import car_signals  # noqa: E402
import vp2lock  # noqa: E402
import vp2shot  # noqa: E402
from test_car_probe import FAKE, READS  # noqa: E402
from test_media_app import png_size  # noqa: E402

COMMON = ROOT / "src" / "Common"

HAVE_MONO = shutil.which("mono") and shutil.which("mcs")
HAVE_REFS = all((media.REFS / f).exists() for f in app.REF_FILES)

DRIVE = Path.home() / "research" / "vp2" / "readback" / "20261226-203253-drive-d4" / "only-drive" / "CAR_REC.TXT"
DRIVE2 = Path.home() / "research" / "vp2" / "readback" / "20261227-224752-car"

READER_MAIN = """
using System; using Drive.Core; using Media.Core; using NavLink.Core; using Vp2Common;
static class M { static void Main() {
    DriveEngine e = new DriveEngine(new CarReader(new LogLine(Console.WriteLine)), CarScale.Car, Lang.It, new LogLine(Console.WriteLine));
    e.Step(0, DateTime.Now); e.Step(450, DateTime.Now);
    Console.WriteLine("shows " + e.Model.Message + "|" + string.Join("|", e.Model.SmallValues)); } }
"""


@unittest.skipUnless(HAVE_MONO, "mono/mcs not installed")
class OffCar(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        """Also makes the harness that the recordings are replayed with."""
        cls.built = subprocess.run([str(ROOT / "media" / "drive" / "build.sh")], capture_output=True, text=True, timeout=300)

    def test_values_layout_and_worker(self):
        self.assertEqual(self.built.returncode, 0, self.built.stdout + self.built.stderr)
        self.assertRegex(self.built.stdout, r"C# tests: \d+ passed, 0 failed")

    def reader(self, **env):
        with tempfile.TemporaryDirectory() as tmp:
            t = Path(tmp)
            (t / "Main.cs").write_text(READER_MAIN)
            subprocess.run(["mcs", "-unsafe", "-target:library", f"-out:{t / 'Continental.VehicleBus.dll'}", str(FAKE)], check=True, capture_output=True)
            subprocess.run(["mcs", f"-out:{t / 'm.exe'}", f"-r:{t / 'Continental.VehicleBus.dll'}", *app.core(), str(COMMON / "CarReader.cs"), str(t / "Main.cs")],
                           check=True, capture_output=True)
            r = subprocess.run(["mono", str(t / "m.exe")], env=dict(os.environ, FAKE_CALLS=str(t / "calls"), **env), capture_output=True, text=True, timeout=60)
            self.assertEqual(r.returncode, 0, r.stderr)
            return r.stdout, (t / "calls").read_text().splitlines()

    def test_the_reader_asks_for_the_proven_signals_and_nothing_else(self):
        """Nine and the two that say reverse with every reading; the low beam, the gearbox's mode and the glow plugs' fault (260) once a second."""
        out, calls = self.reader()
        every = ["Read 341", "Read 271", "Read 214", "Read 345", "Read 338", "Read 339", "Read 270", "Read 280", "Read 130", "Read 273", "Read 234"]
        self.assertEqual(calls, ["InitCanNetwork", "GetActualCANNetworkID"] + every + ["Read 286", "Read 232", "Read 234", "Read 260"] + every)
        self.assertRegex(out, r"shows \|217\|--", "3410 x 0.06353; the stand-in's revs and turbo pressure are impossible")

    def test_the_reader_reads_nothing_on_another_network(self):
        out, calls = self.reader(FAKE_NETWORK="4")
        self.assertEqual(calls, ["InitCanNetwork", "GetActualCANNetworkID"])
        self.assertIn("shows Nessun dato dall'auto|", out)

    @unittest.skipUnless(DRIVE.exists(), "the recorded drive is not here")
    def test_the_recorded_drive_gives_its_trip_at_both_reading_speeds(self):
        """2026-12-26: 6.0 km, 0.43 l, 84 km/h at most, 1.4 bar (docs/65 §2.9, computed there from all rows)."""
        exe = ROOT / "media" / "drive" / "out" / "Drive.Harness.exe"
        for mode in ([], ["slow"]):
            r = subprocess.run(["mono", str(exe), "--replay", str(DRIVE), *mode], capture_output=True, text=True, timeout=120)
            self.assertEqual(r.returncode, 0, r.stderr)
            self.assertRegex(r.stdout, r"trip (5\.9|6\.0) km\|(9|10) min\|average 3[56] km/h\|7\.[123]\|1\.4\|0\.\d\d\|8[34]", mode)
            self.assertNotIn("0-100", r.stdout, "nothing on that drive was a sprint")
            hp, nm = map(int, re.search(r"engine max (\d+) hp\|0\|71\|(\d+)\|Cold engine", r.stdout).groups())
            self.assertTrue(64 <= hp <= 80 and 210 <= nm <= 240, f"{mode}: {hp} hp, {nm} Nm; about 50 kW reached its wheels (docs/65 §2.11)")

    @unittest.skipUnless(DRIVE2.exists(), "the second recorded drive is not here")
    def test_the_second_drive_is_as_long_as_the_car_says(self):
        """2026-12-27: trip A counted 8.3 km, signal 213 8.32 km (docs/65 §2.13)."""
        exe = ROOT / "media" / "drive" / "out" / "Drive.Harness.exe"
        for mode in ([], ["slow"]):
            r = subprocess.run(["mono", str(exe), "--replay", str(next(DRIVE2.rglob("CAR_REC.TXT"))), *mode], capture_output=True, text=True, timeout=120)
            self.assertEqual(r.returncode, 0, r.stderr)
            self.assertIn("trip 8.3 km|9 min|average 50 km/h|7.2|", r.stdout, mode)

    @unittest.skipUnless(DRIVE.exists() and DRIVE2.exists(), "the recordings are not here")
    def test_two_real_drives_give_the_same_wheels(self):
        """docs/65 §2.14: each wheel within half a thousandth of the other drive's; fuel from 40 to 70 °C within a tenth, while the time differs by 40 %."""
        got = []
        for rec in (DRIVE, next(DRIVE2.rglob("CAR_REC.TXT"))):
            r = subprocess.run(["mono", str(ROOT / "media" / "drive" / "out" / "Drive.Harness.exe"), "--replay", str(rec)], capture_output=True, text=True, timeout=120)
            got.append(re.search(r"^wear W1;(.*);end$", r.stdout, re.M).group(1).split(";"))
        for a, b in zip(*(list(map(float, g[5:9])) for g in got)):
            self.assertLess(abs(a - b), 0.5)
        (s1, l1), (s2, l2) = (map(float, g[14:16]) for g in got)
        self.assertTrue(s1 / s2 > 1.35 and 0.9 < l1 / l2 < 1.1, got)

    @unittest.skipUnless(DRIVE2.exists(), "the recordings are not here")
    def test_the_health_page_sees_what_was_done_in_the_car(self):
        """S1 round 2 (docs/66): the driver's door, the other three, the boot, the driver's door twice more; the glow plugs' fault for the first 5 s. Then the drive."""
        def says(folder):
            rec = next((DRIVE2.parent / folder).rglob("CAR_REC.TXT"))
            r = subprocess.run(["mono", str(ROOT / "media" / "drive" / "out" / "Drive.Harness.exe"), "--health", str(rec)], capture_output=True, text=True, timeout=120)
            self.assertEqual(r.returncode, 0, r.stderr)
            return [line.split(" s ", 1)[1] for line in r.stdout.splitlines() if re.match(r"\d+ s ", line)]
        doors = says("20261227-213918-car")
        self.assertEqual([d.split("|")[0] for d in doors if "closed" not in d],
                         ["Door open: front left", "Door open: front right", "Door open: rear left", "Door open: rear right", "Boot: open", "Door open: front left", "Door open: front left", "Doors: --"])
        self.assertTrue(all("|check|--|bonnet" in d for d in doors), doors)
        self.assertEqual(says(DRIVE2.name), ["Doors: closed|service near|no warning|--", "Doors: closed|service near|no warning|OK"])

    @unittest.skipUnless(DRIVE.exists() and DRIVE2.exists(), "both recorded drives are not here")
    def test_track4_intel_validates_on_both_real_drives(self):
        """Track 4 pure-math validation across 26 Dec & 27 Dec: TPMS drift < 0.04%, VGT ratio ~0.079, 3 roundabouts on 26 Dec, ~120 CV dyno on 27 Dec."""
        exe = ROOT / "media" / "drive" / "out" / "Drive.Harness.exe"
        r1 = subprocess.run(["mono", str(exe), "--intel", str(DRIVE)], capture_output=True, text=True, timeout=120)
        r2 = subprocess.run(["mono", str(exe), "--intel", str(next(DRIVE2.rglob("CAR_REC.TXT")))], capture_output=True, text=True, timeout=120)
        self.assertEqual((r1.returncode, r2.returncode), (0, 0), r1.stderr + r2.stderr)
        s1 = [float(x) for x in re.search(r"shares=([0-9.,]+)", r1.stdout).group(1).split(",")]
        s2 = [float(x) for x in re.search(r"shares=([0-9.,]+)", r2.stdout).group(1).split(",")]
        for a, b in zip(s1, s2):
            self.assertLess(abs(a - b) * 100.0, 0.04, f"cross-drive TPMS drift: {s1} vs {s2}")
        self.assertIn("roundabouts=3", r1.stdout)
        self.assertIn("dpf=0", r1.stdout)
        self.assertIn("dpf=0", r2.stdout)
        bf1 = float(re.search(r"boost_per_fuel=([0-9.]+)", r1.stdout).group(1))
        bf2 = float(re.search(r"boost_per_fuel=([0-9.]+)", r2.stdout).group(1))
        self.assertLess(abs(bf1 - bf2), 0.005, f"VGT ratio drift: {bf1} vs {bf2}")
        cv2 = float(re.search(r"peak_nat_cv=([0-9.]+)", r2.stdout).group(1))
        self.assertTrue(105.0 <= cv2 <= 135.0, f"1.6 JTDm-2 virtual dyno peak: {cv2} CV")

    @unittest.skipUnless(DRIVE2.exists(), "the recordings are not here")
    def test_the_parking_radar_replays_the_27_dec_recordings(self):
        """2026-12-27 S2 drive (two reverse maneuvers, L/R 15 -> 9 -> 4 -> 1 STOP, then 15 -> 10 -> 15) and S1 round 1 (lever R)."""
        exe = ROOT / "media" / "drive" / "out" / "Drive.Harness.exe"
        s2 = next(DRIVE2.rglob("CAR_REC.TXT"))
        r = subprocess.run(["mono", str(exe), "--parking", str(s2)], capture_output=True, text=True, timeout=120)
        self.assertEqual(r.returncode, 0, r.stderr)
        for prefix in ("drive ", "media "):
            events = [line[len(prefix):] for line in r.stdout.splitlines() if line.startswith(prefix)]
            states = [e.split(" ms ", 1)[1] for e in events]
            self.assertEqual(states, [
                "on L=0(15) R=0(15) Clear bL=0 bR=0",
                "on L=1(9) R=1(9) Far bL=1 bR=1",
                "on L=3(4) R=3(4) Close bL=1 bR=1",
                "on L=4(1) R=4(1) STOP bL=1 bR=1",
                "off",
                "on L=0(15) R=0(15) Clear bL=0 bR=0",
                "on L=1(10) R=1(10) Far bL=1 bR=1",
                "on L=0(15) R=0(15) Clear bL=0 bR=0",
                "off",
            ], f"{prefix}: {events}")
            # Verify exit debounce (~400 ms after rev dropped at 15076 ms and 95262 ms)
            ms = [int(e.split(" ms ", 1)[0]) for e in events]
            self.assertTrue(7000 <= ms[0] <= 7200 and 15450 <= ms[4] <= 15650, f"{prefix} maneuver 1 timing: {ms}")
            self.assertTrue(55150 <= ms[5] <= 55350 and 95650 <= ms[8] <= 95850, f"{prefix} maneuver 2 timing: {ms}")

        # S1 round 1 (engine off, lever P -> R -> N -> D): rev drops at 60205 ms while lever stays 2 until 60706 ms
        s1 = next((DRIVE2.parent / "20261227-212939-car").rglob("CAR_REC.TXT"))
        r1 = subprocess.run(["mono", str(exe), "--parking", str(s1)], capture_output=True, text=True, timeout=120)
        self.assertEqual(r1.returncode, 0, r1.stderr)
        for prefix in ("drive ", "media "):
            events = [line[len(prefix):] for line in r1.stdout.splitlines() if line.startswith(prefix)]
            self.assertEqual([e.split(" ms ", 1)[1] for e in events], [
                "on L=0(15) R=0(15) Clear bL=0 bR=0",
                "off",
            ], f"S1 {prefix}: {events}")
            ms = [int(e.split(" ms ", 1)[0]) for e in events]
            self.assertTrue(48150 <= ms[0] <= 48350 and 61100 <= ms[1] <= 61300, f"S1 {prefix} timing: {ms}")

    def test_the_parking_radar_uses_the_numbers_of_the_catalogue(self):
        cs = (ROOT / "media" / "core" / "ParkingRadar.cs").read_text()
        block = cs[cs.index("public const int ReverseGearSts"):cs.index("public const int LeverReverse")]
        names = dict(re.findall(r"(\w+) = (\d+)", block))
        self.assertEqual(len(names), 8)
        for name, number in names.items():
            self.assertEqual(car_signals.catalogue()[int(number)], name)

    def test_the_health_page_uses_the_numbers_of_the_catalogue(self):
        cs = (ROOT / "media" / "drive" / "core" / "CarHealth.cs").read_text()
        names = dict(re.findall(r"(\w+) = (\d+)", re.search(r"public const int KeySts = .*?;", cs).group(0)))
        self.assertEqual(len(names), 8)
        for name, number in names.items():
            self.assertEqual(car_signals.catalogue()[int(number)], name)
        self.assertEqual([car_signals.catalogue()[n] for n in range(191, 196)], ["DriverDoorSts", "PsngrDoorSts", "LHRDoorSts", "RHRDoorSts", "RHatchSts"])

    def test_signals_are_scaled_as_in_the_table(self):
        cs = (ROOT / "media" / "core" / "Car.cs").read_text()
        for name, number in re.findall(r"(\w+)Signal = (\d+)", cs):
            factor = re.search(rf"{name}Factor = ([\d.]+)", cs)
            self.assertEqual(car_signals.SIGNALS[int(number)][1], float(factor.group(1)) if factor else 1 if name in ("Dna", "Lever") else None, name)


@unittest.skipUnless(HAVE_MONO and HAVE_REFS and shutil.which("monodis"), "reference assemblies, mcs or monodis missing")
class Built(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.tmp = Path(tempfile.mkdtemp(prefix="vp2drive-"))
        cls.prog = app.build(cls.tmp)

    @classmethod
    def tearDownClass(cls):
        shutil.rmtree(cls.tmp, ignore_errors=True)

    def test_files_and_menu_icons(self):
        patches = re.findall(r'"(\w+)"', re.search(r"Name = \{(.*?)\}", (ROOT / "media" / "drive" / "core" / "HealthPictures.cs").read_text()).group(1))
        self.assertEqual(len(patches), 10)
        cs = (ROOT / "media" / "core" / "ParkingPictures.cs").read_text()
        table = {k: v.replace('"', "").split(", ") for k, v in re.findall(r"(\w+) = \{ (.*?) \}", cs)}
        radar = {n: (int(w), int(h)) for n, w, h in zip(table["Name"], table["W"], table["H"])}
        self.assertEqual(sorted(radar), sorted(["ground", "fault"] + [f"{side}{step}" for side in "blr" for step in range(1, 11)]))
        self.assertEqual({p.name for p in media.PARKING.glob("*.png")}, {f"pk_{n}_{t}.png" for n in radar for t in "dn"})
        pictures = ["background", "list", "plain", "health"] + ["health_" + p for p in patches]
        self.assertEqual(sorted(str(p.relative_to(self.prog)) for p in self.prog.rglob("*") if p.is_file()),
                         sorted([f"ICONS/{p.name}" for p in [*media.DNA.glob("*.png"), *media.PARKING.glob("pk_*.png")]] + [f"ICONS/dr_{i}_{t}.png" for i in pictures for t in "dn"])
                         + ["VP2Drive.exe", "VP2Drive.png", "VP2Drive_SC.png", "VP2Drive_SCD.png"])
        for name, size, kind in (("VP2Drive.png", (32, 32), 6), ("VP2Drive_SC.png", (100, 30), 6), ("VP2Drive_SCD.png", (100, 30), 6),
                                 *((f"ICONS/dr_{i}_{t}.png", (400, 240), 2) for i in pictures[:4] for t in "dn"),
                                 *((f"ICONS/pk_{n}_{t}.png", size, 2) for n, size in radar.items() for t in "dn")):
            data = (self.prog / name).read_bytes()
            self.assertEqual((png_size(data), data[24], data[25]), (size, 8, kind), name)

    def test_the_app_can_only_read_and_touches_no_music(self):
        with tempfile.TemporaryDirectory() as tmp:
            shutil.copy(self.prog / "VP2Drive.exe", tmp)
            media.stage_refs(tmp)
            il = media.disassemble(Path(tmp) / "VP2Drive.exe")
        self.assertEqual(set(re.findall(r"(?:call|callvirt|newobj|ldftn) +.*\[Continental\.VehicleBus\][\w./]+::([\w.']+)\(", il)), READS)
        self.assertNotRegex(il, r"\[Continental\.(Media|Audio|Broadcast)\]")
        self.assertEqual(set(re.findall(r'pinvokeimpl \("([^"]+)"', il)), {"coredll.dll"}, "the watchdog's TerminateProcess")

    def test_no_array_that_the_units_framework_cannot_fill(self):
        """0.8.0 died on the unit on 2026-12-27: RuntimeHelpers.InitializeArray with an array of enums throws there, not in Mono (docs/70 §3)."""
        with tempfile.TemporaryDirectory() as tmp:
            shutil.copy(self.prog / "VP2Drive.exe", tmp)
            media.stage_refs(tmp)
            il = media.disassemble(Path(tmp) / "VP2Drive.exe")
        filled = re.findall(r"newarr +(\S+)\s*\n\s*IL_\w+: +dup\s*\n\s*IL_\w+: +ldtoken", il)
        self.assertGreater(len(filled), 5)
        self.assertLessEqual({f.split("]")[-1] for f in filled}, {"System.Int32", "System.UInt32", "System.Char", "System.Double", "System.UInt64"}, "only kinds that have run there")

    def test_the_circle_in_the_image_is_where_the_dot_moves(self):
        cs = (ROOT / "media" / "drive" / "core" / "DriveLayout.cs").read_text()
        cx, cy, r = map(int, re.search(r"CircleX = (\d+), CircleY = (\d+), CircleR = (\d+)", cs).groups())
        grounds = re.search(r"uint Ground.*0xFF(\w{6}) : 0xFF(\w{6})", cs).groups()
        for theme, ground in zip("nd", grounds):
            w, h, raw = media.rgb((self.prog / "ICONS" / f"dr_background_{theme}.png").read_bytes())
            at = lambda x, y: raw[(y * w + x) * 3:(y * w + x) * 3 + 3].hex()
            for dx, dy in ((6, 6), (-17, 17), (18, -18), (-18, -18)):
                self.assertEqual(at(cx + dx, cy + dy), ground.lower(), f"{theme} {dx},{dy}: the trail fades into this colour")
            self.assertNotEqual(at(cx + r + 2, cy + 3), ground.lower())

    def test_simulated_values_only_in_the_stick_test(self):
        src = (app.SRC / "DriveApp.cs").read_text()
        self.assertEqual(src.count("TripFiles("), 1, "made-up trips are never kept")
        self.assertEqual(re.findall(r"worker = (.+);", src)[0], "probe ? new CarWorker(new SimulatedCar(Array.IndexOf(args, \"events\") > 0), CarScale.Car, Lang.It, log) : RealCar(log)")
        self.assertEqual(src.count("SimulatedCar"), 1)
        self.assertNotIn("gfx.DrawImage", src, "copies every pixel at every paint (docs/59 §12)")

    def test_the_demo_stick(self):
        steps = ["wait:4000", "shot"]
        a = vp2shot.demo_tree(self.tmp / "stick", 40, steps) / "AutoLaunch"
        for f in ("VP2Drive.exe", "Drive.exe", "ICONS/dr_background_n.png", "ICONS/dna_dynamic_00.png", "S/STEPS.TXT"):
            self.assertTrue((a / f).exists(), f)
        self.assertIn('probe 40 demo drive', "".join(p.read_text(errors="replace") for p in a.glob("*.cmd")))
        a = vp2shot.demo_tree(self.tmp / "stick2", 90, steps, True) / "AutoLaunch"
        self.assertIn('probe 90 demo drive events', "".join(p.read_text(errors="replace") for p in a.glob("*.cmd")))
        self.assertTrue((a / "ICONS/ev_turbo_00.png").exists())
        self.assertNotIn(b"Reversing", (a / "VP2Drive.exe").read_bytes())
        self.assertNotIn(b"Reversing", (self.prog / "VP2Drive.exe").read_bytes(), "not in the installed app")
        a = vp2shot.demo_tree(self.tmp / "stick3", 80, steps, reverse=True) / "AutoLaunch"
        self.assertIn(b"Reversing", (a / "VP2Drive.exe").read_bytes())
        self.assertTrue((a / "ICONS/pk_ground_n.png").exists())

    def test_the_reversing_demo(self):
        """What the radar makes of it, second by second."""
        (self.tmp / "R.cs").write_text('''using System; using Media.Core; using Vp2Common;
            static class R { static void Main() { SimulatedCar c = new SimulatedCar(); ParkingTracker t = new ParkingTracker();
            for (int ms = 0; ms < 80000; ms += 100) { c.Now = ms; if (t.Step(ms, c.Read)) Console.WriteLine(ms + " " + (t.State.Active ? ParkingLayout.StatusText(t.State, NavLink.Core.Lang.En) + " " + t.State.LeftStep + " " + t.State.RightStep : "off")); } } }''')
        shared = [str(f) for d in ("navlink/core", "media/core") for f in sorted((app.ROOT / d).glob("*.cs"))] + [str(app.ROOT / "src" / "Common" / "SimulatedCar.cs"), str(self.tmp / "R.cs")]
        subprocess.run(["mcs", "-define:VP2_DEMO_REVERSE", f"-out:{self.tmp / 'R.exe'}", *shared], check=True, capture_output=True)
        said = subprocess.run(["mono", str(self.tmp / "R.exe")], capture_output=True, text=True, check=True).stdout.splitlines()
        self.assertEqual(said[:10], ["24000 Clear 0 0", "28000 Far 10 10", "32000 Caution 6 6", "36000 Close 3 3", "40000 STOP 1 1", "44000 Close 0 4", "48000 Close 7 2",
                                     "52000 Parking sensors unavailable 0 0", "56400 off", "62000 Far 10 10"])
        self.assertEqual((said[-2:], len(said)), (["65600 STOP 1 1", "72400 off"], 20))

    def test_a_demo_that_dies_sets_the_lock(self):
        with tempfile.TemporaryDirectory() as tmp:
            log = Path(tmp) / "VP2DRIVE_LOG.TXT"
            log.write_text("261226 20:00:00.000 run\n")
            self.assertTrue(vp2lock.problems(tmp))
            log.write_text("261226 20:00:00.000 end rc=0\n")
            self.assertFalse(vp2lock.problems(tmp))


if __name__ == "__main__":
    unittest.main()
