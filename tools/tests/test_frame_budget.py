"""Unit tests for tools/frame_budget.py (stdlib only): python3 -m unittest discover -s tools/tests"""
import os
import sys
import unittest

sys.path.insert(0, os.path.join(os.path.dirname(__file__), '..'))
import frame_budget as fb  # noqa: E402


class FrameBudgetTests(unittest.TestCase):
    def test_demand_scales_with_fps_and_dirty_fraction(self):
        self.assertAlmostEqual(fb.demand_bytes_per_s(1000, 10, 1.0, 0.0), 10000)
        self.assertAlmostEqual(fb.demand_bytes_per_s(1000, 10, 0.25, 0.0), 2500)
        self.assertAlmostEqual(fb.demand_bytes_per_s(1000, 10, 1.0, 0.1), 11000)

    def test_dirty_fraction_bounds(self):
        with self.assertRaises(ValueError):
            fb.demand_bytes_per_s(1000, 10, 0.0)
        with self.assertRaises(ValueError):
            fb.demand_bytes_per_s(1000, 10, 1.5)

    def test_max_fps_inverts_demand(self):
        usable = fb.demand_bytes_per_s(15360, 7, 0.5)
        self.assertAlmostEqual(fb.max_fps(15360, usable, 0.5), 7)

    def test_transfer_time(self):
        self.assertAlmostEqual(fb.transfer_ms(1000, 1000, 0.0), 1000)
        self.assertEqual(fb.transfer_ms(1000, 0), float('inf'))

    def test_link_scenarios_never_negative_and_music_costs(self):
        links = fb.link_scenarios()
        self.assertEqual(len(links), 4)
        for link in links:
            self.assertGreaterEqual(link['usable_bytes_per_s'], 0)
        by = {(l['baud'], l['music']): l['usable_bytes_per_s'] for l in links}
        self.assertLess(by[(921600, True)], by[(921600, False)])
        self.assertAlmostEqual(by[(921600, False)], 921600 / 10 * fb.STACK_EFFICIENCY)

    def test_table_shape(self):
        rows = fb.table([10])
        self.assertEqual(len(rows), 4)
        self.assertEqual(set(rows[0]['demand_kb_s']), {'5', '10', '15', '20'})


try:
    import PIL  # noqa: F401
    HAVE_PIL = True
except ImportError:
    HAVE_PIL = False


@unittest.skipUnless(HAVE_PIL, 'Pillow not installed (run with a venv that has it)')
class FrameExperimentTests(unittest.TestCase):
    def test_changed_tiles_and_delta(self):
        import tempfile
        from PIL import Image, ImageDraw
        a = Image.new('RGB', (fb.W, fb.H), (10, 10, 10))
        b = a.copy()
        ImageDraw.Draw(b).rectangle((16, 16, 31, 31), fill=(200, 0, 0))   # exactly tile (1,1)
        self.assertEqual(fb.changed_tiles(a, b), {(1, 1)})
        self.assertEqual(fb.changed_tiles(a, a), set())
        with tempfile.TemporaryDirectory() as d:
            a.save(d + '/000.png'); b.save(d + '/001.png'); b.save(d + '/002.png')
            r = fb.delta(d)
        self.assertEqual(r['updates'], 2)
        self.assertEqual(r['unchanged_updates'], 1)
        self.assertLess(r['mean_bytes_per_update']['bbox'], r['mean_bytes_per_update']['full'])

    def test_psnr_identical_is_infinite_and_jpeg_lossy(self):
        from PIL import Image
        im = Image.new('RGB', (fb.W, fb.H), (120, 30, 200))
        self.assertEqual(fb.psnr(im, im), float('inf'))
        self.assertGreater(len(fb._jpeg(im, 90)), 0)


if __name__ == '__main__':
    unittest.main()
