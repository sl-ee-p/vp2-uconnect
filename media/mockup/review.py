#!/usr/bin/env python3
"""Design review of rendered mock-ups (docs/59 §5): measures what the eye misses.

  media/mockup/review.py OUT_DIR DRAW_DIR      OUT_DIR as written by navlink/mockup/render.js

For every text on every screen: contrast against the pixels really behind it (4.5:1, or 3:1 from 24 px up; grey-by-design
texts are listed in QUIET), overlap with other texts and with images that are not its background. Text that runs out of its box is
in render.js's own report. Needs ffmpeg. Exit status 1 when something is found.
"""
import json
import subprocess
import sys
from collections import Counter
from pathlib import Path

W, H = 400, 240
QUIET = ("_off",)


def rgb(png):
    r = subprocess.run(["ffmpeg", "-v", "error", "-i", str(png), "-f", "rawvideo", "-pix_fmt", "rgb24", "-"], capture_output=True, check=True)
    assert len(r.stdout) == W * H * 3, png
    return r.stdout


def lum(c):
    v = [x / 255 for x in c]
    v = [x / 12.92 if x <= 0.03928 else ((x + 0.055) / 1.055) ** 2.4 for x in v]
    return 0.2126 * v[0] + 0.7152 * v[1] + 0.0722 * v[2]


def contrast(a, b):
    hi, lo = sorted((lum(a), lum(b)), reverse=True)
    return (hi + 0.05) / (lo + 0.05)


def behind(img, x, y, w, h, text):
    """The colour behind a text: the most frequent one in its box that is not the text's own (gradients are bucketed)."""
    c = Counter()
    exact = {}
    for yy in range(max(0, y), min(H, y + h)):
        for xx in range(max(0, x), min(W, x + w)):
            p = tuple(img[(yy * W + xx) * 3:(yy * W + xx) * 3 + 3])
            k = tuple(v >> 4 for v in p)
            c[k] += 1
            exact.setdefault(k, p)
    own = tuple(v >> 4 for v in text)
    for k, _ in c.most_common():
        if k != own:
            return exact[k]
    return text


def box(o, widths):
    """Where the glyphs are: the box, narrowed to the text's real width by its alignment."""
    w = min(o["w"], widths.get((o["t"], o["px"]), o["w"]))
    x = o["x"] + ((o["w"] - w) // 2 if o["a"] == "center" else o["w"] - w if o["a"] == "right" else 0)
    return x, o["y"], w, o["px"]


def overlap(a, b, slack=1):
    return a[0] + slack < b[0] + b[2] and b[0] + slack < a[0] + a[2] and a[1] + slack < b[1] + b[3] and b[1] + slack < a[1] + a[3]


def review(out, draw):
    widths = {(r["text"], r["px"]): r["real"] for r in json.loads((out / "text_widths.json").read_text())}
    found = [f"{r['screen']}: '{r['text']}' runs out of its box, {r['real']} > {r['box']} px" for r in json.loads((out / "overflow_report.json").read_text())]
    names = json.loads((draw / "index.json").read_text())
    texts = 0
    for name in names:
        ops = json.loads((draw / f"{name}.json").read_text())["ops"]
        img = rgb(out / "screens" / f"{name}.png")
        seen = []
        for i, o in enumerate(ops):
            if o["k"] == "text" and o["t"]:
                texts += 1
                b = box(o, widths)
                c = tuple(int(o["c"][j:j + 2], 16) for j in (1, 3, 5))
                bg = behind(img, *b, c)
                r, want = contrast(c, bg), 3.0 if o["px"] >= 24 else 4.5
                fading = name.startswith(("change", "radio_text"))      # frames of a fade are pale on purpose
                if r < want and not fading:
                    found.append(f"{name}: '{o['t']}' {o['px']} px {o['c']} on #{bytes(bg).hex()}: contrast {r:.1f} < {want}")
                for t, tb in seen:
                    if overlap(b, tb):
                        found.append(f"{name}: '{o['t']}' overlaps '{t}'")
                for p in ops[i + 1:]:
                    if p["k"] != "text" and p["k"] != "line" and overlap(b, (p["x"], p["y"], p["w"], p["h"])):
                        found.append(f"{name}: '{o['t']}' is painted over by {p.get('src', p['k'])}")
                seen.append((o["t"], b))
    print(f"{len(names)} screens, {texts} texts reviewed, {len(found)} findings")
    return found


if __name__ == "__main__":
    f = review(Path(sys.argv[1]), Path(sys.argv[2]))
    for line in dict.fromkeys(f):
        print(" ", line)
    sys.exit(1 if f else 0)
