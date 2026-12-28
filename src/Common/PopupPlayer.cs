// PopupPlayer: the pop-ups in a widget of ours (docs/70 §3), the same in both apps. The widget gives it what the car says and its own picture, and paints what comes back; while nothing else
// happens it sends the images of the next pop-up ahead, a few at a time, hidden in a repaint of a small corner that the page then covers. GUI thread only.
using System;
using System.Collections.Generic;
using System.Drawing;
using Continental.GUI;
using Continental.GUI.Resources;
using Media.Core;
using NavLink.Core;

namespace Vp2Common
{
    internal sealed class PopupPlayer
    {
        public delegate List<DrawOp> Page();

        /// <summary>While a pop-up plays: how often the clock is asked for the next picture.</summary>
        public const int FilmTickMs = 30;
        /// <summary>Each turn of sending holds the page up for about 0.2 s, or for SendNowMs of small images.</summary>
        private const int SendGapMs = 350, SendNowMs = 70;
        /// <summary>A draw that takes longer has sent the image (about 140 ms a whole one), a shorter one found it there (1 to 3 ms).</summary>
        private const int SentMs = 12;
        public static readonly Rectangle Corner = new Rectangle(0, 0, 8, 8);

        private readonly LogLine log;
        private readonly Lang lang;
        private readonly DnaPopup popup;
        private readonly FilmImages films;
        private readonly UnitImages unit = new UnitImages();
        private readonly SendAhead ahead;
        private readonly MonoClock clock = new MonoClock();
        private bool sending;
        private int sent, sentMs;
        private PopupKind playing, sendingFor;      // sendingFor: the event whose images are on their way; None: those of the switch
        private int played, slowest, late;       // of the pop-up on the screen: pictures painted, the longest repaint, images that had to be sent while it played
        private ParkingState parking = ParkingState.Off;
        private bool parkDismissed, parkNight, parked;       // parked: the radar was in the last picture
        private string parkClock = "";

        /// <summary>dir: the folder with the pictures. afterMs: how long the page is left alone after it has come up.</summary>
        public PopupPlayer(string dir, int afterMs, LogLine log) : this(dir, afterMs, Lang.It, log) { }

        public PopupPlayer(string dir, int afterMs, Lang lang, LogLine log)
        {
            this.log = log;
            this.lang = lang;
            popup = new DnaPopup(lang);
            films = new FilmImages(dir, log);
            ahead = new SendAhead(unit, SendGapMs, afterMs);
        }

        /// <summary>The rear parking radar is on the screen (takes priority over DNA/engine films).</summary>
        public bool ParkingOn { get { return parking != null && parking.Active && !parkDismissed; } }

        /// <summary>An animated DNA or engine film is on the screen (needs FilmTickMs ticks).</summary>
        public bool FilmOn { get { return !ParkingOn && popup.Shown != PopupKind.None; } }

        /// <summary>Any pop-up (parking radar or film) is on the screen.</summary>
        public bool On { get { return ParkingOn || popup.Shown != PopupKind.None; } }

        /// <summary>Rear parking radar state, as often as the car is read.</summary>
        public void Park(ParkingState state, bool night, string clock)
        {
            ParkingState next = state ?? ParkingState.Off;
            bool wasOn = ParkingOn;
            if (!next.Active) parkDismissed = false;
            parking = next;
            parkNight = night;
            parkClock = clock ?? "";
            if (ParkingOn && popup.Shown != PopupKind.None) popup.Close();
            if (!wasOn && ParkingOn) log("parking radar on");
            else if (wasOn && !ParkingOn) log("parking radar off");
        }

        /// <summary>What the car says, as often as it is new.</summary>
        public void Feed(DnaMode m, int tick) { popup.Feed(m, clock.Read(tick)); }

        /// <summary>The engine has just become warm.</summary>
        public void Warm() { popup.Warm(); }

        /// <summary>hot: the turbo is, so that its pop-up may be needed any moment. seconds: as DnaPopup.Cool.</summary>
        public void Cool(bool hot, int seconds, int tick)
        {
            if (hot) films.Load(PopupKind.Turbo);
            popup.Cool(seconds, clock.Read(tick));
            if (!hot && popup.Wanted != PopupKind.Turbo && popup.Shown != PopupKind.Turbo) Drop(PopupKind.Turbo);
        }

        private void Drop(PopupKind k) { foreach (string s in films.Drop(k)) unit.Orphan(s); }

        /// <summary>The turbo's pop-up cannot wait: the driver is about to switch the engine off. The page gets no time between two turns of Send.</summary>
        public bool Urgent { get { return popup.Wanted == PopupKind.Turbo && !On; } }

        /// <summary>A touch.</summary>
        public void Close()
        {
            if (ParkingOn) { parkDismissed = true; log("parking radar dismissed"); return; }
            popup.Close();
        }

        /// <summary>Our screen is back.</summary>
        public void Back(int tick) { Back(tick, true); }

        /// <summary>Our screen is back. clearCache=false skips 7-9 s re-upload when returning from Factory Radio/Phone/Settings (docs/71 Track 2.3).</summary>
        public void Back(int tick, bool clearCache)
        {
            sending = false;
            if (clearCache) unit.Clear();          // gone only if another 3rd-party app drew meanwhile (docs/33 §2, docs/69 H17)
            ahead.Wait(tick);
        }

