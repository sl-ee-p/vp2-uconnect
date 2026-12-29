#!/usr/bin/env python3
"""Build the VP2Drive standalone app, the live driving data screen (docs/65), against the unit's 12.00.24.01 reference assemblies.

  build_drive_app.py [OUT_DIR]      default ~/research/vp2/apps/VP2Drive-<version>

Writes OUT_DIR/VP2Drive/PROG/ as tools/build_media_app.py does for VP2Media: the EXE, the three APPS menu icons, ICONS/dr_{background,plain,list}_{n,d}.png, the car of the
health page dr_health*.png and the pictures of the pop-ups, ICONS/dna_*.png and ev_*.png (docs/70).
Nothing here touches the unit; installing is a separate, owner-approved step (docs/65 D6).
"""
import re
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
import build_media_app as media  # noqa: E402

APP = "VP2Drive"
SRC = ROOT / "src" / "DriveApp"
REF_FILES = [f for f in media.REF_FILES if "CONTINENTAL.AUDIO" not in f and "CONTINENTAL.MEDIA" not in f]
IMAGES = ROOT / "media" / "drive" / "images"


def version():
    return re.search(r'Version = "([0-9.]+)"', (SRC / "DriveApp.cs").read_text()).group(1)


def core():
    """Everything that also runs off-car: the shared cores and this screen's."""
    return [str(f) for d in ("navlink/core", "media/core", "media/drive/core") for f in sorted((ROOT / d).glob("*.cs"))]


def sources():
    return core() + [str(f) for f in [*sorted(SRC.glob("*.cs")), *sorted((ROOT / "src" / "Common").glob("*.cs")), ROOT / "src" / "MediaApp" / "AppTrace.cs"]]


def compile_exe(out_exe, defines=()):
    cmd = ["mcs", "-noconfig", "-nostdlib+", "-target:winexe", "-optimize+", "-langversion:ISO-2", *[f"-define:{d}" for d in defines], f"-out:{out_exe}"]
    r = subprocess.run(cmd + [f"-reference:{media.REFS / f}" for f in REF_FILES] + sources(), capture_output=True, text=True)
    if r.returncode:
        sys.exit("mcs failed:\n" + r.stdout + r.stderr)
    return out_exe


def build(out=None, defines=()):
    """defines: for the stick test only (vp2shot.demo_tree)."""
    prog = (Path(out) if out else media.RESEARCH / "apps" / f"{APP}-{version()}") / APP / "PROG"
    (prog / "ICONS").mkdir(parents=True, exist_ok=True)
    compile_exe(prog / f"{APP}.exe", defines)
    for stem in ("", "_SC", "_SCD"):
        (prog / f"{APP}{stem}.png").write_bytes((media.ICON_SRC / f"app_{APP}{stem}.png").read_bytes())
    for image in [*sorted(IMAGES.glob("dr_*.png")), *sorted(media.DNA.glob("*.png")), *sorted(media.PARKING.glob("pk_*.png"))]:
        (prog / "ICONS" / image.name).write_bytes(image.read_bytes())
    print(f"built {APP} {version()}: {prog}")
    return prog


if __name__ == "__main__":
    build(sys.argv[1] if len(sys.argv) > 1 else None)
