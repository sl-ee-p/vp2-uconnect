#!/usr/bin/env python3
"""vp2plug: build, stick, write and read back Uconnect LIVE plugins (M1, docs/02-plugin-guide.md §6).

  vp2plug.py build    PLUGIN_DIR                 compile (PluginKit + sources), descriptor, icons → ~/research/vp2/plugins/
  vp2plug.py install  PLUGIN_DIR [--write]       build + install stick tree (retires the plugin's active folders); --write = to TC1
  vp2plug.py remove   FOLDER     [--write]       removal stick tree for an own folder recorded in data/unit-plugins.json
  vp2plug.py logs                [--write]       read-only collection stick tree (traces, DATA, PROG listing)
  vp2plug.py write    TREE                       write a tree to the TC1 stick (wipes it; refuses non-USB devices)
  vp2plug.py readback [--minutes N]              wait on TC1 for the stick, copy it back, print the outcome and traces,
                                                 apply the pending operation to data/unit-plugins.json
  vp2plug.py report   LOCAL                      outcome + traces of a stick already copied back (e.g. vp2stick.py pull LOCAL);
                                                 confirms the pending operation like readback
  vp2plug.py status                              what data/unit-plugins.json says is on the unit

Naming per version (so an old assembly still mapped by the running host can never shadow the new one):
  folder PLUG_<Name>_v<M>_<m>_<p>, assembly <Name>_v<M>_<m>_<p>App.dll, descriptor <folder>.bin, key 7 = plugin.json class.
Writes to the car only happen when the owner inserts a stick; this tool never contacts the car.
"""
import argparse
import datetime
import hashlib
import json
import os
import re
import shutil
import struct
import subprocess
import sys
import tarfile
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
sys.path.insert(0, str(ROOT / "tools" / "s2"))
import autolaunch as al            # noqa: E402
import make_hello_assets as desc   # noqa: E402
import png_flatten                 # noqa: E402

RESEARCH = Path.home() / "research" / "vp2"
REFS = RESEARCH / "phaseZ" / "refs"
CMD_EXE = RESEARCH / "stick-probe" / "AutoLaunch" / "CMD.EXE"
OUT_ROOT = RESEARCH / "plugins"
READBACK_ROOT = RESEARCH / "readback"
STATE = ROOT / "data" / "unit-plugins.json"
KIT = ROOT / "src" / "PluginKit" / "SafePlugin.cs"
TC1 = "claude@192.168.0.246"
TC1_DEV = "/dev/sdb"
REF_FILES = ["GAC_MSCORLIB_V3_5_0_0_CNEUTRAL_1.DLL", "GAC_SYSTEM_V3_5_0_0_CNEUTRAL_1.DLL",
             "GAC_SYSTEM.DRAWING_V3_5_0_0_CNEUTRAL_1.DLL", "GAC_SYSTEM.WINDOWS.FORMS_V3_5_0_0_CNEUTRAL_1.DLL",
             "GAC_MICROSOFT.WINDOWSCE.FORMS_V3_5_0_0_CNEUTRAL_1.DLL",
             "GAC_CONTINENTAL.CONFIGURATIONLIBRARY_V1_0_0_0_CNEUTRAL_1.DLL",
             "GAC_CONTINENTAL.GUI_V1_0_0_0_CNEUTRAL_1.DLL", "UConnect.Utility.dll"]
# IDs used by the factory plugins, the catalogue and the host (docs/02 §2)
RESERVED_IDS = {100100, 100200, 200100, 200200, 200300, 300100, 300200, 300400, 300600, 400100, 900100}


