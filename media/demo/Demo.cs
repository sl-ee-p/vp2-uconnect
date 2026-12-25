// Demo drive (docs/59 §11): the app's own MediaEngine on a virtual clock, fed by a scripted unit, recorded frame by frame as JSON for
// media/demo/player.html (tools/make_demo.py). Shows every screen, also the ones that wait for their factory calls.
// Usage: Media.Demo.exe OUT.json
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Media.Core;
using NavLink.Core;

namespace Media.Demo
{
    sealed class Song
    {
        public string Title, Artist, Album;
        public int Seconds, Cover;      // Cover: colour scheme of the made-up picture, 0 = none
        public Song(string t, string ar, string al, int s, int cover) { Title = t; Artist = ar; Album = al; Seconds = s; Cover = cover; }
    }

    /// <summary>The scripted unit: what is playing now, and slow answers for titles and covers.</summary>
    sealed class Unit : IMediaFeed, IMetadataFeed, IRadioFeed, IArtFeed, IImageDecoder
    {
        public MediaReading Now = new MediaReading();
        public RadioReading Tuner = new RadioReading();
        public Song Song;
        public bool Titles;             // false: as the app is today
        public long StartedAt, Clock;   // of the song; the virtual time
        int asked, artAsked;
        long titleAt = -1, artAt = -1;
        string artAlbum;
        Song titleSong, artSong;

        public string LastError { get { return ""; } }

        public void Play(MediaSource s, Song song, int no, int count, int position)
        {
            Now = new MediaReading();
            Now.Source = s; Now.Deck = Deck.Play; Now.TrackNo = no; Now.TrackCount = count; Now.DurationS = song.Seconds;
            Song = song;
            StartedAt = Clock - position * 1000;
        }

        public MediaReading Poll()
        {
            MediaReading r = Now.Copy();
            if (Song != null && r.Deck == Deck.Play) Now.PositionS = r.PositionS = (int)((Clock - StartedAt) / 1000);
            return r;
        }

        public void Pause() { Now.Deck = Deck.Pause; }
        public void Resume() { Now.Deck = Deck.Play; StartedAt = Clock - Now.PositionS * 1000; }

        RadioReading IRadioFeed.Poll(bool active) { return Tuner.Copy(); }

        void IMetadataFeed.Reset() { titleAt = -1; }
        void IMetadataFeed.Resume(long nowMs) { titleAt = -1; }
        public void Request(int generation, MediaReading track, long nowMs) { if (Titles && Song != null && titleAt < 0) { asked = generation; titleSong = Song; titleAt = nowMs + 450; } }
        public void Hint(int hints, long nowMs) { }
        MetadataAnswer IMetadataFeed.Take(long nowMs)
        {
            if (titleAt < 0 || nowMs < titleAt) return null;
            titleAt = -1;
            MetadataAnswer a = new MetadataAnswer();
            a.Generation = asked; a.Exact = true; a.Title = titleSong.Title; a.Artist = titleSong.Artist; a.Album = titleSong.Album;
            return a;
        }

        void IArtFeed.Reset() { artAt = -1; }
        public void Request(int generation, string album, MediaSource source, long nowMs)
        {
            if (artAt < 0) { artAsked = generation; artAlbum = album; artSong = Song; artAt = nowMs + 400; }
        }
        ArtAnswer IArtFeed.Take(long nowMs)
        {
            if (artAt < 0 || nowMs < artAt) return null;
            artAt = -1;
            ArtAnswer a = new ArtAnswer();
            a.Generation = artAsked; a.Album = artAlbum;
            if (artSong.Cover > 0) a.Data = new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G', 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 140, 0, 0, 0, 140, (byte)artSong.Cover };
            return a;
        }

