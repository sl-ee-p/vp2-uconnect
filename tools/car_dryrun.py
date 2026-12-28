#!/usr/bin/env python3
"""Dry run of the car checklist (docs/61): every documented command through the real tools, with the car replaced.

  tools/car_dryrun.py [TEXT]     run the commands (those containing TEXT) and print what the operator would see

What is real: vp2shot.py, vp2lock.py, vp2stick.py's unlock, the stick tree with its compiled EXEs and scripts. What is replaced: the
phone-stick. Its stand-in reads the tree as the unit's AutoLauncher would, takes the program and its arguments from run.cmd and
  - Svc.exe: runs the same source against the fake SDK (src/SvcProbe/fake/);
  - regs.cmd: executes the script's own dir/copy/ECHO lines on a made-up unit;
  - AppReg.exe: runs its rehearsal build on a made-up registry like the unit's (tools/fake_registry.py), rule 5 taken as lifted;
  - VP2Media.exe, Drive.exe: cannot run off-car; the tree and the step list are checked instead, and the log is a canned one.
Nothing reaches a phone or the unit: adb is never called, and the crash lock and the research folder are temporary copies.
"""
import contextlib
import functools
import io
import os
import re
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path
from unittest import mock

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
import fake_registry  # noqa: E402

FAKE = ROOT / "src" / "SvcProbe" / "fake"
DOC = ROOT / "docs" / "61-car-session-checklist.md"
STICK = "\\Hard Disk\\"


def commands():
    """Every command of the checklist, from `...` and from code blocks. One that runs over a line end is an error: pasted into a
    shell, its second line would be a command of its own."""
    text = DOC.read_text()
    blocks = re.findall(r"^```\n(.*?)^```$", text, re.S | re.M)
    text = re.sub(r"^```\n.*?^```$", "", text, flags=re.S | re.M)
    inline = re.findall(r"`(python3 tools/vp2[^`]+)`", text)
    broken = [c for c in inline if "\n" in c]
    if broken:
        raise SystemExit(f"command broken over two lines in {DOC.name}: {broken[0]!r}")
    return list(dict.fromkeys(inline + [l for b in blocks for l in b.splitlines() if l.startswith("python3 tools/")]))


class Unit:
    """The stand-in for phone and unit."""

    def __init__(self, tmp):
        self.tmp, self.stick, self.notes, self.env = Path(tmp), None, [], {}
        self.svc = self.build_svc()
        self.appreg = fake_registry.compile_exe(self.tmp / "AppReg.exe")
        self.registry = fake_registry.FakeUnit(self.tmp / "unit")

    def build_svc(self):
        t = self.tmp / "svc"
        t.mkdir()

        def mcs(*a):
            r = subprocess.run(["mcs", *map(str, a)], capture_output=True, text=True)
            if r.returncode:
                raise SystemExit(r.stdout + r.stderr)
        win = f"-r:{t / 'FakeWin.dll'}"
        mcs("-target:library", f"-out:{t / 'FakeWin.dll'}", FAKE / "FakeWin.cs")
        mcs("-target:library", win, f"-out:{t / 'Continental.Media.dll'}", FAKE / "FakeMedia.cs")
        for n in ("Audio", "Broadcast"):
            mcs("-target:library", win, f"-define:FAKE_{n.upper()}", f"-out:{t / f'Continental.{n}.dll'}", FAKE / "FakeAudioBroadcast.cs")
        mcs("-define:FAKE_WIN", f"-out:{t / 'Svc.exe'}", win, *[f"-r:{t / f'Continental.{n}.dll'}" for n in ("Media", "Audio", "Broadcast")],
            ROOT / "src" / "SvcProbe" / "Svc.cs", ROOT / "src" / "Common" / "Watchdog.cs")
        return t / "Svc.exe"

    def path(self, ce):
        assert ce.startswith(STICK), ce
        return self.stick / ce[len(STICK):].replace("\\", "/")

    # ---- what vp2shot.stick() would do with vp2stick.py
    def __call__(self, cmd, *args):
        if cmd == "cycle":
            self.stick = self.tmp / "stick"
            shutil.rmtree(self.stick, ignore_errors=True)
            shutil.copytree(args[0], self.stick)
            line = (self.stick / "AutoLaunch" / "Autolaunch.txt").read_text().strip()
            script = re.search(r'/C "([^"]+)"', line).group(1)
            self.run_script(self.path(script).read_text())
        elif cmd == "pull":
            shutil.copytree(self.stick, args[0], dirs_exist_ok=True)
            import vp2lock
            vp2lock.check(args[0])
        else:
            raise AssertionError(f"unexpected stick command {cmd}")

    def run_script(self, script):
        for l in script.replace("\r", "").split("\n"):
            m = re.match(r'"([^"]+\.exe)" "([^"]+)" (.*?) > "([^"]+)"$', l)
            if m:
                self.run_exe(*m.groups())
            elif l and not l.startswith("@"):
                self.shell(l)

    def shell(self, l):
        body, _, out = l.partition(" > ")
        text = ""
        if body.startswith("ECHO "):
            text = body[5:]
        elif body.startswith("dir "):
            text = "(listing)"
        elif body.startswith("copy "):
            src, dst = re.findall(r'"([^"]+)"', body)
            assert src == "\\Applications\\*.reg", f"only the .reg files may be copied: {src}"
            files = ("AppsRegSave_1.reg", "AppsRegSave_2.reg", "AppsLUM.reg", "AppMgrSettings.reg")
            for f in files:
                (self.path(dst) / f).write_text("REGEDIT4\n")
            text = f"{len(files)} file(s) copied"
        else:
            raise AssertionError(f"a line the dry run does not know: {l}")
        if out:
            self.path(out.strip('"')).write_text(text + "\n")

    def run_exe(self, exe, out, args, log):
        name, out = exe.rsplit("\\", 1)[1], self.path(out)
        assert self.path(exe).exists(), f"{name} is not on the stick"
        if name == "Svc.exe":
            steps = out / args[1:]                 # the waits are real time in the probe: shortened here, checked in test_car_checklist.py
            steps.write_text(re.sub(r"wait:\d+", "wait:10", re.sub(r"((?:listen|evmeta):\w+):\d+", r"\1:2", steps.read_text())))
            r = subprocess.run(["mono", str(self.svc), str(out), *args.split()], capture_output=True, text=True,
                               env={**os.environ, "FAKE_FILL_MS": "300", "FAKE_ART_MS": "300", **self.env})
            self.path(log).write_text(r.stdout + r.stderr)
        elif name == "AppReg.exe":
            mode, _, payload = args.partition(" ")
            self.registry.run(self.appreg, out, mode, *([self.path(payload.strip('"'))] if payload else []), **self.env)
        elif name == "Drive.exe":
            self.check_steps(out / args[1:])
            (out / "DRIVE_LOG.TXT").write_text("261225 00:00:00.000 end rc=0\n")
        elif name == "VP2Media.exe":
            assert re.fullmatch(r"probe \d+ drive", args), args
            assert self.path(exe).with_name("Drive.exe").exists(), "the app starts Drive.exe from its own folder"
            self.check_steps(out / "STEPS.TXT")
            import build_media_app
            all_imgs = build_media_app.shipped_images(self.path(exe).with_name("ICONS"))
            have = {i for i in all_imgs if not i.startswith(("dna_", "pk_"))} - {"cf_sheet_n", "cf_sheet_d"}
            want = {f"cf_{p.stem}_{t[0]}" for t in ("night", "day") for p in (ROOT / "media" / "cofano" / t).glob("*.png")}
            want |= {f"cf_ring_{i:02d}_{t}" for t in "nd" for i in range(5, 41, 5)}
            assert have == want, "images missing on the stick"
            assert {i for i in all_imgs if i.startswith("pk_")} == {p.stem for p in build_media_app.PARKING.glob("pk_*.png")}, "parking images missing on the stick"
            (out / "MEDIA_LOG.TXT").write_text("261225 00:00:00.000 end rc=0\n")
            (out / "DRIVE_LOG.TXT").write_text("261225 00:00:00.000 end rc=0\n")
        else:
            raise AssertionError(f"no stand-in for {name}")

    def check_steps(self, f):
        known = set(re.findall(r'st(?: == |\.StartsWith\()"(\w+:?)"', (ROOT / "src" / "Drive" / "Drive.cs").read_text()))
        for s in f.read_text().split():
            assert s in known or s.split(":")[0] + ":" in known, f"Drive.exe does not know the step {s}"
            assert s != "key:03", "never ON/OFF (docs/56 §3)"


