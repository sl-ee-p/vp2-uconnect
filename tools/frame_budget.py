"""Phase AA: frame-size and Bluetooth bandwidth budget for 400x240 projection (offline, PC only).

  python3 -I frame_budget.py table [--frame-kb 8,15,25] [--json]
      Bandwidth demand at 5/10/15/20 fps against the link scenarios below (stdlib only).
  python3 -I frame_budget.py measure OUT_DIR [IMAGE.png ...]
      Encode synthetic 400x240 frames (and any given images, resized to 400x240) as JPEG
      q=30/50/70 and PNG; print byte sizes. Needs Pillow (use a throwaway venv).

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


def main(argv):
    if not argv or argv[0] not in ('table', 'measure'):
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
    else:
        print(json.dumps(measure(argv[1], argv[2:]), indent=1))


if __name__ == '__main__':
    main(sys.argv[1:])
