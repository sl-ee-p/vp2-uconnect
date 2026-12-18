"""Phase AA: frame-size and Bluetooth bandwidth budget for 400x240 projection (offline, PC only).

  python3 -I frame_budget.py table [--frame-kb 8,15,25] [--json]
      Bandwidth demand at 5/10/15/20 fps against the link scenarios below (stdlib only).
  python3 -I frame_budget.py measure OUT_DIR [IMAGE.png ...]
      Encode synthetic 400x240 frames (and any given images, resized to 400x240) as JPEG
      q=30/50/70 and PNG; print byte sizes. Needs Pillow (use a throwaway venv).
  python3 -I frame_budget.py rasterize DRAWLIST_DIR ICON_DIR OUT_DIR
      Phase S0: rasterise NavLink draw lists (JSON from the C# harness or the Kotlin port) into 400x240 PNGs.
  python3 -I frame_budget.py quality IMAGE.png ...
      JPEG q=20..90 sizes and PSNR against the 400x240 original, plus PNG size.
  python3 -I frame_budget.py scale IMAGE.png ...
      Downscale an 800x480 / 1280x720 source to 400x240 (bilinear vs Lanczos) and compare JPEG q50 sizes.
  python3 -I frame_budget.py delta FRAME_DIR [--q 50]
      Consecutive-frame update strategies: full JPEG, dirty bounding box, 16x16 changed tiles, row bands.
  python3 -I frame_budget.py mapseq OUT_DIR
      Synthetic scrolling map sequence (own drawing) for the delta experiment.

Every link figure is an ASSUMPTION documented in docs/40; nothing here was measured on a head unit.
"""
import io
import json
import random
import sys

W, H = 400, 240
FPS = (5, 10, 15, 20)

# H4 UART between the CE host and the CSR Bluetooth controller: 8N1 = 10 line bits per byte.
# The two rates are the only baud strings found in the 12.x OS image (docs/37 §3); which one is
# used is UNKNOWN.
UART_BAUD = (460800, 921600)
# Share of the UART that RFCOMM payload can use after HCI/ACL/L2CAP/RFCOMM headers and stack gaps.
# 0.8 is an assumption (public RFCOMM figures range from ~65 KB/s to ~136 KB/s on faster links).
STACK_EFFICIENCY = 0.8
# A2DP SBC "high quality" stereo bitpool 53 at 44.1 kHz = 328 kbit/s, plus ~10 % ACL/L2CAP overhead.
A2DP_BYTES_PER_S = 328000 / 8 * 1.10
# IP over PPP/SLIP + TCP + HTTP or RFB framing per frame payload (assumption, MSS ~ 1 KB).
TRANSPORT_OVERHEAD = 0.08


def link_scenarios():
    """Usable payload bytes/s for each (baud, music playing) combination; never below zero."""
    out = []
    for baud in UART_BAUD:
        raw = baud / 10.0
        for music in (False, True):
            usable = raw * STACK_EFFICIENCY - (A2DP_BYTES_PER_S if music else 0.0)
            out.append({
                'name': '%d baud, %s' % (baud, 'A2DP music playing' if music else 'no audio stream'),
                'baud': baud,
                'music': music,
                'raw_bytes_per_s': raw,
                'usable_bytes_per_s': max(0.0, usable),
            })
    return out


def demand_bytes_per_s(frame_bytes, fps, dirty_fraction=1.0, overhead=TRANSPORT_OVERHEAD):
    """Link demand for a frame stream; dirty_fraction scales the bytes actually sent per frame."""
    if not 0.0 < dirty_fraction <= 1.0:
        raise ValueError('dirty_fraction must be in (0, 1]')
    return frame_bytes * dirty_fraction * fps * (1.0 + overhead)


def max_fps(frame_bytes, usable_bytes_per_s, dirty_fraction=1.0, overhead=TRANSPORT_OVERHEAD):
    """Highest sustainable frame rate on a link (ignores latency and decode time)."""
    per_frame = frame_bytes * dirty_fraction * (1.0 + overhead)
    return usable_bytes_per_s / per_frame if per_frame else float('inf')


def transfer_ms(frame_bytes, usable_bytes_per_s, overhead=TRANSPORT_OVERHEAD):
    """Serialisation time of one frame on an otherwise idle link, in milliseconds."""
    if usable_bytes_per_s <= 0:
        return float('inf')
    return frame_bytes * (1.0 + overhead) / usable_bytes_per_s * 1000.0


