// Renders the DNA scenes to the frames the unit gets (docs/70).   node render.js OUT_DIR [--fast]
// Each frame is the average of many moments, as a camera with an open shutter sees it: at ten pictures a second that is what makes movement look smooth.
// The last moment counts for more, like a flash at the end of a long exposure: a sharp needle with a trail behind it, not a haze.
// Then it is brought to the 65,536 colours of the unit's screen with a fine pattern, so that glows do not break into bands.
'use strict';
const fs = require('fs');
const path = require('path');
const { chromium } = require('playwright-core');
const outDir = path.resolve(process.argv[2] || 'out');
const FAST = process.argv.includes('--fast');
const plan = JSON.parse(fs.readFileSync(path.join(__dirname, 'frames.json'), 'utf8'));
const FONTS = process.env.DNA_FONTS;                 // a folder with Exo 2 (SIL Open Font License)

const ONLY = (process.argv.find(a => a.startsWith('--only=')) || '').slice(7);

async function main() {
  fs.mkdirSync(outDir, { recursive: true });
  const browser = await chromium.launch({ executablePath: process.env.CHROME_PATH, args: ['--no-sandbox'] });
  const page = await browser.newPage();
  page.on('console', m => console.log(m.text()));
  page.on('pageerror', e => { console.error(e); process.exitCode = 1; });
  const font = f => 'data:font/ttf;base64,' + fs.readFileSync(path.join(FONTS, f)).toString('base64');
  await page.setContent(`<style>@font-face{font-family:Exo;src:url(${font('exo2_Exo2[wght].ttf')});font-weight:100 900}
    @font-face{font-family:Exo;font-style:italic;src:url(${font('exo2_Exo2-Italic[wght].ttf')});font-weight:100 900}</style>`);
  await page.evaluate(async () => { await Promise.all(['500 20px Exo', '700 20px Exo', '800 20px Exo', 'italic 500 20px Exo', 'italic 700 20px Exo', 'italic 800 20px Exo'].map(f => document.fonts.load(f))); });
  await page.addScriptTag({ content: `var module={exports:{}};\n${fs.readFileSync(path.join(__dirname, 'scenes.js'), 'utf8')}\nwindow.S=module.exports;` });
  for (const [mode, frames] of Object.entries(plan)) {
    if (ONLY && mode !== ONLY) continue;
    for (let i = 0; i < frames.length; i++) {
      const png = await page.evaluate(({ mode, at, open, scale, n, flash }) => {
        const S = window.S, w = S.W * scale, h = S.H * scale;
        const make = f => { const e = document.createElement('canvas'); e.width = w; e.height = h; const c = e.getContext('2d', { willReadFrequently: true }); c.scale(scale, scale); f(c); return e; };
        if (mode === 'weather' && !window.still) {
          const clean = make(S.winter);
          window.still = { clean, dirty: make(c => { S.blur(c, 5); c.drawImage(clean, 0, 0, S.W, S.H); S.blur(c, 0); S.frost(c); }) };
        }
        // light adds up linearly, so the average is taken there
        const lin = window.lin || (window.lin = Float32Array.from({ length: 256 }, (_, v) => Math.pow(v / 255, 2.2)));
        const sum = new Float32Array(S.W * S.H * 3);
        for (let j = 0; j < n; j++) {
          const share = n === 1 ? 1 : j === n - 1 ? flash : (1 - flash) * 2 * (j + 1) / (n * (n - 1));
          const t = n === 1 ? at : at - open + open * j / (n - 1);
          const e = make(c => S[mode](c, Math.max(0, t), window.still, at)), d = e.getContext('2d').getImageData(0, 0, w, h).data;
          for (let y = 0, p = 0; y < h; y++) for (let x = 0; x < w; x++, p += 4) {
            const q = ((y / scale | 0) * S.W + (x / scale | 0)) * 3;
            sum[q] += share * lin[d[p]]; sum[q + 1] += share * lin[d[p + 1]]; sum[q + 2] += share * lin[d[p + 2]];
          }
        }
        const o = document.createElement('canvas'); o.width = S.W; o.height = S.H;
        const c = o.getContext('2d'), img = c.createImageData(S.W, S.H), k = 1 / (scale * scale);
        const bayer = [0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5];
        for (let y = 0; y < S.H; y++) for (let x = 0; x < S.W; x++) {
          const q = y * S.W + x, th = (bayer[(y & 3) * 4 + (x & 3)] + 0.5) / 16;
          for (let b = 0; b < 3; b++) {
            const v = Math.pow(sum[q * 3 + b] * k, 1 / 2.2), top = b === 1 ? 63 : 31, u = Math.min(top, Math.floor(v * top + th));
            img.data[q * 4 + b] = b === 1 ? (u << 2) | (u >> 4) : (u << 3) | (u >> 2);
          }
          img.data[q * 4 + 3] = 255;
        }
        c.putImageData(img, 0, 0);
        return o.toDataURL('image/png').split(',')[1];
      }, { mode, flash: 0.30, at: frames[i].at, open: frames[i].open, scale: FAST ? 2 : 3, n: FAST ? 8 : frames[i].moments || 24 });
      fs.writeFileSync(path.join(outDir, `${mode}_${String(i).padStart(2, '0')}.png`), Buffer.from(png, 'base64'));
    }
    console.log(mode, frames.length);
  }
  await browser.close();
}
main().catch(e => { console.error(e); process.exit(1); });
