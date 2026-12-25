"""Tests for tools/vp2plug.py, PluginKit (SafePlugin/PluginTrace), M2Bench, and M1 AutoLauncher script builders."""
import io
import json
import os
import re
import shutil
import struct
import subprocess
import sys
import tempfile
import unittest
import zlib
from contextlib import redirect_stdout
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))
sys.path.insert(0, str(ROOT / "tools" / "s2"))
import autolaunch as al            # noqa: E402
import make_hello_assets as desc   # noqa: E402
import vp2plug                     # noqa: E402

WRITES = re.compile(r"^(md|copy|del|rd)\b", re.I)


def script_lines(script):
    return [l for l in script.split("\r\n") if l]


def assert_common_script_invariants(tc, script, allow_root=None):
    ls = script_lines(script)
    # Unique labels and all goto targets exist
    labels = [l[1:] for l in ls if l.startswith(":")]
    tc.assertEqual(len(labels), len(set(labels)), f"duplicate labels: {labels}")
    for target in re.findall(r"goto (\w+)", script):
        tc.assertIn(target, labels, f"missing label: {target}")
    # File-only IF EXIST (CE CMD IF EXIST is false for folders)
    for path in re.findall(r'if (?:not )?exist "([^"]+)"', script):
        tc.assertRegex(path, r"\.[A-Za-z0-9]{2,4}$", f"IF EXIST on non-file: {path}")
    # Never reference \Hard Disk\Applications (triggers USB app-manager scan)
    tc.assertNotIn("\\Hard Disk\\Applications", script)
    # Never use rd /S
    for l in ls:
        if l.lower().startswith("rd "):
            tc.assertNotIn("/s", l.lower(), f"recursive rd forbidden: {l}")
    # All redirections go to the stick
    for target in re.findall(r'2?> "([^"]+)"', script):
        tc.assertTrue(target.startswith("\\Hard Disk\\AutoLaunch\\"), f"redirect off stick: {target}")
    # No factory plugin folder touched by del/rd/md/copy dst
    for ff in al.FACTORY_FOLDERS:
        for l in ls:
            if WRITES.match(l) or l.lower().startswith("if exist"):
                if ff in l and not (l.lower().startswith("if not exist") and "PLUG_TuneInApp" in l):
                    tc.fail(f"touches factory folder {ff}: {l}")


class DescriptorAndNamingTests(unittest.TestCase):
    def test_hello_descriptor_matches_verified_helloapp_bin(self):
        meta = vp2plug.load_meta(ROOT / "src" / "HelloApp")
        got = desc.encode(vp2plug.descriptor_fields(meta))
        want = (ROOT / "build" / "PLUG_HelloApp" / "PLUG_HelloApp.bin").read_bytes()
        self.assertEqual(got, want)

    def test_version_naming(self):
        meta = vp2plug.load_meta(ROOT / "src" / "HelloApp")
        folder, dll, binf = vp2plug.names(meta)
        self.assertEqual(folder, "PLUG_Hello_v0_3_0")
        self.assertEqual(dll, "Hello_v0_3_0App.dll")
        self.assertEqual(binf, "PLUG_Hello_v0_3_0.bin")
        self.assertEqual(vp2plug.payload_files(meta)[-1], binf)

    def test_validation_rejects_bad_meta_and_factory_names(self):
        for bad in ("PLUG_TuneInApp", "PLUG_EcoDriveApp", "PLUG_NavigatorManager", "badname", "PLUG_../x"):
            with self.assertRaises(ValueError):
                al.check_own_folder(bad)
        with tempfile.TemporaryDirectory() as td:
            base = {
                "name": "TestApp", "version": "0.1.0", "id": 990200, "class": "TestApp.Main",
                "menu_letter": "T", "rgb": [1, 2, 3], "icon_base": "Test",
                "icons_dir": "build/PLUG_HelloApp/ICONS", "sources": ["src/HelloApp/HelloApp.cs"],
            }
            for patch in ({"name": "lower"}, {"version": "1.2"}, {"id": 100100}, {"id": 900100}, {"class": "NoDot"}):
                m = dict(base)
                m.update(patch)
                (Path(td) / "plugin.json").write_text(json.dumps(m))
                with self.assertRaises(SystemExit):
                    vp2plug.load_meta(td)


