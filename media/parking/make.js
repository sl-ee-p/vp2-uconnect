// The pictures of the parking radar (docs/71): the car from behind with its reversing lights on, and behind it a curtain of light that stands where the obstacle is.
//   NODE_PATH=... CHROME_PATH=... node media/parking/make.js RENDER_DIR OUT_DIR [CHECK.png]
// RENDER_DIR: radar_{n,d}.png of car.py. The curtain is drawn through the same camera (view.json), so it stands on the ground.
// Writes OUT_DIR/pk_*.png, opaque as the unit wants them: pk_ground_{n,d} the whole screen without an obstacle; pk_b1..10 the curtain on both sides at the same distance (1 the nearest, as the
// car counts), pk_l1..10 and pk_r1..10 one side of it; pk_fault the sign for sensors that do not answer. And ../core/ParkingPictures.cs with the place of each.
'use strict';
const fs = require('fs');
const path = require('path');
const { execFileSync } = require('child_process');
const { chromium } = require('playwright-core');

const [renderDir, outDir, check] = process.argv.slice(2).map(p => p && path.resolve(p));
if (!outDir) { console.error('usage: make.js RENDER_DIR OUT_DIR [CHECK.png]'); process.exit(2); }
const VIEW = JSON.parse(fs.readFileSync(path.join(__dirname, 'view.json'), 'utf8'));
// The ground is that of DRIVE's other pages (../drive/build.sh), the glow behind the car that of the health page. steps: the curtain's colour from 1 (nearest) to 10.
const THEMES = {
  n: { top: '#1c0408', bottom: '#3a0610', glow: 'rgba(255,30,50,.40)', shade: 'rgba(6,0,2,.80)', lamps: 'rgba(255,240,236,.15)', lines: 'rgba(255,214,218,.20)', add: true, fault: '#ffc857',
       steps: ['#ff1f35', '#ff3a2e', '#ff5a2c', '#ff7a2e', '#ff9a34', '#ffb23e', '#ffc857', '#ffe3b4', '#fff2e6', '#fff6f2'] },
  d: { top: '#e3e4e9', bottom: '#cfd0d7', glow: 'rgba(20,16,30,.34)', shade: 'rgba(20,20,34,.34)', lamps: 'rgba(255,255,255,.42)', lines: 'rgba(60,62,80,.26)', add: false, fault: '#9a5600',
       steps: ['#d0021f', '#d61f14', '#dd3f0c', '#e05c06', '#dd7600', '#cf8300', '#b98500', '#7d7a70', '#5f6470', '#525866'] },
};

