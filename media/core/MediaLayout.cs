// Measures and switches of the older 400x240 look, which the Radio screen still has (docs/59 §5; the Media screen: CofanoLayout.cs). It emits the NavLink.Core draw list (rectangles, lines, PNG images at native size,
// text): all the 12.x Continental GraphicsContext offers. The look comes from pre-rendered PNGs (media/mockup/design.py).
// The unit ignores PNG alpha, so every image that sits on the gradient is composited at build time
// onto the exact patch of background it covers and must be drawn there: design.py's PLACED and the positions here are
// compared in tools/tests/test_media_app.py. What both screens share is in Parts.cs.
// Flat = true draws solid colours instead of the background images (fallback if text over images draws badly on the unit).
using System;

namespace Media.Core
{
    public static class MediaLayout
    {
        public const int Width = 400, Height = 240;
        public const int CoverX = 14, CoverY = 30, CoverPx = 140;
        public const int ColX = 170, ColW = Width - ColX - 14;
        public const int ChipY = 32, ChipIconPx = 18;
        public const int BarTop = 186, ProgY = 151, ProgH = 6;
        public const int SkipPx = 36, PlayPx = 48, IndPx = 20;
        public const int MsgIconX = 148, MsgIconY = 28, MsgIconPx = 104, MsgTitleY = 140;

        /// <summary>Draw solid colours instead of the background images. The images must be cut to match: change this default
        /// (design.py reads it), run media/build_mockups.sh, then build the app.</summary>
        public static bool Flat = false;

        /// <summary>Album-coloured variants (glow, accent, cover tint). Off: the neutral set only, at most ~25 images ever
        /// drawn (CAFE keeps every drawn image until focus loss, docs/33: switch off if A2/A4 show memory pressure).</summary>
        public static bool Ambient = true;
    }
}