class GenericScriptTests(unittest.TestCase):
    FILES = ["Demo_v0_1_0App.dll", "ICONS\\Demo.png", "ICONS\\Demo_Disabled.png",
             "ICONS\\Demo_MainImageDisabled.png", "PLUG_Demo_v0_1_0.bin"]

    def test_plugin_install_cmd_rules(self):
        script = al.plugin_install_cmd("PLUG_Demo_v0_1_0", self.FILES, retire_bins=["PLUG_Hello2"])
        assert_common_script_invariants(self, script)
        ls = script_lines(script)
        first_write = next(i for i, l in enumerate(ls) if re.search(r"\b(del|md|copy) ", l))
        guards = [i for i, l in enumerate(ls) if l.startswith("if ") and "goto abort_" in l and "retire" not in l]
        self.assertTrue(guards and max(guards) < first_write)
        # Only deletion is the retired .bin
        dels = [l for l in ls if re.search(r"\bdel ", l)]
        self.assertEqual(len(dels), 1)
        self.assertTrue(dels[0].endswith('PLUG_Hello2\\PLUG_Hello2.bin"'))
        # Copies go into PLUG_Demo_v0_1_0 (except the final read-only trace collect copy to stick), .bin last
        install_copies = [l for l in ls if l.startswith("copy ") and al.COLLECT not in l]
        self.assertEqual(len(install_copies), len(self.FILES))
        self.assertIn('PLUG_Demo_v0_1_0.bin"', install_copies[-1])
        for c in install_copies:
            self.assertIn(al.PROG + "\\PLUG_Demo_v0_1_0\\", c.split('" "')[1])
        # Rejects wrong descriptor order or self-retire
        with self.assertRaises(ValueError):
            al.plugin_install_cmd("PLUG_Demo_v0_1_0", list(reversed(self.FILES)))
        with self.assertRaises(ValueError):
            al.plugin_install_cmd("PLUG_Demo_v0_1_0", self.FILES, retire_bins=["PLUG_Demo_v0_1_0"])

    def test_plugin_remove_cmd_rules(self):
        script = al.plugin_remove_cmd("PLUG_Hello2", ["Hello2App.dll", "ICONS\\Hello.png", "PLUG_Hello2.bin"])
        assert_common_script_invariants(self, script)
        ops = [l for l in script_lines(script) if re.search(r"\b(del|rd) ", l)]
        self.assertIn("PLUG_Hello2.bin", ops[0])
        for op in ops:
            self.assertIn(al.PROG + "\\PLUG_Hello2", op)

    def test_plugin_logs_cmd_read_only(self):
        script = al.plugin_logs_cmd()
        assert_common_script_invariants(self, script)
        for l in script_lines(script):
            self.assertNotRegex(l, r"(?i)^(md|del|rd|move|ren)\b")
            if l.lower().startswith("copy"):
                self.assertIn(al.COLLECT, l.split('" "')[1])

    def test_appmgr_regs_cmd_read_only(self):
        """docs/59 A1: only dir/copy, every copy and every redirect lands on the stick."""
        script = al.appmgr_regs_cmd()
        assert_common_script_invariants(self, script)
        for l in script_lines(script):
            self.assertNotRegex(l, r"(?i)^(md|mkdir|del|erase|rd|rmdir|move|ren|rename|regedit|attrib)\b")
            if l.lower().startswith("copy"):
                self.assertIn(al.COLLECT, l.split('" "')[1])
            if ">" in l:
                self.assertTrue(l.split(">")[-1].strip().strip('"').startswith(al.OUT), l)
        self.assertIn('copy "\\Applications\\*.reg"', script)

    def test_remove_hello2_and_01_script(self):
        script = al.REMOVE_HELLO2_ALL_CMD
        assert_common_script_invariants(self, script)
        ls = script_lines(script)
        ops = [l for l in ls if re.search(r"\b(del|rd) ", l)]
        # Both descriptors must be deleted before any DLL, icon or rd
        self.assertIn("PLUG_Hello2\\PLUG_Hello2.bin", ops[0])
        self.assertIn("PLUG_HelloApp\\PLUG_HelloApp.bin", ops[1])
        for op in ops[2:]:
            self.assertTrue("PLUG_Hello2" in op or "PLUG_HelloApp" in op, op)
            self.assertNotIn(".bin", op)
        # No copy onto the unit (only read-only trace collection to stick)
        for l in ls:
            if l.lower().startswith("copy"):
                self.assertIn(al.COLLECT, l.split('" "')[1])
        # Rejects duplicate or factory folders
        with self.assertRaises(ValueError):
            al.plugin_remove_multi_cmd([])
        with self.assertRaises(ValueError):
            al.plugin_remove_multi_cmd([("PLUG_Hello2", ["PLUG_Hello2.bin"]), ("PLUG_Hello2", ["PLUG_Hello2.bin"])])
        with self.assertRaises(ValueError):
            al.plugin_remove_multi_cmd([("PLUG_TuneInApp", ["PLUG_TuneInApp.bin"])])


