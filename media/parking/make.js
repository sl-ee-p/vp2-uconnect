// Cofano Rear Parking Radar assets (docs/71 Track 1 Stage 1A):
//   NODE_PATH=/tmp/pw/node_modules CHROME_PATH=... node media/parking/make.js CAR_PNG OUT_DIR
//
// Takes the transparent Blender render of the Giulietta rear (media/drive/studio/car.py --view radar --state reverse)
// and writes opaque 8-bit RGB PNGs to OUT_DIR:
//   pk_car_{n,d}.png      184x114 at (108, 0)    - 3D Giulietta rear emerging from the top edge
//   pk_l{0..4}_{n,d}.png  108x90  at (92, 114)   - Left-rear graduated proximity arcs (0=clear .. 4=STOP)
//   pk_r{0..4}_{n,d}.png  108x90  at (200, 114)  - Right-rear graduated proximity arcs (0=clear .. 4=STOP)
//   pk_fault_{n,d}.png    108x76  at (146, 120)  - Rear-bumper amber warning badge for NSPFailSts != 0
//
// Every image is composited onto the exact 8-band Cofano vertical gradient that ParkingLayout draws with Draw.Rect,
// so patches join seamlessly with zero alpha and minimal CAFE cache footprint (~40.4k px per frame, never evicting DNA films).
'use strict';
const fs = require('fs');
const path = require('path');
const { execFileSync } = require('child_process');
const { chromium } = require('playwright-core');

const [carPng, outDir] = process.argv.slice(2).map(p => p && path.resolve(p));
if (!outDir) { console.error('usage: make.js CAR_PNG OUT_DIR'); process.exit(2); }

// Exact 8 horizontal 30-px gradient bands (must match media/core/ParkingRadar.cs BandColors, tested in test_drive_app.py).
const BANDS = {
  n: ['#1c0408', '#200409', '#24050a', '#29050b', '#2d050d', '#31050e', '#36060f', '#3a0610'],
  d: ['#dfe0e5', '#dddde3', '#dadbdf', '#d8d9df', '#d6d7dd', '#d4d5db', '#d1d2d9', '#cfd0d7'],
};

const RECT = {
  car:   { x: 108, y: 0,   w: 184, h: 114 },
  left:  { x: 92,  y: 114, w: 108, h: 90  },
  right: { x: 200, y: 114, w: 108, h: 90  },
  fault: { x: 146, y: 120, w: 108, h: 76  },
};

const PAL = {
  n: {
    glow: 'rgba(255,30,50,.36)',
    revGlow: 'rgba(255,248,230,.20)',
    standbyFill: 'rgba(92,38,48,.52)',
    standbyStroke: 'rgba(138,68,78,.50)',
    bands: [
      null,
      { fill: '#28d8a4', hi: '#8effdf', glow: 'rgba(40,216,164,.55)', stroke: '#106c52' },
      { fill: '#ffb830', hi: '#ffe39a', glow: 'rgba(255,184,48,.55)', stroke: '#8c5a00' },
      { fill: '#ff5d2e', hi: '#ffb394', glow: 'rgba(255,93,46,.62)',  stroke: '#8a2308' },
      { fill: '#ff2438', hi: '#ff9aa4', glow: 'rgba(255,36,56,.78)',  stroke: '#7a0514' },
    ],
    faultBg: '#ffb830',
    faultHi: '#ffe59c',
    faultInk: '#1c0408',
    faultGlow: 'rgba(255,184,48,.48)',
  },
  d: {
    glow: 'rgba(22,18,32,.36)',
    revGlow: 'rgba(255,255,255,.28)',
    standbyFill: 'rgba(154,158,170,.42)',
    standbyStroke: 'rgba(122,126,140,.55)',
    bands: [
      null,
      { fill: '#0b8c6a', hi: '#45c7a2', glow: 'rgba(11,140,106,.24)', stroke: '#075c45' },
      { fill: '#d67d00', hi: '#ffbe55', glow: 'rgba(214,125,0,.26)',  stroke: '#8c5100' },
      { fill: '#df3c16', hi: '#ff8a6b', glow: 'rgba(223,60,22,.28)',  stroke: '#942107' },
      { fill: '#c8102e', hi: '#ff667a', glow: 'rgba(200,16,46,.36)',  stroke: '#7a0619' },
    ],
    faultBg: '#d67d00',
    faultHi: '#ffbd52',
    faultInk: '#ffffff',
    faultGlow: 'rgba(180,100,0,.22)',
  },
};

