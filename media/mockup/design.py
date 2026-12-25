"""Media screen design v5 (docs/59 §5): every image as SVG, original artwork from simple geometry, night (_n) and day (_d).

    python3 media/mockup/design.py OUTDIR

The unit draws PNGs without alpha, so nothing here relies on transparency:
  - bg_track_* / bg_msg_* (400x240): gradient background with a soft accent glow; bg_track_* has the solid control bar;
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

# stem prefix -> (x, y, px): images composited onto the background (MediaLayout.Placed). Longest prefix wins.
PLACED = {"cover_": (14, 30, 140), "src_usb": (170, 32, 18), "src_bt": (170, 32, 18), "st_": (148, 28, 104),
          "btn_prev": (82, 195, 36), "btn_next": (282, 195, 36), "btn_play": (176, 189, 48), "btn_pause": (176, 189, 48),
          "ind_shuffle": (18, 203, 20), "ind_repeat": (362, 203, 20),
          # radio (docs/60)
          "tile_": (14, 30, 140), "src_radio": (170, 32, 18), "btn_seekdn": (12, 195, 36), "btn_seekup": (352, 195, 36)}

# Variants: "" = neutral (no album known, accent red); _v0.._v7 follow the placeholder cover tint picked by
# FNV-1a(album or artist) % 8. The accent (glow, progress, meter, play button) follows the tint: Palette.Accents.
# Status screens: tone by icon (MediaColors.ToneOf); each icon is composited on bg_msg_TONE_*. Tone -> ACCENTS index.
TONES = {"red": 0, "blue": 2, "teal": 3, "amber": 4}
STATUS = {"st_media": "red", "st_usb": "red", "st_nofiles": "red", "st_usboff": "red", "st_bt": "blue", "st_btoff": "blue",
          "st_radio": "teal", "st_error": "amber"}


class Night:
    """Colours of one image set. The runtime colours (Palette in MediaLayout.cs) must match `accents` and `bg` (tested)."""
    sfx = "n"
    bg = ("#17191e", "#08090b")
    bar, bar_line, bar_shine = ("#14161a", "#0c0d10"), "#23262c", "#ffffff08"
    fg, fg2 = "#f3f4f6", "#b9bdc7"
    off_glyph, off_plate = "#4a4e57", "#24272d"
    accents = ["#e8424f", "#9b6bff", "#4a95ff", "#2ec4a6", "#f5a524", "#ff5a6e", "#6f86ff", "#8cc63f", "#d466c9"]
    tints = [("#3a2a52", "#1a1426"), ("#22405a", "#101c28"), ("#1f4a44", "#0e211f"), ("#4a3a1c", "#21190c"),
             ("#55262c", "#251013"), ("#2c3a5c", "#131a2a"), ("#3c4a26", "#1a2110"), ("#4a2a48", "#211220")]
    plain_tint, plain_ring, plain_note, tint_note = ("#30343e", "#16181d"), "#353a45", "#6b717d", "#ffffff70"
    edge = "#ffffff18"
    glow, glow2 = ("0.26", "0.08"), "0.07"
    btn_shadow = "#00000066"
    # status icon: plate, its shadow, glyph, tone opacity of the halo rings, the plate's fill and its edge
    plate, plate_shadow, glyph = "#1a1d23", "#00000055", "#e9ecf2"
    halo, plate_tone, plate_edge = ("0.10", "0.18"), ("0.30", "0.06"), "0.55"


class Day(Night):
    """Light background, dark text; accents darkened until they read as 16 px text on it (contrast tested). Covers and
    station tiles stay saturated with white artwork, so the album colour is as clear as at night."""
    sfx = "d"
    bg = ("#f8f9fb", "#e2e5ea")
    bar, bar_line, bar_shine = ("#ffffff", "#eceef2"), "#c3c8d1", "#ffffff"
    fg, fg2 = "#14161a", "#434853"
    off_glyph, off_plate = "#a9afba", "#dde1e7"
    accents = ["#c42434", "#6a3fd0", "#1b62c4", "#08705f", "#8a5200", "#be2742", "#4456c8", "#44700f", "#a03493"]
    tints = [("#7d58d6", "#4a2c9c"), ("#2f6fc8", "#164a92"), ("#17806e", "#0a4f44"), ("#a3650a", "#663d02"),
             ("#cc3e57", "#8a1b31"), ("#586ad6", "#303f9c"), ("#557f1f", "#33500d"), ("#ae489f", "#742069")]
    plain_tint, plain_ring, plain_note, tint_note = ("#69707f", "#434955"), "#ffffff22", "#ffffffa0", "#ffffffc0"
    edge = "#00000022"
    glow, glow2 = ("0.20", "0.07"), "0.06"
    btn_shadow = "#00000033"
    plate, plate_shadow, glyph = "#ffffff", "#00000026", "#262a32"
    halo, plate_tone, plate_edge = ("0.22", "0.34"), ("0.05", "0.18"), "0.75"


THEMES = (Night, Day)


def variants(t):
    return [("", t.accents[0], None)] + [(f"_v{i}", t.accents[i + 1], t.tints[i]) for i in range(8)]


def background(t, track, accent, glow=(84, 100)):
    gx, gy = glow
    body = ('<defs><linearGradient id="bgv" x1="0" y1="0" x2="0" y2="1">'
            f'<stop offset="0" stop-color="{t.bg[0]}"/><stop offset="1" stop-color="{t.bg[1]}"/></linearGradient>'
            f'<radialGradient id="glow" cx="{gx}" cy="{gy}" r="230" gradientUnits="userSpaceOnUse">'
            f'<stop offset="0" stop-color="{accent}" stop-opacity="{t.glow[0]}"/>'
            f'<stop offset="0.45" stop-color="{accent}" stop-opacity="{t.glow[1]}"/>'
            f'<stop offset="1" stop-color="{accent}" stop-opacity="0"/></radialGradient>'
            '<radialGradient id="glow2" cx="360" cy="10" r="160" gradientUnits="userSpaceOnUse">'
            f'<stop offset="0" stop-color="{accent}" stop-opacity="{t.glow2}"/><stop offset="1" stop-color="{accent}" stop-opacity="0"/></radialGradient>'
            f'<linearGradient id="barg" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="{t.bar[0]}"/>'
            f'<stop offset="1" stop-color="{t.bar[1]}"/></linearGradient></defs>'
            f'<rect x="0" y="0" width="{W}" height="{H}" fill="url(#bgv)"/>'
            f'<rect x="0" y="0" width="{W}" height="{H}" fill="url(#glow)"/>'
            f'<rect x="0" y="0" width="{W}" height="{H}" fill="url(#glow2)"/>')
    if track:
        body += (f'<rect x="0" y="{BAR}" width="{W}" height="{H - BAR}" fill="url(#barg)"/>'
                 f'<rect x="0" y="{BAR}" width="{W}" height="1" fill="{t.bar_line}"/>'
                 f'<rect x="0" y="{BAR + 1}" width="{W}" height="1" fill="{t.bar_shine}"/>')
    return body


def svg(body, w, h, view=None):
    vb = view or (0, 0, w, h)
    return (f'<svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="{h}" viewBox="{vb[0]} {vb[1]} {vb[2]} {vb[3]}">'
            f'{body}</svg>\n')


MSG_GLOW = (200, 80)


def placed(t, stem, overlay, track_bg, accent, glow=(84, 100)):
    """overlay is drawn in screen coordinates; the result is the screen patch at the image's position."""
    pre = max((p for p in PLACED if stem.startswith(p)), key=len)
    x, y, px = PLACED[pre]
    return svg(background(t, track_bg, accent, glow) + overlay(x, y, px), px, px, (x, y, px, px)), (x, y)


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
def cover(t, x, y, px, tint=None):
    top, bottom = tint or t.plain_tint
    ring = t.plain_ring if tint is None else "#ffffff22"
    cx, cy, r = x + px / 2, y + px / 2, px / 2
    rings = "".join(f'<circle cx="{cx}" cy="{cy}" r="{r * k:.1f}" fill="none" stroke="{ring}" stroke-width="1.2"/>'
                    for k in (0.86, 0.74, 0.62, 0.50))
    shine = ('<defs><linearGradient id="shine" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#ffffff" stop-opacity="0.10"/>'
             '<stop offset="0.5" stop-color="#ffffff" stop-opacity="0"/></linearGradient></defs>')
    return ('<defs><linearGradient id="cov" x1="0" y1="0" x2="1" y2="1">'
            f'<stop offset="0" stop-color="{top}"/><stop offset="1" stop-color="{bottom}"/></linearGradient></defs>' + shine +
            f'<rect x="{x}" y="{y}" width="{px}" height="{px}" rx="12" fill="url(#cov)"/>'
            f'<rect x="{x}" y="{y}" width="{px}" height="{px}" rx="12" fill="url(#shine)"/>'
            f'<rect x="{x + 0.5}" y="{y + 0.5}" width="{px - 1}" height="{px - 1}" rx="12" fill="none" stroke="{t.edge}" stroke-width="1"/>'
            + rings + f'<circle cx="{cx}" cy="{cy}" r="{r * 0.30:.1f}" fill="#00000040"/>'
            + g(cx - px * 0.15, cy - px * 0.15, px * 0.30, note(t.tint_note if tint else t.plain_note)))