class ApplyPendingTests(unittest.TestCase):
    def setUp(self):
        self.td = tempfile.TemporaryDirectory()
        self.state_path = Path(self.td.name) / "unit-plugins.json"
        self.orig_state = vp2plug.STATE
        vp2plug.STATE = self.state_path
        self.state_path.write_text(json.dumps({
            "folders": [
                {"folder": "PLUG_Hello2", "name": "Hello", "version": "0.2.0", "state": "active", "files": {"PLUG_Hello2.bin": "aa"}},
            ],
            "pending": None,
        }))

    def tearDown(self):
        vp2plug.STATE = self.orig_state
        self.td.cleanup()

    def test_apply_pending_install_retires_old(self):
        st = vp2plug.load_state()
        st["pending"] = {
            "op": "install", "tree": "/tmp/x", "folder": "PLUG_Hello_v0_3_0", "retire": ["PLUG_Hello2"],
            "record": {"folder": "PLUG_Hello_v0_3_0", "name": "Hello", "version": "0.3.0", "files": {"a": "b"}},
        }
        vp2plug.save_state(st)
        vp2plug.apply_pending(["N9_INSTALLED.TXT"])
        after = vp2plug.load_state()
        self.assertIsNone(after["pending"])
        self.assertEqual(vp2plug.find(after, "PLUG_Hello2")["state"], "retired")
        self.assertEqual(vp2plug.find(after, "PLUG_Hello_v0_3_0")["state"], "active")

    def test_apply_pending_unconfirmed_keeps_pending(self):
        st = vp2plug.load_state()
        st["pending"] = {"op": "remove", "tree": "/tmp/x", "folder": "PLUG_Hello2"}
        vp2plug.save_state(st)
        vp2plug.apply_pending(["X9_BIN_LEFT.TXT"])
        after = vp2plug.load_state()
        self.assertIsNotNone(after["pending"])
        self.assertEqual(vp2plug.find(after, "PLUG_Hello2")["state"], "active")

    def test_apply_pending_remove_and_logs(self):
        st = vp2plug.load_state()
        st["pending"] = {"op": "remove", "tree": "/tmp/x", "folder": "PLUG_Hello2"}
        vp2plug.save_state(st)
        vp2plug.apply_pending(["X9_REMOVED.TXT"])
        self.assertEqual(vp2plug.find(vp2plug.load_state(), "PLUG_Hello2")["state"], "removed")
        st = vp2plug.load_state()
        st["pending"] = {"op": "logs", "tree": "/tmp/x"}
        vp2plug.save_state(st)
        vp2plug.apply_pending(["G9_DONE.TXT"])
        self.assertIsNone(vp2plug.load_state()["pending"])