# ---------------------------------------------------------------- plugin metadata
def load_meta(plugin_dir):
    meta = json.loads((Path(plugin_dir) / "plugin.json").read_text())
    if not re.fullmatch(r"[A-Z][A-Za-z0-9]{0,20}", meta["name"]):
        raise SystemExit("name: letters/digits, starting with a capital")
    if not re.fullmatch(r"\d{1,2}\.\d{1,2}\.\d{1,2}", meta["version"]):
        raise SystemExit("version: MAJOR.MINOR.PATCH, each < 100")
    if int(meta["id"]) in RESERVED_IDS:
        raise SystemExit(f"id {meta['id']} is reserved")
    if not re.fullmatch(r"[A-Za-z_][A-Za-z0-9_.]*\.[A-Za-z_][A-Za-z0-9_]*", meta["class"]):
        raise SystemExit("class: Namespace.Type")
    if "display_name" in meta:
        dn = meta["display_name"]
        if not isinstance(dn, str) or not dn.strip() or len(dn) > 32:
            raise SystemExit("display_name: non-empty string up to 32 chars")
    return meta


def tag(version):
    return "v" + "_".join(str(int(x)) for x in version.split("."))


def names(meta):
    t = tag(meta["version"])
    folder = f"PLUG_{meta['name']}_{t}"
    return folder, f"{meta['name']}_{t}App.dll", f"{folder}.bin"


def descriptor_fields(meta):
    b = meta["icon_base"]
    r, g, bl = meta["rgb"]
    label = meta.get("display_name", meta["name"])
    p1, p2 = meta.get("pronunciation", [label, label])
    return [(0, label), (1, str(meta["id"])), (2, "False"),
            (3, f"\\\\ICONS\\\\{b}_Disabled.png"), (4, f"\\\\ICONS\\\\{b}.png"),
            (6, "APP"), (7, meta["class"]), (8, meta["menu_letter"]),
            (9, str(r)), (10, str(g)), (11, str(bl)),
            (12, f"\\\\ICONS\\\\{b}_MainImageDisabled.png"),
            (101, p1), (102, p2)]


def icon_files(meta):
    b = meta["icon_base"]
    return [(f"{b}.png", (50, 50)), (f"{b}_Disabled.png", (50, 50)), (f"{b}_MainImageDisabled.png", (101, 101))]


def png_size(data):
    if data[:8] != b"\x89PNG\r\n\x1a\n":
        raise SystemExit("icon is not a PNG")
    return struct.unpack(">II", data[16:24])


def asset_files(meta):
    """plugin.json "assets": [{"dir": repo-relative dir, "regex": file-name pattern, "flatten": "RRGGBB" optional}]
    → sorted (name, (source path, flatten colour or None)), copied into ICONS\\."""
    out = {}
    for a in meta.get("assets", []):
        rx = re.compile(a["regex"])
        for f in sorted((ROOT / a["dir"]).iterdir()):
            if f.is_file() and rx.fullmatch(f.name):
                if not re.fullmatch(r"[A-Za-z0-9_]{1,40}\.png", f.name):
                    raise SystemExit(f"asset name not allowed: {f.name}")
                out[f.name] = (f, a.get("flatten"))
    reserved = {n for n, _ in icon_files(meta)}
    if reserved & set(out):
        raise SystemExit(f"asset clashes with a tile icon: {reserved & set(out)}")
    return sorted(out.items())


def payload_files(meta):
    """Relative names in install order; the descriptor last."""
    folder, dll, binf = names(meta)
    return [dll] + [f"ICONS\\{n}" for n, _ in icon_files(meta)] + [f"ICONS\\{n}" for n, _ in asset_files(meta)] + [binf]