async function inPage({ cars, THEMES, VIEW }) {
  const W = VIEW.width, H = VIEW.height, S = 4;               // drawn four times as large, then made small
  const canvas = (w, h) => { const c = document.createElement('canvas'); c.width = w; c.height = h; return c.getContext('2d', { willReadFrequently: true }); };
  const clamp = v => Math.min(1, Math.max(0, v)), smooth = v => { v = clamp(v); return v * v * (3 - 2 * v); };
  // ---- the camera
  const sub = (a, b) => a.map((v, i) => v - b[i]), dot = (a, b) => a.reduce((s, v, i) => s + v * b[i], 0), unit = a => a.map(v => v / Math.hypot(...a));
  const cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
  const fwd = unit(sub(VIEW.target, VIEW.eye)), right = unit(cross(fwd, [0, 1, 0])), up = cross(right, fwd), f = H / 2 / Math.tan(VIEW.fov * Math.PI / 360);
  const at = (x, y, z) => { const p = sub([x, y, z], VIEW.eye), d = dot(p, fwd); return [(W / 2 + f * dot(p, right) / d) * S, (H / 2 - f * dot(p, up) / d) * S]; };
  // ---- a line on the ground, `d` metres from the bumper; a: -1 the left end .. 0 behind the middle .. 1 the right end
  const line = (d, a, y) => { const t = a * 1.02, n = 2 / 2.7, c = Math.cos(t), s = Math.sin(t); return at(-Math.sign(s) * Math.abs(s) ** n * (.93 + d * .92), y, -1.42 - Math.abs(c) ** n * (.67 + d)); };
  const far = r => .12 + (r - 1) / 9 * .86;                  // the car's 1..10 in metres on the picture: only an order, the car sends no distance
  const small = c => { let o = c, w = W * S, h = H * S; while (w > W) { const n = canvas(w / 2, h / 2); n.imageSmoothingQuality = 'high'; n.drawImage(o.canvas, 0, 0, w / 2, h / 2); o = n; w /= 2; h /= 2; } return o; };

  function ground(t) {
    const th = THEMES[t], c = canvas(W * S, H * S), g = c.createLinearGradient(0, 0, 0, H * S);
    g.addColorStop(0, th.top); g.addColorStop(1, th.bottom);
    c.fillStyle = g; c.fillRect(0, 0, W * S, H * S);
    const spot = (x, z, rx, rz, color, blur) => {
      const [px, py] = at(x, 0, z), [ex] = at(x - rx, 0, z), [, ey] = at(x, 0, z - rz);
      c.save(); c.filter = `blur(${blur * S}px)`; c.fillStyle = color; c.beginPath(); c.ellipse(px, py, Math.abs(ex - px), Math.abs(ey - py), 0, 0, 7); c.fill(); c.restore();
    };
    c.save(); c.filter = `blur(${22 * S}px)`; c.fillStyle = th.glow; c.beginPath(); c.ellipse(W / 2 * S, 52 * S, 92 * S, 62 * S, 0, 0, 7); c.fill(); c.restore();
    for (const x of [.47, -.47]) { spot(x, -2.52, .40, .30, th.lamps, 9); spot(x * 1.1, -2.80, .52, .34, th.lamps, 13); }
    for (const d of [.36, .67, .98]) {                       // how far the sensors see: three thin lines that end in nothing
      for (let i = 0; i < 240; i++) {
        const a = -1 + i / 120, b = a + 1 / 118;
        c.globalAlpha = 1 - smooth((Math.abs(a) - .45) / .5);
        c.strokeStyle = th.lines; c.lineWidth = 1.05 * S; c.beginPath(); c.moveTo(...line(d, a, 0)); c.lineTo(...line(d, b, 0)); c.stroke();
      }
    }
    c.globalAlpha = 1;
    spot(0, -1.72, .80, .40, th.shade, 7);
    const car = canvas(W * S, H * S);
    car.drawImage(cars[t], 0, 0, W * S, H * S);
    const m = car.createLinearGradient(0, 0, 0, 34 * S);      // the front of the car fades into the page
    m.addColorStop(0, 'rgba(0,0,0,0)'); m.addColorStop(1, 'rgba(0,0,0,1)');
    car.globalCompositeOperation = 'destination-in'; car.fillStyle = m; car.fillRect(0, 0, W * S, H * S);
    c.drawImage(car.canvas, 0, 0);
    return c;
  }

  /** The curtain on side -1 (left), 1 or 0 (both), r as the car counts. */
  function curtain(base, t, side, r) {
    const th = THEMES[t], c = canvas(W * S, H * S), l = canvas(W * S, H * S), color = th.steps[r - 1], near = 1 - (r - 1) / 9, d = far(r), high = .30 + .14 * near;
    c.drawImage(base.canvas, 0, 0);
    const N = 260, alpha = a => (1 - smooth((Math.abs(a) - .62) / .36)) * (side === 0 ? 1 : smooth((a * side - .015) / .20));
    l.globalCompositeOperation = 'lighter';                   // neighbours meet without a seam
    for (let i = 0; i < N; i++) {
      const a = -1 + 2 * i / N, b = a + 2 / N, k = alpha(a + 1 / N);
      if (k <= .003) continue;
      const p = line(d, a, 0), q = line(d, b, 0), u = line(d, b, high), v = line(d, a, high), g = l.createLinearGradient(0, p[1], 0, v[1]);
      const rgb = color + '00', full = Math.round((.50 + .22 * near) * k * 255).toString(16).padStart(2, '0'), mid = Math.round((.20 + .12 * near) * k * 255).toString(16).padStart(2, '0');
      g.addColorStop(0, color + full); g.addColorStop(.38, color + mid); g.addColorStop(1, rgb);
      l.fillStyle = g; l.beginPath(); l.moveTo(...p); l.lineTo(...q); l.lineTo(...u); l.lineTo(...v); l.fill();
    }
    l.globalCompositeOperation = 'source-over';
    const foot = (width, blur, strength, white) => {          // the bright line where it stands, and its shine
      const n = canvas(W * S, H * S); n.lineCap = 'butt';
      for (let i = 0; i < N; i++) {
        const a = -1 + 2 * i / N; n.globalAlpha = alpha(a + 1 / N); n.strokeStyle = white || color; n.lineWidth = width * S;
        n.beginPath(); n.moveTo(...line(d, a, 0)); n.lineTo(...line(d, a + 2 / N + .003, 0)); n.stroke();
      }
      l.save(); l.filter = blur ? `blur(${blur * S}px)` : 'none'; l.globalAlpha = strength; l.drawImage(n.canvas, 0, 0); l.restore();
    };
    if (r === 1) foot(30, 15, th.add ? .60 : .34);            // STOP: the ground is red too
    foot(9 + 5 * near, 6, th.add ? .55 : .30); foot(3.4 + 1.4 * near, 0, 1);
    if (th.add) foot(1.1, .3, .55, '#fff');
    if (th.add) c.globalCompositeOperation = 'lighter';
    if (th.add) { c.globalAlpha = .55; c.drawImage(l.canvas, 0, 0); c.globalCompositeOperation = 'source-over'; c.globalAlpha = .75; }
    c.drawImage(l.canvas, 0, 0);
    return c;
  }

  function fault(base, t) {
    const th = THEMES[t], c = canvas(W * S, H * S), x = 200 * S, y = 157 * S;
    c.drawImage(base.canvas, 0, 0);
    c.strokeStyle = c.fillStyle = th.fault; c.lineJoin = c.lineCap = 'round'; c.lineWidth = 2.6 * S;
    c.beginPath(); c.moveTo(x, y - 15 * S); c.lineTo(x + 17 * S, y + 14 * S); c.lineTo(x - 17 * S, y + 14 * S); c.closePath(); c.stroke();
    c.beginPath(); c.moveTo(x, y - 4 * S); c.lineTo(x, y + 3.5 * S); c.stroke();
    c.beginPath(); c.arc(x, y + 9 * S, 1.7 * S, 0, 7); c.fill();
    return c;
  }

  const files = {}, places = {}, data = {}, masks = {};
  for (const t in THEMES) {
    const g = ground(t), b = small(g).getImageData(0, 0, W, H);
    data['ground_' + t] = b;
    const all = { fault: () => fault(g, t) };
    for (let r = 1; r <= 10; r++) for (const [n, side] of [['b', 0], ['l', -1], ['r', 1]]) all[n + r] = () => curtain(g, t, side, r);
    for (const n in all) {
      const p = small(all[n]()).getImageData(0, 0, W, H), m = { x: W, y: H, x1: -1, y1: -1 };
      for (let i = 0; i < W * H; i++) if (Math.max(...[0, 1, 2].map(j => Math.abs(p.data[4 * i + j] - b.data[4 * i + j]))) > 4) { const x = i % W, y = (i - x) / W; m.x = Math.min(m.x, x); m.y = Math.min(m.y, y); m.x1 = Math.max(m.x1, x); m.y1 = Math.max(m.y1, y); }
      if (n[0] === 'l') m.x1 = Math.min(m.x1, W / 2 - 1);
      if (n[0] === 'r') m.x = Math.max(m.x, W / 2);
      const o = places[n] || m;                               // one place for both themes
      places[n] = { x: Math.min(o.x, m.x), y: Math.min(o.y, m.y), x1: Math.max(o.x1, m.x1), y1: Math.max(o.y1, m.y1) };
      data[n + '_' + t] = p;
    }
  }
  places.ground = { x: 0, y: 0, x1: W - 1, y1: H - 1 };
  for (const k in data) { const r = places[k.slice(0, -2)], c = canvas(r.x1 - r.x + 1, r.y1 - r.y + 1); c.putImageData(data[k], -r.x, -r.y); files['pk_' + k] = c.canvas.toDataURL('image/png'); }
  // a sheet to look at
  const SHOW = [['ground'], ['b10'], ['b7'], ['b4'], ['b1'], ['l3', 'r8'], ['l2'], ['fault']], sheet = canvas(W * 4, H * 4);
  ['n', 'd'].forEach((t, k) => SHOW.forEach((names, i) => { const c = canvas(W, H); c.putImageData(data['ground_' + t], 0, 0); for (const n of names) { const r = places[n]; c.putImageData(data[n + '_' + t], 0, 0, r.x, r.y, r.x1 - r.x + 1, r.y1 - r.y + 1); }
    sheet.drawImage(c.canvas, i % 4 * W, (2 * k + (i >> 2)) * H); }));
  return { files, places, sheet: sheet.canvas.toDataURL('image/png') };
}

