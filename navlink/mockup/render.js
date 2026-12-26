// Off-device rasteriser for the NavLink mock-ups (not part of the core).
//   node mockup/render.js SVG_DIR DRAW_DIR OUT_DIR [SHEET_TITLE]
// 1. SVG icons -> PNG (native size, transparent) in OUT_DIR/icons
// 2. each draw list (from NavLink.Harness.exe mockup) -> OUT_DIR/screens/<name>.png at
//    exactly 400x240, using only rectangles, lines, PNG images and text, like the unit's
//    GraphicsContext; text overflow against the real font is reported
//    the real width of every text goes to OUT_DIR/text_widths.json (media/mockup/review.py)
// 3. review sheets at 2x (or SHEET_SCALE) in OUT_DIR
// Needs playwright-core (NODE_PATH) and a Chromium binary (CHROME_PATH).
'use strict';
const fs = require('fs');
const path = require('path');
const { chromium } = require('playwright-core');

const [svgDir, drawDir, outDir] = process.argv.slice(2).map(p => p && path.resolve(p));
if (!outDir) { console.error('usage: render.js SVG_DIR DRAW_DIR OUT_DIR [SHEET_TITLE]'); process.exit(2); }
const TITLE = process.argv[5] || 'NavLink v1 mock-ups';
const SHEET_SCALE = +(process.env.SHEET_SCALE || 2);
const FONT = "'DejaVu Sans Condensed', 'DejaVu Sans', sans-serif"; // stand-in: the unit's typeface is unknown
const iconOut = path.join(outDir, 'icons');
const screenOut = path.join(outDir, 'screens');
const tmp = path.join(outDir, '.html');
for (const d of [iconOut, screenOut, tmp]) fs.mkdirSync(d, { recursive: true });
const esc = s => s.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');