class BuildTest(unittest.TestCase):
    @unittest.skipUnless(shutil.which("mcs") and vp2plug.REFS.exists(), "mcs or refs not available")
    def test_build_hello_into_temp_dir(self):
        with tempfile.TemporaryDirectory() as td:
            orig_out = vp2plug.OUT_ROOT
            vp2plug.OUT_ROOT = Path(td)
            try:
                meta, out, rec = vp2plug.build(ROOT / "src" / "HelloApp")
                self.assertEqual(rec["folder"], "PLUG_Hello_v0_3_0")
                self.assertIn("Hello_v0_3_0App.dll", rec["files"])
                self.assertEqual((out / rec["folder"] / "PLUG_Hello_v0_3_0.bin").read_bytes(),
                                 (ROOT / "build" / "PLUG_HelloApp" / "PLUG_HelloApp.bin").read_bytes())
            finally:
                vp2plug.OUT_ROOT = orig_out

    @unittest.skipUnless(shutil.which("mcs") and vp2plug.REFS.exists(), "mcs or refs not available")
    def test_build_m2bench_into_temp_dir(self):
        with tempfile.TemporaryDirectory() as td:
            orig_out = vp2plug.OUT_ROOT
            vp2plug.OUT_ROOT = Path(td)
            try:
                meta, out, rec = vp2plug.build(ROOT / "src" / "M2Bench")
                folder = rec["folder"]
                self.assertEqual(folder, "PLUG_HelloM2Bench_v0_1_0")
                self.assertTrue(folder.startswith("PLUG_Hello"), "Hard Rule #5 requires PLUG_Hello* folder prefix")
                self.assertIn("HelloM2Bench_v0_1_0App.dll", rec["files"])
                bin_bytes = (out / folder / (folder + ".bin")).read_bytes()
                fields = dict(desc.decode(bin_bytes))
                self.assertEqual(fields[0], "M2Bench")
                self.assertEqual(fields[1], "990200")
                self.assertEqual(fields[2], "False")
                self.assertEqual(fields[7], "M2Bench.M2BenchPlugin")
                # Generated icons have exact required RGBA dimensions
                self.assertEqual(vp2plug.png_size((out / folder / "ICONS" / "M2Bench.png").read_bytes()), (50, 50))
                self.assertEqual(vp2plug.png_size((out / folder / "ICONS" / "M2Bench_Disabled.png").read_bytes()), (50, 50))
                self.assertEqual(vp2plug.png_size((out / folder / "ICONS" / "M2Bench_MainImageDisabled.png").read_bytes()), (101, 101))
            finally:
                vp2plug.OUT_ROOT = orig_out