def sha(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def generate_icon(size, disabled, rgb):
    """Generate a deterministic rounded-square RGBA PNG icon (own data only) when icons_dir is omitted."""
    r0, g0, b0 = (int(rgb[0]), int(rgb[1]), int(rgb[2]))
    fg = (255, 255, 255, 255) if not disabled else (175, 175, 175, 255)
    bg = (r0, g0, b0, 255) if not disabled else (105, 105, 105, 255)
    rad = size * 0.18

    def inside(x, y):
        cx = min(max(x, rad), size - 1 - rad)
        cy = min(max(y, rad), size - 1 - rad)
        return (x - cx) ** 2 + (y - cy) ** 2 <= rad * rad

    def painter(x, y):
        if not inside(x, y):
            return (0, 0, 0, 0)
        u, v = x / size, y / size
        b1 = (0.20 <= u <= 0.34) and (0.56 <= v <= 0.78)
        b2 = (0.43 <= u <= 0.57) and (0.40 <= v <= 0.78)
        b3 = (0.66 <= u <= 0.80) and (0.24 <= v <= 0.78)
        return fg if (b1 or b2 or b3) else bg

    return desc.png(size, size, painter)


# ---------------------------------------------------------------- build
def build(plugin_dir):
    meta = load_meta(plugin_dir)
    folder, dll, binf = names(meta)
    out = OUT_ROOT / meta["name"] / meta["version"]
    if out.exists():
        shutil.rmtree(out)
    pd = out / folder
    (pd / "ICONS").mkdir(parents=True)
    info = out / "AssemblyInfo.cs"
    info.write_text('using System.Reflection;\n'
                    f'[assembly: AssemblyTitle("{meta.get("title", meta["name"])}")]\n'
                    f'[assembly: AssemblyVersion("{meta["version"]}.0")]\n')
    srcs = [str(KIT), str(info)] + [str(ROOT / s) for s in meta["sources"]]
    refs = [f"-reference:{REFS / f}" for f in REF_FILES]
    cmd = ["mcs", "-noconfig", "-nostdlib+", "-target:library", "-optimize+", f"-out:{pd / dll}"] + refs + srcs
    r = subprocess.run(cmd, capture_output=True, text=True)
    if r.returncode != 0:
        raise SystemExit("mcs failed:\n" + r.stdout + r.stderr)
    (pd / binf).write_bytes(desc.encode(descriptor_fields(meta)))
    for n, size in icon_files(meta):
        if meta.get("icons_dir"):
            data = (ROOT / meta["icons_dir"] / n).read_bytes()
        else:
            data = generate_icon(size[0], "Disabled" in n, meta["rgb"])
        if png_size(data) != size:
            raise SystemExit(f"{n}: {png_size(data)} != {size}")
        (pd / "ICONS" / n).write_bytes(data)
    for n, (src, bg) in asset_files(meta):
        data = src.read_bytes()
        png_size(data)
        # The unit draws plugin PNGs without alpha (VERIFIED 2026-12-24): composite onto the colour they sit on.
        (pd / "ICONS" / n).write_bytes(png_flatten.flatten(data, png_flatten.parse_rgb(bg)) if bg else data)
    record = {"name": meta["name"], "version": meta["version"], "id": meta["id"], "class": meta["class"],
              "folder": folder, "files": {f: sha(pd / f.replace("\\", "/")) for f in payload_files(meta)},
              "built": datetime.datetime.now().isoformat(timespec="seconds")}
    (out / "build.json").write_text(json.dumps(record, indent=1))
    print(f"built {folder}: {dll} {record['files'][dll][:8]}…  → {pd}")
    return meta, out, record


# ---------------------------------------------------------------- unit state
def load_state():
    return json.loads(STATE.read_text())


def save_state(st):
    STATE.write_text(json.dumps(st, indent=1) + "\n")


def find(st, folder):
    for p in st["folders"]:
        if p["folder"] == folder:
            return p
    return None


def new_tree(kind, label):
    d = RESEARCH / "sticks" / f"{datetime.datetime.now():%Y%m%d-%H%M%S}-{kind}-{label}"
    d.parent.mkdir(parents=True, exist_ok=True)
    return d


# ---------------------------------------------------------------- stick trees
def install_tree(plugin_dir):
    meta, out, rec = build(plugin_dir)
    st = load_state()
    folder = rec["folder"]
    if find(st, folder) and find(st, folder)["state"] != "removed":
        raise SystemExit(f"{folder} is already recorded on the unit; bump the version")
    retire = [p["folder"] for p in st["folders"] if p["name"] == meta["name"] and p["state"] == "active"]
    files = payload_files(meta)
    tree = new_tree("install", folder)
    l = al.script_tree(CMD_EXE, tree, "install", al.plugin_install_cmd(folder, files, retire))
    dst = tree / "AutoLaunch" / "P" / folder
    shutil.copytree(out / folder, dst)
    for f, h in rec["files"].items():
        if sha(dst / f.replace("\\", "/")) != h:
            raise SystemExit(f"payload hash mismatch: {f}")
    st["pending"] = {"op": "install", "tree": str(tree), "folder": folder, "retire": retire, "record": rec}
    save_state(st)
    print(f"install tree {tree}\n  retires: {retire or 'nothing'}\n  {l}")
    return tree


def remove_tree(folder):
    st = load_state()
    p = find(st, folder)
    if not p:
        raise SystemExit(f"{folder} is not recorded as an own folder")
    tree = new_tree("remove", folder)
    al.script_tree(CMD_EXE, tree, "remove", al.plugin_remove_cmd(folder, list(p["files"])))
    st["pending"] = {"op": "remove", "tree": str(tree), "folder": folder}
    save_state(st)
    print(f"remove tree {tree}")
    return tree


def logs_tree():
    tree = new_tree("logs", "collect")
    al.script_tree(CMD_EXE, tree, "logs", al.plugin_logs_cmd())
    st = load_state()
    st["pending"] = {"op": "logs", "tree": str(tree)}
    save_state(st)
    print(f"logs tree {tree}")
    return tree


# ---------------------------------------------------------------- TC1
def ssh(cmd, **kw):
    return subprocess.run(["ssh", "-o", "ConnectTimeout=10", TC1, cmd], text=True, **kw)


def write(tree):
    tree = Path(tree)
    with tempfile.TemporaryDirectory() as td:
        tgz = Path(td) / "tree.tgz"
        with tarfile.open(tgz, "w:gz") as t:
            t.add(tree, arcname="tree")
        subprocess.run(["scp", "-q", str(tgz), str(ROOT / "tools" / "s2" / "write_probe_stick.sh"), f"{TC1}:/tmp/"],
                       check=True)
    r = ssh(f"cd /tmp && rm -rf tree && tar xzf tree.tgz && bash write_probe_stick.sh {TC1_DEV} /tmp/tree --yes")
    if r.returncode != 0:
        raise SystemExit("write failed (is the stick enumerated on TC1? re-seat it)")


WATCH = r'''#!/bin/bash
# vp2plug readback: mount the stick read-only the instant it appears (TC1's port drops it) and copy everything.
OUT=$1; N=$2; rm -rf "$OUT"; mkdir -p "$OUT"; M=$(mktemp -d)
for i in $(seq 1 "$N"); do
  if [ -b /dev/sdb1 ] && sudo mount -o ro /dev/sdb1 "$M" 2>/dev/null; then
    cp -r "$M"/. "$OUT"/ 2>>"$OUT.err"; sudo umount "$M"; rmdir "$M"; echo GOT; exit 0
  fi; sleep 0.05
done; rmdir "$M"; echo TIMEOUT; exit 1
'''


def readback(minutes):
    stamp = f"{datetime.datetime.now():%Y%m%d-%H%M%S}"
    remote = f"/tmp/vp2-readback-{stamp}"
    with tempfile.NamedTemporaryFile("w", suffix=".sh", delete=False) as f:
        f.write(WATCH)
    subprocess.run(["scp", "-q", f.name, f"{TC1}:/tmp/vp2watch.sh"], check=True)
    os.unlink(f.name)
    print(f"waiting up to {minutes} min for the stick on TC1 (re-seat it if nothing happens)…", flush=True)
    r = ssh(f"bash /tmp/vp2watch.sh {remote} {int(minutes * 60 * 20)}", capture_output=True)
    if "GOT" not in r.stdout:
        raise SystemExit("stick not seen on TC1 (port 'Cannot enable'? try another port or stick)")
    local = READBACK_ROOT / stamp
    local.mkdir(parents=True)
    subprocess.run(["scp", "-q", "-r", f"{TC1}:{remote}/.", str(local)], check=True)
    print(f"copied to {local}")
    report(local)
    return local


def outcome(local):
    al_dir = local / "AutoLaunch"
    marks = sorted(p.name for p in al_dir.glob("[NXG]9_*.TXT")) if al_dir.exists() else []
    return marks


def report(local):
    marks = outcome(local)
    print("outcome:", ", ".join(marks) or "NO OUTCOME MARKER (script did not finish or did not run)")
    for m in marks:
        print("  ", (local / "AutoLaunch" / m).read_text(errors="replace").strip())
    traces = sorted(
        set(local.glob("*Trace.txt"))
        | set(local.glob("*Trace.txt.prev"))
        | set((local / "AutoLaunch" / "T").glob("*Trace.txt"))
        | set((local / "AutoLaunch" / "T").glob("*Trace.txt.prev"))
    )
    for t in traces:
        print(f"--- {t.relative_to(local)} (last 15 lines)")
        print("\n".join(t.read_text(errors="replace").splitlines()[-15:]))
    apply_pending(marks)


def apply_pending(marks):
    st = load_state()
    p = st.get("pending")
    if not p:
        return
    today = datetime.date.today().isoformat()
    if p["op"] == "install" and "N9_INSTALLED.TXT" in marks:
        for r in p["retire"]:
            find(st, r)["state"] = "retired"
        rec = p["record"]
        st["folders"].append({"folder": rec["folder"], "name": rec["name"], "version": rec["version"], "state": "active",
                              "files": rec["files"], "installed": today})
        print(f"state: {rec['folder']} active; retired {p['retire'] or 'nothing'}")
    elif p["op"] == "remove" and "X9_REMOVED.TXT" in marks:
        find(st, p["folder"])["state"] = "removed"
        print(f"state: {p['folder']} removed")
    elif p["op"] == "logs" and "G9_DONE.TXT" in marks:
        pass
    else:
        print("state unchanged (pending operation kept): outcome did not confirm it")
        return
    st["pending"] = None
    save_state(st)


def status():
    st = load_state()
    for p in st["folders"]:
        print(f"{p['state']:8} {p['folder']:20} {p['name']} {p['version']}")
    if st.get("pending"):
        print("pending:", st["pending"]["op"], st["pending"].get("folder", ""), st["pending"]["tree"])


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = ap.add_subparsers(dest="cmd", required=True)
    sub.add_parser("build").add_argument("plugin_dir")
    for name in ("install", "remove"):
        s = sub.add_parser(name)
        s.add_argument("target")
        s.add_argument("--write", action="store_true")
    sub.add_parser("logs").add_argument("--write", action="store_true")
    sub.add_parser("write").add_argument("tree")
    sub.add_parser("readback").add_argument("--minutes", type=float, default=10)
    sub.add_parser("report").add_argument("local")
    sub.add_parser("status")
    a = ap.parse_args()
    if a.cmd == "build":
        build(a.plugin_dir)
    elif a.cmd in ("install", "remove", "logs"):
        tree = install_tree(a.target) if a.cmd == "install" else remove_tree(a.target) if a.cmd == "remove" else logs_tree()
        if a.write:
            write(tree)
    elif a.cmd == "write":
        write(a.tree)
    elif a.cmd == "readback":
        readback(a.minutes)
    elif a.cmd == "report":
        report(Path(a.local))
    elif a.cmd == "status":
        status()


if __name__ == "__main__":
    main()