async function main() {
  const browser = await chromium.launch({ executablePath: process.env.CHROME_PATH, args: ['--no-sandbox'] });
  const page = await browser.newPage({ deviceScaleFactor: 1 });

  // 1. icons
  const svgs = fs.readdirSync(svgDir).filter(f => f.endsWith('.svg')).sort();
  for (const f of svgs) {
    const html = path.join(tmp, 'icon.html');
    fs.writeFileSync(html, `<html><body style="margin:0;background:transparent">${fs.readFileSync(path.join(svgDir, f), 'utf8')}</body></html>`);
    await page.goto('file://' + html);
    await page.locator('svg').screenshot({ path: path.join(iconOut, f.replace(/\.svg$/, '.png')), omitBackground: true });
  }

  // 2. screens
  const names = JSON.parse(fs.readFileSync(path.join(drawDir, 'index.json'), 'utf8'));
  const report = [];
  const widths = new Map();
  const missing = new Set();
  for (const name of names) {
    const dl = JSON.parse(fs.readFileSync(path.join(drawDir, name + '.json'), 'utf8'));
    let body = '';
    dl.ops.forEach((o, i) => {
      if (o.k === 'rect') body += `<div style="position:absolute;left:${o.x}px;top:${o.y}px;width:${o.w}px;height:${o.h}px;background:${o.c}"></div>`;
      else if (o.k === 'line' && o.x !== o.w && o.y !== o.h) {
        body += `<svg style="position:absolute;left:0;top:0" width="400" height="240"><line x1="${o.x + .5}" y1="${o.y + .5}" x2="${o.w + .5}" y2="${o.h + .5}" stroke="${o.c}" stroke-width="${o.lw || 1}"/></svg>`;
      } else if (o.k === 'line') {
        const w = Math.max(1, Math.abs(o.w - o.x) + 1, o.lw || 1), h = Math.max(1, Math.abs(o.h - o.y) + 1, o.lw || 1);
        body += `<div style="position:absolute;left:${Math.min(o.x, o.w)}px;top:${Math.min(o.y, o.h)}px;width:${w}px;height:${h}px;background:${o.c}"></div>`;
      } else if (o.k === 'image') {
        const png = path.join(iconOut, o.src + '.png');
        if (!fs.existsSync(png)) missing.add(o.src);
        body += `<img src="file://${png}" style="position:absolute;left:${o.x}px;top:${o.y}px;width:${o.w}px;height:${o.h}px;image-rendering:pixelated">`;
      } else if (o.k === 'text') {
        body += `<div class="t" data-i="${i}" data-w="${o.w}" data-tw="${o.tw || ''}" style="position:absolute;left:${o.x}px;top:${o.y}px;width:${o.w}px;height:${o.h}px;` +
          `font:${o.px}px/${o.px}px ${FONT};color:${o.c};text-align:${o.a};white-space:pre;overflow:visible">` +
          `<span style="display:inline-block;transform-origin:${o.a} center">${esc(o.t)}</span></div>`;
      }
    });
    const html = path.join(tmp, name + '.html');
    fs.writeFileSync(html, `<html><head><meta charset="utf-8"></head><body style="margin:0;width:400px;height:240px;overflow:hidden;position:relative">${body}</body></html>`);
    await page.setViewportSize({ width: 400, height: 240 });
    await page.goto('file://' + html);
    const texts = await page.$$eval('div.t', els => els.map(e => {
      // tw (media screens): the text's width in the unit's own font; the stand-in font is squeezed to it
      const s = e.firstChild, natural = s.getBoundingClientRect().width;
      if (e.dataset.tw && natural) {
        const tw = +e.dataset.tw, box = e.getBoundingClientRect(), al = e.style.textAlign;
        const left = al === 'center' ? (box.width - tw) / 2 : al === 'right' ? box.width - tw : 0;
        s.style.cssText = `position:absolute;left:${left}px;top:0;display:inline-block;transform-origin:left center;transform:scaleX(${tw / natural})`;
      }
      const w = Math.round(s.getBoundingClientRect().width * 100) / 100;
      return { text: e.textContent, px: parseInt(e.style.fontSize, 10), box: +e.dataset.w, real: Math.ceil(w) };
    }));
    for (const x of texts) widths.set(`${x.px} ${x.text}`, { text: x.text, px: x.px, real: x.real });
    const over = texts.filter(x => x.real > x.box);
    for (const o of over) report.push({ screen: name, ...o });
    await page.screenshot({ path: path.join(screenOut, name + '.png') });
  }

  // 3. review sheets (2x, for people)
  const sheet = async (file, title, list, cols) => {
    const cells = list.map(n => `<figure><img src="file://${path.join(screenOut, n + '.png')}"><figcaption>${n}</figcaption></figure>`).join('');
    const html = path.join(tmp, file + '.html');
    fs.writeFileSync(html, `<html><head><meta charset="utf-8"><style>body{margin:12px;font:13px sans-serif;background:#777}
      h1{font-size:16px;color:#fff;margin:0 0 8px} .g{display:grid;grid-template-columns:repeat(${cols},400px);gap:14px}
      figure{margin:0} img{display:block;width:400px;height:240px;outline:1px solid #222} figcaption{color:#fff;padding-top:3px}</style></head>
      <body><h1>${title}</h1><div class="g">${cells}</div></body></html>`);
    const rows = Math.ceil(list.length / cols);
    await page.setViewportSize({ width: 24 + cols * 414, height: 44 + rows * 262 });
    const p2 = await browser.newPage({ deviceScaleFactor: SHEET_SCALE, viewport: { width: 24 + cols * 414, height: 44 + rows * 262 } });
    await p2.goto('file://' + html);
    await p2.screenshot({ path: path.join(outDir, file + '.png'), fullPage: true });
    await p2.close();
  };
  const pick = (lang, theme) => names.filter(n => n.endsWith(`_${lang}_${theme}`));
  await sheet('sheet_en_day', `${TITLE}: English, day theme (400x240, shown at ${SHEET_SCALE}x)`, pick('en', 'day'), 3);
  await sheet('sheet_en_night', `${TITLE}: English, night theme`, pick('en', 'night'), 3);
  await sheet('sheet_it_day', `${TITLE}: Italiano, tema giorno`, pick('it', 'day'), 3);
  await sheet('sheet_it_night', `${TITLE}: Italiano, tema notte`, pick('it', 'night'), 3);

  // icon sheet
  const icons = fs.readdirSync(iconOut).filter(f => /_(d|n)\.png$/.test(f)).sort();
  const cells = icons.map(f => `<figure class="${f.endsWith('_n.png') ? 'n' : 'd'}"><img src="file://${path.join(iconOut, f)}"><figcaption>${f.replace('.png', '')}</figcaption></figure>`).join('');
  const ih = path.join(tmp, 'icons.html');
  fs.writeFileSync(ih, `<html><head><style>body{margin:10px;font:11px sans-serif;background:#888} .g{display:grid;grid-template-columns:repeat(10,130px);gap:6px}
    figure{margin:0;padding:4px;text-align:center} .d{background:#f2f2ee} .n{background:#000;color:#fff} img{display:block;margin:auto}</style></head>
    <body><div class="g">${cells}</div></body></html>`);
  const p3 = await browser.newPage({ deviceScaleFactor: SHEET_SCALE, viewport: { width: 1400, height: 400 } });
  await p3.goto('file://' + ih);
  await p3.screenshot({ path: path.join(outDir, 'icons_sheet.png'), fullPage: true });
  await p3.close();

  await browser.close();
  fs.rmSync(tmp, { recursive: true, force: true });
  fs.writeFileSync(path.join(outDir, 'text_widths.json'), JSON.stringify([...widths.values()]));
  fs.writeFileSync(path.join(outDir, 'overflow_report.json'), JSON.stringify(report, null, 1));
  console.log(`icons: ${svgs.length}, screens: ${names.length}, text overflows: ${report.length}, missing images: ${[...missing].join(',') || 'none'}`);
  if (report.length) for (const r of report) console.log('  OVERFLOW', r.screen, JSON.stringify(r.text), r.real, '>', r.box);
  process.exit(report.length || missing.size ? 1 : 0);
}
main().catch(e => { console.error(e); process.exit(1); });
