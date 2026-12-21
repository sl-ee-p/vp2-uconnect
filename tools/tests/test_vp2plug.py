"""Tests for tools/vp2plug.py and generic M1 AutoLauncher script builders (including PLUG_Hello2 + 0.1 removal)."""
import json
import re
import shutil
import sys
import tempfile
import unittest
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


if __name__ == "__main__":
    unittest.main()