class M2BenchMetadataAndSafetyTests(unittest.TestCase):
    def test_m2bench_metadata_and_rule5_naming(self):
        meta = vp2plug.load_meta(ROOT / "src" / "M2Bench")
        hello_meta = vp2plug.load_meta(ROOT / "src" / "HelloApp")
        folder, dll, binf = vp2plug.names(meta)
        self.assertEqual(folder, "PLUG_HelloM2Bench_v0_1_0")
        self.assertTrue(folder.startswith("PLUG_Hello"))
        self.assertEqual(al.check_own_folder(folder), folder)
        self.assertEqual(dll, "HelloM2Bench_v0_1_0App.dll")
        self.assertEqual(binf, "PLUG_HelloM2Bench_v0_1_0.bin")
        self.assertEqual(vp2plug.payload_files(meta)[-1], binf)
        self.assertNotIn(int(meta["id"]), vp2plug.RESERVED_IDS)
        self.assertNotEqual(int(meta["id"]), int(hello_meta["id"]))
        fields = dict(vp2plug.descriptor_fields(meta))
        self.assertEqual(fields[0], "M2Bench")
        self.assertEqual(fields[7], "M2Bench.M2BenchPlugin")
        self.assertEqual(desc.decode(desc.encode(vp2plug.descriptor_fields(meta))), vp2plug.descriptor_fields(meta))

    def test_m2bench_and_pluginkit_have_zero_can_vehicle_or_cache_leak_calls(self):
        forbidden = [
            "VehicleBus", "VehicleFunctions", "EcoDrive", "ECO1:", "DCAN1:", "VAC1:", "DSR1:",
            "IProxi", "IPowernet", "IAmFmTuner", "IMediaPlayer", "SetSignalValue", "GetSignalValue",
            "GetCarInMotionState", "LoadImageToCache", "hs_changeImgResource",
        ]
        for rel in ("src/PluginKit/SafePlugin.cs", "src/M2Bench/M2BenchApp.cs"):
            src = (ROOT / rel).read_text()
            code_lines = [l.split("//", 1)[0] for l in src.splitlines()]
            code = "\n".join(code_lines)
            for tok in forbidden:
                self.assertNotIn(tok, code, f"forbidden token {tok!r} found in {rel}")

    def test_report_finds_active_and_rotated_prev_traces(self):
        with tempfile.TemporaryDirectory() as td:
            local = Path(td)
            (local / "AutoLaunch" / "T").mkdir(parents=True)
            (local / "AutoLaunch" / "G9_DONE.TXT").write_text("G_DONE\n")
            (local / "AutoLaunch" / "T" / "M2BenchTrace.txt").write_text("261223 12:00:01 line-new\n")
            (local / "AutoLaunch" / "T" / "M2BenchTrace.txt.prev").write_text("261223 12:00:00 line-prev\n")
            orig_state = vp2plug.STATE
            state_path = local / "state.json"
            state_path.write_text(json.dumps({"folders": [], "pending": None}))
            vp2plug.STATE = state_path
            try:
                buf = io.StringIO()
                with redirect_stdout(buf):
                    vp2plug.report(local)
                out = buf.getvalue()
                self.assertIn("M2BenchTrace.txt", out)
                self.assertIn("M2BenchTrace.txt.prev", out)
                self.assertIn("line-new", out)
                self.assertIn("line-prev", out)
            finally:
                vp2plug.STATE = orig_state


def _verify_png_bytes(tc, data, expected_w, expected_h):
    tc.assertEqual(data[:8], b"\x89PNG\r\n\x1a\n")
    pos = 8
    ihdr = None
    idat = bytearray()
    seen_iend = False
    while pos < len(data):
        length = struct.unpack(">I", data[pos:pos + 4])[0]
        ctype = data[pos + 4:pos + 8]
        chunk = data[pos + 8:pos + 8 + length]
        crc_got = struct.unpack(">I", data[pos + 8 + length:pos + 12 + length])[0]
        crc_want = zlib.crc32(ctype + chunk) & 0xFFFFFFFF
        tc.assertEqual(crc_got, crc_want, f"bad CRC in chunk {ctype!r}")
        if ctype == b"IHDR":
            ihdr = struct.unpack(">IIBBBBB", chunk)
        elif ctype == b"IDAT":
            idat.extend(chunk)
        elif ctype == b"IEND":
            seen_iend = True
        pos += 12 + length
    tc.assertTrue(seen_iend)
    tc.assertIsNotNone(ihdr)
    tc.assertEqual(ihdr[:2], (expected_w, expected_h))
    raw = zlib.decompress(bytes(idat))
    tc.assertEqual(len(raw), (1 + expected_w * 3) * expected_h)


