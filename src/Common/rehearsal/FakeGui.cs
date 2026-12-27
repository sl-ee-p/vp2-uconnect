// Stand-ins for the three classes of the unit's framework that the pop-up player needs, with the HMI's memory behind them (docs/64 F11), so that PopupPlayer and FilmImages run off-car as they are.
using System;
using System.Collections.Generic;
using System.Drawing;

namespace Continental.GUI
{
    public class GraphicsContext { }
}

namespace Continental.GUI.Resources
{
    public class ImageResource
    {
        /// <summary>What the HMI has, the one not drawn for the longest time first.</summary>
        static readonly List<ImageResource> there = new List<ImageResource>();
        /// <summary>Images sent, and the time all drawing has taken: a whole screen 140 ms, one that is there 2 ms (DEVICE, docs/70 §3).</summary>
        public static int Sent, SpentMs;
        public static void Clear() { there.Clear(); }

        readonly Image image;
        readonly int w, h;
        public ImageResource(Image image) { this.image = image; w = image.Width; h = image.Height; }
        public int Width { get { return w; } }
        public int Height { get { return h; } }

        public void Draw(Continental.GUI.GraphicsContext gfx, int x, int y)
        {
            if (there.Remove(this)) { there.Add(this); SpentMs += 2; return; }
            if (image.Width != w) throw new InvalidOperationException("drawn after it was dropped");       // a disposed bitmap throws by itself
            Sent++;
            SpentMs += 4 + w * h * 140 / 96000;
            there.Add(this);
            for (int bytes = 0, i = there.Count - 1; i >= 0; i--)
            {
                bytes += there[i].w * there[i].h * 4;
                if (bytes <= 0x500000 && there.Count - i <= 50) continue;
                there.RemoveRange(0, i + 1);
                break;
            }
        }
    }
}
