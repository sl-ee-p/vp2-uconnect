#!/usr/bin/env python3
"""Build the VP2Media standalone app (docs/59) against the unit's 12.00.24.01 reference assemblies.

  build_media_app.py [OUT_DIR]      default ~/research/vp2/apps/VP2Media-<version>

Writes OUT_DIR/VP2Media/PROG/ in the layout AppManager expects (docs/25 §2.1):
  VP2Media.exe                .NET CF 3.5 WinExe: src/MediaApp + src/Common + media/core + navlink/core
  VP2Media.png                32x32 RGBA list icon
  VP2Media_SC.png, _SCD.png   100x30 RGBA APPS-menu shortcut (enabled / disabled)
  ICONS/dna_*.png             the pictures of the DNA pop-ups (docs/70)
  ICONS/cf_background_*.png   the Media screen's background, night _n and day _d (media/cofano)
  ICONS/cf_sheet_*.png, .txt  all its other images in one, and where each lies (docs/59 §12); also the progress ring's first
                              5, 10 .. 40 steps as one image each (rings), put together here from the design's images
Nothing here touches the unit; installing is a separate, owner-approved step (docs/59 A3).
"""
import json
import re
import shutil
import struct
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
             "GAC_CONTINENTAL.AUDIO_V1_0_0_0_CNEUTRAL_1.DLL", "GAC_CONTINENTAL.MEDIA_V1_0_0_0_CNEUTRAL_1.DLL",
             "GAC_CONTINENTAL.VEHICLEBUS_V1_0_0_0_CNEUTRAL_1.DLL"]
ICON_SRC = ROOT / "media" / "mockup" / "out" / "icons"      # the APPS menu icons
COFANO = ROOT / "media" / "cofano"                           # the owner's Media screen images, one folder per theme
DNA = ROOT / "media" / "dna" / "images"                       # the pop-ups, the same in both apps
PARKING = ROOT / "media" / "parking" / "images"              # Cofano Rear Parking Radar (docs/71 Track 1), shared by both apps
SHADE = 14                                                   # pixels around the badge that the design darkens
BADGE = RESEARCH / "design"                                  # logo_night.png, logo_day.png: a trademark, so not in the public repo


def version():
    m = re.search(r'Version = "([0-9.]+)"', (ROOT / "src" / "MediaApp" / "MediaApp.cs").read_text())
    return m.group(1)


# Unproven factory calls (docs/01 rule 9): switch -> files of src/MediaApp/pending/ it adds, see src/MediaApp/Wiring.cs.
# build(), the only way to an installable app or a stick, takes no switches: these are for the rehearsal and IL tests.
PENDING = {"VP2_ART": ["ArtReader.cs"],
           "VP2_RADIO_COMMANDS": ["RadioCommands.cs"],
           "VP2_RADIO": ["RadioReader.cs"]}
BROADCAST = ["GAC_CONTINENTAL.BROADCAST_V1_0_0_0_CNEUTRAL_1.DLL"]            # an assembly the shipped app does not need
PENDING_REFS = {"VP2_RADIO": BROADCAST, "VP2_RADIO_COMMANDS": BROADCAST}


BENCH = "VP2_BENCH"          # the stick probe that measures drawing (vp2shot.py bench): src/MediaApp/bench/ and src/Drive/Load.cs, no factory media call


# what needs the unit's own screen or signal library: the rehearsals off-car go without
ON_THE_UNIT = ("MediaApp.cs", "ArtImages.cs", "Pictures.cs", "Watchdog.cs", "CarReader.cs", "FilmImages.cs", "PopupPlayer.cs")


def off_car(switches=()):
    return [f for f in sources(switches) if Path(f).name not in ON_THE_UNIT]


def sources(switches=()):
    files = sorted((ROOT / "navlink" / "core").glob("*.cs")) + sorted((ROOT / "media" / "core").glob("*.cs"))
    files += sorted((ROOT / "src" / "MediaApp").glob("*.cs")) + sorted((ROOT / "src" / "Common").glob("*.cs"))
    files += [ROOT / "src" / "MediaApp" / "pending" / f for s in switches for f in PENDING.get(s, [])]
    files += sorted((ROOT / "src" / "MediaApp" / "bench").glob("*.cs")) + [ROOT / "src" / "Drive" / "Load.cs"] if BENCH in switches else []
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


def _png(w, h, raw):
    """The smallest lossless PNG that ffmpeg makes of RGB bytes: the unit needs less time to read it."""
    return min((subprocess.run(["ffmpeg", "-loglevel", "error", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{w}x{h}", "-i", "-", "-pred", pred, "-compression_level", "9",
                                "-f", "image2pipe", "-c:v", "png", "-"], input=bytes(raw), capture_output=True, check=True).stdout
                for pred in ("none", "sub", "up", "avg", "paeth", "mixed")), key=len)


def rgb(data):
    """(width, height, RGB bytes) of a PNG without alpha."""
    if data[24] != 8 or data[25] != 2:
        sys.exit("not 8-bit RGB (the design's images are opaque)")
    w, h = struct.unpack(">II", data[16:24])
    raw = subprocess.run(["ffmpeg", "-loglevel", "error", "-i", "-", "-pix_fmt", "rgb24", "-f", "rawvideo", "-"], input=data, capture_output=True, check=True).stdout
    return w, h, raw


def sheet_places(sizes, width=400):
    """Shelves, the tallest images first: name -> (x, y), and the height."""
    places, x, y, shelf = {}, 0, 0, 0
    for name, (w, h) in sorted(sizes.items(), key=lambda s: (-s[1][1], s[0])):
        if x + w > width:
            x, y, shelf = 0, y + shelf, 0
        places[name] = (x, y)
        x, shelf = x + w, max(shelf, h)
    return places, y + shelf


