"""Media screen design v2 (docs/59 §5): every image as SVG, original artwork from simple geometry.

    python3 media/mockup/design.py OUTDIR

The unit draws PNGs without alpha, so nothing here relies on transparency:
  - bg_track_n / bg_msg_n (400x240): gradient background with a soft accent glow; bg_track_n has the solid control bar;
  - images that sit on the gradient (cover placeholder, source icons, message icons) are drawn ON TOP OF THE EXACT PATCH
    of background they cover (same gradient, viewBox cropped to their position): positions in PLACED below, which must
    match Media.Core.MediaLayout.Placed (checked by tools/tests/test_media_app.py via OUTDIR/design_manifest.json);
  - control-bar images are drawn on the bar's solid colour.
navlink/mockup/render.js rasterises the SVGs (Chromium); tools/build_media_app.py ships the PNGs.
"""
import json
import os
import sys

W, H, BAR = 400, 240, 186
BG_TOP, BG_BOTTOM, BAR_C, BAR_LINE = "#17191e", "#08090b", "#0c0d10", "#23262c"
FG, FG2, DIM, ACCENT, NOTE = "#f3f4f6", "#b9bdc7", "#737884", "#e8424f", "#ffb547"
OFF_GLYPH, OFF_PLATE = "#4a4e57", "#24272d"

# stem prefix -> (x, y, px): images composited onto the background (MediaLayout.Placed). Longest prefix wins.
PLACED = {"cover_": (14, 30, 140), "src_usb": (170, 32, 18), "src_bt": (170, 32, 18), "st_": (148, 28, 104),
          "btn_prev": (82, 195, 36), "btn_next": (282, 195, 36), "btn_play": (176, 189, 48), "btn_pause": (176, 189, 48),
          "ind_shuffle": (18, 203, 20), "ind_repeat": (362, 203, 20),
          # radio (docs/60)
          "tile_": (14, 30, 140), "src_radio": (170, 32, 18), "btn_seekdn": (12, 195, 36), "btn_seekup": (352, 195, 36)}

# Variants: "" = neutral (no album known, accent red); _v0.._v7 follow the placeholder cover tint picked by
# FNV-1a(album or artist) % 8. The accent (glow, progress, meter, play button) follows the tint: MediaColors.Accents.
ACCENTS = ["#e8424f", "#9b6bff", "#4a95ff", "#2ec4a6", "#f5a524", "#ff5a6e", "#6f86ff", "#8cc63f", "#d466c9"]
COVER_TINTS = [("#3a2a52", "#1a1426"), ("#22405a", "#101c28"), ("#1f4a44", "#0e211f"), ("#4a3a1c", "#21190c"),
               ("#55262c", "#251013"), ("#2c3a5c", "#131a2a"), ("#3c4a26", "#1a2110"), ("#4a2a48", "#211220")]
# Status screens: tone by icon (MediaColors.ToneOf); each icon is composited on bg_msg_TONE_n.
TONES = {"red": ACCENTS[0], "blue": ACCENTS[2], "teal": ACCENTS[3], "amber": ACCENTS[4]}
STATUS = {"st_media": "red", "st_usb": "red", "st_nofiles": "red", "st_usboff": "red", "st_bt": "blue", "st_btoff": "blue",
          "st_radio": "teal", "st_error": "amber"}
VARIANTS = [("", ACCENTS[0], None)] + [(f"_v{i}", ACCENTS[i + 1], COVER_TINTS[i]) for i in range(8)]


def background(track, accent=ACCENT, glow=(84, 100)):
    gx, gy = glow
    body = ('<defs><linearGradient id="bgv" x1="0" y1="0" x2="0" y2="1">'
            f'<stop offset="0" stop-color="{BG_TOP}"/><stop offset="1" stop-color="{BG_BOTTOM}"/></linearGradient>'
            f'<radialGradient id="glow" cx="{gx}" cy="{gy}" r="230" gradientUnits="userSpaceOnUse">'
            f'<stop offset="0" stop-color="{accent}" stop-opacity="0.26"/>'
            f'<stop offset="0.45" stop-color="{accent}" stop-opacity="0.08"/>'
            f'<stop offset="1" stop-color="{accent}" stop-opacity="0"/></radialGradient>'
            '<radialGradient id="glow2" cx="360" cy="10" r="160" gradientUnits="userSpaceOnUse">'
            f'<stop offset="0" stop-color="{accent}" stop-opacity="0.07"/><stop offset="1" stop-color="{accent}" stop-opacity="0"/></radialGradient>'
            '<linearGradient id="barg" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#14161a"/>'
            f'<stop offset="1" stop-color="{BAR_C}"/></linearGradient></defs>'
            f'<rect x="0" y="0" width="{W}" height="{H}" fill="url(#bgv)"/>'
            f'<rect x="0" y="0" width="{W}" height="{H}" fill="url(#glow)"/>'
            f'<rect x="0" y="0" width="{W}" height="{H}" fill="url(#glow2)"/>')
    if track:
        body += (f'<rect x="0" y="{BAR}" width="{W}" height="{H - BAR}" fill="url(#barg)"/>'
                 f'<rect x="0" y="{BAR}" width="{W}" height="1" fill="{BAR_LINE}"/>'
                 f'<rect x="0" y="{BAR + 1}" width="{W}" height="1" fill="#ffffff08"/>')
    return body