async function inPage({ carUrl, BANDS, RECT, PAL }) {
  const W = 400, H = 240;
  const makeCanvas = (w, h) => {
    const c = document.createElement('canvas');
    c.width = w; c.height = h;
    return c.getContext('2d', { willReadFrequently: true });
  };
  const drawBands = (ctx, theme) => {
    const cols = BANDS[theme];
    for (let i = 0; i < 8; i++) {
      ctx.fillStyle = cols[i];
      ctx.fillRect(0, i * 30, W, 30);
    }
  };
  const cropPng = (srcCtx, r) => {
    const c = makeCanvas(r.w, r.h);
    c.drawImage(srcCtx.canvas, r.x, r.y, r.w, r.h, 0, 0, r.w, r.h);
    return c.canvas.toDataURL('image/png');
  };

  // Load and crop transparent car render to its opaque bounds
  const carImg = new Image();
  carImg.src = carUrl;
  await carImg.decode();
  const cw = carImg.width, ch = carImg.height;
  const raw = makeCanvas(cw, ch);
  raw.drawImage(carImg, 0, 0);
  const px = raw.getImageData(0, 0, cw, ch).data;
  // Measure opaque bounds on the rear body (below mirrors) so the Giulietta's rear haunches span targetW cleanly.
  let x0 = cw, x1 = 0, y0 = ch, y1 = 0;
  for (let y = Math.floor(ch * 0.35); y < ch; y++) {
    for (let x = 0; x < cw; x++) {
      if (px[(y * cw + x) * 4 + 3] > 24) {
        if (x < x0) x0 = x;
        if (x > x1) x1 = x;
        if (y < y0) y0 = y;
        if (y > y1) y1 = y;
      }
    }
  }
  if (x1 <= x0) throw new Error('car render is empty');

  // Progressive halving for crisp Lanczos-like downscale
  const targetW = 136;
  const k = targetW / (x1 - x0 + 1);
  let small = raw, sw = cw, sh = ch;
  while (sw / 2 > cw * k * 1.1) {
    const n = makeCanvas(Math.round(sw / 2), Math.round(sh / 2));
    n.imageSmoothingQuality = 'high';
    n.drawImage(small.canvas, 0, 0, n.canvas.width, n.canvas.height);
    small = n; sw = n.canvas.width; sh = n.canvas.height;
  }

  // Concentric rear radar arc helper (4 rings: idx 0 = outermost/far .. idx 3 = innermost/stop)
  const CX = 200, CY = 58;
  const ARCS = [
    { r: 132, w: 12.5, a0: 4.3, a1: 39.5 }, // 0: far (outermost)
    { r: 113, w: 11.5, a0: 4.7, a1: 37.5 }, // 1: medium
    { r: 94,  w: 10.5, a0: 5.2, a1: 35.5 }, // 2: close
    { r: 76,  w: 9.5,  a0: 5.8, a1: 33.5 }, // 3: stop (innermost)
  ];

  const drawArc = (ctx, side, arc, style, lit) => {
    // side: -1 = left (angles > 90 deg), +1 = right (angles < 90 deg) in canvas coords (down = +pi/2)
    const rad = d => d * Math.PI / 180;
    const start = side > 0 ? (Math.PI / 2 - rad(arc.a1)) : (Math.PI / 2 + rad(arc.a0));
    const end   = side > 0 ? (Math.PI / 2 - rad(arc.a0)) : (Math.PI / 2 + rad(arc.a1));

    ctx.save();
    ctx.lineCap = 'round';
    if (lit) {
      // Soft outer glow
      ctx.save();
      ctx.shadowColor = style.glow;
      ctx.shadowBlur = 9;
      ctx.strokeStyle = style.fill;
      ctx.lineWidth = arc.w;
      ctx.beginPath();
      ctx.arc(CX, CY, arc.r, start, end);
      ctx.stroke();
      ctx.restore();

      // Crisp dark outline for sunlight readability
      ctx.strokeStyle = style.stroke;
      ctx.lineWidth = arc.w + 1.4;
      ctx.beginPath();
      ctx.arc(CX, CY, arc.r, start, end);
      ctx.stroke();

      // Main vibrant band
      ctx.strokeStyle = style.fill;
      ctx.lineWidth = arc.w - 0.6;
      ctx.beginPath();
      ctx.arc(CX, CY, arc.r, start, end);
      ctx.stroke();

      // Subtle glossy top highlight inside the arc
      ctx.strokeStyle = style.hi;
      ctx.globalAlpha = 0.42;
      ctx.lineWidth = Math.max(2, arc.w * 0.28);
      ctx.beginPath();
      ctx.arc(CX, CY, arc.r - arc.w * 0.16, start + 0.03, end - 0.03);
      ctx.stroke();
    } else {
      // Standby subtle track
      ctx.strokeStyle = style.standbyStroke;
      ctx.lineWidth = arc.w;
      ctx.beginPath();
      ctx.arc(CX, CY, arc.r, start, end);
      ctx.stroke();

      ctx.strokeStyle = style.standbyFill;
      ctx.lineWidth = arc.w - 2.2;
      ctx.beginPath();
      ctx.arc(CX, CY, arc.r, start, end);
      ctx.stroke();
    }
    ctx.restore();
  };

  const out = {};
  for (const t of ['n', 'd']) {
    const pal = PAL[t];

    // 1. Car rear patch (184x114 at 108,0)
    const carCtx = makeCanvas(W, H);
    drawBands(carCtx, t);
    carCtx.save();
    carCtx.beginPath();
    carCtx.rect(RECT.car.x, RECT.car.y, RECT.car.w, RECT.car.h);
    carCtx.clip();

    // Soft studio glow/shadow constrained inside the car patch so edges blend to 0 at patch border
    carCtx.save();
    carCtx.filter = t === 'n' ? 'blur(12px)' : 'blur(9px)';
    carCtx.fillStyle = pal.glow;
    carCtx.beginPath();
    carCtx.ellipse(200, 62, 66, 40, 0, 0, Math.PI * 2);
    carCtx.fill();
    // Subtle reverse-light spill below bumper
    carCtx.fillStyle = pal.revGlow;
    carCtx.beginPath();
    carCtx.ellipse(200, 102, 46, 8, 0, 0, Math.PI * 2);
    carCtx.fill();
    carCtx.restore();

    // Align car bottom (rear bumper) at y = 109, centered at x = 200
    const drawW = cw * k, drawH = ch * k;
    const dx = 200 - (x0 + x1 + 1) / 2 * k;
    const dy = 109 - (y1 + 1) * k;
    carCtx.imageSmoothingQuality = 'high';
    carCtx.drawImage(small.canvas, dx, dy, drawW, drawH);
    carCtx.restore();
    out[`pk_car_${t}`] = cropPng(carCtx, RECT.car);

    // 2. Left & Right proximity sectors (levels 0..4)
    for (const [sideKey, sideSign, box] of [['l', -1, RECT.left], ['r', 1, RECT.right]]) {
      for (let level = 0; level <= 4; level++) {
        const ctx = makeCanvas(W, H);
        drawBands(ctx, t);
        ctx.save();
        ctx.beginPath();
        ctx.rect(box.x, box.y, box.w, box.h);
        ctx.clip();
        // level 0: all standby; level 1: arc 0 lit; level 2: arcs 0..1 lit; level 3: arcs 0..2 lit; level 4: arcs 0..3 lit
        for (let i = 0; i < 4; i++) {
          const lit = i < level;
          const style = lit ? pal.bands[level] : pal;
          drawArc(ctx, sideSign, ARCS[i], style, lit);
        }
        ctx.restore();
        out[`pk_${sideKey}${level}_${t}`] = cropPng(ctx, box);
      }
    }

    // 3. Sensor fault icon at rear bumper (108x76 at 146,120)
    const fCtx = makeCanvas(W, H);
    drawBands(fCtx, t);
    fCtx.save();
    fCtx.beginPath();
    fCtx.rect(RECT.fault.x, RECT.fault.y, RECT.fault.w, RECT.fault.h);
    fCtx.clip();

    const fx = 200, fy = 158;
    // Rounded warning triangle
    fCtx.save();
    fCtx.shadowColor = pal.faultGlow;
    fCtx.shadowBlur = 10;
    fCtx.fillStyle = pal.faultBg;
    fCtx.strokeStyle = pal.faultBg;
    fCtx.lineJoin = 'round';
    fCtx.lineWidth = 7;
    fCtx.beginPath();
    fCtx.moveTo(fx, fy - 24);
    fCtx.lineTo(fx + 27, fy + 22);
    fCtx.lineTo(fx - 27, fy + 22);
    fCtx.closePath();
    fCtx.stroke();
    fCtx.fill();
    fCtx.restore();

    // Inner highlight border
    fCtx.strokeStyle = pal.faultHi;
    fCtx.globalAlpha = 0.55;
    fCtx.lineWidth = 1.5;
    fCtx.lineJoin = 'round';
    fCtx.beginPath();
    fCtx.moveTo(fx, fy - 20);
    fCtx.lineTo(fx + 23, fy + 19);
    fCtx.lineTo(fx - 23, fy + 19);
    fCtx.closePath();
    fCtx.stroke();
    fCtx.globalAlpha = 1;

    // Crisp exclamation mark
    fCtx.fillStyle = pal.faultInk;
    fCtx.beginPath();
    fCtx.roundRect(fx - 3, fy - 11, 6, 18, 3);
    fCtx.fill();
    fCtx.beginPath();
    fCtx.arc(fx, fy + 14, 3.3, 0, Math.PI * 2);
    fCtx.fill();
    fCtx.restore();
    out[`pk_fault_${t}`] = cropPng(fCtx, RECT.fault);
  }
  return out;
}

(async () => {
  const carUrl = 'data:image/png;base64,' + fs.readFileSync(carPng).toString('base64');
  const browser = await chromium.launch({ executablePath: process.env.CHROME_PATH, args: ['--no-sandbox'] });
  let files;
  try {
    const page = await browser.newPage({ deviceScaleFactor: 1 });
    files = await page.evaluate(inPage, { carUrl, BANDS, RECT, PAL });
  } finally {
    await browser.close();
  }
  fs.mkdirSync(outDir, { recursive: true });
  let totalBytes = 0;
  for (const name of Object.keys(files).sort()) {
    const dst = path.join(outDir, name + '.png');
    execFileSync('ffmpeg', ['-loglevel', 'error', '-y', '-f', 'png_pipe', '-i', '-', '-pix_fmt', 'rgb24', dst],
      { input: Buffer.from(files[name].split(',')[1], 'base64') });
    totalBytes += fs.statSync(dst).size;
  }
  console.log(`wrote ${Object.keys(files).length} parking radar images to ${outDir} (${(totalBytes / 1024).toFixed(1)} KB total)`);
})().catch(e => { console.error(String(e.message || e)); process.exit(1); });