def theme_images(theme, public=False):
    """name -> PNG of media/cofano/THEME. The logo is the owner's badge if it is there, else plain; in the public download nothing is
    seen in its place."""
    badge = BADGE / f"logo_{theme}.png"
    images = {p.stem: (badge if p.stem == "logo" and badge.exists() else p).read_bytes() for p in sorted((COFANO / theme).glob("*.png"))}
    if public:
        x, y, w, h = json.loads((COFANO / "positions.json").read_text())["logo"]
        width, height, raw = rgb(images["background"])
        raw, left, right = bytearray(raw), x - SHADE, x + w + SHADE
        for row in range(0, y + h + SHADE):                      # the design has a shade behind the badge: each line goes on evenly from its left to its right
            a, b = (row * width + left) * 3, (row * width + right) * 3
            for i in range(1, right - left):
                for c in range(3):
                    raw[a + i * 3 + c] = round(raw[a + c] + (raw[b + c] - raw[a + c]) * i / (right - left))
        images["background"] = _png(width, height, raw)
        images["logo"] = _png(w, h, b"".join(raw[((y + r) * width + x) * 3:((y + r) * width + x + w) * 3] for r in range(h)))
    return images


RING = 5                     # a ready-made part of the ring every so many steps, as CofanoLayout.Part


def ring_place(places, steps):
    """The rectangle around the first `steps` steps of the progress ring."""
    r = [places[f"progress_{i:02d}"] for i in range(1, steps + 1)]
    x, y = min(p[0] for p in r), min(p[1] for p in r)
    return x, y, max(p[0] + p[2] for p in r) - x, max(p[1] + p[3] for p in r) - y


def rings(images):
    """ring_05 .. ring_40 of one theme, name -> (w, h, RGB): the background with the first steps on it, in their order, as the unit draws them.
    One upload instead of up to 40 (docs/64 O2). images: name -> (w, h, RGB)."""
    places = json.loads((COFANO / "positions.json").read_text())
    width, _, ground = images["background"]
    ground, out = bytearray(ground), {}
    for i in range(1, 41):
        x, y, w, h = places[f"progress_{i:02d}"]
        raw = images[f"progress_{i:02d}"][2]
        for row in range(h):
            at = ((y + row) * width + x) * 3
            ground[at:at + w * 3] = raw[row * w * 3:(row + 1) * w * 3]
        if i % RING == 0:
            x, y, w, h = ring_place(places, i)
            out[f"ring_{i:02d}"] = w, h, b"".join(bytes(ground[((y + r) * width + x) * 3:((y + r) * width + x + w) * 3]) for r in range(h))
    return out


def ring_files(directory):
    """The same as cf_ring_*.png files, for the mock-ups (media/build_mockups.sh)."""
    for theme in ("night", "day"):
        for name, image in rings({name: rgb(data) for name, data in theme_images(theme).items()}).items():
            (Path(directory) / f"cf_{name}_{theme[0]}.png").write_bytes(_png(*image))


def shipped_images(icons):
    """Image names the app finds in an ICONS folder, as Pictures.cs resolves them: name -> (file, x, y, w, h), w 0 for a whole file."""
    images = {p.stem: (p, 0, 0, 0, 0) for p in Path(icons).glob("*.png")}
    for line in (Path(icons) / "cf_sheet.txt").read_text().splitlines():
        name, *place = line.split(" ")
        for t in "nd":
            images[f"cf_{name}_{t}"] = (Path(icons) / f"cf_sheet_{t}.png", *map(int, place))
    return images


def screen_icons(prog, public=False):
    """ICONS/: per theme the background and one sheet with all other images, and cf_sheet.txt with their places (src/MediaApp/Pictures.cs)."""
    icons = prog / "ICONS"
    if icons.exists():
        shutil.rmtree(icons)
    icons.mkdir(parents=True)
    n, text = 0, None
    for theme in ("night", "day"):
        images = {name: rgb(data) for name, data in theme_images(theme, public).items()}
        images.update(rings(images))
        w, h, raw = images.pop("background")
        (icons / f"cf_background_{theme[0]}.png").write_bytes(_png(w, h, raw))
        places, height = sheet_places({name: i[:2] for name, i in images.items()})
        sheet = bytearray(400 * height * 3)
        for name, (x, y) in places.items():
            w, h, raw = images[name]
            for row in range(h):
                at = ((y + row) * 400 + x) * 3
                sheet[at:at + w * 3] = raw[row * w * 3:(row + 1) * w * 3]
        (icons / f"cf_sheet_{theme[0]}.png").write_bytes(_png(400, height, sheet))
        lines = "".join(f"{name} {x} {y} {images[name][0]} {images[name][1]}\r\n" for name, (x, y) in sorted(places.items()))
        if text not in (None, lines):
            sys.exit("the two themes have images of different sizes")
        text = lines
        n += len(images) + 1
    (icons / "cf_sheet.txt").write_bytes(text.encode("ascii"))
    for image in [*sorted(DNA.glob("dna_*.png")), *sorted(PARKING.glob("pk_*.png"))]:
        (icons / image.name).write_bytes(image.read_bytes())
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


def build(out=None, public=False):
    out = Path(out) if out else RESEARCH / "apps" / f"{APP}-{version()}"
    prog = out / APP / "PROG"
    prog.mkdir(parents=True, exist_ok=True)
    compile_exe(prog / f"{APP}.exe")
    app_icons(prog)
    n = screen_icons(prog, public)
    print(f"built {APP} {version()}: {prog} ({n} screen icons)")
    return prog


if __name__ == "__main__":
    build(sys.argv[1] if len(sys.argv) > 1 else None)