def svg(body, w, h, view=None):
    vb = view or (0, 0, w, h)
    return (f'<svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="{h}" viewBox="{vb[0]} {vb[1]} {vb[2]} {vb[3]}">'
            f'{body}</svg>\n')


MSG_GLOW = (200, 80)


def placed(stem, overlay, track_bg, accent=ACCENT, glow=(84, 100)):
    """overlay is drawn in screen coordinates; the result is the screen patch at the image's position."""
    pre = max((p for p in PLACED if stem.startswith(p)), key=len)
    x, y, px = PLACED[pre]
    return svg(background(track_bg, accent, glow) + overlay(x, y, px), px, px, (x, y, px, px)), (x, y)


def g(x, y, px, body):
    """Glyph drawn in a 120-unit box, placed at (x, y) with size px."""
    return f'<g transform="translate({x} {y}) scale({px / 120:.5f})">{body}</g>'


def tri(points, col):
    return '<path d="M' + " L".join(f"{a} {b}" for a, b in points) + f' Z" fill="{col}"/>'


# ---- glyphs (120-unit box)
def note(col):
    return (f'<rect x="44" y="18" width="10" height="62" fill="{col}"/>'
            f'<path d="M44 18 L92 8 L92 28 L54 36 Z" fill="{col}"/>'
            f'<rect x="82" y="10" width="10" height="60" fill="{col}"/>'
            f'<ellipse cx="35" cy="84" rx="19" ry="14" fill="{col}"/><ellipse cx="73" cy="74" rx="19" ry="14" fill="{col}"/>')


def usb(col):
    return (f'<path d="M60 10 L60 98" stroke="{col}" stroke-width="10" fill="none"/>' + tri([(60, 0), (44, 24), (76, 24)], col)
            + f'<circle cx="60" cy="104" r="13" fill="{col}"/>'
            f'<path d="M60 80 L28 60 L28 42 M60 66 L92 46 L92 34" stroke="{col}" stroke-width="9" fill="none" stroke-linejoin="round"/>'
            f'<circle cx="28" cy="36" r="10" fill="{col}"/><rect x="82" y="18" width="20" height="18" fill="{col}"/>')


def bt(col, sw=11):
    return (f'<path d="M32 36 L86 84 L60 108 L60 12 L86 36 L32 84" stroke="{col}" stroke-width="{sw}" fill="none" '
            'stroke-linejoin="round" stroke-linecap="round"/>')


def play(col):
    return tri([(40, 24), (40, 96), (98, 60)], col)


def pause(col):
    return f'<rect x="32" y="26" width="20" height="68" rx="3" fill="{col}"/><rect x="68" y="26" width="20" height="68" rx="3" fill="{col}"/>'


def skip(col, forward):
    body = tri([(14, 26), (14, 94), (62, 60)], col) + tri([(58, 26), (58, 94), (104, 60)], col) + \
        f'<rect x="100" y="26" width="10" height="68" rx="2" fill="{col}"/>'
    return body if forward else f'<g transform="translate(120 0) scale(-1 1)">{body}</g>'


def shuffle(col):
    return (f'<path d="M10 34 L36 34 L80 86 L100 86 M10 86 L36 86 L80 34 L100 34" stroke="{col}" stroke-width="11" fill="none" '
            'stroke-linejoin="round"/>' + tri([(96, 18), (118, 34), (96, 50)], col) + tri([(96, 70), (118, 86), (96, 102)], col))


def repeat(col):
    return (f'<path d="M22 66 L22 36 L92 36 M98 54 L98 84 L28 84" stroke="{col}" stroke-width="11" fill="none" stroke-linejoin="round"/>'
            + tri([(88, 18), (112, 36), (88, 54)], col) + tri([(32, 66), (8, 84), (32, 102)], col))


