"""Generate the NavLink icon set as SVG (original artwork, drawn from simple geometry).

    python3 mockup/icons.py OUTDIR

Writes OUTDIR/<key>_<variant>.svg for every manoeuvre in spec/maneuvers.tsv (120 px)
and every status icon (96 px), variants d (day), n (night), dx/nx (dimmed), plus
link_ok/link_stale/link_lost/link_off (28 px) and limit (44 px). render.js
rasterises them to PNG: the unit would store PNGs only (no SVG renderer on the VP2).
"""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
SPEC = os.path.join(HERE, "..", "spec", "maneuvers.tsv")

VARIANTS = {
    "d": ("#101010", "#9a9a9a"),
    "n": ("#ffffff", "#707070"),
    "dx": ("#9c9c9c", "#cfcfc9"),
    "nx": ("#5e5e5e", "#333333"),
}
RED, AMBER, GREEN, GREY = "#d0302a", "#e0a000", "#2e9e44", "#8a8a8a"
W = 16  # stroke width of the main arrow (in a 120 unit box)


def arrow(points, col, width=W, head=True):
    """Polyline with round joins and a triangular head on the last segment."""
    (x1, y1), (x2, y2) = points[-2], points[-1]
    ang = math.atan2(y2 - y1, x2 - x1)
    hl, hw = 30, 22
    # shorten the shaft so it ends inside the head
    sx, sy = x2 - math.cos(ang) * (hl - 4), y2 - math.sin(ang) * (hl - 4)
    pts = points[:-1] + [(sx, sy)] if head else points
    d = "M" + " L".join("%.1f %.1f" % p for p in pts)
    out = '<path d="%s" fill="none" stroke="%s" stroke-width="%d" stroke-linejoin="round" stroke-linecap="butt"/>' % (d, col, width)
    if head:
        bx, by = x2 - math.cos(ang) * hl, y2 - math.sin(ang) * hl
        px, py = -math.sin(ang) * hw, math.cos(ang) * hw
        out += '<path d="M%.1f %.1f L%.1f %.1f L%.1f %.1f Z" fill="%s"/>' % (x2, y2, bx + px, by + py, bx - px, by - py, col)
    return out


def line(points, col, width=10):
    d = "M" + " L".join("%.1f %.1f" % p for p in points)
    return '<path d="%s" fill="none" stroke="%s" stroke-width="%d" stroke-linejoin="round"/>' % (d, col, width)


def mirror(points):
    return [(120 - x, y) for x, y in points]


def turn_shapes():
    """Right-hand geometry; left variants are mirrored."""
    return {
        "straight": [(60, 112), (60, 12)],
        "slight": [(48, 112), (48, 70), (88, 22)],
        "turn": [(40, 112), (40, 56), (106, 56)],
        "sharp": [(38, 112), (38, 34), (96, 96)],
        "uturn": None,
    }


