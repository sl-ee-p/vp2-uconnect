// The car of the health page (docs/65 D8): from the pictures of a 3D model to the page's backgrounds and the patches for what is open or needs care.
//   NODE_PATH=... CHROME_PATH=... node media/drive/health/make.js CAR_DIR OUT_DIR
// CAR_DIR: car_closed, car_door_fl, _fr, _rl, _rr, car_boot, car_bonnet .png, all with the same size and camera, seen from above, nose up, transparent ground.
// Writes OUT_DIR/dr_health*_{n,d}.png, opaque as the unit wants them, and ../core/HealthPictures.cs with the place of each patch. A patch holds only what differs from the closed car;
// two open doors on one side are a patch of their own, and so is the corner where an open rear door and the open boot meet. Stops if a patch would hide more than a few
// pixels of another one that can be there at the same time.
'use strict';
const fs = require('fs');
const path = require('path');
const { execFileSync } = require('child_process');
const { chromium } = require('playwright-core');

const [carDir, outDir] = process.argv.slice(2).map(p => p && path.resolve(p));
if (!outDir) { console.error('usage: make.js CAR_DIR OUT_DIR'); process.exit(2); }
const STATES = { closed: 'car_closed', fl: 'car_door_fl', fr: 'car_door_fr', rl: 'car_door_rl', rr: 'car_door_rr', boot: 'car_boot', bonnet: 'car_bonnet' };
// The ground is that of the other pages (../build.sh).
const THEMES = { n: { top: '#1c0408', bottom: '#3a0610', glow: 'rgba(255,30,50,.42)', blur: 20 }, d: { top: '#dfe0e5', bottom: '#cfd0d7', glow: 'rgba(20,16,30,.50)', blur: 12 } };
const PLACE = { x: 200, y: 28, length: 205 };          // the closed car: its middle, its nose, nose to tail
const GROUPS = { fl: ['fl'], rl: ['rl'], left: ['fl', 'rl'], fr: ['fr'], rr: ['rr'], right: ['fr', 'rr'], boot: ['boot'], bonnet: ['bonnet'] };
const TOGETHER = ['boot', 'bonnet', 'left', 'right'], MOST_LOST = 12;        // the order of drawing (DriveLayout.Health)
const CORNERS = { boot_left: ['left', 'rl'], boot_right: ['right', 'rr'] };   // drawn last, with the boot and this rear door open: what the side's patch and the boot's have in common

