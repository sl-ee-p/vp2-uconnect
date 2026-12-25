#!/usr/bin/env python3
"""Build the VP2Media standalone app (docs/59) against the unit's 12.00.24.01 reference assemblies.

  build_media_app.py [OUT_DIR]      default ~/research/vp2/apps/VP2Media-<version>

Writes OUT_DIR/VP2Media/PROG/ in the layout AppManager expects (docs/25 §2.1):
  VP2Media.exe                .NET CF 3.5 WinExe: src/MediaApp + media/core + navlink/core + src/Common/Watchdog.cs
  VP2Media.png                32x32 RGBA list icon
  VP2Media_SC.png, _SCD.png   100x30 RGBA APPS-menu shortcut (enabled / disabled)
  ICONS/cf_*.png              the Media screen's images (night _n and day _d; opaque: no PNG alpha on the unit), media/cofano
Nothing here touches the unit; installing is a separate, owner-approved step (docs/59 A3).
"""
import re
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))

RESEARCH = Path.home() / "research" / "vp2"
REFS = RESEARCH / "phaseZ" / "refs"
APP = "VP2Media"
REF_FILES = ["GAC_MSCORLIB_V3_5_0_0_CNEUTRAL_1.DLL", "GAC_SYSTEM_V3_5_0_0_CNEUTRAL_1.DLL",
             "GAC_SYSTEM.DRAWING_V3_5_0_0_CNEUTRAL_1.DLL", "GAC_SYSTEM.WINDOWS.FORMS_V3_5_0_0_CNEUTRAL_1.DLL",
             "GAC_MICROSOFT.WINDOWSCE.FORMS_V3_5_0_0_CNEUTRAL_1.DLL", "GAC_CONTINENTAL.GUI_V1_0_0_0_CNEUTRAL_1.DLL",
             "GAC_CONTINENTAL.APPMANAGEMENT_V1_0_0_0_CNEUTRAL_1.DLL", "GAC_CONTINENTAL.GENERAL.LOGGER_V1_0_0_0_CNEUTRAL_1.DLL",
             "GAC_CONTINENTAL.AUDIO_V1_0_0_0_CNEUTRAL_1.DLL", "GAC_CONTINENTAL.MEDIA_V1_0_0_0_CNEUTRAL_1.DLL"]
ICON_SRC = ROOT / "media" / "mockup" / "out" / "icons"      # the APPS menu icons
COFANO = ROOT / "media" / "cofano"                           # the owner's Media screen images, one folder per theme
BADGE = RESEARCH / "design"                                  # logo_night.png, logo_day.png: a trademark, so not in the public repo


def version():
    m = re.search(r'Version = "([0-9.]+)"', (ROOT / "src" / "MediaApp" / "MediaApp.cs").read_text())
    return m.group(1)


# Unproven factory calls (docs/01 rule 9): switch -> files of src/MediaApp/pending/ it adds, see src/MediaApp/Wiring.cs.
# build(), the only way to an installable app or a stick, takes no switches: these are for the rehearsal and IL tests.
PENDING = {"VP2_ART": ["ArtReader.cs"],
           "VP2_MEDIA_COMMANDS": ["MediaCommands.cs"], "VP2_RADIO_COMMANDS": ["RadioCommands.cs"],
           "VP2_RADIO": ["RadioReader.cs"]}
BROADCAST = ["GAC_CONTINENTAL.BROADCAST_V1_0_0_0_CNEUTRAL_1.DLL"]            # an assembly the shipped app does not need
PENDING_REFS = {"VP2_RADIO": BROADCAST, "VP2_RADIO_COMMANDS": BROADCAST}


def sources(switches=()):
    files = sorted((ROOT / "navlink" / "core").glob("*.cs")) + sorted((ROOT / "media" / "core").glob("*.cs"))
    files += sorted((ROOT / "src" / "MediaApp").glob("*.cs")) + [ROOT / "src" / "Common" / "Watchdog.cs"]
    files += [ROOT / "src" / "MediaApp" / "pending" / f for s in switches for f in PENDING[s]]
    return [str(f) for f in files]