def table(frame_kbs, dirty=(1.0, 0.5, 0.25, 0.1)):
    rows = []
    for link in link_scenarios():
        for kb in frame_kbs:
            fb = kb * 1024
            t = transfer_ms(fb, link['usable_bytes_per_s'])
            row = {'link': link['name'], 'usable_kb_s': round(link['usable_bytes_per_s'] / 1024, 1),
                   'frame_kb': kb, 'transfer_ms': None if t == float('inf') else round(t),
                   'max_fps': {}, 'demand_kb_s': {}}
            for d in dirty:
                row['max_fps'][str(d)] = round(max_fps(fb, link['usable_bytes_per_s'], d), 2)
            for f in FPS:
                row['demand_kb_s'][str(f)] = round(demand_bytes_per_s(fb, f) / 1024, 1)
            rows.append(row)
    return rows


def _synthetic_frames(Image, ImageDraw):
    """Own test frames: flat UI, map-like vector drawing, photo-like noise. Deterministic."""
    rnd = random.Random(400240)
    frames = {}
    ui = Image.new('RGB', (W, H), (18, 22, 30))
    d = ImageDraw.Draw(ui)
    d.rectangle((0, 0, W, 36), fill=(30, 36, 48))
    for i in range(4):
        d.rectangle((12 + i * 96, 60, 96 + i * 96, 200), fill=(40 + i * 30, 90, 160))
        d.text((24 + i * 96, 120), 'App %d' % i, fill=(255, 255, 255))
    frames['flat_ui'] = ui
    mp = Image.new('RGB', (W, H), (236, 232, 222))
    d = ImageDraw.Draw(mp)
    for _ in range(14):
        pts = [(rnd.randint(-40, W + 40), rnd.randint(-40, H + 40)) for _ in range(4)]
        d.line(pts, fill=(255, 255, 255), width=rnd.choice((4, 6, 9)))
    for _ in range(6):
        x, y = rnd.randint(0, W), rnd.randint(0, H)
        d.rectangle((x, y, x + rnd.randint(20, 80), y + rnd.randint(20, 60)), fill=(200, 222, 190))
    d.line([(60, 230), (150, 150), (260, 140), (330, 40)], fill=(66, 133, 244), width=8)
    d.rectangle((0, 0, W, 44), fill=(16, 120, 70))
    d.text((12, 14), '300 m  Via Roma', fill=(255, 255, 255))
    frames['map_like'] = mp
    ph = Image.new('RGB', (W, H))
    px = ph.load()
    for y in range(H):
        for x in range(W):
            n = rnd.randint(-40, 40)
            px[x, y] = (max(0, min(255, x * 255 // W + n)), max(0, min(255, y * 255 // H + n)),
                        max(0, min(255, 128 + n)))
    frames['photo_like'] = ph
    return frames


def measure(out_dir, extra):
    try:
        from PIL import Image, ImageDraw
    except ImportError:
        sys.exit('measure needs Pillow (e.g. a throwaway venv); table does not')
    import os
    frames = _synthetic_frames(Image, ImageDraw)
    for p in extra:
        frames[os.path.splitext(os.path.basename(p))[0]] = Image.open(p).convert('RGB').resize((W, H))
    os.makedirs(out_dir, exist_ok=True)
    result = {}
    for name, im in sorted(frames.items()):
        sizes = {}
        for q in (30, 50, 70):
            buf = io.BytesIO()
            im.save(buf, 'JPEG', quality=q, optimize=True)
            sizes['jpeg_q%d' % q] = buf.tell()
        buf = io.BytesIO()
        im.save(buf, 'PNG', optimize=True)
        sizes['png'] = buf.tell()
        sizes['raw_rgb565'] = W * H * 2
        im.save(os.path.join(out_dir, name + '.png'))
        result[name] = sizes
    return result


def _pil():
    try:
        from PIL import Image, ImageChops, ImageDraw, ImageFont, ImageStat
    except ImportError:
        sys.exit('this command needs Pillow (e.g. a throwaway venv); table does not')
    return Image, ImageChops, ImageDraw, ImageFont, ImageStat


def _jpeg(im, q):
    buf = io.BytesIO()
    im.save(buf, 'JPEG', quality=q, optimize=True)
    return buf.getvalue()


def psnr(a, b):
    """Peak signal-to-noise ratio (dB) of RGB image b against a."""
    import math
    _, ImageChops, _, _, ImageStat = _pil()
    st = ImageStat.Stat(ImageChops.difference(a.convert('RGB'), b.convert('RGB')))
    mse = sum(x * x for x in st.rms) / 3.0
    return float('inf') if mse == 0 else 10 * math.log10(255.0 * 255.0 / mse)


def rasterize(drawlist_dir, icon_dir, out_dir):
    """Rasterise draw lists (format of harness/Mockups.cs) like the mock-up renderer, with DejaVu Sans Condensed."""
    import os
    Image, _, ImageDraw, ImageFont, _ = _pil()
    font_path = '/usr/share/fonts/truetype/dejavu/DejaVuSansCondensed.ttf'
    fonts, icons = {}, {}
    os.makedirs(out_dir, exist_ok=True)
    names = sorted(n for n in os.listdir(drawlist_dir) if n.endswith('.json') and n != 'index.json')
    for n in names:
        d = json.load(open(os.path.join(drawlist_dir, n), encoding='utf-8'))
        im = Image.new('RGB', (W, H))
        dr = ImageDraw.Draw(im)
        for o in d['ops']:
            k = o['k']
            if k == 'rect':
                dr.rectangle((o['x'], o['y'], o['x'] + o['w'] - 1, o['y'] + o['h'] - 1), fill=o['c'])
            elif k == 'line':
                dr.line((o['x'], o['y'], o['w'], o['h']), fill=o['c'])
            elif k == 'image':
                p = os.path.join(icon_dir, o['src'] + '.png')
                if p not in icons:
                    icons[p] = Image.open(p).convert('RGBA') if os.path.exists(p) else None
                ic = icons[p]
                if ic is not None:
                    ic2 = ic if ic.size == (o['w'], o['h']) else ic.resize((o['w'], o['h']))
                    im.paste(ic2, (o['x'], o['y']), ic2)
            elif k == 'text':
                px = o['px']
                f = fonts.get(px) or fonts.setdefault(px, ImageFont.truetype(font_path, px))
                tw = dr.textlength(o['t'], font=f)
                x = o['x'] if o['a'] == 'left' else (o['x'] + (o['w'] - tw) / 2 if o['a'] == 'center' else o['x'] + o['w'] - tw)
                dr.text((x, o['y'] + px * 0.5), o['t'], font=f, fill=o['c'], anchor='lm')
        im.save(os.path.join(out_dir, n[:-5] + '.png'))
    return len(names)


def quality(paths):
    Image = _pil()[0]
    out = {}
    for p in paths:
        im = Image.open(p).convert('RGB')
        if im.size != (W, H):
            im = im.resize((W, H), Image.LANCZOS)
        row = {}
        for q in (20, 30, 40, 50, 60, 70, 80, 90):
            b = _jpeg(im, q)
            row['q%d' % q] = {'bytes': len(b), 'psnr_db': round(psnr(im, Image.open(io.BytesIO(b))), 1)}
        buf = io.BytesIO()
        im.save(buf, 'PNG', optimize=True)
        row['png'] = {'bytes': buf.tell(), 'psnr_db': None}
        out[p.rsplit('/', 1)[-1]] = row
    return out


def scale(paths):
    Image = _pil()[0]
    out = {}
    for p in paths:
        src = Image.open(p).convert('RGB')
        row = {'source': '%dx%d' % src.size}
        for name, flt in (('bilinear', Image.BILINEAR), ('lanczos', Image.LANCZOS)):
            im = src.resize((W, H), flt)
            row[name + '_jpeg_q50'] = len(_jpeg(im, 50))
        row['source_jpeg_q50'] = len(_jpeg(src, 50))
        out[p] = row
    return out


TILE = 16


def changed_tiles(a, b, threshold=0):
    """Set of (tx, ty) 16x16 tiles whose pixels differ between a and b."""
    _, ImageChops, _, _, _ = _pil()
    diff = ImageChops.difference(a, b).convert('L')
    tiles = set()
    px = diff.load()
    for ty in range(H // TILE):
        for tx in range(W // TILE):
            hit = False
            for y in range(ty * TILE, ty * TILE + TILE):
                for x in range(tx * TILE, tx * TILE + TILE):
                    if px[x, y] > threshold:
                        hit = True
                        break
                if hit:
                    break
            if hit:
                tiles.add((tx, ty))
    return tiles


def delta(frame_dir, q=50):
    """Bytes per update for four strategies over a frame sequence (first frame always sent in full)."""
    import os
    Image = _pil()[0]
    names = sorted(n for n in os.listdir(frame_dir) if n.endswith('.png'))
    frames = [Image.open(os.path.join(frame_dir, n)).convert('RGB') for n in names]
    tot = {'full': 0, 'bbox': 0, 'tiles': 0, 'bands': 0}
    changed_frac, unchanged = [], 0
    for i in range(1, len(frames)):
        a, b = frames[i - 1], frames[i]
        full = len(_jpeg(b, q))
        tiles = changed_tiles(a, b)
        tot['full'] += full
        if not tiles:
            unchanged += 1
            changed_frac.append(0.0)
            continue
        changed_frac.append(len(tiles) / float((W // TILE) * (H // TILE)))
        xs = [t[0] for t in tiles]
        ys = [t[1] for t in tiles]
        box = (min(xs) * TILE, min(ys) * TILE, (max(xs) + 1) * TILE, (max(ys) + 1) * TILE)
        tot['bbox'] += len(_jpeg(b.crop(box), q)) + 8
        tot['tiles'] += sum(len(_jpeg(b.crop((tx * TILE, ty * TILE, tx * TILE + TILE, ty * TILE + TILE)), q)) + 8 for tx, ty in tiles)
        for ty in sorted(set(ys)):
            row = [t[0] for t in tiles if t[1] == ty]
            tot['bands'] += len(_jpeg(b.crop((min(row) * TILE, ty * TILE, (max(row) + 1) * TILE, ty * TILE + TILE)), q)) + 8
    n = max(1, len(frames) - 1)
    return {
        'frames': len(frames), 'updates': n, 'unchanged_updates': unchanged, 'jpeg_quality': q,
        'first_full_frame_bytes': len(_jpeg(frames[0], q)) if frames else 0,
        'mean_changed_tile_fraction': round(sum(changed_frac) / n, 3),
        'mean_bytes_per_update': {k: round(v / n) for k, v in tot.items()},
        'note': 'per-region header of 8 B assumed; JPEG headers (~600 B) are paid per region',
    }


def mapseq(out_dir, frames=60, step_px=6):
    """Own synthetic map (roads, blocks, labels) scrolled along a path: worst case for dirty rectangles."""
    import os
    Image, _, ImageDraw, ImageFont, _ = _pil()
    rnd = random.Random(2412)
    big = Image.new('RGB', (W + frames * step_px + 200, H + frames * step_px // 2 + 200), (236, 232, 222))
    d = ImageDraw.Draw(big)
    f = ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSansCondensed.ttf', 13)
    for _ in range(120):
        x, y = rnd.randint(0, big.width), rnd.randint(0, big.height)
        d.rectangle((x, y, x + rnd.randint(20, 90), y + rnd.randint(20, 70)), fill=rnd.choice([(200, 222, 190), (222, 218, 208), (210, 225, 240)]))
    for _ in range(45):
        pts = [(rnd.randint(0, big.width), rnd.randint(0, big.height)) for _ in range(3)]
        d.line(pts, fill=(255, 255, 255), width=rnd.choice((5, 7, 10)))
    for _ in range(40):
        d.text((rnd.randint(0, big.width), rnd.randint(0, big.height)), rnd.choice(['Via Roma', 'Corso Italia', 'SP 41', 'Piazza Duomo']), font=f, fill=(90, 90, 90))
    os.makedirs(out_dir, exist_ok=True)
    for i in range(frames):
        x0, y0 = 100 + i * step_px, 100 + i * step_px // 2
        fr = big.crop((x0, y0, x0 + W, y0 + H))
        dr = ImageDraw.Draw(fr)
        dr.polygon([(200, 150), (190, 175), (200, 168), (210, 175)], fill=(66, 133, 244))   # fixed position arrow
        dr.rectangle((0, 0, W, 40), fill=(16, 120, 70))
        dr.text((10, 12), '%d m  Via Roma' % (800 - i * 10), font=f, fill=(255, 255, 255))
        fr.save(os.path.join(out_dir, '%03d.png' % i))
    return frames


def main(argv):
    if not argv or argv[0] not in ('table', 'measure', 'rasterize', 'quality', 'scale', 'delta', 'mapseq'):
        sys.exit(__doc__)
    if argv[0] == 'table':
        kbs = [8, 15, 25]
        if '--frame-kb' in argv:
            kbs = [float(x) for x in argv[argv.index('--frame-kb') + 1].split(',')]
        rows = table(kbs)
        if '--json' in argv:
            print(json.dumps(rows, indent=1))
            return
        print('%-42s %8s %6s %8s  %s' % ('link', 'KB/s', 'KB/fr', 'xfer ms', 'max fps (dirty 1/.5/.25/.1)'))
        for r in rows:
            print('%-42s %8.1f %6g %8s  %s' % (r['link'], r['usable_kb_s'], r['frame_kb'], r['transfer_ms'] or 'n/a',
                                             ' / '.join('%.1f' % v for v in r['max_fps'].values())))
        print('\ndemand KB/s at %s fps (full frames):' % '/'.join(map(str, FPS)))
        for kb in kbs:
            print('  %5g KB frame: %s' % (kb, ' / '.join('%.0f' % (demand_bytes_per_s(kb * 1024, f) / 1024)
                                                         for f in FPS)))
    elif argv[0] == 'measure':
        print(json.dumps(measure(argv[1], argv[2:]), indent=1))
    elif argv[0] == 'rasterize':
        print('rasterised', rasterize(argv[1], argv[2], argv[3]))
    elif argv[0] == 'quality':
        print(json.dumps(quality(argv[1:]), indent=1))
    elif argv[0] == 'scale':
        print(json.dumps(scale(argv[1:]), indent=1))
    elif argv[0] == 'delta':
        q = int(argv[argv.index('--q') + 1]) if '--q' in argv else 50
        print(json.dumps(delta(argv[1], q), indent=1))
    else:
        print('frames', mapseq(argv[1]))


if __name__ == '__main__':
    main(sys.argv[1:])
