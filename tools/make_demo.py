#!/usr/bin/env python3
"""Demo of VP2Media for any browser (docs/59 §11): media/demo/vp2media-demo.html, one file, nothing loaded from elsewhere.

  tools/make_demo.py [OUT.html]

media/demo/Demo.cs drives the app's own engine with a scripted unit and records every repaint; this script puts the recording, the
images it uses (media/mockup/out/icons) and the player (media/demo/player.html) into one file.
"""
import base64
import json
import re
import subprocess
import sys
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
ICONS = ROOT / "media" / "mockup" / "out" / "icons"
OUT = ROOT / "media" / "demo" / "vp2media-demo.html"


def record():
    with tempfile.TemporaryDirectory(prefix="demo-") as tmp:
        exe, out = Path(tmp) / "Media.Demo.exe", Path(tmp) / "demo.json"
        src = [ROOT / "media" / "demo" / "Demo.cs", *sorted((ROOT / "media" / "core").glob("*.cs")), *sorted((ROOT / "navlink" / "core").glob("*.cs"))]
        r = subprocess.run(["mcs", "-langversion:ISO-2", "-nologo", f"-out:{exe}", *map(str, src)], capture_output=True, text=True)
        if r.returncode:
            sys.exit("mcs failed:\n" + r.stdout + r.stderr)
        subprocess.run(["mono", str(exe), str(out)], check=True)
        return json.loads(out.read_text())


def images(demo):
    names = {o[5] for lang in ("it", "en") for f in demo[lang] for o in f[2] if o[0] == 1 and not o[5].startswith("art:")}
    return {n: base64.b64encode((ICONS / f"{n}.png").read_bytes()).decode() for n in sorted(names)}


def page(demo):
    def js(v):
        return json.dumps(v, ensure_ascii=False, separators=(",", ":")).replace("</", "<\\/")
    html = (ROOT / "media" / "demo" / "player.html").read_text()
    for mark, value in (("/*DEMO*/null", js(demo)), ("/*IMAGES*/null", js(images(demo)))):
        assert html.count(mark) == 1
        html = html.replace(mark, value)
    return html


def main():
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else OUT
    demo = record()
    out.write_text(page(demo))
    screens = sorted({f[1] for f in demo["it"]})
    print(f"{out}: {out.stat().st_size / 1e6:.1f} MB, {demo['length'] / 1000:.0f} s, {len(demo['it'])} repaints, {len(screens)} screens: {', '.join(screens)}")


if __name__ == "__main__":
    main()