        /// <summary>Another screen is in front.</summary>
        public void Forget()
        {
            parking = ParkingState.Off;
            parkDismissed = false;
            popup.Forget();
            playing = PopupKind.None;
            Drop(PopupKind.Warm);
        }

        /// <summary>The page, or the pop-up over it. Also notices that one begins or has ended.</summary>
        public List<DrawOp> Over(Page page, int tick)
        {
            if (ParkingOn)
            {
                parked = true;
                if (playing != PopupKind.None)
                {
                    log("film " + DnaPopup.Film(playing).Name + ": " + played.ToString() + " pictures, slowest " + slowest.ToString() + " ms, " + late.ToString() + " images sent while it played");
                    if (playing == PopupKind.Warm) Drop(playing);
                    playing = PopupKind.None;
                    played = slowest = late = 0;
                    ahead.Wait(tick, SendAhead.AfterFilmMs);
                }
                return ParkingLayout.Render(parking, parkNight, parkClock, lang);
            }
            if (parked) { parked = false; ahead.Wait(tick, SendAhead.AfterFilmMs); }      // its pictures have pushed out some of the films'
            long now = clock.Read(tick);
            if (popup.Shown != playing && popup.Shown != PopupKind.None && !films.Has(popup.Shown))
            {
                log("film " + DnaPopup.Film(popup.Shown).Name + ": pictures not read yet");         // turned in the first seconds: better none than an empty screen
                popup.Close();
            }
            List<DrawOp> ops = popup.Covers(now) ? popup.Over(null, now) : popup.Over(page(), now);
            if (popup.Shown == playing) return ops;
            if (playing != PopupKind.None)
                log("film " + DnaPopup.Film(playing).Name + ": " + played.ToString() + " pictures, slowest " + slowest.ToString() + " ms, " + late.ToString() + " images sent while it played");
            if (playing == PopupKind.Warm) Drop(playing);                    // once a trip
            playing = popup.Shown;
            played = slowest = late = 0;
            ahead.Wait(tick, SendAhead.AfterFilmMs);
            return ops;
        }

        /// <summary>The page stands still, and nobody needs it now. True: repaint Corner, and call SendNow in that paint.</summary>
        public bool Send(int tick)
        {
            if (sending || On) return false;
            if (popup.Wanted != sendingFor && popup.Wanted == PopupKind.None) ahead.Wait(tick, SendAhead.AfterFilmMs);
            else if (popup.Wanted != sendingFor || Urgent) ahead.Hurry(tick, popup.Wanted != sendingFor);
            sendingFor = popup.Wanted;
            List<string> need = popup.Ahead();
            if (sendingFor != PopupKind.None)
            {
                films.Load(sendingFor);
                if (!films.Read(sendingFor)) return false;
                if (!films.Has(sendingFor)) { log("film " + DnaPopup.Film(sendingFor).Name + ": pictures missing"); popup.GiveUp(); return false; }
                if (need.TrueForAll(unit.Has)) { popup.Begin(clock.Read(tick)); return false; }
            }
            if (!ahead.Due(need, tick)) return false;
            for (PopupKind k = PopupKind.Natural; k <= PopupKind.AllWeather; k++) films.Load(k);
            sending = sendingFor != PopupKind.None || films.Read(PopupKind.AllWeather);
            return sending;
        }

        /// <summary>Inside a paint, before the page: images that are there already are only drawn (so the unit keeps them), others are sent until SendNowMs are over: one large or some small ones.</summary>
        public void SendNow(GraphicsContext gfx)
        {
            if (!sending || On) return;
            sending = false;
            int began = Environment.TickCount;
            while (ahead.Next != null && unchecked(Environment.TickCount - began) < SendNowMs)
            {
                ImageResource img = films.Get(ahead.Next);
                if (img != null)
                {
                    int t0 = Environment.TickCount;
                    img.Draw(gfx, 0, 0);
                    int ms = unchecked(Environment.TickCount - t0);
                    unit.Drawn(ahead.Next, img.Width, img.Height);
                    if (ms > SentMs) { sent++; sentMs += ms; }
                }
                ahead.Done(Environment.TickCount);
                if (ahead.Next == null && sent > 0) { log("images ready, " + sent.ToString() + " sent in " + sentMs.ToString() + " ms"); sent = sentMs = 0; }
            }
        }

        /// <summary>Draws one of the pop-ups' images. False: it is not one, but the page's own.</summary>
        public bool Draw(GraphicsContext gfx, DrawOp op)
        {
            if (!op.Image.StartsWith("dna_") && !op.Image.StartsWith("ev_")) { unit.Drawn(op.Image, op.W, op.H); return false; }
            ImageResource img = films.Get(op.Image);
            if (img == null) return true;
            int t0 = Environment.TickCount;
            img.Draw(gfx, op.X, op.Y);
            unit.Drawn(op.Image, op.W, op.H);
            if (unchecked(Environment.TickCount - t0) > SentMs) late++;
            return true;
        }

        /// <summary>A picture is on the screen, ms after its paint began. True: a pop-up plays, and its next picture may be due already.</summary>
        public bool Painted(int ms)
        {
            if (playing == PopupKind.None) return false;
            played++;
            slowest = Math.Max(slowest, ms);
            return true;
        }
    }
}