def radio_waves(col, sw=9):
    """Antenna mast with two pairs of waves (120-unit box)."""
    return (f'<circle cx="60" cy="46" r="9" fill="{col}"/><path d="M60 52 L60 112 M44 112 L76 112" stroke="{col}" stroke-width="{sw}" fill="none"/>'
            f'<path d="M38 24 A32 32 0 0 0 38 68 M82 24 A32 32 0 0 1 82 68" stroke="{col}" stroke-width="{sw}" fill="none" stroke-linecap="round"/>'
            f'<path d="M22 8 A54 54 0 0 0 22 84 M98 8 A54 54 0 0 1 98 84" stroke="{col}" stroke-width="{sw}" fill="none" stroke-linecap="round"/>')


def tile(t, x, y, px, tint=None):
    """Station tile: tinted rounded square with faint broadcast arcs; the frequency is drawn on it at run time."""
    top, bottom = tint or t.plain_tint
    arcs = "".join(f'<path d="M{x + px * 0.70} {y + px * 0.08} A{px * k:.1f} {px * k:.1f} 0 0 1 {x + px * 0.70 + px * k * 0.9:.1f} {y + px * 0.08 + px * k:.1f}" '
                   f'stroke="#ffffff{a}" stroke-width="2" fill="none"/>' for k, a in ((0.18, "26"), (0.32, "1c"), (0.46, "12")))
    shine = ('<defs><linearGradient id="tshine" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#ffffff" stop-opacity="0.10"/>'
             '<stop offset="0.5" stop-color="#ffffff" stop-opacity="0"/></linearGradient>'
             '<linearGradient id="tcov" x1="0" y1="0" x2="1" y2="1">'
             f'<stop offset="0" stop-color="{top}"/><stop offset="1" stop-color="{bottom}"/></linearGradient></defs>')
    return (shine + f'<rect x="{x}" y="{y}" width="{px}" height="{px}" rx="12" fill="url(#tcov)"/>'
            f'<rect x="{x}" y="{y}" width="{px}" height="{px}" rx="12" fill="url(#tshine)"/>'
            f'<rect x="{x + 0.5}" y="{y + 0.5}" width="{px - 1}" height="{px - 1}" rx="12" fill="none" stroke="{t.edge}" stroke-width="1"/>'
            + arcs)


