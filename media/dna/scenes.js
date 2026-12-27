// The three DNA pop-ups as pictures of time (docs/70): what the driver sees in each mode. Runs in Chromium (render.js), never on the unit: the unit gets
// ready-made frames, because it paints at most ten pictures a second and draws only rectangles, lines, text and opaque images.
//   dynamic   the rev counter: the needle is thrown into the red, shivers there and comes back
//   natural   a winding road at blue hour: its edges light up ahead of two tail lights that follow it over the hills
//   weather   a snowed-up windscreen: one stroke of the wiper lays the road, and the name, free
// Every scene is draw(c, t): t in seconds, in the unit's 400 x 240 coordinates. No state, no random numbers but seeded ones: the same t is the same picture.
'use strict';
const W = 400, H = 240, TAU = Math.PI * 2;
const clamp = (x, a = 0, b = 1) => Math.min(b, Math.max(a, x));
const lerp = (a, b, k) => a + (b - a) * k;
const part = (t, from, to) => clamp((t - from) / (to - from));
const smooth = k => k * k * (3 - 2 * k);
const out = (k, p = 3) => 1 - Math.pow(1 - k, p);
const rgba = (r, g, b, a) => `rgba(${r | 0},${g | 0},${b | 0},${a})`;

function dice(seed) {
  return () => {
    seed = (seed + 0x6D2B79F5) | 0;
    let t = Math.imul(seed ^ (seed >>> 15), 1 | seed);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

function gradient(c, x0, y0, x1, y1, stops) {
  const g = c.createLinearGradient(x0, y0, x1, y1);
  for (const [k, col] of stops) g.addColorStop(k, col);
  return g;
}
function glow(c, x, y, r, stops) {
  const g = c.createRadialGradient(x, y, 0, x, y, r);
  for (const [k, col] of stops) g.addColorStop(k, col);
  c.fillStyle = g;
  c.fillRect(x - r, y - r, 2 * r, 2 * r);
}
const blur = (c, px) => { c.filter = px > 0 ? `blur(${px * c.canvas.width / W}px)` : 'none'; };

/** The name of the mode, centred on x. */
function word(c, text, o) {
  c.save();
  c.font = `${o.style || 'normal'} ${o.weight || 700} ${o.px}px ${o.family || 'Exo'}`;
  c.letterSpacing = `${o.track || 0}px`;
  c.textAlign = 'center';
  c.textBaseline = 'alphabetic';
  const x = o.x + (o.track || 0) / 2;
  c.globalAlpha = o.alpha === undefined ? 1 : o.alpha;
  if (o.glow) { c.shadowColor = o.glow; c.shadowBlur = (o.glowPx || 10) * c.canvas.width / W; c.fillStyle = o.color; c.fillText(text, x, o.y); c.shadowBlur = 0; }
  c.fillStyle = o.color;
  c.fillText(text, x, o.y);
  c.restore();
}

// ---------------------------------------------------------------------------------------------------------------- dynamic
const DIAL = { x: 200, y: 182, r: 164, max: 6, red: 4.6 };
const angle = v => Math.PI + Math.PI * v / DIAL.max;

function revs(t) {
  if (t < 0.02) return 0;
  if (t < 0.34) { const k = part(t, 0.02, 0.34); return 5.72 * Math.pow(k, 1.6); }
  if (t < 0.80) { const k = t - 0.34; return 5.5 + 0.24 * Math.cos(TAU * 7.3 * k) * Math.exp(-3.2 * k); }
  const k = part(t, 0.80, 1.30);
  return lerp(5.5, 2.5, smooth(k)) + 0.10 * Math.sin(TAU * k) * (1 - k);
}

/** `picture`: the moment the frame ends, so that everything in it is shaken the same way. */
function dynamic(c, t, still, picture) {
  const v = revs(t), a = angle(v), heat = t < 0.28 ? 0.18 * part(t, 0.05, 0.28) : t < 0.36 ? lerp(0.18, 1, part(t, 0.28, 0.36)) : lerp(1, 0.42, smooth(part(t, 0.5, 1.3)));
  const { x, y, r } = DIAL;
  const hit = part(t, 0.32, 0.40) * (1 - part(t, 0.40, 0.78));           // the blow when the needle meets the red
  c.fillStyle = '#060103';
  c.fillRect(0, 0, W, H);
  c.save();
  const blow = part(picture, 0.32, 0.40) * (1 - part(picture, 0.40, 0.75));
  c.translate(Math.round(4.4 * blow * Math.sin(picture * 47)), Math.round(-3.4 * blow * Math.cos(picture * 31)));

  // the bonnet with its two creases, as behind the other screens
  c.fillStyle = gradient(c, 0, 0, 0, 135, [[0, rgba(42 + 60 * heat, 5 + 4 * heat, 11 + 8 * heat, 1)], [1, rgba(92, 12, 26, 1)]]);
  c.beginPath(); c.moveTo(64, 0); c.lineTo(336, 0); c.lineTo(262, 135); c.lineTo(138, 135); c.fill();
  c.lineWidth = 1.6; c.strokeStyle = rgba(255, 75, 85, 0.55 + 0.45 * heat);
  c.beginPath(); c.moveTo(60, -8); c.lineTo(138, 135); c.moveTo(340, -8); c.lineTo(262, 135); c.stroke();
  c.globalCompositeOperation = 'lighter';
  glow(c, x, y, 300, [[0, rgba(150, 10, 26, 0.10 + 0.55 * heat)], [0.55, rgba(120, 6, 20, 0.08 + 0.42 * heat)], [1, 'rgba(0,0,0,0)']]);
  c.globalCompositeOperation = 'source-over';

  // the instrument: chrome ring, black face
  c.save(); blur(c, 6); c.fillStyle = 'rgba(0,0,0,0.85)'; c.beginPath(); c.arc(x, y + 3, r + 4, 0, TAU); c.fill(); c.restore();
  const chrome = c.createConicGradient(Math.PI, x, y);
  [[0, '#5c5a60'], [0.07, '#c9c8cf'], [0.13, '#ffffff'], [0.19, '#8b8990'], [0.27, '#3a383d'], [0.34, '#b7b5bd'], [0.39, '#f6f5fa'], [0.45, '#77757c'], [0.5, '#4a484d'], [1, '#5c5a60']].forEach(s => chrome.addColorStop(s[0], s[1]));
  c.fillStyle = chrome; c.beginPath(); c.arc(x, y, r, 0, TAU); c.fill();
  c.fillStyle = '#0a0607'; c.beginPath(); c.arc(x, y, r - 5.5, 0, TAU); c.fill();
  const face = c.createRadialGradient(x, y - 30, 10, x, y, r - 7);
  face.addColorStop(0, rgba(30 + 46 * heat, 12 + 2 * heat, 16 + 6 * heat, 1)); face.addColorStop(0.72, rgba(16 + 26 * heat, 7, 10, 1)); face.addColorStop(1, '#050203');
  c.fillStyle = face; c.beginPath(); c.arc(x, y, r - 7, 0, TAU); c.fill();
  // light from above on the glass
  c.save(); c.beginPath(); c.arc(x, y, r - 7, 0, TAU); c.clip();
  c.fillStyle = gradient(c, 0, y - r, 0, y - r + 70, [[0, 'rgba(255,255,255,0.10)'], [1, 'rgba(255,255,255,0)']]);
  c.beginPath(); c.ellipse(x, y - r + 18, r * 0.78, 52, 0, 0, TAU); c.fill(); c.restore();

  // red zone
  const rr = r - 17;
  c.lineWidth = 9; c.strokeStyle = rgba(170 + 85 * heat, 16 + 40 * heat, 34 + 40 * heat, 1);
  c.beginPath(); c.arc(x, y, rr, angle(DIAL.red), angle(DIAL.max)); c.stroke();
  if (heat > 0.2) {
    c.save(); c.globalCompositeOperation = 'lighter'; blur(c, 5); c.strokeStyle = rgba(255, 40, 60, 0.95 * heat); c.lineWidth = 13;
    c.beginPath(); c.arc(x, y, rr, angle(DIAL.red), angle(DIAL.max)); c.stroke(); c.restore();
  }
  // scale
  for (let i = 0; i <= DIAL.max * 5; i++) {
    const s = i / 5, big = i % 5 === 0, w = angle(s), o = r - 12, n = o - (big ? 15 : 8);
    c.strokeStyle = s >= DIAL.red - 0.01 ? '#fff' : rgba(236, 232, 234, big ? 1 : 0.75);
    c.lineWidth = big ? 3 : 1.4;
    c.beginPath(); c.moveTo(x + Math.cos(w) * o, y + Math.sin(w) * o); c.lineTo(x + Math.cos(w) * n, y + Math.sin(w) * n); c.stroke();
  }
  c.textAlign = 'center'; c.textBaseline = 'middle';
  for (let i = 0; i <= DIAL.max; i++) {
    const w = angle(i), near = Math.exp(-Math.pow((v - i) * 1.6, 2));
    c.font = 'italic 700 25px Exo';
    c.fillStyle = i >= 5 ? rgba(255, 92 + 90 * near, 100 + 90 * near, 1) : rgba(232, 228, 230, 0.86 + 0.14 * near);
    c.fillText(String(i), x + Math.cos(w) * (r - 43), y + Math.sin(w) * (r - 43) - (i === 0 || i === DIAL.max ? 6 : 0));
  }
  c.fillStyle = 'rgba(232,228,230,0.72)'; c.font = 'italic 500 14px Exo'; c.fillText('giri', x, y - 72);
  c.font = 'italic 500 10px Exo'; c.fillText('x 1000', x, y - 58);

  // what the needle leaves behind
  const tail = 0.16 + 2.4 * clamp((v - revs(t - 0.07)) / 2) + 0.9 * heat;
  const from = angle(Math.max(0, v - tail));
  if (a > from + 0.002) {
    c.save(); c.globalCompositeOperation = 'lighter';
    const g = c.createConicGradient(from, x, y), span = (a - from) / TAU;
    g.addColorStop(0, 'rgba(255,30,50,0)'); g.addColorStop(span * 0.7, rgba(255, 30, 50, 0.20)); g.addColorStop(span, rgba(255, 70, 70, 0.55)); g.addColorStop(Math.min(1, span + 0.0005), 'rgba(255,30,50,0)');
    c.fillStyle = g; c.beginPath(); c.moveTo(x, y); c.arc(x, y, r - 22, from, a); c.fill(); c.restore();
  }
  // needle
  const needle = (len, w0, w1) => {
    const ux = Math.cos(a), uy = Math.sin(a);
    c.beginPath(); c.moveTo(x - uy * w0, y + ux * w0); c.lineTo(x + ux * len - uy * w1, y + uy * len + ux * w1);
    c.lineTo(x + ux * len + uy * w1, y + uy * len - ux * w1); c.lineTo(x + uy * w0, y - ux * w0); c.fill();
  };
  c.save(); c.globalCompositeOperation = 'lighter'; blur(c, 4.5); c.fillStyle = rgba(255, 40, 50, 0.95); needle(r - 20, 5, 3); c.restore();
  c.fillStyle = '#ff3a40'; needle(r - 19, 4.6, 1.5);
  c.fillStyle = '#ffd9d2'; needle(r - 21, 1.5, 0.6);

  // sparks off the red zone
  if (hit > 0) {
    const rnd = dice(7);
    c.save(); c.globalCompositeOperation = 'lighter'; c.lineCap = 'round';
    for (let i = 0; i < 46; i++) {
      const w = angle(lerp(4.4, 6.05, rnd())), sp = 60 + 190 * rnd(), k = (t - 0.33) * sp, d0 = r - 16 + k, len = 6 + 26 * rnd() * hit;
      c.strokeStyle = rgba(255, 110 + 120 * rnd(), 70 + 60 * rnd(), hit * (0.35 + 0.6 * rnd())); c.lineWidth = 0.7 + 1.1 * rnd();
      c.beginPath(); c.moveTo(x + Math.cos(w) * d0, y + Math.sin(w) * d0); c.lineTo(x + Math.cos(w) * (d0 + len), y + Math.sin(w) * (d0 + len)); c.stroke();
    }
    glow(c, x + Math.cos(angle(5.6)) * rr, y + Math.sin(angle(5.6)) * rr, 150, [[0, rgba(255, 120, 90, 0.75 * hit)], [0.3, rgba(255, 30, 50, 0.38 * hit)], [1, 'rgba(0,0,0,0)']]);
    c.restore();
  }

  // the binnacle's edge hides the lower half
  c.fillStyle = gradient(c, 0, 184, 0, 240, [[0, '#12060a'], [0.25, '#0a0205'], [1, '#050102']]);
  c.beginPath(); c.moveTo(-10, 250); c.lineTo(-10, 196); c.quadraticCurveTo(200, 180, 410, 196); c.lineTo(410, 250); c.fill();
  c.strokeStyle = gradient(c, 0, 0, 400, 0, [[0, 'rgba(255,75,85,0)'], [0.5, rgba(255, 75, 85, 0.35 + 0.6 * heat)], [1, 'rgba(255,75,85,0)']]); c.lineWidth = 1.4;
  c.beginPath(); c.moveTo(-10, 196); c.quadraticCurveTo(200, 180, 410, 196); c.stroke();
  // hub
  c.fillStyle = '#000'; c.beginPath(); c.arc(x, y, 15, 0, TAU); c.fill();
  c.lineWidth = 1.8; c.strokeStyle = gradient(c, x, y - 14, x, y + 14, [[0, '#f2f1f5'], [0.5, '#6d6b71'], [1, '#b8b6bd']]); c.beginPath(); c.arc(x, y, 14, 0, TAU); c.stroke();
  c.fillStyle = gradient(c, x, y - 12, x, y + 12, [[0, '#3c3a3f'], [1, '#0a090b']]); c.beginPath(); c.arc(x, y, 12.2, 0, TAU); c.fill();

  // the name comes in at speed
  const k = part(t, 0.30, 0.52), slide = lerp(-300, 0, out(k, 3)) + 9 * Math.sin(Math.PI * part(t, 0.50, 0.72)) * (1 - part(t, 0.5, 0.72));
  if (k > 0) {
    if (k < 1) for (let i = 0; i < 9; i++) { const yy = 206 + i * 3; c.fillStyle = gradient(c, 200 + slide - 260, 0, 200 + slide - 40, 0, [[0, 'rgba(255,60,70,0)'], [1, rgba(255, 60, 70, 0.32 * (1 - k))]]); c.fillRect(200 + slide - 260, yy, 220, 1.4); }
    word(c, 'DYNAMIC', { x: 200 + slide, y: 229, px: 32, weight: 800, style: 'italic', track: 3.5, color: '#ffffff', glow: rgba(255, 40, 60, 0.5 + 0.5 * heat), glowPx: 9 });
  }
  c.restore();
}

// ---------------------------------------------------------------------------------------------------------------- natural
const ROAD = [[128, 262, 170], [212, 204, 96], [286, 172, 56], [236, 148, 34], [146, 134, 22], [122, 120, 14.5], [196, 110, 9], [246, 102, 5.6], [226, 94, 3.4], [205, 88, 1.8]];

/** The road's middle and width at k 0 (here) .. 1 (the pass), through all points of ROAD. */
function road(k) {
  const n = ROAD.length - 1, s = clamp(k) * n, i = Math.min(n - 1, Math.floor(s)), u = s - i;
  const p = [ROAD[Math.max(0, i - 1)], ROAD[i], ROAD[i + 1], ROAD[Math.min(n, i + 2)]];
  return [0, 1, 2].map(d => 0.5 * (2 * p[1][d] + (p[2][d] - p[0][d]) * u + (2 * p[0][d] - 5 * p[1][d] + 4 * p[2][d] - p[3][d]) * u * u + (3 * p[1][d] - p[0][d] - 3 * p[2][d] + p[3][d]) * u * u * u));
}

function ridge(c, seed, base, high, color, from = -10) {
  const rnd = dice(seed), a = [rnd() * TAU, rnd() * TAU, rnd() * TAU];
  c.fillStyle = color; c.beginPath(); c.moveTo(from, H + 10);
  for (let x = from; x <= W + 10; x += 4) c.lineTo(x, base - high * (0.55 * Math.sin(x / 61 + a[0]) + 0.3 * Math.sin(x / 27 + a[1]) + 0.12 * Math.sin(x / 11 + a[2])));
  c.lineTo(W + 10, H + 10); c.fill();
}

function natural(c, t) {
  const go = Math.pow(smooth(part(t, -0.12, 1.36)), 1.25), dawn = smooth(part(t, 0.1, 1.4));
  c.fillStyle = gradient(c, 0, 0, 0, 104, [[0, rgba(5, 14, 34, 1)], [0.55, rgba(lerp(10, 20, dawn), lerp(38, 62, dawn), lerp(84, 122, dawn), 1)], [1, rgba(lerp(38, 122, dawn), lerp(88, 160, dawn), lerp(144, 204, dawn), 1)]]);
  c.fillRect(0, 0, W, H);
  const rnd = dice(21);
  for (let i = 0; i < 60; i++) { const y = 62 * rnd() * rnd() + 3; c.fillStyle = rgba(220, 235, 255, (0.25 + 0.6 * rnd()) * (1 - y / 75)); const s = 0.5 + 0.9 * rnd(); c.fillRect(W * rnd(), y, s, s); }
  c.save(); c.globalCompositeOperation = 'lighter';
  glow(c, 205, 92, 190, [[0, rgba(255, 196, 140, 0.15 + 0.62 * dawn)], [0.16, rgba(236, 150, 120, 0.08 + 0.32 * dawn)], [0.5, rgba(70, 120, 200, 0.05 + 0.16 * dawn)], [1, 'rgba(0,0,0,0)']]);
  c.restore();
  ridge(c, 5, 84, 13, gradient(c, 0, 66, 0, 120, [[0, rgba(lerp(28, 60, dawn), lerp(66, 104, dawn), lerp(116, 156, dawn), 1)], [1, '#24507e']]));
  ridge(c, 11, 101, 11, gradient(c, 0, 84, 0, 140, [[0, '#1d4470'], [1, '#143458']]));
  ridge(c, 17, 124, 10, gradient(c, 0, 106, 0, 170, [[0, '#123050'], [1, '#0b2038']]));
  ridge(c, 29, 158, 12, gradient(c, 0, 140, 0, 240, [[0, '#0b2139'], [1, '#040c18']]));

  // the asphalt, then its two edges; what lies ahead of the car is still dark
  const N = 150, side = (k, s) => { const p = road(k); return [p[0] + s * p[2] / 2, p[1]]; };
  c.beginPath();
  for (let i = 0; i <= N; i++) { const p = side(i / N, -1); i ? c.lineTo(p[0], p[1]) : c.moveTo(p[0], p[1]); }
  for (let i = N; i >= 0; i--) { const p = side(i / N, 1); c.lineTo(p[0], p[1]); }
  c.fillStyle = gradient(c, 0, 88, 0, 240, [[0, '#3b6796'], [0.25, '#1f3f62'], [0.6, '#12263e'], [1, '#0a1422']]); c.fill();
  for (let i = 0; i < N; i++) {
    const k = i / N, p = road(k), lit = smooth(clamp((go * 1.04 - k) / 0.05)), near = Math.exp(-Math.pow((k - go) / 0.09, 2));
    const w = clamp(p[2] / 26, 0.5, 3.4);
    for (const s of [-1, 1]) {
      const a = side(k, s * 0.96), b = side((i + 1.3) / N, s * 0.96);
      if (lit > 0) { c.strokeStyle = rgba(70, 160, 255, 0.28 * lit); c.lineWidth = w * 3.2; c.beginPath(); c.moveTo(...a); c.lineTo(...b); c.stroke(); }
      c.strokeStyle = rgba(lerp(70, 172 + 70 * near, lit), lerp(110, 214 + 30 * near, lit), lerp(160, 255, lit), 0.30 + 0.70 * lit); c.lineWidth = w;
      c.beginPath(); c.moveTo(...a); c.lineTo(...b); c.stroke();
    }
    if (i % 6 < 3 && p[2] > 4) { const q = road((i + 1.1) / N); c.strokeStyle = rgba(220, 236, 255, 0.18 + 0.5 * lit); c.lineWidth = w * 0.7; c.beginPath(); c.moveTo(p[0], p[1]); c.lineTo(q[0], q[1]); c.stroke(); }
  }
  c.save(); c.globalCompositeOperation = 'lighter'; c.lineCap = 'round';
  for (let i = 0; i < 70; i++) {
    const k0 = go - 0.30 * i / 70, k1 = go - 0.30 * (i + 1) / 70;
    if (k1 < 0) break;
    const p = road(k0), q = road(k1), f = Math.pow(1 - i / 70, 1.8);
    for (const s of [-1, 1]) {
      const line = (w, col) => { c.strokeStyle = col; c.lineWidth = w; c.beginPath(); c.moveTo(p[0] + s * p[2] * 0.2, p[1] - p[2] * 0.10); c.lineTo(q[0] + s * q[2] * 0.2, q[1] - q[2] * 0.10); c.stroke(); };
      line(clamp(p[2] * 0.12, 1.6, 9), rgba(255, 24, 36, 0.13 * f)); line(clamp(p[2] * 0.035, 0.7, 2.8), rgba(255, 70, 62, 0.75 * f));
    }
  }
  c.restore();
  // the car: a pool of light ahead of it and two tail lights
  const at = road(go), ahead = road(Math.min(1, go + 0.055)), size = clamp(at[2], 3.2, 90), gone = 1 - part(go, 0.985, 1);
  c.save(); c.globalCompositeOperation = 'lighter';
  glow(c, ahead[0], ahead[1], size * 0.95 + 4, [[0, rgba(190, 220, 255, 0.55)], [0.5, rgba(120, 170, 240, 0.16)], [1, 'rgba(0,0,0,0)']]);
  for (const s of [-1, 1]) {
    const x = at[0] + s * size * 0.20, y = at[1] - size * 0.12, r = clamp(size * 0.075, 0.9, 6);
    glow(c, x, y, r * 6, [[0, rgba(255, 40, 40, 0.85)], [0.35, rgba(255, 20, 30, 0.28)], [1, 'rgba(0,0,0,0)']]);
    c.fillStyle = '#ff5a4e'; c.beginPath(); c.ellipse(x, y, r * 1.5, r * 0.8, 0, 0, TAU); c.fill();
  }
  c.restore();

  c.fillStyle = gradient(c, 0, 176, 0, 240, [[0, 'rgba(3,9,19,0)'], [0.55, 'rgba(3,9,19,0.72)'], [1, 'rgba(3,9,19,0.92)']]); c.fillRect(0, 176, W, 64);
  const k = smooth(part(t, 0.35, 1.15));
  if (k > 0) word(c, 'NATURAL', { x: 200, y: 229, px: 32, weight: 500, track: lerp(17, 7, out(part(t, 0.35, 1.25), 3)), color: '#ffffff', alpha: k, glow: 'rgba(80,165,255,0.85)', glowPx: 9 });
}

// ---------------------------------------------------------------------------------------------------------------- all weather
const WIPER = { x: 200, y: 352, r0: 104, r1: 352, from: 214, to: 326 };          // degrees; the pivot lies below the picture
const blade = t => lerp(WIPER.from, WIPER.to, (k => k < 0.5 ? 2 * k * k : 1 - Math.pow(-2 * k + 2, 2) / 2)(part(t, 0.10, 0.92)));

function pine(c, x, y, h, dark) {
  for (let i = 0; i < 4; i++) {
    const w = h * (0.14 + 0.085 * i), top = y - h + h * 0.21 * i, bot = top + h * 0.34;
    c.fillStyle = dark; c.beginPath(); c.moveTo(x, top); c.lineTo(x + w, bot); c.lineTo(x - w, bot); c.fill();
    c.fillStyle = 'rgba(226,238,248,0.85)'; c.beginPath(); c.moveTo(x, top); c.lineTo(x + w * 0.62, bot - h * 0.115); c.quadraticCurveTo(x, bot - h * 0.20, x - w * 0.80, bot - h * 0.06); c.fill();
  }
}

/** The world outside, sharp: dusk, the headlights on a road with two tracks, and the bonnet in front. */
function winter(c) {
  c.fillStyle = gradient(c, 0, 0, 0, 112, [[0, '#0a1522'], [0.55, '#20384c'], [1, '#7f97a6']]); c.fillRect(0, 0, W, H);
  c.save(); c.globalCompositeOperation = 'lighter'; glow(c, 200, 112, 170, [[0, 'rgba(190,206,214,0.42)'], [0.4, 'rgba(120,150,170,0.16)'], [1, 'rgba(0,0,0,0)']]); c.restore();
  ridge(c, 8, 97, 17, gradient(c, 0, 74, 0, 118, [[0, '#6f8798'], [1, '#55707f']]));
  ridge(c, 14, 111, 7, '#3b5361');
  c.fillStyle = gradient(c, 0, 110, 0, 240, [[0, '#7d95a5'], [0.25, '#6b8597'], [1, '#33495a']]); c.fillRect(0, 112, W, 130);
  // the road: packed snow and two dark tracks, all of it running to one point
  const strip = (x0, x1, col) => { c.fillStyle = col; c.beginPath(); c.moveTo(200 + x0 * 0.012, 112); c.lineTo(200 + x1 * 0.012, 112); c.lineTo(200 + x1, 246); c.lineTo(200 + x0, 246); c.fill(); };
  strip(-206, 206, gradient(c, 0, 112, 0, 240, [[0, '#8aa1b0'], [1, '#6e8799']]));
  c.save(); c.globalCompositeOperation = 'lighter';
  c.beginPath(); c.rect(0, 112, W, 130); c.clip(); c.translate(200, 168); c.scale(1.9, 0.62);
  glow(c, 0, 0, 92, [[0, 'rgba(210,218,214,0.52)'], [0.5, 'rgba(150,166,170,0.26)'], [1, 'rgba(0,0,0,0)']]); c.restore();
  for (const s of [-1, 1]) {
    strip(s * 92 - 30, s * 92 + 30, gradient(c, 0, 112, 0, 240, [[0, 'rgba(70,92,106,0.9)'], [1, 'rgba(20,32,41,0.95)']]));
    strip(s * 92 - 12, s * 92 + 10, 'rgba(8,15,21,0.45)');
    c.strokeStyle = 'rgba(240,247,251,0.75)'; for (const e of [-31, 31]) { c.lineWidth = 0.8; c.beginPath(); c.moveTo(200 + (s * 92 + e) * 0.012, 112); c.lineTo(200 + s * 92 + e, 246); c.stroke(); }
  }
  const rnd = dice(33), things = [];
  for (let i = 0; i < 34; i++) { const s = i % 2 ? 1 : -1, z = rnd(); things.push([200 + s * lerp(20, 262, Math.pow(z, 1.35)) + 10 * rnd(), lerp(113, 178, z * z), lerp(11, 122, z * z) * (0.75 + 0.45 * rnd())]); }
  // snow poles along the road, red and white
  for (const z of [0.10, 0.17, 0.30, 0.55, 1.0]) for (const s of [-1, 1]) things.push([200 + s * 238 * z * 0.92, 112 + 134 * z * 0.62, -58 * z]);
  things.sort((a, b) => a[1] - b[1]).forEach(p => {
    if (p[2] > 0) { const far = clamp(1 - p[2] / 70); pine(c, p[0], p[1], p[2], rgba(lerp(13, 62, far), lerp(28, 86, far), lerp(36, 101, far), 1)); return; }
    const h = -p[2], w = Math.max(0.9, h * 0.075);
    for (let k = 0; k < 4; k++) { c.fillStyle = k % 2 ? '#e8f0f4' : '#e0283c'; c.fillRect(p[0] - w / 2, p[1] - h * (k + 1) / 4, w, h / 4 + 0.3); }
  });
  for (let i = 0; i < 110; i++) { const z = rnd(); c.fillStyle = rgba(236, 244, 250, 0.25 + 0.5 * z); c.beginPath(); c.arc(W * rnd(), 200 * rnd(), 0.4 + 1.1 * z * z, 0, TAU); c.fill(); }
  // the bonnet
  c.save(); blur(c, 3); c.fillStyle = 'rgba(4,10,16,0.6)'; c.beginPath(); c.moveTo(-10, 212); c.quadraticCurveTo(200, 172, 410, 212); c.lineTo(410, 250); c.lineTo(-10, 250); c.fill(); c.restore();
  c.beginPath(); c.moveTo(-10, 216); c.quadraticCurveTo(200, 176, 410, 216); c.lineTo(410, 250); c.lineTo(-10, 250); c.closePath();
  c.fillStyle = gradient(c, 0, 194, 0, 240, [[0, '#2f4353'], [0.18, '#16232e'], [1, '#060c12']]); c.fill();
  c.lineWidth = 1.2; c.strokeStyle = gradient(c, 0, 0, W, 0, [[0, 'rgba(170,220,250,0.15)'], [0.5, 'rgba(200,235,255,0.85)'], [1, 'rgba(170,220,250,0.15)']]);
  c.beginPath(); c.moveTo(-10, 216); c.quadraticCurveTo(200, 176, 410, 216); c.stroke();
  for (const s of [-1, 1]) { c.strokeStyle = gradient(c, 0, 197, 0, 240, [[0, 'rgba(190,230,255,0.85)'], [1, 'rgba(130,190,230,0.25)']]); c.lineWidth = 1.4; c.beginPath(); c.moveTo(200 + s * 66, 198.3); c.lineTo(200 + s * 146, 246); c.stroke(); }
}

/** Snow and ice on the glass: clumps, grains and what has run down. */
function frost(c) {
  c.fillStyle = 'rgba(100,124,142,0.86)'; c.fillRect(0, 0, W, H);
  const rnd = dice(91);
  c.save(); blur(c, 7);
  for (let i = 0; i < 90; i++) { c.fillStyle = rnd() < 0.45 ? 'rgba(46,70,89,0.55)' : 'rgba(160,181,196,0.50)'; c.beginPath(); c.ellipse(W * rnd(), H * rnd(), 14 + 30 * rnd(), 9 + 18 * rnd(), 3 * rnd(), 0, TAU); c.fill(); }
  c.restore();
  c.save(); blur(c, 0.5);
  for (let i = 0; i < 1500; i++) {
    const x = W * rnd(), y = H * rnd(), r = 0.6 + 3.4 * Math.pow(rnd(), 3);
    c.fillStyle = 'rgba(44,66,82,0.30)'; c.beginPath(); c.arc(x + 0.5, y + 0.9, r, 0, TAU); c.fill();
    c.fillStyle = rgba(236, 244, 250, 0.35 + 0.55 * rnd()); c.beginPath(); c.arc(x, y, r, 0, TAU); c.fill();
  }
  c.restore();
}

function weather(c, t, still) {
  const deg = blade(t), a = deg * Math.PI / 180, a0 = (WIPER.from - 12) * Math.PI / 180, { x, y, r0, r1 } = WIPER;
  const wiped = () => { c.beginPath(); c.arc(x, y, r1, a0, a); c.arc(x, y, r0, a, a0, true); c.closePath(); };
  c.drawImage(still.dirty, 0, 0, W, H);
  c.save(); wiped(); c.clip();
  c.drawImage(still.clean, 0, 0, W, H);
  const k = part(t, 0.92, 1.25);
  word(c, 'ALL WEATHER', { x: 200, y: 229, px: 32, weight: 700, track: 3, color: '#ffffff', glow: rgba(10, 26, 38, 0.95), glowPx: 7 });
  if (k > 0) { c.save(); c.globalCompositeOperation = 'lighter'; const sx = lerp(20, 420, smooth(k)); c.beginPath(); c.rect(sx - 34, 200, 50, 34); c.clip(); word(c, 'ALL WEATHER', { x: 200, y: 229, px: 32, weight: 700, track: 3, color: 'rgba(120,210,255,0.55)', glow: 'rgba(120,210,255,0.8)', glowPx: 5 }); c.restore(); }
  // a film of water that dries behind the blade
  const wet = 1 - part(t, 0.9, 1.3);
  if (wet > 0) { const g = c.createConicGradient(a - 0.55, x, y); g.addColorStop(0, 'rgba(210,232,246,0)'); g.addColorStop(0.55 / TAU, rgba(210, 232, 246, 0.34 * wet)); g.addColorStop(0.56 / TAU, 'rgba(210,232,246,0)'); c.fillStyle = g; c.fillRect(0, 0, W, H); }
  c.restore();
  // what the blade leaves along its two arcs
  const rnd = dice(55);
  c.save();
  for (let i = 0; i < 420; i++) {
    const w = lerp(a0, (WIPER.to + 8) * Math.PI / 180, rnd()), outer = rnd() < 0.75, rr = outer ? r1 + (rnd() - 0.35) * 6 : r0 + (rnd() - 0.6) * 5, s = 0.8 + 2.3 * rnd();
    if (w > a) continue;
    c.fillStyle = rgba(238, 246, 251, 0.6 + 0.4 * rnd()); c.beginPath(); c.arc(x + Math.cos(w) * rr, y + Math.sin(w) * rr, s, 0, TAU); c.fill();
  }
  c.restore();
  // the blade with the snow it pushes
  const moving = part(t, 0.10, 0.16) * (1 - part(t, 0.86, 0.95));
  c.save(); c.translate(x, y); c.rotate(a);
  if (deg < WIPER.to - 0.5) {
    const rnd2 = dice(77);
    for (let i = 0; i < 260; i++) { const d = lerp(r0, r1 - 2, rnd2()), off = 3 + 13 * Math.pow(rnd2(), 2) * (0.35 + 0.65 * moving), s = 1 + 3.6 * rnd2() * rnd2(); c.fillStyle = rgba(232 + 20 * rnd2(), 243, 250, 0.92); c.beginPath(); c.arc(d, off, s, 0, TAU); c.fill(); }
  }
  c.save(); blur(c, 2.5); c.fillStyle = 'rgba(0,0,0,0.55)'; c.fillRect(r0 - 4, -7, r1 - r0 + 2, 9); c.restore();
  c.fillStyle = gradient(c, 0, -3.5, 0, 3.5, [[0, '#4a5258'], [0.35, '#1a1e21'], [1, '#050607']]); c.fillRect(r0 - 6, -3.4, r1 - r0 + 6, 5.6);
  c.fillStyle = '#0b0d0e'; c.fillRect(r0 - 60, -8, 200, 6.5); c.fillStyle = 'rgba(190,205,215,0.55)'; c.fillRect(r0 - 60, -7.6, 200, 1);
  c.fillStyle = 'rgba(160,176,186,0.8)'; c.fillRect(r0 - 4, -3.2, r1 - r0 + 2, 0.8);
  c.restore();
}

module.exports = { W, H, dynamic, natural, weather, winter, frost, blur };