class PluginKitRuntimeTests(unittest.TestCase):
    @unittest.skipUnless(shutil.which("mcs") and shutil.which("mono") and vp2plug.REFS.exists(),
                         "mcs, mono, or refs not available")
    def test_plugintrace_isolation_rotation_guards_and_png_builder(self):
        harness = r'''
using System;
using System.IO;
using System.Threading;
using Continental.GUI;
using PluginKit;
using M2Bench;

public class Harness
{
    public static int Main(string[] args)
    {
        string dataDir = args[0];
        string stickDir = args[1];
        string missingDir = args[2];
        string outDir = args[3];

        // 1. Isolation: Hello 0.2, Hello 0.3.0, and M2Bench write distinct trace files
        PluginTrace t02 = new PluginTrace("Hello", null, 200, dataDir, missingDir);
        PluginTrace t03 = new PluginTrace("Hello", "v0_3_0", 200, dataDir, missingDir);
        PluginTrace tm2 = new PluginTrace("M2Bench", null, 200, dataDir, stickDir);

        if (t02.FileName != "HelloTrace.txt") return 10;
        if (t03.FileName != "Hello_v0_3_0Trace.txt") return 11;
        if (tm2.FileName != "M2BenchTrace.txt") return 12;

        t02.Write("from-02");
        t03.Write("from-03");

        // Missing stick dir must NOT be created
        if (Directory.Exists(missingDir)) return 13;

        // 2. Rotation: write 30 lines (~35 bytes each -> > 1000 bytes) with 200-byte limit
        for (int i = 0; i < 30; i++)
        {
            tm2.Write("bench-line-" + i.ToString("00") + "-payload");
        }

        // Unwritable/missing data dir must never throw
        PluginTrace tbad = new PluginTrace("../bad.name", "1.2", 128, missingDir, missingDir);
        tbad.Write("should-not-throw");
        tbad.Fail("null-ex", null);

        // 3. Exception guards: paint, events, WinForms timer, threading timer, background thread
        PluginTrace tg = new PluginTrace("GuardTest", null, 16384, dataDir, missingDir);
        SafePlugin.GuardPaint(tg, "paint-ex", (GraphicsContext)null, new SafePaintAction(ThrowPaint));
        SafePlugin.GuardPaint(tg, "paint-act", new SafeAction(ThrowAction));

        EventHandler ev = SafePlugin.GuardEvent(tg, "btn-click", new EventHandler(ThrowEvent));
        ev(null, EventArgs.Empty);
        SafePlugin.GuardEvent(tg, "inline-evt", new SafeAction(ThrowAction));

        EventHandler wfTick = SafePlugin.GuardTimer(tg, "wf-timer", new EventHandler(ThrowEvent));
        wfTick(null, EventArgs.Empty);
        TimerCallback thTick = SafePlugin.GuardTimer(tg, "th-timer", new TimerCallback(ThrowTimer));
        thTick(null);
        SafePlugin.GuardTimer(tg, "inline-timer", new SafeAction(ThrowAction));

        Thread bg = SafePlugin.RunSafeThread(tg, "bg-thread", new ThreadStart(ThrowAction));
        if (bg == null) return 20;
        if (!bg.Join(5000)) return 21;

        Thread bg2 = SafePlugin.RunSafeThread(tg, "bg-state", new SafeStateAction(ThrowState), "ctx");
        if (bg2 == null) return 22;
        if (!bg2.Join(5000)) return 23;

        // 4. Synthetic PNG builder verification (FileStream: CF 3.5 lacks File.WriteAllBytes)
        WriteBytes(Path.Combine(outDir, "p64.png"), SyntheticImages.BuildRgbPng(64, 64));
        WriteBytes(Path.Combine(outDir, "p190.png"), SyntheticImages.BuildRgbPng(190, 160));
        return 0;
    }

    private static void WriteBytes(string path, byte[] data)
    {
        using (FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write))
        {
            fs.Write(data, 0, data.Length);
        }
    }

    private static void ThrowPaint(GraphicsContext gfx) { throw new InvalidOperationException("paint boom"); }
    private static void ThrowAction() { throw new ApplicationException("action boom"); }
    private static void ThrowEvent(object s, EventArgs e) { throw new ArgumentException("event boom"); }
    private static void ThrowTimer(object state) { throw new InvalidOperationException("timer boom"); }
    private static void ThrowState(object state) { throw new InvalidOperationException("state boom " + state); }
}
'''
        with tempfile.TemporaryDirectory() as td:
            tdp = Path(td)
            data_dir = tdp / "data"
            stick_dir = tdp / "stick"
            missing_dir = tdp / "missing_stick"
            out_dir = tdp / "out"
            mono_refs = tdp / "refs"
            for d in (data_dir, stick_dir, out_dir, mono_refs):
                d.mkdir()
            # Copy non-mscorlib/System CF assemblies by short name so desktop Mono uses its own mscorlib/System
            ref_map = {
                "GAC_SYSTEM.DRAWING_V3_5_0_0_CNEUTRAL_1.DLL": "System.Drawing.dll",
                "GAC_SYSTEM.WINDOWS.FORMS_V3_5_0_0_CNEUTRAL_1.DLL": "System.Windows.Forms.dll",
                "GAC_MICROSOFT.WINDOWSCE.FORMS_V3_5_0_0_CNEUTRAL_1.DLL": "Microsoft.WindowsCE.Forms.dll",
                "GAC_CONTINENTAL.CONFIGURATIONLIBRARY_V1_0_0_0_CNEUTRAL_1.DLL": "Continental.ConfigurationLibrary.dll",
                "GAC_CONTINENTAL.GUI_V1_0_0_0_CNEUTRAL_1.DLL": "Continental.GUI.dll",
                "UConnect.Utility.dll": "UConnect.Utility.dll",
            }
            for src_name, dst_name in ref_map.items():
                shutil.copy2(vp2plug.REFS / src_name, mono_refs / dst_name)

            harness_cs = tdp / "Harness.cs"
            harness_exe = tdp / "Harness.exe"
            harness_cs.write_text(harness)
            refs = [f"-reference:{vp2plug.REFS / f}" for f in vp2plug.REF_FILES]
            cmd = [
                "mcs", "-langversion:ISO-2", "-noconfig", "-nostdlib+", "-target:exe", f"-out:{harness_exe}",
            ] + refs + [
                str(ROOT / "src" / "PluginKit" / "SafePlugin.cs"),
                str(ROOT / "src" / "M2Bench" / "M2BenchApp.cs"),
                str(harness_cs),
            ]
            c = subprocess.run(cmd, capture_output=True, text=True)
            self.assertEqual(c.returncode, 0, f"mcs harness failed:\n{c.stdout}\n{c.stderr}")

            env = dict(os.environ)
            env["MONO_PATH"] = str(mono_refs)
            r = subprocess.run(["mono", str(harness_exe), str(data_dir), str(stick_dir), str(missing_dir), str(out_dir)],
                               capture_output=True, text=True, env=env)
            self.assertEqual(r.returncode, 0, f"mono harness failed (rc={r.returncode}):\n{r.stdout}\n{r.stderr}")

            # Isolation checks
            self.assertIn("from-02", (data_dir / "HelloTrace.txt").read_text())
            self.assertNotIn("from-03", (data_dir / "HelloTrace.txt").read_text())
            self.assertIn("from-03", (data_dir / "Hello_v0_3_0Trace.txt").read_text())
            self.assertNotIn("from-02", (data_dir / "Hello_v0_3_0Trace.txt").read_text())
            self.assertFalse(missing_dir.exists())

            # Rotation checks on both data_dir and stick_dir
            for base in (data_dir, stick_dir):
                cur = base / "M2BenchTrace.txt"
                prev = base / "M2BenchTrace.txt.prev"
                self.assertTrue(cur.exists(), f"missing {cur}")
                self.assertTrue(prev.exists(), f"missing {prev}")
                self.assertLessEqual(cur.stat().st_size, 200)
                self.assertLessEqual(prev.stat().st_size, 200)
                cur_text = cur.read_text()
                prev_text = prev.read_text()
                self.assertIn("bench-line-29-payload", cur_text)
                self.assertNotIn("bench-line-00-payload", prev_text)
                self.assertIn("bench-line-", prev_text)

            # Guard checks: every throwing callback was caught and traced
            guard_text = (data_dir / "GuardTestTrace.txt").read_text()
            for tag in ("paint-ex", "paint-act", "btn-click", "inline-evt",
                        "wf-timer", "th-timer", "inline-timer", "bg-thread", "bg-state"):
                self.assertIn(f"EXC {tag}:", guard_text)

            # Synthetic PNG checks
            _verify_png_bytes(self, (out_dir / "p64.png").read_bytes(), 64, 64)
            _verify_png_bytes(self, (out_dir / "p190.png").read_bytes(), 190, 160)


if __name__ == "__main__":
    unittest.main()