async function inPage({ urls, THEMES, PLACE, GROUPS, TOGETHER, CORNERS }) {
  const W = 400, H = 240;
  const canvas = (w, h) => { const c = document.createElement('canvas'); c.width = w; c.height = h; return c.getContext('2d', { willReadFrequently: true }); };
  const img = {};
  for (const s in urls) { img[s] = new Image(); img[s].src = urls[s]; await img[s].decode(); }
  const { width: w, height: h } = img.closed;
  for (const s in img) if (img[s].width !== w || img[s].height !== h) throw new Error(s + ' has another size than closed');
  const full = canvas(w, h);
  full.drawImage(img.closed, 0, 0);
  const a = full.getImageData(0, 0, w, h).data;
  let x0 = w, x1 = 0, y0 = h, y1 = 0;
  for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) if (a[(y * w + x) * 4 + 3] > 128) { x0 = Math.min(x0, x); x1 = Math.max(x1, x); y0 = Math.min(y0, y); y1 = Math.max(y1, y); }
  if (x1 <= x0) throw new Error('closed is empty');
  if (x0 === 0 && y0 === 0 && x1 === w - 1 && y1 === h - 1) throw new Error('the ground is not transparent');
  const k = PLACE.length / (y1 - y0 + 1);
  // Halved until it is nearly small enough: one step would leave out most pixels.
  const small = {};
  for (const s in img) {
    let c = canvas(w, h), cw = w, ch = h;
    c.drawImage(img[s], 0, 0);
    while (cw / 2 > w * k) { const n = canvas(cw / 2, ch / 2); n.imageSmoothingQuality = 'high'; n.drawImage(c.canvas, 0, 0, cw / 2, ch / 2); c = n; cw /= 2; ch /= 2; }
    small[s] = c.canvas;
  }
  const png = (d, r) => { const c = canvas(r.w, r.h); c.putImageData(d, -r.x, -r.y); return c.canvas.toDataURL('image/png'); };
  const out = { files: {}, places: {}, box: { x: PLACE.x - (x1 - x0) * k / 2, w: (x1 - x0) * k } };
  const masks = {};
  const pages = {};
  for (const t in THEMES) {
    const th = THEMES[t];
    for (const s in img) {
      const c = canvas(W, H), g = c.createLinearGradient(0, 0, 0, H);
      g.addColorStop(0, th.top); g.addColorStop(1, th.bottom);
      c.fillStyle = g; c.fillRect(0, 0, W, H);
      c.filter = `blur(${th.blur}px)`; c.fillStyle = th.glow;
      c.beginPath(); c.ellipse(PLACE.x, PLACE.y + PLACE.length / 2 + 4, 64, 100, 0, 0, 7); c.fill();
      c.filter = 'none'; c.imageSmoothingQuality = 'high';
      c.drawImage(small[s], PLACE.x - (x0 + x1 + 1) / 2 * k, PLACE.y - y0 * k, w * k, h * k);
      pages[t + s] = c.getImageData(0, 0, W, H);
    }
    // What differs from the closed car, without the noise of a renderer: a pixel counts if most around it differ too.
    for (const s in img) {
      if (s === 'closed') continue;
      const p = pages[t + s].data, q = pages[t + 'closed'].data, d = new Uint8Array(W * H), m = masks[t + s] = new Uint8Array(W * H);
      for (let i = 0; i < W * H; i++) d[i] = Math.max(Math.abs(p[4 * i] - q[4 * i]), Math.abs(p[4 * i + 1] - q[4 * i + 1]), Math.abs(p[4 * i + 2] - q[4 * i + 2])) > 20 ? 1 : 0;
      for (let y = 1; y < H - 1; y++) for (let x = 1; x < W - 1; x++) {
        let n = 0;
        for (let j = -1; j < 2; j++) for (let i = -1; i < 2; i++) n += d[(y + j) * W + x + i];
        if (n >= 5) for (let j = -1; j < 2; j++) for (let i = -1; i < 2; i++) m[(y + j) * W + x + i] = 1;
      }
      // Specks elsewhere (a reflection of the open door on the roof) are not worth a patch of the whole car: only pieces of a size count.
      const piece = new Int32Array(W * H), size = [0];
      for (let i = 0; i < W * H; i++) {
        if (!m[i] || piece[i]) continue;
        const n = size.length, todo = [i];
        piece[i] = n; size.push(0);
        while (todo.length) { const j = todo.pop(); size[n]++; for (const l of [j - 1, j + 1, j - W, j + W]) if (m[l] && !piece[l]) { piece[l] = n; todo.push(l); } }
      }
      const least = Math.max(...size) / 5;
      for (let i = 0; i < W * H; i++) if (m[i] && size[piece[i]] < least) m[i] = 0;
    }
  }
  for (const g in GROUPS) {                              // one place for both themes
    const r = { x: W, y: H, x1: -1, y1: -1 };
    for (const t in THEMES) for (const s of GROUPS[g]) masks[t + s].forEach((v, i) => { if (v) { const x = i % W, y = (i - x) / W; r.x = Math.min(r.x, x); r.y = Math.min(r.y, y); r.x1 = Math.max(r.x1, x); r.y1 = Math.max(r.y1, y); } });
    if (r.x1 < 0) throw new Error(GROUPS[g].join(' and ') + ': no difference from the closed car');
    out.places[g] = { x: r.x, y: r.y, w: r.x1 - r.x + 1, h: r.y1 - r.y + 1 };
  }
  const common = (p, q) => { const x = Math.max(p.x, q.x), y = Math.max(p.y, q.y); return { x, y, w: Math.min(p.x + p.w, q.x + q.w) - x, h: Math.min(p.y + p.h, q.y + q.h) - y }; };
  for (const c in CORNERS) {
    const r = out.places[c] = common(out.places.boot, out.places[CORNERS[c][0]]);
    if (r.w <= 0 || r.h <= 0) throw new Error(c + ': the boot and the door do not meet, this picture is not needed');
  }
  // Drawn in the order of TOGETHER: what a later patch covers of an earlier one. Between the boot and a side the corner puts it right, but only with the rear door open:
  // the front door alone must not touch the boot.
  out.lost = {};
  const pairs = [].concat(...TOGETHER.map((a, i) => TOGETHER.slice(i + 1).map(b => [a, b]))).filter(([a, b]) => !('boot_' + b in CORNERS && a === 'boot'));
  for (const [a, b] of [...pairs, ['boot', 'fl'], ['boot', 'fr']]) {
    const r = common(out.places[a], out.places[b]), has = (g, j) => Object.keys(THEMES).some(t => GROUPS[g].some(s => masks[t + s][j]));
    let n = 0;
    for (let y = r.y; y < r.y + r.h; y++) for (let x = r.x; x < r.x + r.w; x++) if (has(a, y * W + x) && !has(b, y * W + x)) n++;
    if (n) out.lost[a + ' under ' + b] = n;
  }
  for (const t in THEMES) {
    out.files['dr_health_' + t] = png(pages[t + 'closed'], { x: 0, y: 0, w: W, h: H });
    for (const g in out.places) {
      const c = new ImageData(new Uint8ClampedArray(pages[t + 'closed'].data), W, H);
      for (const s of GROUPS[g] || [CORNERS[g][1], 'boot']) { const p = pages[t + s].data, m = masks[t + s]; for (let i = 0; i < W * H; i++) if (m[i]) for (let j = 0; j < 3; j++) c.data[4 * i + j] = p[4 * i + j]; }
      out.files[`dr_health_${g}_${t}`] = png(c, out.places[g]);
    }
  }
  return out;
}