        /// <summary>Made-up covers: nobody's artwork.</summary>
        public Pixels Decode(byte[] data)
        {
            Pixels p = new Pixels(140, 140);
            for (int y = 0; y < 140; y++)
                for (int x = 0; x < 140; x++)
                {
                    int r, g, b;
                    if (data[24] == 1)        // a sun over the sea
                    {
                        double d = Math.Sqrt((x - 70) * (x - 70) + (y - 62) * (y - 62));
                        bool sea = y > 92;
                        r = sea ? 20 + (y - 92) : d < 30 ? 255 : 250 - y; g = sea ? 90 + (y % 8 < 3 ? 30 : 0) : d < 30 ? 214 : 120 - y / 3; b = sea ? 130 : d < 30 ? 120 : 90 + y / 2;
                    }
                    else                      // coloured stripes
                    {
                        int s = (x + y) / 28 % 5;
                        r = s == 0 ? 20 : s == 1 ? 238 : s == 2 ? 230 : s == 3 ? 40 : 245; g = s == 0 ? 33 : s == 1 ? 197 : s == 2 ? 57 : s == 3 ? 120 : 240; b = s == 0 ? 61 : s == 1 ? 66 : s == 2 ? 70 : s == 3 ? 160 : 225;
                    }
                    p.Argb[y * 140 + x] = unchecked((int)0xFF000000) | r << 16 | g << 8 | b;
                }
            return p;
        }
    }

    public static class Program
    {
        delegate void Step();
        sealed class Event { public int At; public Step Do; }

        static readonly StringBuilder Chapters = new StringBuilder();
        static readonly List<Event> Script = new List<Event>();
        static int cursor;

        static ImageBudget budget;

        /// <summary>A chapter counts as opening the app anew: the image budget starts again (docs/59 §8).</summary>
        static void Chapter(string it, string en) { Do(delegate { budget.Reset(); }); Chapters.Append(Chapters.Length > 0 ? "," : "").Append("{\"t\":").Append(cursor).Append(",\"it\":").Append(Q(it)).Append(",\"en\":").Append(Q(en)).Append('}'); }
        static void Do(Step s) { Event e = new Event(); e.At = cursor; e.Do = s; Script.Add(e); }
        static void Wait(int ms) { cursor += ms; }

        public static int Main(string[] args)
        {
            StringBuilder b = new StringBuilder("{");
            foreach (Lang L in new Lang[] { Lang.It, Lang.En })
            {
                ArtStore covers = new ArtStore();
                b.Append(L == Lang.It ? "\"it\":" : ",\"en\":").Append(Drive(L, covers));
                if (L != Lang.En) continue;
                b.Append(",\"covers\":{");
                for (int id = 1, n = 0; covers.Get(id) != null; id++) b.Append(n++ > 0 ? "," : "").Append('"').Append(id).Append("\":\"").Append(Rgb(covers.Get(id))).Append('"');
                b.Append('}');
            }
            b.Append(",\"chapters\":[").Append(Chapters).Append("],\"length\":").Append(cursor).Append('}');
            File.WriteAllText(args[0], b.ToString());
            return 0;
        }

        static string Rgb(Pixels p)
        {
            byte[] d = new byte[p.Argb.Length * 3];
            for (int i = 0; i < p.Argb.Length; i++) { d[i * 3] = (byte)(p.Argb[i] >> 16); d[i * 3 + 1] = (byte)(p.Argb[i] >> 8); d[i * 3 + 2] = (byte)p.Argb[i]; }
            return Convert.ToBase64String(d);
        }