(async () => {
  const urls = {};
  for (const t in THEMES) urls[t] = 'data:image/png;base64,' + fs.readFileSync(path.join(renderDir, `radar_${t}.png`)).toString('base64');
  const browser = await chromium.launch({ executablePath: process.env.CHROME_PATH, args: ['--no-sandbox'] });
  let r;
  try {
    const page = await browser.newPage();
    await page.evaluate(async urls => { window.cars = {}; for (const t in urls) { const i = window.cars[t] = new Image(); i.src = urls[t]; await i.decode(); } }, urls);
    r = await page.evaluate(`(${inPage})({ cars: window.cars, THEMES: ${JSON.stringify(THEMES)}, VIEW: ${JSON.stringify(VIEW)} })`);
  } finally { await browser.close(); }
  const bytes = u => Buffer.from(u.split(',')[1], 'base64');
  if (check) fs.writeFileSync(check, bytes(r.sheet));
  fs.rmSync(outDir, { recursive: true, force: true });
  fs.mkdirSync(outDir, { recursive: true });
  let total = 0;
  for (const f in r.files) {
    const to = path.join(outDir, f + '.png');
    execFileSync('ffmpeg', ['-loglevel', 'error', '-y', '-f', 'png_pipe', '-i', '-', '-pix_fmt', 'rgb24', '-pred', 'mixed', '-compression_level', '9', to], { input: bytes(r.files[f]) });
    total += fs.statSync(to).size;
  }
  const names = Object.keys(r.places).sort(), row = g => names.map(n => g(r.places[n])).join(', ');
  fs.writeFileSync(path.join(__dirname, '..', 'core', 'ParkingPictures.cs'), `// Written by media/parking/make.js: where the pictures of the parking radar lie.
namespace Media.Core
{
    public static class ParkingPictures
    {
        public static readonly string[] Name = { "${names.join('", "')}" };
        public static readonly int[] X = { ${row(p => p.x)} };
        public static readonly int[] Y = { ${row(p => p.y)} };
        public static readonly int[] W = { ${row(p => p.x1 - p.x + 1)} };
        public static readonly int[] H = { ${row(p => p.y1 - p.y + 1)} };
    }
}
`);
  const px = names.map(n => (r.places[n].x1 - r.places[n].x + 1) * (r.places[n].y1 - r.places[n].y + 1));
  console.log(`${Object.keys(r.files).length} pictures, ${(total / 1024).toFixed(0)} KB; the largest curtain ${Math.max(...px.filter((v, i) => names[i][0] === 'b'))} pixels`);
})().catch(e => { console.error(String(e.message || e)); process.exit(1); });