def compile_exe(out_exe, switches=()):
    cmd = ["mcs", "-noconfig", "-nostdlib+", "-target:winexe", "-optimize+", "-langversion:ISO-2", f"-out:{out_exe}"]
    cmd += [f"-define:{s}" for s in switches]
    cmd += [f"-reference:{REFS / f}" for f in REF_FILES + sorted({f for s in switches for f in PENDING_REFS.get(s, [])})] + sources(switches)
    r = subprocess.run(cmd, capture_output=True, text=True)
    if r.returncode:
        sys.exit("mcs failed:\n" + r.stdout + r.stderr)
    return out_exe


def app_icons(prog):
    """APPS menu icons from media/mockup/design.py (app_*.png): RGBA like the factory's, the HMI keeps their alpha."""
    for stem in ("", "_SC", "_SCD"):
        src = ICON_SRC / f"app_{APP}{stem}.png"
        if not src.exists():
            sys.exit(f"missing {src}: run media/build_mockups.sh")
        (prog / f"{APP}{stem}.png").write_bytes(src.read_bytes())


def screen_icons(prog):
    """The images of media/cofano under the names CofanoLayout.cs draws. The logo is the owner's badge if it is there, else plain."""
    icons = prog / "ICONS"
    icons.mkdir(parents=True, exist_ok=True)
    n = 0
    for theme in ("night", "day"):
        for p in sorted((COFANO / theme).glob("*.png")):
            badge = BADGE / f"logo_{theme}.png"
            data = (badge if p.stem == "logo" and badge.exists() else p).read_bytes()
            if data[24] != 8 or data[25] != 2:
                sys.exit(f"{p}: not 8-bit RGB (the unit ignores alpha)")
            (icons / f"cf_{p.stem}_{theme[0]}.png").write_bytes(data)
            n += 1
    return n


def stage_refs(directory):
    """Copy the Continental and forms/drawing reference assemblies into `directory` under their assembly names, so monodis can resolve
    them when it disassembles an EXE placed there (otherwise it prints BROKEN CLASS or crashes)."""
    directory = Path(directory)
    for f in sorted([*REFS.glob("GAC_CONTINENTAL.*.DLL"), *REFS.glob("GAC_SYSTEM.WINDOWS.FORMS_*.DLL"), *REFS.glob("GAC_SYSTEM.DRAWING_*.DLL"),
                     *REFS.glob("GAC_MICROSOFT.WINDOWSCE.FORMS_*.DLL")]):
        r = subprocess.run(["monodis", "--assembly", str(f)], capture_output=True, text=True)
        m = re.search(r"^Name:\s*(\S+)", r.stdout, re.M)
        if m:
            (directory / (m.group(1) + ".dll")).write_bytes(f.read_bytes())


def disassemble(exe):
    """The whole IL of an EXE staged with stage_refs. monodis dies halfway on a signature it cannot resolve and leaves a dump
    that looks fine, so an incomplete one is an error: the allowlist tests must never pass on half an EXE."""
    r = subprocess.run(["monodis", exe.name], capture_output=True, text=True, cwd=exe.parent)
    types = subprocess.run(["monodis", "--typedef", exe.name], capture_output=True, text=True, cwd=exe.parent).stdout
    want = len(re.findall(r"^\d+: ", types, re.M)) - 1        # without <Module>
    got = len(re.findall(r"\} // end of class ", r.stdout))
    if r.returncode or not want or got < want:
        raise RuntimeError(f"monodis {exe.name}: exit {r.returncode}, {got} of {want} types dumped\n{r.stderr[-300:]}{r.stdout[-300:]}")
    return r.stdout


def factory_calls(exe):
    """Members of Continental.Media / .Audio / .Broadcast types that the EXE's IL calls."""
    with tempfile.TemporaryDirectory() as tmp:
        shutil.copy(exe, tmp)
        stage_refs(tmp)
        il = disassemble(Path(tmp) / Path(exe).name)
    return il, set(re.findall(r"(?:call|callvirt|newobj|ldftn) +.*\[Continental\.(?:Media|Audio|Broadcast)\]Continental\.[\w./]+::([A-Za-z_.']+)\(", il))


def build(out=None):
    out = Path(out) if out else RESEARCH / "apps" / f"{APP}-{version()}"
    prog = out / APP / "PROG"
    prog.mkdir(parents=True, exist_ok=True)
    compile_exe(prog / f"{APP}.exe")
    app_icons(prog)
    n = screen_icons(prog)
    print(f"built {APP} {version()}: {prog} ({n} screen icons)")
    return prog


if __name__ == "__main__":
    build(sys.argv[1] if len(sys.argv) > 1 else None)