# ---- composited images
def cover(x, y, px, tint=None):
    top, bottom = tint or ("#30343e", "#16181d")
    ring = "#353a45" if tint is None else "#ffffff22"
    cx, cy, r = x + px / 2, y + px / 2, px / 2
    rings = "".join(f'<circle cx="{cx}" cy="{cy}" r="{r * k:.1f}" fill="none" stroke="{ring}" stroke-width="1.2"/>'
                    for k in (0.86, 0.74, 0.62, 0.50))
    shine = ('<defs><linearGradient id="shine" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#ffffff" stop-opacity="0.10"/>'
             '<stop offset="0.5" stop-color="#ffffff" stop-opacity="0"/></linearGradient></defs>')
    return ('<defs><linearGradient id="cov" x1="0" y1="0" x2="1" y2="1">'
            f'<stop offset="0" stop-color="{top}"/><stop offset="1" stop-color="{bottom}"/></linearGradient></defs>' + shine +
            f'<rect x="{x}" y="{y}" width="{px}" height="{px}" rx="12" fill="url(#cov)"/>'
            f'<rect x="{x}" y="{y}" width="{px}" height="{px}" rx="12" fill="url(#shine)"/>'
            f'<rect x="{x + 0.5}" y="{y + 0.5}" width="{px - 1}" height="{px - 1}" rx="12" fill="none" stroke="#ffffff18" stroke-width="1"/>'
            + rings + f'<circle cx="{cx}" cy="{cy}" r="{r * 0.30:.1f}" fill="#00000040"/>'
            + g(cx - px * 0.15, cy - px * 0.15, px * 0.30, note("#ffffff70" if tint else "#6b717d")))


def radio_waves(col, sw=9):
    """Antenna mast with two pairs of waves (120-unit box)."""
    return (f'<circle cx="60" cy="46" r="9" fill="{col}"/><path d="M60 52 L60 112 M44 112 L76 112" stroke="{col}" stroke-width="{sw}" fill="none"/>'
            f'<path d="M38 24 A32 32 0 0 0 38 68 M82 24 A32 32 0 0 1 82 68" stroke="{col}" stroke-width="{sw}" fill="none" stroke-linecap="round"/>'
            f'<path d="M22 8 A54 54 0 0 0 22 84 M98 8 A54 54 0 0 1 98 84" stroke="{col}" stroke-width="{sw}" fill="none" stroke-linecap="round"/>')


def tile(x, y, px, tint=None):
    """Station tile: tinted rounded square with faint broadcast arcs; the frequency is drawn on it at run time."""
    top, bottom = tint or ("#30343e", "#16181d")
    arcs = "".join(f'<path d="M{x + px * 0.70} {y + px * 0.08} A{px * k:.1f} {px * k:.1f} 0 0 1 {x + px * 0.70 + px * k * 0.9:.1f} {y + px * 0.08 + px * k:.1f}" '
                   f'stroke="#ffffff{a}" stroke-width="2" fill="none"/>' for k, a in ((0.18, "26"), (0.32, "1c"), (0.46, "12")))
    shine = ('<defs><linearGradient id="tshine" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#ffffff" stop-opacity="0.10"/>'
             '<stop offset="0.5" stop-color="#ffffff" stop-opacity="0"/></linearGradient>'
             '<linearGradient id="tcov" x1="0" y1="0" x2="1" y2="1">'
             f'<stop offset="0" stop-color="{top}"/><stop offset="1" stop-color="{bottom}"/></linearGradient></defs>')
    return (shine + f'<rect x="{x}" y="{y}" width="{px}" height="{px}" rx="12" fill="url(#tcov)"/>'
            f'<rect x="{x}" y="{y}" width="{px}" height="{px}" rx="12" fill="url(#tshine)"/>'
            f'<rect x="{x + 0.5}" y="{y + 0.5}" width="{px - 1}" height="{px - 1}" rx="12" fill="none" stroke="#ffffff18" stroke-width="1"/>'
            + arcs)


def seek(col, up):
    body = tri([(16, 26), (16, 94), (62, 60)], col) + tri([(60, 26), (60, 94), (106, 60)], col)
    return body if up else f'<g transform="translate(120 0) scale(-1 1)">{body}</g>'


def chip(glyph):
    return lambda x, y, px: g(x, y, px, glyph(FG2))


def slash(col, plate):
    """Diagonal strike with a gap in the plate colour, so it reads over any glyph."""
    return (f'<path d="M14 106 L106 14" stroke="{plate}" stroke-width="22" stroke-linecap="round"/>'
            f'<path d="M14 106 L106 14" stroke="{col}" stroke-width="10" stroke-linecap="round"/>')