def maneuver_svg(icon, main, sec):
    s = turn_shapes()
    side = "right" if icon.endswith("right") else "left"
    m = (lambda p: p) if side == "right" else mirror
    g = ""
    if icon == "straight":
        g = arrow(s["straight"], main)
    elif icon == "depart":
        g = arrow([(60, 96), (60, 12)], main) + '<circle cx="60" cy="104" r="11" fill="%s"/>' % main
    elif icon in ("slight_left", "slight_right"):
        g = line(m([(48, 112), (48, 70), (48, 14)]), sec) + arrow(m(s["slight"]), main)
    elif icon in ("left", "right"):
        g = arrow(m(s["turn"]), main)
    elif icon in ("sharp_left", "sharp_right"):
        g = arrow(m(s["sharp"]), main)
    elif icon in ("uturn_left", "uturn_right"):
        # right-hand traffic u-turn goes through the left: drawn for "left", mirrored for "right"
        mm = (lambda p: p) if side == "left" else mirror
        pts = [(82, 112), (82, 52)]
        for a in range(0, 181, 15):
            r = math.radians(a)
            pts.append((60 + 22 * math.cos(r), 52 - 22 * math.sin(r)))
        pts.append((38, 96))
        g = arrow(mm(pts), main)
    elif icon in ("keep_left", "keep_right"):
        g = line(mirror(m([(60, 112), (60, 70), (88, 24)])), sec) + arrow(m([(60, 112), (60, 70), (90, 22)]), main)
    elif icon in ("ramp_left", "ramp_right"):
        g = line(m([(46, 112), (46, 10)]), sec) + arrow(m([(46, 112), (46, 72), (98, 26)]), main)
    elif icon in ("merge_left", "merge_right"):
        # move into the lane on the indicated side
        g = line(m([(88, 112), (88, 8)]), sec) + arrow(m([(36, 112), (36, 78), (86, 36), (86, 10)]), main)
    elif icon == "ferry":
        g = ('<path d="M18 70 L102 70 L88 92 L32 92 Z" fill="%s"/>' % main
             + '<path d="M40 70 L40 46 L78 46 L86 70" fill="none" stroke="%s" stroke-width="9"/>' % main
             + '<path d="M60 46 L60 26" stroke="%s" stroke-width="7"/>' % main
             + '<path d="M14 106 q12 -9 23 0 t23 0 t23 0 t23 0" fill="none" stroke="%s" stroke-width="6"/>' % sec)
    elif icon in ("arrive", "arrive_left", "arrive_right"):
        if icon == "arrive":
            g = flag(main, sec)
        else:
            dx = 26 if icon == "arrive_right" else -26
            g = (arrow([(60, 112), (60, 62)], main, head=False)
                 + line([(60, 62), (60 + dx * 0.55, 46)], main, W)
                 + '<circle cx="%d" cy="36" r="20" fill="%s"/>' % (60 + dx, main)
                 + '<circle cx="%d" cy="36" r="8" fill="%s"/>' % (60 + dx, sec))
    elif icon == "waypoint":
        g = arrow([(60, 112), (60, 12)], main) + '<circle cx="60" cy="74" r="17" fill="%s" stroke="%s" stroke-width="7"/>' % (sec, main)
    elif icon == "generic":
        g = '<path d="M60 10 L100 108 L60 86 L20 108 Z" fill="%s"/>' % main
    elif icon.startswith("rb"):
        g = roundabout(icon, main, sec)
    else:
        raise ValueError(icon)
    return g


def flag(main, sec):
    return ('<path d="M34 112 L34 12" stroke="%s" stroke-width="9"/>' % main
            + '<path d="M38 14 L98 14 L84 36 L98 58 L38 58 Z" fill="%s"/>' % main
            + '<path d="M50 14 h12 v11 h-12 z M74 14 h12 v11 h-12 z M62 25 h12 v11 h-12 z M50 36 h12 v11 h-12 z M74 36 h12 v11 h-12 z M62 47 h12 v11 h-12 z" fill="%s"/>' % sec)


def roundabout(icon, main, sec):
    cw = icon.startswith("rbcw")
    exit_n = int(icon.rsplit("_", 1)[1]) if "exit" in icon else 0
    cx, cy, r = 60, 52, 24
    flip = (lambda p: (120 - p[0], p[1])) if cw else (lambda p: p)
    ring = '<circle cx="%d" cy="%d" r="%d" fill="none" stroke="%s" stroke-width="9"/>' % (cx, cy, r, sec)
    # angles in screen degrees (0 = east, 90 = south); counter-clockwise travel = decreasing angle
    target = {1: 0, 2: -90, 3: -180}.get(exit_n, -225) if exit_n else 20
    pts = [(cx, 114), (cx, cy + r)]
    a = 90
    while a > target:
        a = max(target, a - 10)
        pts.append((cx + r * math.cos(math.radians(a)), cy + r * math.sin(math.radians(a))))
    if exit_n:
        ex = (cx + 56 * math.cos(math.radians(target)), cy + 56 * math.sin(math.radians(target)))
        pts.append(ex)
    g = ring + arrow([flip(p) for p in pts], main, width=12)
    if exit_n:
        label = str(exit_n) + ("+" if exit_n == 8 else "")
        tx, ty = (cx, cy)
        g += ('<text x="%d" y="%d" font-family="DejaVu Sans" font-weight="bold" font-size="%d" fill="%s" '
              'text-anchor="middle" dominant-baseline="central">%s</text>') % (tx, ty + 1, 24 if len(label) == 1 else 19, main, label)
    return g