def seek(col, up):
    body = tri([(16, 26), (16, 94), (62, 60)], col) + tri([(60, 26), (60, 94), (106, 60)], col)
    return body if up else f'<g transform="translate(120 0) scale(-1 1)">{body}</g>'


def chip(t, glyph):
    return lambda x, y, px: g(x, y, px, glyph(t.fg2))


def slash(col, plate):
    """Diagonal strike with a gap in the plate colour, so it reads over any glyph."""
    return (f'<path d="M14 106 L106 14" stroke="{plate}" stroke-width="22" stroke-linecap="round"/>'
            f'<path d="M14 106 L106 14" stroke="{col}" stroke-width="10" stroke-linecap="round"/>')


def hourglass(col):
    return (f'<path d="M30 10 L90 10 M30 110 L90 110" stroke="{col}" stroke-width="10" stroke-linecap="round"/>'
            f'<path d="M36 12 L36 30 L60 60 L84 30 L84 12 M36 108 L36 90 L60 60 L84 90 L84 108" stroke="{col}" stroke-width="8" '
            'fill="none" stroke-linejoin="round"/>' + tri([(46, 104), (74, 104), (60, 84)], col))


def message(t, kind):
    """Status icon: a plate tinted with the screen's tone inside two faint halo rings, the glyph in the tone's light."""
    tone = t.accents[TONES[STATUS[kind]]]

    def draw(x, y, px):
        cx, cy = x + px / 2, y + px / 2
        plate_c = t.plate
        halo = (f'<circle cx="{cx}" cy="{cy}" r="{px / 2 - 2}" fill="none" stroke="{tone}" stroke-opacity="{t.halo[0]}" stroke-width="1.5"/>'
                f'<circle cx="{cx}" cy="{cy}" r="{px / 2 - 10}" fill="none" stroke="{tone}" stroke-opacity="{t.halo[1]}" stroke-width="1.5"/>')
        plate = (f'<defs><radialGradient id="sp" cx="0.5" cy="0.35" r="0.75"><stop offset="0" stop-color="{tone}" stop-opacity="{t.plate_tone[0]}"/>'
                 f'<stop offset="1" stop-color="{tone}" stop-opacity="{t.plate_tone[1]}"/></radialGradient></defs>'
                 f'<circle cx="{cx}" cy="{cy + 1.5}" r="{px / 2 - 17}" fill="{t.plate_shadow}"/>'
                 f'<circle cx="{cx}" cy="{cy}" r="{px / 2 - 17}" fill="{plate_c}"/>'
                 f'<circle cx="{cx}" cy="{cy}" r="{px / 2 - 17}" fill="url(#sp)" stroke="{tone}" stroke-opacity="{t.plate_edge}" stroke-width="1.5"/>')
        light = t.glyph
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
def skip_btn(t, forward, enabled):
    return lambda x, y, px: g(x, y, px, skip(t.fg if enabled else t.off_glyph, forward))