def hourglass(col):
    return (f'<path d="M30 10 L90 10 M30 110 L90 110" stroke="{col}" stroke-width="10" stroke-linecap="round"/>'
            f'<path d="M36 12 L36 30 L60 60 L84 30 L84 12 M36 108 L36 90 L60 60 L84 90 L84 108" stroke="{col}" stroke-width="8" '
            'fill="none" stroke-linejoin="round"/>' + tri([(46, 104), (74, 104), (60, 84)], col))


def message(kind):
    """Status icon: a plate tinted with the screen's tone inside two faint halo rings, the glyph in the tone's light."""
    tone = TONES[STATUS[kind]]

    def draw(x, y, px):
        cx, cy = x + px / 2, y + px / 2
        plate_c = "#1a1d23"
        halo = (f'<circle cx="{cx}" cy="{cy}" r="{px / 2 - 2}" fill="none" stroke="{tone}" stroke-opacity="0.10" stroke-width="1.5"/>'
                f'<circle cx="{cx}" cy="{cy}" r="{px / 2 - 10}" fill="none" stroke="{tone}" stroke-opacity="0.18" stroke-width="1.5"/>')
        plate = (f'<defs><radialGradient id="sp" cx="0.5" cy="0.35" r="0.75"><stop offset="0" stop-color="{tone}" stop-opacity="0.30"/>'
                 f'<stop offset="1" stop-color="{tone}" stop-opacity="0.06"/></radialGradient></defs>'
                 f'<circle cx="{cx}" cy="{cy + 1.5}" r="{px / 2 - 17}" fill="#00000055"/>'
                 f'<circle cx="{cx}" cy="{cy}" r="{px / 2 - 17}" fill="{plate_c}"/>'
                 f'<circle cx="{cx}" cy="{cy}" r="{px / 2 - 17}" fill="url(#sp)" stroke="{tone}" stroke-opacity="0.55" stroke-width="1.5"/>')
        light = "#e9ecf2"
        glyph = {
            "st_media": note(light),
            "st_usb": usb(light),
            "st_nofiles": note(light) + slash(tone, plate_c),
            "st_usboff": usb(light) + slash(tone, plate_c),
            "st_bt": bt(light, 10),
            "st_btoff": bt(light, 10) + slash(tone, plate_c),
            "st_radio": radio_waves(light, 8),
            "st_error": tri([(60, 8), (114, 106), (6, 106)], tone) + f'<rect x="54" y="40" width="12" height="36" fill="{plate_c}"/>'
                        f'<rect x="54" y="84" width="12" height="12" fill="{plate_c}"/>',
        }[kind]
        gp = px * 0.36
        return halo + plate + g(cx - gp / 2, cy - gp / 2, gp, glyph)
    return draw


# ---- control bar (on the bar gradient, composited at fixed positions)
def skip_btn(forward, enabled):
    return lambda x, y, px: g(x, y, px, skip(FG if enabled else OFF_GLYPH, forward))


def play_btn(glyph, enabled, accent):
    def draw(x, y, px):
        c, r = x + px / 2, px / 2 - 0.5
        plate = (f'<defs><radialGradient id="pb" cx="0.35" cy="0.3" r="0.8"><stop offset="0" stop-color="#ffffff" stop-opacity="0.28"/>'
                 f'<stop offset="1" stop-color="#ffffff" stop-opacity="0"/></radialGradient></defs>'
                 f'<circle cx="{c}" cy="{y + px / 2 + 1.5}" r="{r}" fill="#00000066"/>'
                 f'<circle cx="{c}" cy="{y + px / 2}" r="{r}" fill="{accent}"/><circle cx="{c}" cy="{y + px / 2}" r="{r}" fill="url(#pb)"/>'
                 if enabled else f'<circle cx="{c}" cy="{y + px / 2}" r="{r}" fill="{OFF_PLATE}"/>')
        return plate + g(x + px / 4, y + px / 4, px / 2, glyph("#ffffff" if enabled else OFF_GLYPH))
    return draw


def mark(glyph, accent):
    return lambda x, y, px: g(x, y, px, glyph(accent))


# ---- APPS menu icons (docs/25 §2.2): drawn by the factory HMI, which keeps PNG alpha (its own icons are white
# artwork on transparency, the button draws the plate). Monochrome like UConnectApp_SC.png: white, disabled grey,
# with the app's red only on the ring's arc. Shipped as VP2Media.png / _SC.png / _SCD.png by tools/build_media_app.py.
APP_ON, APP_OFF, APP_OFF_ARC = "#ffffff", "#6a6a6a", "#7a4045"