        static string Drive(Lang L, ArtStore covers)
        {
            Script.Clear(); Chapters.Length = 0; cursor = 0;
            Unit u = new Unit();
            DateTime local = new DateTime(2026, 6, 21, 18, 40, 0);
            Write(u, delegate(int h, int m) { local = new DateTime(2026, 6, 21, h, m, 0); });

            MediaEngine e = new MediaEngine(u, u, u, new MediaEvents(), null);
            e.UseArt(u, u, covers);
            e.Context.Language = L;
            ScreenPainter painter = new ScreenPainter(new UnitFont());
            budget = painter.Budget;
            StringBuilder b = new StringBuilder("[");
            int next = 0, frames = 0;
            string last = null;
            for (long t = 0; t < cursor;)
            {
                u.Clock = t;
                while (next < Script.Count && Script[next].At <= t) { Script[next++].Do(); e.Hurry(t); }
                if (e.Step(t, local))
                {
                    string ops = Ops(painter.Ops(e.Frame));
                    if (ops != last) b.Append(frames++ > 0 ? ",\n" : "").Append('[').Append(t).Append(',').Append(Q(e.Frame.Name)).Append(',').Append(ops).Append(']');
                    last = ops;
                }
                int sleep = e.SleepMs(t);
                if (next < Script.Count) sleep = Math.Max(1, Math.Min(sleep, (int)(Script[next].At - t)));
                t += sleep;
                local = local.AddMilliseconds(sleep);
            }
            return b.Append(']').ToString();
        }

        delegate void SetTime(int hour, int minute);

        /// <summary>The drive. Songs and stations are examples; texts on the screen come from the app.</summary>
        static void Write(Unit u, SetTime time)
        {
            Song mare1 = new Song("Onde lunghe", "I Faraglioni", "Estate al mare", 214, 1), mare2 = new Song("Ombrellone in terza fila", "I Faraglioni", "Estate al mare", 187, 1),
                 strada = new Song("Statale 36", "Quattro Ruote Band", "Notte in autostrada", 243, 2), senza = new Song("Curva dopo curva", "Duo Biscione", "Passo del Giovo", 201, 0);

            Chapter("Chiavetta USB, com'è oggi", "USB stick, as it is today");
            Do(delegate { u.Now.Source = MediaSource.Usb; u.Now.Deck = Deck.Loading; u.Now.TrackCount = 0; }); Wait(3500);
            Do(delegate { u.Play(MediaSource.Usb, mare1, 3, 12, 41); }); Wait(6000);
            Do(delegate { u.Play(MediaSource.Usb, mare2, 4, 12, 0); }); Wait(5000);

            Chapter("Con titoli e copertine", "With titles and covers");
            Do(delegate { u.Titles = true; u.Play(MediaSource.Usb, mare1, 3, 12, 58); }); Wait(9000);
            Do(delegate { u.Play(MediaSource.Usb, mare2, 4, 12, 0); }); Wait(6000);
            Do(delegate { u.Play(MediaSource.Usb, strada, 5, 12, 0); }); Wait(9000);
            Do(delegate { u.Pause(); }); Wait(3000);
            Do(delegate { u.Resume(); }); Wait(2500);
            Do(delegate { u.Play(MediaSource.Usb, senza, 6, 12, 0); u.Now.Shuffle = u.Now.Repeat = true; }); Wait(7000);

            Chapter("Bluetooth", "Bluetooth");
            Do(delegate { u.Song = null; u.Now = new MediaReading(); u.Now.Source = MediaSource.Bluetooth; u.Now.Deck = Deck.Loading; u.Now.TrackCount = 0; }); Wait(3500);
            Do(delegate { u.Play(MediaSource.Bluetooth, strada, 0, 0, 20); }); Wait(6000);
            Do(delegate { u.Song = null; u.Now = new MediaReading(); u.Now.Source = MediaSource.Bluetooth; u.Now.Deck = Deck.Unloaded; }); Wait(3500);

            Chapter("Radio", "Radio");
            Do(delegate
            {
                u.Now = new MediaReading(); u.Now.Source = MediaSource.Radio; u.Now.AmFm = true;
                Station(u, 102500, "ESEMPIO1", "In onda: Statale 36 della Quattro Ruote Band, poi il traffico e il meteo", 10, 85);
                foreach (object[] p in new object[][] { new object[] { "Prova", 99700 }, new object[] { "ESEMPIO1", 102500 }, new object[] { "Demo FM", 104500 }, new object[] { "", 0 } })
                {
                    Preset x = new Preset(); x.Name = (string)p[0]; x.Frequency = (int)p[1]; x.Empty = x.Frequency == 0;
                    u.Tuner.Presets.Add(x);
                }
            }); Wait(17000);
            for (int i = 1; i <= 8; i++) { int f = 102500 + i * 250; Do(delegate { u.Tuner.Tuning = true; u.Tuner.Frequency = f; u.Tuner.Ps = u.Tuner.RadioText = null; }); Wait(250); }
            Do(delegate { u.Tuner.Tuning = false; }); Wait(1500);
            Do(delegate { Station(u, 104500, "Demo FM", "Musica senza pubblicità", 11, 55); }); Wait(6000);
            Do(delegate { u.Tuner.Band = Band.AM; Station(u, 576, null, null, -1, 30); }); Wait(4500);

            Chapter("Quando qualcosa manca", "When something is missing");
            Do(delegate { u.Now = new MediaReading(); u.Now.Source = MediaSource.Usb; u.Now.Deck = Deck.Stop; u.Now.TrackCount = 0; u.Now.NoFiles = true; }); Wait(3500);
            Do(delegate { u.Now = new MediaReading(); u.Now.Source = MediaSource.Usb; u.Now.Deck = Deck.Unloaded; }); Wait(3500);
            Do(delegate { u.Now = new MediaReading(); u.Now.ServiceOk = false; }); Wait(5500);

            Chapter("Dopo il tramonto", "After sunset");
            Do(delegate { time(21, 30); u.Play(MediaSource.Usb, mare1, 3, 12, 95); }); Wait(7000);
            Do(delegate { u.Play(MediaSource.Usb, senza, 6, 12, 30); }); Wait(6000);
            Do(delegate { u.Now = new MediaReading(); u.Now.Source = MediaSource.Radio; u.Now.AmFm = true; u.Tuner.Band = Band.FM; Station(u, 102500, "ESEMPIO1", "Buona notte e buon viaggio", 10, 85); }); Wait(8000);
        }