(async () => {
  const urls = {};
  for (const s in STATES) urls[s] = 'data:image/png;base64,' + fs.readFileSync(path.join(carDir, STATES[s] + '.png')).toString('base64');
  const browser = await chromium.launch({ executablePath: process.env.CHROME_PATH, args: ['--no-sandbox'] });
  let r;
  try { r = await (await browser.newPage()).evaluate(inPage, { urls, THEMES, PLACE, GROUPS, TOGETHER, CORNERS }); } finally { await browser.close(); }
  const p = r.places, names = Object.keys(p);
  console.log(`car ${r.box.w.toFixed(0)} px wide; ` + names.map(n => `${n} ${p[n].x},${p[n].y} ${p[n].w}x${p[n].h}`).join('; '));
  for (const l in r.lost) {
    console.log(`${l}: ${r.lost[l]} pixels covered`);
    if (r.lost[l] > MOST_LOST) { console.error('too many: the patches need another shape'); process.exitCode = 1; }
  }
  if (process.exitCode) return;
  fs.mkdirSync(outDir, { recursive: true });
  for (const f in r.files)
    execFileSync('ffmpeg', ['-loglevel', 'error', '-y', '-f', 'png_pipe', '-i', '-', '-pix_fmt', 'rgb24', path.join(outDir, f + '.png')], { input: Buffer.from(r.files[f].split(',')[1], 'base64') });
  const row = k => names.map(n => p[n][k]).join(', ');
  fs.writeFileSync(path.join(__dirname, '..', 'core', 'HealthPictures.cs'), `// Written by media/drive/health/make.js: where the patches of the car lie on the health page.
namespace Drive.Core
{
    public static class HealthPictures
    {
        public static readonly string[] Name = { "${names.join('", "')}" };
        public static readonly int[] X = { ${row('x')} };
        public static readonly int[] Y = { ${row('y')} };
        public static readonly int[] W = { ${row('w')} };
        public static readonly int[] H = { ${row('h')} };
    }
}
`);
})().catch(e => { console.error(String(e.message || e)); process.exit(1); });
