"""docs/61: every command in the car checklist must be one the tools accept, wait longer than its run can last, and make
at most the new calls it names. Nothing is run: only the argument parser is used, with every action replaced."""
import re
import shlex
import sys
import unittest
from pathlib import Path
from unittest import mock

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))
import car_dryrun  # noqa: E402
import vp2shot  # noqa: E402

DOC = (ROOT / "docs" / "61-car-session-checklist.md").read_text()
START_S = 25        # attach to EXE start on the unit (22 s on 2026-12-25, docs/58 §2)


def commands():
    p = "python3 tools/vp2shot.py "
    return sorted(c[len(p):] for c in car_dryrun.commands() if c.startswith(p))


def parse(line):
    """The action and arguments vp2shot would run, with every action stubbed."""
    seen = []
    names = ("take", "fb", "erg", "drive", "net", "nav", "svc", "media_probe", "regs", "tap_selftest", "proc", "stick")
    patches = [mock.patch.object(vp2shot, n, side_effect=lambda *a, _n=n, **k: seen.append((_n, a))) for n in names]
    with mock.patch.object(sys, "argv", ["vp2shot.py"] + shlex.split(line)):
        for p in patches:
            p.start()
        try:
            vp2shot.main()
        finally:
            mock.patch.stopall()
    return seen[0]


def longest(step):
    """Seconds a Svc step can take at most (src/SvcProbe/Svc.cs)."""
    kind, _, rest = step.partition(":")
    if kind == "wait":
        return int(rest) / 1000
    if kind == "listen":
        return min(60, int(rest.rsplit(":", 1)[1]))
    if kind == "evmeta":
        parts = rest.split(":")
        return int(parts[1]) * (1 if len(parts) > 2 else 2)
    if kind == "meta":
        return 15 if rest.endswith(":list") else 9 if rest.endswith(":art") else 24
    return 3


class Checklist(unittest.TestCase):
    def test_every_command_parses(self):
        self.assertGreaterEqual(len(commands()), 10)
        for c in commands():
            with self.subTest(c):
                self.assertTrue(parse(c))

    def test_the_stick_is_never_pulled_while_the_probe_runs(self):
        """docs/58: a process that dies inside a factory call reset the unit, and the EXE runs from the stick."""
        checked = 0
        for c in commands():
            name, args = parse(c)
            if name == "svc":
                run = sum(longest(s) for s in args[0])
                self.assertLess(run, 110, f"{c}: the probe's own watchdog fires at 120 s")
                self.assertGreater(args[1], START_S + run + 10, c)
                checked += 1
            elif name == "media_probe":
                self.assertGreater(args[1], START_S + args[0] + 30, f"{c}: longer than the watchdog")
                checked += 1
        self.assertGreaterEqual(checked, 7)

    def test_the_lift_of_rule_5_names_only_our_own_places(self):
        rules = " ".join((ROOT / "docs" / "01-status.md").read_text().split())
        lift = rules[rules.index("Lifted by the owner on 2026-12-25 for the app **VP2Media** only"):rules.index("The lift ends when the app is removed.")]
        allowed, forbidden = lift.split("Everything else stays forbidden")
        self.assertEqual(set(re.findall(r"`([^`]*\\[^`]*)`", allowed)),
                         {"\\Applications\\VP2Media\\", "HKLM\\Applications\\VP2Media", "HKLM\\Application_Manifests\\VP2Media"})
        for place in ("HKLM\\LUM", "HKLM\\SETTINGS", ".reg"):
            self.assertIn(place, forbidden)
        extension = rules[rules.index("*Extended by the owner on 2026-12-25*"):rules.index("(Only on removal,")]
        self.assertEqual(set(re.findall(r"`([^`]*\\[^`]*)`", extension)),
                         {"HKLM\\Applications\\VP2Media", "\\Applications\\AppsRegSave_2.reg"})


if __name__ == "__main__":
    unittest.main()
