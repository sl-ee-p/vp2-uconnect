// Which images the unit has, and when it gets those of the next pop-up (docs/70 §3). Sending one takes up to 0.14 s, longer than its picture stands, so they have to be there before. Pure logic, C# 2.0.
using System;
using System.Collections.Generic;

namespace Media.Core
{
    /// <summary>The HMI's images as far as this app knows: 50 at most and 5 MB at four bytes a pixel (docs/64 F11); when that is full, the one not drawn for the longest time goes.
    /// If this is wrong once, the framework notices by itself and sends the image when it is drawn.</summary>
    public sealed class UnitImages
    {
        private readonly List<string> names = new List<string>();        // the one drawn last at the end
        private readonly Dictionary<string, int> bytes = new Dictionary<string, int>();
        private int all, orphans;

        public int Count { get { return names.Count; } }
        public int Bytes { get { return all; } }
        public bool Has(string name) { return bytes.ContainsKey(name); }

        /// <summary>Another app may have drawn meanwhile, and then all are gone.</summary>
        public void Clear() { names.Clear(); bytes.Clear(); all = 0; }

        /// <summary>Our object for this image is gone. The unit keeps its copy until it needs the room, but a new object is sent again.</summary>
        public void Orphan(string name)
        {
            int i = names.IndexOf(name);
            if (i < 0) return;
            string other = name + "~" + (orphans++).ToString();
            names[i] = other;
            bytes[other] = bytes[name];
            bytes.Remove(name);
        }

        /// <summary>An image is drawn. True: it had to be sent.</summary>
        public bool Drawn(string name, int w, int h)
        {
            if (names.Remove(name)) { names.Add(name); return false; }
            int b = w * h * 4;
            while (names.Count > 0 && (names.Count >= ImageBudget.HmiSlots || all + b > ImageBudget.HmiBytes))
            {
                all -= bytes[names[0]];
                bytes.Remove(names[0]);
                names.RemoveAt(0);
            }
            names.Add(name);
            bytes[name] = b;
            all += b;
            return true;
        }
    }

    /// <summary>Keeps the pop-up's images on the unit while its page goes on. A page needs a new image now and then, and the unit makes room for it: then those that are left are drawn once more
    /// before the missing ones are sent, so that the page's old images go and not the pop-up's.</summary>
    public sealed class SendAhead
    {
        private readonly UnitImages unit;
        private readonly int gapMs, afterMs;
        private List<string> todo = new List<string>();
        private int at;

        /// <summary>gapMs: the page gets that much time between two turns. afterMs: so long after Wait, and after everything was there, nothing is sent.</summary>
        public SendAhead(UnitImages unit, int gapMs, int afterMs) { this.unit = unit; this.gapMs = gapMs; this.afterMs = afterMs; }

        /// <summary>After a pop-up the driver may turn the switch again: the next images are sent this soon.</summary>
        public const int AfterFilmMs = 1000;

        /// <summary>The screen has just come up.</summary>
        public void Wait(int tick) { Wait(tick, afterMs); }

        /// <summary>For so long nothing is sent.</summary>
        public void Wait(int tick, int ms) { todo.Clear(); at = unchecked(tick + ms - gapMs); }

        /// <summary>Nothing is waited for. anew: other images are needed than a moment ago.</summary>
        public void Hurry(int tick, bool anew) { if (anew) todo.Clear(); at = unchecked(tick - gapMs); }

        /// <summary>Is there something to do now? want: the images of the next pop-up.</summary>
        public bool Due(List<string> want, int tick)
        {
            if (unchecked(tick - at) < gapMs) return false;
            if (todo.Count == 0)
            {
                List<string> missing = new List<string>();
                for (int i = 0; i < want.Count; i++) (unit.Has(want[i]) ? todo : missing).Add(want[i]);
                if (missing.Count == 0) todo.Clear();
                else todo.AddRange(missing);
            }
            if (todo.Count == 0) return false;
            at = tick;
            return true;
        }

        /// <summary>The image to draw next; null: none is left.</summary>
        public string Next { get { return todo.Count == 0 ? null : todo[0]; } }
        /// <summary>It has been drawn, or cannot be. After the last one the page is left alone for a while, whatever goes missing.</summary>
        public void Done(int tick) { todo.RemoveAt(0); if (todo.Count == 0) Wait(tick); }
    }
}
