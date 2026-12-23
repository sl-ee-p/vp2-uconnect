"""Static checks of the stage-3 HelloApp install/removal scripts (docs/68). Stdlib unittest."""
import re
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "s2"))
import autolaunch as al  # noqa: E402

WRITES = re.compile(r'^(md|copy|del|rd)\b', re.I)


def lines(script):
    return [l for l in script.split("\r\n") if l]


class Labels(unittest.TestCase):
    def test_labels_unique_and_targets_exist(self):
        for script in (al.INSTALL_CMD, al.REMOVE_CMD, al.INSTALL2_CMD, al.INSTALL3_CMD):
            labels = [l[1:] for l in lines(script) if l.startswith(":")]
            self.assertEqual(len(labels), len(set(labels)))
            for t in re.findall(r"goto (\w+)", script):
                self.assertIn(t, labels)


class NoFolderExistTests(unittest.TestCase):
    def test_if_exist_only_on_files(self):
        # docs/68 §9: CE CMD's IF EXIST is false for folders, so every tested path must end in a file name
        for script in (al.INSTALL_CMD, al.REMOVE_CMD, al.INSTALL2_CMD, al.INSTALL3_CMD):
            for path in re.findall(r'if (?:not )?exist "([^"]+)"', script):
                self.assertRegex(path, r"\.[A-Za-z]{3}$", path)


class Install(unittest.TestCase):
    def test_guards_before_first_write(self):
        ls = lines(al.INSTALL_CMD)
        first = next(i for i, l in enumerate(ls) if WRITES.match(l))
        guards = [i for i, l in enumerate(ls) if l.startswith("if ") and "goto abort" in l]
        self.assertTrue(guards and max(guards) < first)

    def test_only_targets_plug_dir_and_no_overwrite(self):
        for l in lines(al.INSTALL_CMD):
            if WRITES.match(l):
                self.assertNotRegex(l, r'^(del|rd)', l)
                self.assertIn(al.PLUG, l.split('" "')[-1] if l.lower().startswith("copy") else l)
            if ">" in l:
                self.assertIn('> "\\Hard Disk\\AutoLaunch\\', l)

    def test_descriptor_copied_last(self):
        copies = [l for l in lines(al.INSTALL_CMD) if l.lower().startswith("copy")]
        self.assertTrue(copies[-1].endswith('PLUG_HelloApp.bin"'))
        self.assertEqual(len(copies), len(al.PAYLOAD))

    def test_payload_never_under_applications_on_stick(self):
        self.assertNotIn("\\Hard Disk\\Applications", al.INSTALL_CMD)


class Install2(unittest.TestCase):
    def test_guards_before_first_write_and_no_delete(self):
        ls = lines(al.INSTALL2_CMD)
        first = next(i for i, l in enumerate(ls) if re.search(r"\b(md|copy) ", l))
        guards = [i for i, l in enumerate(ls) if l.startswith("if ") and "goto abort" in l]
        self.assertTrue(guards and max(guards) < first)
        self.assertNotRegex(al.INSTALL2_CMD, r"(?im)^\s*(if .*\s)?(del|rd) ")

    def test_every_copy_skipped_if_target_exists_and_bin_last(self):
        ls = lines(al.INSTALL2_CMD)
        copies = [i for i, l in enumerate(ls) if l.startswith("copy ")]
        bin_copies = [i for i in copies if "PLUG_HelloApp.bin" in ls[i]]
        self.assertTrue(min(bin_copies) > max(i for i in copies if i not in bin_copies))
        for i in copies:   # the guard is the nearest "if exist <dst> goto next_" above (cd lines between)
            j = max(k for k in range(i) if ls[k].startswith("if exist") and "goto next_" in ls[k])
            self.assertLess(i - j, 3)

    def test_outputs_only_to_stick(self):
        for l in lines(al.INSTALL2_CMD):
            for target in re.findall(r'2?> "([^"]+)"', l):
                self.assertTrue(target.startswith("\\Hard Disk\\AutoLaunch\\"), target)


class Logs(unittest.TestCase):
    def test_read_only_on_unit(self):
        for l in lines(al.LOGS_CMD):
            self.assertNotRegex(l, r"(?i)^(md|del|rd|move|ren)\b")
            if l.lower().startswith("copy"):
                self.assertTrue(l.split('" "')[1].startswith(al.G), l)
            for target in re.findall(r'> "([^"]+)"', l):
                self.assertTrue(target.startswith(al.G), target)


class Collect(unittest.TestCase):
    def test_collects_rotated_traces_read_only(self):
        ls = al.collect_lines("Z")
        self.assertTrue(any(l.startswith("copy") and "*Trace.txt.prev" in l for l in ls))
        for l in ls:
            self.assertNotRegex(l, r"(?i)^(md|del|rd|move|ren)\b")
            if l.lower().startswith("copy"):
                self.assertTrue(l.split('" "')[1].startswith(al.COLLECT), l)


class Install3(unittest.TestCase):
    def test_only_deletion_is_old_bin_and_guards_first(self):
        ls = lines(al.INSTALL3_CMD)
        dels = [l for l in ls if re.search(r"\bdel ", l)]
        self.assertEqual(len(dels), 1)
        self.assertTrue(dels[0].endswith('"%s"' % al.OLD_BIN))
        first = next(i for i, l in enumerate(ls) if re.search(r"\b(del|md|copy) ", l))
        guards = [i for i, l in enumerate(ls) if l.startswith("if ") and "goto abort_" in l and "old_bin" not in l]
        self.assertTrue(max(guards) < first)

    def test_new_files_only_in_plug2_bin_last(self):
        copies = [l for l in lines(al.INSTALL3_CMD) if l.startswith("copy ")]
        self.assertTrue(copies[-1].split('" "')[1].endswith('PLUG_Hello2.bin"' ) or 'PLUG_Hello2.bin"' in copies[-1])
        for l in copies:
            self.assertTrue(l.split('" "')[1].startswith(al.PLUG2), l)


class Remove(unittest.TestCase):
    def test_bin_deleted_first_and_scope(self):
        dels = [l for l in lines(al.REMOVE_CMD) if re.search(r"\b(del|rd) ", l)]
        self.assertIn("PLUG_HelloApp.bin", dels[0])
        for l in dels:
            self.assertIn(al.PLUG, l)
            self.assertNotIn("/S", l.upper().split('"')[-1] + l.upper().split('"')[0])


if __name__ == "__main__":
    unittest.main()