@contextlib.contextmanager
def session():
    """vp2shot and vp2stick with the car replaced; yields (run, unit)."""
    import make_test_music
    import vp2app
    import vp2lock
    import vp2shot
    import vp2stick
    with tempfile.TemporaryDirectory(prefix="dryrun-") as tmp:
        t = Path(tmp)
        unit = Unit(t)
        lock = t / "STICK_LOCK.TXT"
        lock.write_text("2026-12-25 01:05:35 the lock of the incident\n")

        def adb(serial, *a, **k):
            raise AssertionError(f"adb must never be called in a dry run: {a}")

        def run(cmd):
            shutil.rmtree(t / "research", ignore_errors=True)      # names are by the second, and nothing waits here
            argv = cmd.replace("python3 tools/", "").split()
            text = io.StringIO()
            with mock.patch.object(sys, "argv", argv), contextlib.redirect_stdout(text), contextlib.redirect_stderr(text):
                try:
                    {"vp2app.py": vp2app.main, "vp2shot.py": vp2shot.main, "vp2lock.py": vp2lock.main, "vp2stick.py": vp2stick.main}[argv[0]]()
                except SystemExit as e:
                    if e.code:
                        text.write(f"[exit {e.code}]\n")
            return text.getvalue()

        with mock.patch.object(vp2shot, "stick", unit), mock.patch.object(vp2app, "lifted", lambda mode, drive=False: True), mock.patch.object(vp2shot.time, "sleep"), \
                mock.patch.object(vp2shot, "RESEARCH", t / "research"), mock.patch.object(vp2lock, "LOCK", lock), \
                mock.patch.object(make_test_music, "make", functools.partial(make_test_music.make, seconds=1)), \
                mock.patch.object(vp2stick, "adb", adb), mock.patch.object(vp2stick, "usb_powered", lambda s: True), \
                mock.patch.object(vp2stick, "attached", lambda s: False), \
                mock.patch.object(vp2stick, "unlock", functools.partial(vp2stick.unlock, sleep=lambda s: None)), \
                mock.patch.object(vp2stick, "sh", lambda s, script, check=True: "configured\n"):
            yield run, unit


def main():
    only = sys.argv[1] if len(sys.argv) > 1 else ""
    with session() as (run, unit):
        for c in commands():
            if only in c and "<" not in c:
                print(f"\n$ {c}\n{run(c).rstrip()}")


if __name__ == "__main__":
    main()
