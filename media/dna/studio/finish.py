"""From the renderer's linear light to the pictures the unit gets (docs/70): lens glow, grading, 400 x 240, the 65,536 colours of its screen with a fine pattern against bands.

  python finish.py EXR_DIR OUT_DIR NAME...     needs numpy and OpenImageIO (both in Blender's own python)

A picture in frames.json with "patches" [x, y, w, h] shows only those parts; around them stands its "on" picture (which can have patches itself). Their outer edges are blended
into that one, so no seam shows.
"""
import json
import sys
from pathlib import Path

import numpy as np
import OpenImageIO as oiio

W, H = 400, 240
PLAN = json.loads((Path(__file__).resolve().parent.parent / "frames.json").read_text())
BAYER = (np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) + 0.5) / 16


def read(p):
    b = oiio.ImageBuf(str(p))
    return np.asarray(b.get_pixels(oiio.FLOAT))[..., :3]


def soften(a, sigma):
    """Gaussian, by the frequencies; edges mirrored."""
    p = int(3 * sigma) + 1
    b = np.pad(a, ((p, p), (p, p), (0, 0)), "reflect" if p < min(a.shape[:2]) else "edge")
    fy, fx = np.fft.fftfreq(b.shape[0])[:, None], np.fft.rfftfreq(b.shape[1])[None, :]
    g = np.exp(-2 * (np.pi * sigma) ** 2 * (fy ** 2 + fx ** 2))
    r = np.stack([np.fft.irfft2(np.fft.rfft2(b[..., c]) * g, b.shape[:2]) for c in range(3)], -1)
    return r[p:p + a.shape[0], p:p + a.shape[1]]


def star(a, x, y, k, start, much, length, turns, colour):
    """The rays that the blades of an aperture draw around the sun: thin, long ones and short ones in turn. start: how bright (green) counts as sun."""
    sun = np.clip(a[..., 1] - start, 0, 40)
    if sun.sum() < 1:
        return 0
    cx, cy, size = (sun * x).sum() / sun.sum(), (sun * y).sum() / sun.sum(), min(1.0, sun.sum() / (40 * 20 * k * k))
    rays = 0
    for i, turn in enumerate(turns):
        u, v = np.cos(np.radians(turn)), np.sin(np.radians(turn))
        along, across = np.abs((x - cx) * u + (y - cy) * v) / k, np.abs((y - cy) * u - (x - cx) * v) / k
        far = length * (1.0 if i % 2 == 0 else 0.45) * size ** 0.5
        rays = rays + np.exp(-along / far * 2.2) * np.exp(-(across / np.maximum(0.25, 1.5 * (1 - along / (3 * far)))) ** 2)
    return much * size ** 0.5 * rays[..., None] * np.array(colour)


def shrink(a):
    h, w = a.shape[0] // H, a.shape[1] // W
    return a[:H * h, :W * w].reshape(H, h, W, w, 3).mean((1, 3))


def film_curve(x):
    """Soft shoulder, a little foot (Hable)."""
    f = lambda v: (v * (0.22 * v + 0.03) + 0.002) / (v * (0.22 * v + 0.30) + 0.06) - 0.002 / 0.06
    return np.clip(f(x) / f(11.2), 0, 1)


def grade(a, g):
    """g: the film's own settings in frames.json."""
    k = a.shape[1] / W
    a = np.maximum(a, 0) * g.get("exposure", 1.0)
    lit = np.minimum(np.maximum(a - g.get("glow_from", 3.0), 0), 40)
    for sigma, much in zip((1.6, 5, 16, 42), g.get("glow", (0.10, 0.07, 0.05, 0.03))):
        a = a + much * soften(lit, sigma * k)
    y, x = np.mgrid[0:a.shape[0], 0:a.shape[1]]
    r = np.hypot((x / a.shape[1] - 0.5) * 1.25, y / a.shape[0] - 0.5)
    if g.get("star"):
        a = a + star(a, x, y, k, **g["star"])
    a = a * (1 - g.get("vignette", 0.35) * np.clip(r - 0.25, 0, 1) ** 1.5 * 2)[..., None]
    dark = g.get("floor", 0)       # the ground the name stands on
    a = a * (1 - dark * np.clip((y / a.shape[0] - 0.74) / 0.16, 0, 1))[..., None] if dark else a
    a = shrink(a)
    a = film_curve(a * 2.0)
    # a little stronger colours than the film curve leaves
    grey = a @ np.array([0.2126, 0.7152, 0.0722])
    a = np.clip(grey[..., None] + (a - grey[..., None]) * g.get("colour", 1.12), 0, 1)
    return np.where(a <= 0.0031308, 12.92 * a, 1.055 * a ** (1 / 2.4) - 0.055)


def screen(a):
    """To the unit's 5, 6 and 5 bits."""
    t = np.tile(BAYER, (H // 4, W // 4))
    r = np.empty((H, W, 3), np.uint8)
    for c, top in enumerate((31, 63, 31)):
        u = np.minimum(top, np.floor(a[..., c] * top + t)).astype(np.uint8)
        r[..., c] = (u << 2) | (u >> 4) if c == 1 else (u << 3) | (u >> 2)
    return r


def write(p, a):
    b = oiio.ImageBuf(oiio.ImageSpec(a.shape[1], a.shape[0], 3, oiio.UINT8))
    b.set_pixels(oiio.ROI(), np.ascontiguousarray(a))
    if not b.write(str(p)):
        sys.exit(b.geterror())


def feather(patches, edge):
    """1 inside the patches, falling to nothing over `edge` pixels at their outer border; not at the border of the screen."""
    m = np.zeros((H, W))
    for x, y, w, h in patches:
        m[y:y + h, x:x + w] = 1
    total, now = m.copy(), np.pad(m, 1, "edge")
    for _ in range(edge - 1):
        now[1:-1, 1:-1] = np.minimum.reduce([now[1:-1, 1:-1], now[:-2, 1:-1], now[2:, 1:-1], now[1:-1, :-2], now[1:-1, 2:]])
        now = np.pad(now[1:-1, 1:-1], 1, "edge")
        total += now[1:-1, 1:-1]
    return (total / edge)[..., None]


def main():
    src, dst = Path(sys.argv[1]), Path(sys.argv[2])
    dst.mkdir(parents=True, exist_ok=True)
    for name in sys.argv[3:]:
        plan, whole = PLAN[name], {}
        stem = f'{plan.get("prefix", "dna")}_{name}'

        def picture(i):
            """All of picture i as it stands on the screen."""
            if i not in whole:
                f = plan["pictures"][i]
                a = grade(read(src / f"{name}_{i:02d}.exr"), plan.get("look", {}))
                if "on" in f:
                    m = feather(f["patches"], plan.get("edge", 6))
                    a = picture(f["on"]) * (1 - m) + a * m
                whole[i] = a
            return whole[i]

        for i, f in enumerate(plan["pictures"]):
            a = screen(picture(i))
            if "on" not in f:
                write(dst / f"{stem}_{i:02d}.png", a)
            for k, (x, y, w, h) in enumerate(f.get("patches", [])):
                write(dst / f"{stem}_{i:02d}{'abcd'[k]}.png", a[y:y + h, x:x + w])


if __name__ == "__main__":
    main()
