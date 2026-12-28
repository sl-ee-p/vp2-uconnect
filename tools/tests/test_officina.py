"""Tests for Track 5.1 Officina Cofano browser telemetry dashboard (tools/officina/index.html)."""
import json
import os
import subprocess
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
HTML = ROOT / "tools" / "officina" / "index.html"
DRIVE2 = Path.home() / "research" / "vp2" / "readback" / "20261227-224752-car"
CHROME = Path(os.environ.get("CHROME_PATH", str(Path.home() / ".cache/ms-playwright/chromium-1255/chrome-linux64/chrome")))
NODE_PATH = Path(os.environ.get("NODE_PATH", "/tmp/pw/node_modules"))


class Officina(unittest.TestCase):
    def test_self_contained_zero_external_urls(self):
        text = HTML.read_text(encoding="utf-8")
        self.assertNotIn("http://", text)
        self.assertNotIn("https://", text)
        for chart_id in ("cDyno", "cBsfc", "cVgt", "cRoute", "cTpms", "cRadar"):
            self.assertIn(f'id="{chart_id}"', text)

    @unittest.skipUnless(CHROME.exists() and (NODE_PATH / "playwright-core").exists(), "chromium or playwright-core missing")
    def test_renders_demo_and_real_27_dec_drive_with_zero_errors(self):
        rec = str(next(DRIVE2.rglob("CAR_REC.TXT"))) if DRIVE2.exists() else ""
        script = r"""
const fs = require('fs');
const { chromium } = require('playwright-core');
(async () => {
  const [html, recPath, shotPath] = process.argv.slice(1);
  const browser = await chromium.launch({ executablePath: process.env.CHROME_PATH, args: ['--no-sandbox'] });
  const page = await browser.newPage({ viewport: { width: 1360, height: 1120 } });
  const errs = [];
  page.on('pageerror', e => errs.push(String(e)));
  await page.goto('file://' + html);
  const demo = await page.evaluate(() => ({
    dist: document.getElementById('kDist').textContent,
    dyno: document.getElementById('kDyno').textContent,
    radar: document.getElementById('mRadar').textContent,
  }));
  let real = null;
  if (recPath) {
    const text = fs.readFileSync(recPath, 'utf8');
    real = await page.evaluate(t => {
      const rows = window.Officina.parseCarRec(t);
      window.Officina.renderAll('27 Dec S2 CAR_REC.TXT', rows);
      return {
        rows: rows.length,
        dist: document.getElementById('kDist').textContent,
        dyno: document.getElementById('kDyno').textContent,
        vgt: document.getElementById('kVgt').textContent,
        dpf: document.getElementById('kDpf').textContent,
        radar: document.getElementById('mRadar').textContent,
      };
    }, text);
    if (shotPath) await page.screenshot({ path: shotPath, fullPage: true });
  }
  await browser.close();
  console.log(JSON.stringify({ errs, demo, real }));
})().catch(e => { console.error(e); process.exit(1); });
"""
        env = dict(os.environ, NODE_PATH=str(NODE_PATH), CHROME_PATH=str(CHROME), XDG_CONFIG_HOME="/tmp/xdg", XDG_CACHE_HOME="/tmp/xdg")
        Path("/tmp/xdg").mkdir(parents=True, exist_ok=True)
        shot = os.environ.get("OFFICINA_SHOT", "")
        r = subprocess.run(["node", "-e", script, str(HTML), rec, shot], env=env, capture_output=True, text=True, timeout=60)
        self.assertEqual(r.returncode, 0, r.stderr)
        data = json.loads(r.stdout)
        self.assertEqual(data["errs"], [])
        self.assertIn("km", data["demo"]["dist"])
        self.assertIn("frame in R", data["demo"]["radar"])
        if rec:
            self.assertGreater(data["real"]["rows"], 500)
            self.assertIn("8.3", data["real"]["dist"])
            self.assertEqual(data["real"]["dpf"], "Nessuna rigenerazione vista", "a signal that has never been anything but 0 is no OK")
            self.assertIn("frame in R", data["real"]["radar"])


if __name__ == "__main__":
    unittest.main()
