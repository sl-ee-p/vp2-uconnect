"""Generate the Media screen icon set as SVG (original artwork from simple geometry), docs/59.

    python3 media/mockup/icons.py OUTDIR

Writes OUTDIR/<key>_<variant>.svg, variants n (night) and d (day):
  src_usb, src_bt                                   24 px (header)
  ctl_prev, ctl_play, ctl_pause, ctl_next (+ _off)  32 px (control row; _off = disabled until R2)
  st_media, st_nofiles, st_bt, st_error             72 px (message screens)
navlink/mockup/render.js rasterises them to PNG; the app ships PNGs flattened onto the theme background (the unit ignores
PNG alpha, docs/03 HelloNav 0.1.0).
"""
import os
import sys

VARIANTS = {"n": ("#ffffff", "#5e5e5e"), "d": ("#101010", "#9c9c9c")}
AMBER = "#e0a000"


def svg(body, px):
    return ('<svg xmlns="http://www.w3.org/2000/svg" width="%d" height="%d" viewBox="0 0 120 120">%s</svg>\n' % (px, px, body))


def poly(points, col):
    return '<path d="M%s Z" fill="%s"/>' % (" L".join("%g %g" % p for p in points), col)


def usb(col):
    # trident: shaft, round foot, three prongs (circle, arrow head, square)
    return ('<path d="M60 8 L60 100" stroke="%s" stroke-width="10" fill="none"/>' % col
            + poly([(60, 2), (46, 24), (74, 24)], col)
            + '<circle cx="60" cy="104" r="12" fill="%s"/>' % col
            + '<path d="M60 78 L30 58 L30 40 M60 66 L90 46 L90 32" stroke="%s" stroke-width="9" fill="none" stroke-linejoin="round"/>' % col
            + '<circle cx="30" cy="34" r="10" fill="%s"/>' % col
            + '<rect x="80" y="18" width="20" height="18" fill="%s"/>' % col)


def bt(col, width=10):
    return ('<path d="M34 36 L84 82 L60 104 L60 16 L84 38 L34 84" stroke="%s" stroke-width="%d" fill="none" '
            'stroke-linejoin="round" stroke-linecap="round"/>' % (col, width))


def ctl(kind, col):
    if kind == "play":
        return poly([(34, 18), (34, 102), (102, 60)], col)
    if kind == "pause":
        return '<rect x="28" y="18" width="24" height="84" fill="%s"/><rect x="68" y="18" width="24" height="84" fill="%s"/>' % (col, col)
    if kind == "next":
        return poly([(14, 22), (14, 98), (64, 60)], col) + poly([(56, 22), (56, 98), (100, 60)], col) + \
            '<rect x="98" y="22" width="12" height="76" fill="%s"/>' % col
    if kind == "prev":
        return poly([(106, 22), (106, 98), (56, 60)], col) + poly([(64, 22), (64, 98), (20, 60)], col) + \
            '<rect x="10" y="22" width="12" height="76" fill="%s"/>' % col
    raise ValueError(kind)


def note(col):
    return ('<rect x="46" y="14" width="10" height="66" fill="%s"/>' % col
            + poly([(46, 14), (92, 4), (92, 26), (56, 34)], col)
            + '<ellipse cx="36" cy="84" rx="20" ry="15" fill="%s"/>' % col
            + '<rect x="82" y="8" width="10" height="64" fill="%s"/>' % col
            + '<ellipse cx="72" cy="76" rx="20" ry="15" fill="%s"/>' % col)


def status(key, main, sec):
    if key == "st_media":
        return note(main)
    if key == "st_nofiles":
        return note(sec) + '<path d="M14 106 L106 14" stroke="%s" stroke-width="10"/>' % main
    if key == "st_bt":
        return '<circle cx="60" cy="60" r="54" fill="none" stroke="%s" stroke-width="6"/>' % sec + bt(main, 9)
    if key == "st_error":
        return poly([(60, 8), (114, 108), (6, 108)], AMBER) + \
            '<rect x="54" y="40" width="12" height="38" fill="#000"/><rect x="54" y="86" width="12" height="12" fill="#000"/>'
    raise ValueError(key)


def main(outdir):
    os.makedirs(outdir, exist_ok=True)
    n = 0

    def write(name, body, px):
        nonlocal n
        with open(os.path.join(outdir, name + ".svg"), "w") as f:
            f.write(svg(body, px))
        n += 1

    for v, (main_c, sec_c) in VARIANTS.items():
        write("src_usb_" + v, usb(main_c), 24)
        write("src_bt_" + v, bt(main_c, 12), 24)
        for k in ("prev", "play", "pause", "next"):
            write("ctl_%s_%s" % (k, v), ctl(k, main_c), 32)
            write("ctl_%s_off_%s" % (k, v), ctl(k, sec_c), 32)
        for key in ("st_media", "st_nofiles", "st_bt", "st_error"):
            write("%s_%s" % (key, v), status(key, main_c, sec_c), 72)
    print("wrote %d SVG icons to %s" % (n, outdir))


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else "media/out/icons_svg")