def app_badge(cx, cy, r, col, arc):
    """Ring (an open arc in the accent at the top right) with a note inside."""
    sw = max(1.6, r * 0.13)
    a0, a1 = -80, 20   # degrees, accent arc
    import math
    p = lambda d: (cx + r * math.cos(math.radians(d)), cy + r * math.sin(math.radians(d)))
    (x0, y0), (x1, y1) = p(a0), p(a1)
    ring = (f'<circle cx="{cx}" cy="{cy}" r="{r}" fill="none" stroke="{col}" stroke-width="{sw:.2f}"/>'
            f'<path d="M{x0:.2f} {y0:.2f} A{r} {r} 0 0 1 {x1:.2f} {y1:.2f}" fill="none" stroke="{arc}" stroke-width="{sw:.2f}" stroke-linecap="round"/>')
    gp = r * 1.45
    return ring + g(cx - gp / 2 - r * 0.02, cy - gp / 2 + r * 0.04, gp, note(col))


def app_icon_svgs():
    files = {"app_VP2Media": svg(app_badge(16, 16, 13.5, APP_ON, ACCENT), 32, 32)}
    for name, col, arc in (("app_VP2Media_SC", APP_ON, ACCENT), ("app_VP2Media_SCD", APP_OFF, APP_OFF_ARC)):
        files[name] = svg(app_badge(15, 15, 12, col, arc)
                          + f'<text x="33" y="21" font-family="DejaVu Sans" font-weight="bold" font-size="16" letter-spacing="0.6" '
                          f'fill="{col}">MEDIA</text>', 100, 30)
    return files


def main(outdir):
    os.makedirs(outdir, exist_ok=True)
    manifest, files = {}, {}
    for tone, col in TONES.items():
        files[f"bg_msg_{tone}_n"] = svg(background(False, col, MSG_GLOW), W, H)
    for kind, tone in STATUS.items():
        files[kind + "_n"], manifest[kind + "_n"] = placed(kind, message(kind), False, TONES[tone], MSG_GLOW)
    for sfx, accent, tint in VARIANTS:
        files[f"bg_track{sfx}_n"] = svg(background(True, accent), W, H)
        cov = f"cover{sfx or '_none'}_n"
        files[cov], manifest[cov] = placed(cov, (lambda t: lambda x, y, px: cover(x, y, px, t))(tint), True, accent)
        til = f"tile{sfx or '_none'}_n"
        files[til], manifest[til] = placed(til, (lambda t: lambda x, y, px: tile(x, y, px, t))(tint), True, accent)
        for stem, glyph in (("src_usb", usb), ("src_bt", bt), ("src_radio", radio_waves)):
            files[f"{stem}{sfx}_n"], manifest[f"{stem}{sfx}_n"] = placed(stem, chip(glyph), True, accent)
        for stem, glyph in (("btn_play", play), ("btn_pause", pause)):
            files[f"{stem}{sfx}_n"], manifest[f"{stem}{sfx}_n"] = placed(stem, play_btn(glyph, True, accent), True, accent)
        for stem, glyph in (("ind_shuffle", shuffle), ("ind_repeat", repeat)):
            files[f"{stem}{sfx}_n"], manifest[f"{stem}{sfx}_n"] = placed(stem, mark(glyph, accent), True, accent)
    for on, off in ((True, ""), (False, "_off")):
        for stem, fwd in (("btn_prev", False), ("btn_next", True)):
            files[f"{stem}{off}_n"], manifest[f"{stem}{off}_n"] = placed(stem, skip_btn(fwd, on), True)
        for stem, up in (("btn_seekdn", False), ("btn_seekup", True)):
            files[f"{stem}{off}_n"], manifest[f"{stem}{off}_n"] = placed(
                stem, (lambda u, e: lambda x, y, px: g(x, y, px, seek(FG if e else OFF_GLYPH, u)))(up, on), True)
    for stem, glyph in (("btn_play", play), ("btn_pause", pause)):
        files[f"{stem}_off_n"], manifest[f"{stem}_off_n"] = placed(stem, play_btn(glyph, False, ACCENT), True)
    files.update(app_icon_svgs())
    for stem, text in files.items():
        with open(os.path.join(outdir, stem + ".svg"), "w") as f:
            f.write(text)
    with open(os.path.join(outdir, "design_manifest.json"), "w") as f:
        json.dump({"placed": manifest, "accents": ACCENTS, "status_tones": {k + "_n": v for k, v in STATUS.items()}}, f, indent=1, sort_keys=True)
    print(f"wrote {len(files)} SVG images to {outdir}")


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else "media/out/design_svg")
