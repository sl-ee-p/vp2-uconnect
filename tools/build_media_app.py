#!/usr/bin/env python3
"""Build the VP2Media standalone app (docs/59) against the unit's 12.00.24.01 reference assemblies.

  build_media_app.py [OUT_DIR]      default ~/research/vp2/apps/VP2Media-<version>

Writes OUT_DIR/VP2Media/PROG/ in the layout AppManager expects (docs/25 §2.1):
  VP2Media.exe                .NET CF 3.5 WinExe: src/MediaApp + media/core + navlink/core + src/Common/Watchdog.cs
  VP2Media.png                32x32 RGBA list icon
  VP2Media_SC.png, _SCD.png   100x30 RGBA APPS-menu shortcut (enabled / disabled)
  ICONS/*.png                 design v2 images (night set; opaque, composited at build: no PNG alpha on the unit)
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
import make_hello_assets as desc   # noqa: E402
import png_flatten                 # noqa: E402

RESEARCH = Path.home() / "research" / "vp2"
REFS = RESEARCH / "phaseZ" / "refs"
APP = "VP2Media"
REF_FILES = ["GAC_MSCORLIB_V3_5_0_0_CNEUTRAL_1.DLL", "GAC_SYSTEM_V3_5_0_0_CNEUTRAL_1.DLL",
             "GAC_SYSTEM.DRAWING_V3_5_0_0_CNEUTRAL_1.DLL", "GAC_SYSTEM.WINDOWS.FORMS_V3_5_0_0_CNEUTRAL_1.DLL",
             "GAC_MICROSOFT.WINDOWSCE.FORMS_V3_5_0_0_CNEUTRAL_1.DLL", "GAC_CONTINENTAL.GUI_V1_0_0_0_CNEUTRAL_1.DLL",
             "GAC_CONTINENTAL.APPMANAGEMENT_V1_0_0_0_CNEUTRAL_1.DLL", "GAC_CONTINENTAL.GENERAL.LOGGER_V1_0_0_0_CNEUTRAL_1.DLL",
             "GAC_CONTINENTAL.AUDIO_V1_0_0_0_CNEUTRAL_1.DLL", "GAC_CONTINENTAL.MEDIA_V1_0_0_0_CNEUTRAL_1.DLL"]
ICON_SRC = ROOT / "media" / "mockup" / "out" / "icons"
# design v2 images are opaque by construction (media/mockup/design.py); flattening onto the bar colour is a safety net
SAFETY_BG = "0c0d10"


def version():
    m = re.search(r'Version = "([0-9.]+)"', (ROOT / "src" / "MediaApp" / "MediaApp.cs").read_text())
    return m.group(1)


def sources():
    files = sorted((ROOT / "navlink" / "core").glob("*.cs")) + sorted((ROOT / "media" / "core").glob("*.cs"))
    files += sorted((ROOT / "src" / "MediaApp").glob("*.cs")) + [ROOT / "src" / "Common" / "Watchdog.cs"]
    return [str(f) for f in files]


def compile_exe(out_exe):
    cmd = ["mcs", "-noconfig", "-nostdlib+", "-target:winexe", "-optimize+", "-langversion:ISO-2", f"-out:{out_exe}"]
    cmd += [f"-reference:{REFS / f}" for f in REF_FILES] + sources()
    r = subprocess.run(cmd, capture_output=True, text=True)
    if r.returncode:
        sys.exit("mcs failed:\n" + r.stdout + r.stderr)
    return out_exe


def note_painter(w, h, fg, bg, label_bars):
    """A music note (stem, flag, head) on a rounded dark plate; optional bars to the right for the 100x30 shortcut."""
    rad = min(w, h) * 0.2

    def inside(x, y):
        cx = min(max(x, rad), w - 1 - rad)
        cy = min(max(y, rad), h - 1 - rad)
        return (x - cx) ** 2 + (y - cy) ** 2 <= rad * rad

    s = min(w, h)

    def painter(x, y):
        if not inside(x, y):
            return (0, 0, 0, 0)
        u, v = x / s, y / s
        stem = 0.52 <= u <= 0.60 and 0.18 <= v <= 0.70
        flag = 0.60 <= u <= 0.80 and 0.18 <= v <= 0.30 + (u - 0.60) * 0.6
        head = ((u - 0.44) / 0.17) ** 2 + ((v - 0.72) / 0.12) ** 2 <= 1
        bars = label_bars and any(lo <= x <= lo + 6 and h * (0.75 - k * 0.15) <= y <= h * 0.8
                                  for k, lo in enumerate((44, 56, 68, 80)))
        return fg if (stem or flag or head or bars) else bg

    return painter


def app_icons(prog):
    on, off = (255, 168, 32, 255), (150, 150, 150, 255)   # Theme accent / grey
    plate, plate_off = (26, 26, 26, 255), (60, 60, 60, 255)
    (prog / f"{APP}.png").write_bytes(desc.png(32, 32, note_painter(32, 32, on, plate, False)))
    (prog / f"{APP}_SC.png").write_bytes(desc.png(100, 30, note_painter(100, 30, on, plate, True)))
    (prog / f"{APP}_SCD.png").write_bytes(desc.png(100, 30, note_painter(100, 30, off, plate_off, True)))


def screen_icons(prog):
    icons = prog / "ICONS"
    icons.mkdir(parents=True, exist_ok=True)
    pngs = sorted(ICON_SRC.glob("*_n.png"))
    if not pngs:
        sys.exit(f"no images in {ICON_SRC}: run media/build_mockups.sh")
    for p in pngs:
        data = p.read_bytes()
        opaque = data[25] == 2   # IHDR colour type 2 = RGB without alpha: nothing to flatten
        (icons / p.name).write_bytes(data if opaque else png_flatten.flatten(data, png_flatten.parse_rgb(SAFETY_BG)))
    return len(pngs)


def stage_refs(directory):
    """Copy the Continental reference assemblies into `directory` under their assembly names, so monodis can resolve
    them when it disassembles an EXE placed there (otherwise it prints BROKEN CLASS or crashes)."""
    directory = Path(directory)
    for f in sorted(REFS.glob("GAC_CONTINENTAL.*.DLL")):
        r = subprocess.run(["monodis", "--assembly", str(f)], capture_output=True, text=True)
        m = re.search(r"^Name:\s*(\S+)", r.stdout, re.M)
        if m:
            (directory / (m.group(1) + ".dll")).write_bytes(f.read_bytes())


def factory_calls(exe):
    """Members of Continental.Media / Continental.Audio types that the EXE's IL calls."""
    with tempfile.TemporaryDirectory() as tmp:
        shutil.copy(exe, tmp)
        stage_refs(tmp)
        il = subprocess.run(["monodis", Path(exe).name], capture_output=True, text=True, cwd=tmp).stdout
    return il, set(re.findall(r"(?:call|callvirt|newobj|ldftn) +.*\[Continental\.(?:Media|Audio)\]Continental\.[\w./]+::([A-Za-z_.']+)\(", il))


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
