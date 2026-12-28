#!/usr/bin/env python3
"""The public download: two USB sticks as ZIP files, one that installs VP2 Media and VP2 Drive, one that takes them out again (docs/install.md).

  make_release.py [OUT_DIR]      default ~/research/vp2/release; writes the ZIPs, the same as folders, and SHA256SUMS.txt

What is on them is ours only. The unit's AutoLauncher starts any program whose digest is in Autolaunch.txt (docs/44 §4), so CMD.EXE from the
firmware, which our own test sticks carry, is not needed; and the badge on the owner's Media screen is left out (build_media_app.theme_images).
Nothing here touches the unit.
"""
import hashlib
import shutil
import sys
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
sys.path.insert(0, str(ROOT / "tools" / "s2"))
import autolaunch  # noqa: E402
import build_drive_app  # noqa: E402
import build_media_app  # noqa: E402
import vp2shot  # noqa: E402

APPS = (("MEDIA", build_media_app, ()), ("DRIVE", build_drive_app, ("VP2DRIVE",)))
STICK = "\\Hard Disk\\AutoLaunch"
APPREG = ROOT / "src" / "AppReg" / "AppReg.cs"
PROC = ROOT / "src" / "ProcTool" / "Proc.cs"
TEXTS = ROOT / "src" / "Finish"
KINDS = {"install": "setup", "remove": "out"}
MOST_ARGS = 256                                   # characters CE passes to a program (src/Drive/Drive.cs)


def tree(kind, out, badge=False, look=False):
    """The stick `kind` as a folder. For the session in the car (tools/car_session.py) only: badge, the owner's own MEDIA; look, a run before the others that only reads and
    writes nothing on the unit; kind "look", nothing but that."""
    out = Path(out)
    if out.exists():
        shutil.rmtree(out)
    a = out / "AutoLaunch"
    lines, looks = [], []
    for name, app, defines in APPS:
        (a / "LOG" / name).mkdir(parents=True)
        (a / "LOG" / name / "README.TXT").write_bytes(b"The installer writes its log here.\r\n")     # ZIP programs leave empty folders out
        exe = a / f"Unit{name.capitalize()}.exe"            # not "Setup": Windows takes that for an installer of its own
        vp2shot.build_exe(exe, [APPREG, PROC], defines=(*defines, "PUBLIC_STICK"))
        if look or kind == "look":
            (a / "LOG" / f"{name}-LOOK").mkdir()
            (a / "LOG" / f"{name}-LOOK" / "README.TXT").write_bytes(b"output target\r\n")
            looks.append((exe, f'"{STICK}\\LOG\\{name}-LOOK" read'))
        if kind == "look":
            continue
        payload = ""
        if kind == "install":
            prog = app.build(out / "build", public=not badge) if app is build_media_app else app.build(out / "build")
            shutil.move(prog, a / f"VP2{name.capitalize()}")
            payload = f' "{STICK}\\VP2{name.capitalize()}"'
        lines.append((exe, f'"{STICK}\\LOG\\{name}" {KINDS[kind]}{payload}'))
    shutil.rmtree(out / "build", ignore_errors=True)
    if kind != "look":
        vp2shot.build_exe(a / "Finish.exe", TEXTS / "Finish.cs")
        lines.append((a / "Finish.exe", f'"{STICK}\\LOG" "\\Hard Disk"'))
    text = ""
    for exe, args in looks + lines:
        if len(args) > MOST_ARGS:
            sys.exit(f"{exe.name}: {len(args)} characters of arguments")
        text += autolaunch.line(autolaunch.digest(exe.read_bytes()), 1, f"{STICK}\\{exe.name}", args) + "\r\n"
    (a / "Autolaunch.txt").write_bytes(text.encode("ascii"))
    if kind == "look":
        return out
    (out / "READ ME - LEGGIMI.txt").write_bytes((TEXTS / f"readme-{kind}.txt").read_text(encoding="utf-8").replace("\n", "\r\n").encode("utf-8-sig"))
    (out / "LICENSE.txt").write_bytes((ROOT / "LICENSE").read_text().replace("\n", "\r\n").encode("ascii"))
    return out


def pack(folder, archive):
    """The same files always give the same ZIP."""
    with zipfile.ZipFile(archive, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as z:
        for f in sorted(p for p in Path(folder).rglob("*") if p.is_file()):
            info = zipfile.ZipInfo(str(f.relative_to(folder)), (2026, 1, 1, 0, 0, 0))
            info.compress_type = zipfile.ZIP_DEFLATED
            z.writestr(info, f.read_bytes())
    return archive


def main(out):
    out = Path(out)
    out.mkdir(parents=True, exist_ok=True)
    sums = ""
    for kind in KINDS:
        z = pack(tree(kind, out / f"vp2-{kind}"), out / f"vp2-usb-{kind}.zip")
        sums += f"{hashlib.sha256(z.read_bytes()).hexdigest()}  {z.name}\n"
        print(f"{z}: {z.stat().st_size / 1e6:.1f} MB")
    (out / "SHA256SUMS.txt").write_text(sums)
    print(f"VP2 Media {build_media_app.version()}, VP2 Drive {build_drive_app.version()}")


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else vp2shot.RESEARCH / "release")