        static void Station(Unit u, int frequency, string ps, string text, int pty, int signal)
        {
            if (u.Tuner.Band == Band.Unknown) u.Tuner.Band = Band.FM;
            u.Tuner.Frequency = frequency; u.Tuner.Ps = ps; u.Tuner.RadioText = text; u.Tuner.Pty = pty; u.Tuner.Signal = signal;
        }

        /// <summary>[kind, x, y, w, h, colour | image | text, ...] per op: 0 rect, 1 image, 2 text, 3 line.</summary>
        static readonly UnitFont unitFont = new UnitFont();

        static string Ops(List<DrawOp> ops)
        {
            StringBuilder b = new StringBuilder("[");
            for (int i = 0; i < ops.Count; i++)
            {
                DrawOp o = ops[i];
                int k = o.Kind == DrawKind.Rect ? 0 : o.Kind == DrawKind.Image ? 1 : o.Kind == DrawKind.Text ? 2 : 3;
                b.Append(i > 0 ? "," : "").Append('[').Append(k).Append(',').Append(o.X).Append(',').Append(o.Y).Append(',').Append(o.W).Append(',').Append(o.H).Append(',');
                b.Append(k == 1 ? Q(o.Image) : "\"" + (o.Color & 0xFFFFFF).ToString("x6") + "\"");
                if (k == 2) b.Append(',').Append(o.FontPx).Append(',').Append(Q(o.Text)).Append(',').Append((int)o.Align).Append(',').Append(unitFont.Width(o.Text, o.FontPx));
                b.Append(']');
            }
            return b.Append(']').ToString();
        }

        static string Q(string s)
        {
            StringBuilder b = new StringBuilder("\"");
            foreach (char c in s) { if (c == '"' || c == '\\') b.Append('\\'); b.Append(c); }
            return b.Append('"').ToString();
        }
    }
}