def play_btn(t, glyph, enabled, accent):
    def draw(x, y, px):
        c, r = x + px / 2, px / 2 - 0.5
        plate = (f'<defs><radialGradient id="pb" cx="0.35" cy="0.3" r="0.8"><stop offset="0" stop-color="#ffffff" stop-opacity="0.28"/>'
                 f'<stop offset="1" stop-color="#ffffff" stop-opacity="0"/></radialGradient></defs>'
                 f'<circle cx="{c}" cy="{y + px / 2 + 1.5}" r="{r}" fill="{t.btn_shadow}"/>'
                 f'<circle cx="{c}" cy="{y + px / 2}" r="{r}" fill="{accent}"/><circle cx="{c}" cy="{y + px / 2}" r="{r}" fill="url(#pb)"/>'
                 if enabled else f'<circle cx="{c}" cy="{y + px / 2}" r="{r}" fill="{t.off_plate}"/>')
        return plate + g(x + px / 4, y + px / 4, px / 2, glyph("#ffffff" if enabled else t.off_glyph))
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
    files = {"app_VP2Media": svg(app_badge(16, 16, 13.5, APP_ON, Night.accents[0]), 32, 32)}
    for name, col, arc in (("app_VP2Media_SC", APP_ON, Night.accents[0]), ("app_VP2Media_SCD", APP_OFF, APP_OFF_ARC)):
        files[name] = svg(app_badge(15, 15, 12, col, arc)
                          + f'<text x="33" y="21" font-family="DejaVu Sans" font-weight="bold" font-size="16" letter-spacing="0.6" '
                          f'fill="{col}">MEDIA</text>', 100, 30)
    return files


def theme_svgs(t, files, manifest):
    """The whole image set of one theme; every name ends in its suffix."""
    n, red = "_" + t.sfx, t.accents[0]

    def put(name, stem, overlay, track_bg, accent, **kw):
        files[name + n], manifest[name + n] = placed(t, stem, overlay, track_bg, accent, **kw)

    for tone, i in TONES.items():
        files[f"bg_msg_{tone}{n}"] = svg(background(t, False, t.accents[i], MSG_GLOW), W, H)
    for kind, tone in STATUS.items():
        put(kind, kind, message(t, kind), False, t.accents[TONES[tone]], glow=MSG_GLOW)
    for sfx, accent, tint in variants(t):
        files[f"bg_track{sfx}{n}"] = svg(background(t, True, accent), W, H)
        for stem, art in (("cover", cover), ("tile", tile)):
            put(stem + (sfx or "_none"), stem + "_", (lambda a, c: lambda x, y, px: a(t, x, y, px, c))(art, tint), True, accent)
        for stem, glyph in (("src_usb", usb), ("src_bt", bt), ("src_radio", radio_waves)):
            put(stem + sfx, stem, chip(t, glyph), True, accent)
        for stem, glyph in (("btn_play", play), ("btn_pause", pause)):
            put(stem + sfx, stem, play_btn(t, glyph, True, accent), True, accent)
        for stem, glyph in (("ind_shuffle", shuffle), ("ind_repeat", repeat)):
            put(stem + sfx, stem, mark(glyph, accent), True, accent)
    for on, off in ((True, ""), (False, "_off")):
        for stem, fwd in (("btn_prev", False), ("btn_next", True)):
            put(stem + off, stem, skip_btn(t, fwd, on), True, red)
        for stem, up in (("btn_seekdn", False), ("btn_seekup", True)):
            put(stem + off, stem, (lambda u, e: lambda x, y, px: g(x, y, px, seek(t.fg if e else t.off_glyph, u)))(up, on), True, red)
    for stem, glyph in (("btn_play", play), ("btn_pause", pause)):
        put(stem + "_off", stem, play_btn(t, glyph, False, red), True, red)


def main(outdir):
    os.makedirs(outdir, exist_ok=True)
    manifest, files = {}, {}
    for t in THEMES:
        theme_svgs(t, files, manifest)
    files.update(app_icon_svgs())
    for stem, text in files.items():
        with open(os.path.join(outdir, stem + ".svg"), "w") as f:
            f.write(text)
    with open(os.path.join(outdir, "design_manifest.json"), "w") as f:
        json.dump({"placed": manifest, "status_tones": {f"{k}_{t.sfx}": v for t in THEMES for k, v in STATUS.items()},
                   "themes": {t.sfx: {"accents": t.accents, "bg": t.bg, "bar": t.bar, "tiles": [t.plain_tint] + t.tints} for t in THEMES}},
                  f, indent=1, sort_keys=True)
    print(f"wrote {len(files)} SVG images to {outdir}")


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else "media/out/design_svg")