def status_svg(key, main, sec):
    phone = '<rect x="38" y="14" width="44" height="80" rx="8" fill="none" stroke="%s" stroke-width="8"/><circle cx="60" cy="82" r="4" fill="%s"/>' % (main, main)
    if key == "st_recalc":
        g = ""
        for start, end in ((200, 340), (20, 160)):
            pts = [(60 + 38 * math.cos(math.radians(a)), 60 + 38 * math.sin(math.radians(a))) for a in range(start, end + 1, 10)]
            g += arrow(pts, main, width=12)
        return g
    if key == "st_noroute":
        return ('<path d="M60 108 C40 80 26 64 26 46 A34 34 0 0 1 94 46 C94 64 80 80 60 108 Z" fill="none" stroke="%s" stroke-width="8"/>' % main
                + '<circle cx="60" cy="46" r="11" fill="%s"/>' % sec)
    if key == "st_disconnected":
        return phone + '<path d="M18 104 L102 18" stroke="%s" stroke-width="10" stroke-linecap="round"/>' % RED
    if key == "st_stale":
        return ('<circle cx="60" cy="60" r="42" fill="none" stroke="%s" stroke-width="8"/>' % AMBER
                + '<path d="M60 30 L60 62 L82 74" fill="none" stroke="%s" stroke-width="8" stroke-linecap="round"/>' % main)
    if key == "st_incompatible":
        return (phone + '<path d="M84 58 L112 108 L56 108 Z" fill="%s"/>' % AMBER
                + '<path d="M84 74 L84 94" stroke="#000" stroke-width="6"/><circle cx="84" cy="101" r="3.5" fill="#000"/>')
    if key == "st_phone":
        g = phone
        for rr in (14, 26):
            g += '<path d="M%d %d A%d %d 0 0 1 %d %d" fill="none" stroke="%s" stroke-width="6"/>' % (88, 30 - rr, rr, rr, 88 + rr, 30, sec)
        return g
    if key == "st_nogps":
        return ('<circle cx="60" cy="60" r="30" fill="none" stroke="%s" stroke-width="8"/>' % main
                + '<path d="M60 12 V36 M60 84 V108 M12 60 H36 M84 60 H108" stroke="%s" stroke-width="8"/>' % main
                + '<path d="M22 100 L100 20" stroke="%s" stroke-width="9" stroke-linecap="round"/>' % RED)
    if key == "st_arrived":
        return flag(main, sec)
    raise ValueError(key)


STATUS = ["st_recalc", "st_noroute", "st_disconnected", "st_stale", "st_incompatible", "st_phone", "st_nogps", "st_arrived"]


def link_svg(kind):
    if kind == "off":
        body = '<circle cx="60" cy="60" r="44" fill="none" stroke="%s" stroke-width="14"/>' % GREY
    else:
        col = {"ok": GREEN, "stale": AMBER, "lost": RED}[kind]
        mark = {"ok": '<path d="M34 62 L52 80 L88 40" fill="none" stroke="#fff" stroke-width="16" stroke-linecap="round" stroke-linejoin="round"/>',
                "stale": '<path d="M60 28 V70" stroke="#fff" stroke-width="16" stroke-linecap="round"/><circle cx="60" cy="92" r="9" fill="#fff"/>',
                "lost": '<path d="M38 38 L82 82 M82 38 L38 82" stroke="#fff" stroke-width="16" stroke-linecap="round"/>'}[kind]
        body = '<circle cx="60" cy="60" r="56" fill="%s"/>' % col + mark
    return body


def svg(body, px):
    return ('<svg xmlns="http://www.w3.org/2000/svg" width="%d" height="%d" viewBox="0 0 120 120">%s</svg>\n' % (px, px, body))


def maneuver_icons():
    out = []
    with open(SPEC, encoding="utf-8") as f:
        for line in f:
            if line.startswith("#") or not line.strip():
                continue
            out.append(line.split("\t")[2])
    return out


def main(outdir):
    os.makedirs(outdir, exist_ok=True)
    n = 0
    for v, (main_c, sec_c) in VARIANTS.items():
        for icon in maneuver_icons():
            open(os.path.join(outdir, "%s_%s.svg" % (icon, v)), "w").write(svg(maneuver_svg(icon, main_c, sec_c), 120))
            n += 1
        for key in STATUS:
            open(os.path.join(outdir, "%s_%s.svg" % (key, v)), "w").write(svg(status_svg(key, main_c, sec_c), 96))
            n += 1
    for kind in ("ok", "stale", "lost", "off"):
        open(os.path.join(outdir, "link_%s.svg" % kind), "w").write(svg(link_svg(kind), 28))
        n += 1
    open(os.path.join(outdir, "limit.svg"), "w").write(
        svg('<circle cx="60" cy="60" r="54" fill="#fff"/><circle cx="60" cy="60" r="47" fill="none" stroke="%s" stroke-width="14"/>' % RED, 44))
    n += 1
    print("wrote %d SVG icons to %s" % (n, outdir))


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else os.path.join(HERE, "icons", "svg"))
