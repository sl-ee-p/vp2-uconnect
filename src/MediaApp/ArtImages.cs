// ArtImages: the only place where cover pixels meet System.Drawing (docs/59 §9). Decode runs on the worker thread, the
// rest on the GUI thread. No factory call. In the shipped build nothing asks for covers (VP2_ART), so none of it runs.
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using Media.Core;

namespace Vp2Media
{
    internal sealed class ArtImages : IImageDecoder
    {
        public Pixels Decode(byte[] data)
        {
            using (MemoryStream s = new MemoryStream(data))
            using (Bitmap b = new Bitmap(s))
                return Read(b, new Rectangle(0, 0, b.Width, b.Height));
        }

        /// <summary>Pixels of a part of an opaque bitmap (JPEG covers and our own background images are opaque).</summary>
        public static Pixels Read(Bitmap b, Rectangle part)
        {
            Pixels p = new Pixels(part.Width, part.Height);
            BitmapData d = b.LockBits(part, ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
            try
            {
                for (int y = 0; y < p.H; y++) Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + y * d.Stride), p.Argb, y * p.W, p.W);
            }
            finally { b.UnlockBits(d); }
            for (int i = 0; i < p.Argb.Length; i++) p.Argb[i] |= unchecked((int)0xFF000000);   // the fourth byte is undefined
            return p;
        }

        public static Bitmap ToBitmap(Pixels p)
        {
            Bitmap b = new Bitmap(p.W, p.H, PixelFormat.Format32bppRgb);
            BitmapData d = b.LockBits(new Rectangle(0, 0, p.W, p.H), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
            try
            {
                for (int y = 0; y < p.H; y++) Marshal.Copy(p.Argb, y * p.W, new IntPtr(d.Scan0.ToInt64() + y * d.Stride), p.W);
            }
            finally { b.UnlockBits(d); }
            return b;
        }
    }
}
