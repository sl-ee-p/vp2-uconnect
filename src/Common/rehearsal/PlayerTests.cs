// PopupPlayer as the apps use it, against the stand-ins: loading, sending ahead, the events of the engine, and what is still held afterwards. args[0]: the folder with the pictures.
using System;
using System.Collections.Generic;
using System.Threading;
using Continental.GUI;
using Continental.GUI.Resources;
using Media.Core;
using NavLink.Core;
using NavLink.Tests;
using Vp2Common;

namespace Rehearsal
{
    public static class PlayerTests
    {
        static readonly GraphicsContext gfx = new GraphicsContext();
        static readonly List<string> log = new List<string>();
        static readonly List<DrawOp> page = new List<DrawOp>(new DrawOp[] { Draw.Img("dr_background_n", 0, 0, 400, 240) });
        static readonly ImageResource background = new ImageResource(new System.Drawing.Bitmap(400, 240));
        static string Dir { get { return Environment.GetEnvironmentVariable("FILMS"); } }

        /// <summary>A widget: ticks every 250 ms, paints what the player gives it, and counts.</summary>
        sealed class Widget
        {
            public readonly PopupPlayer Pops = new PopupPlayer(Dir, 1500, new LogLine(delegate(string s) { lock (log) log.Add(s); }));
            public int Tick = 1000, Late, Films;
            public readonly List<string> Shown = new List<string>();
            readonly Canvas canvas = new Canvas();

            public Widget() { ImageResource.Clear(); ImageResource.Sent = 0; lock (log) log.Clear(); Pops.Back(Tick); }

            public void Paint()
            {
                List<DrawOp> ops = Pops.Over(delegate { return page; }, Tick);
                canvas.Show(ops, Tick);
                foreach (DrawOp o in canvas.Paint(Area.Whole))
                {
                    if (o.Kind != DrawKind.Image) continue;
                    int before = ImageResource.Sent;
                    if (!Pops.Draw(gfx, o)) { background.Draw(gfx, 0, 0); continue; }
                    Films++;
                    Late += ImageResource.Sent - before;
                    if (Shown.Count == 0 || Shown[Shown.Count - 1] != o.Image) Shown.Add(o.Image);
                }
                Pops.Painted(100);
            }

            /// <summary>The page stands for so long, or pop-ups play, until `until` says so. Returns whether it did.</summary>
            public bool Go(int ms, Func<bool> until)
            {
                for (int end = Tick + ms; Tick < end; )
                {
                    if (until != null && until()) return true;
                    if (Pops.On) { Paint(); Tick += 100; continue; }
                    if (Pops.Send(Tick))
                    {
                        int spent = ImageResource.SpentMs;
                        Pops.SendNow(gfx);
                        Tick += ImageResource.SpentMs - spent;
                        if (Pops.Urgent) { Tick += 60; continue; }
                    }
                    Paint();
                    Tick += 250;
                    Thread.Sleep(5);                                      // the pictures are read by a real thread
                }
                return until != null && until();
            }
        }

        /// <summary>The films of Dynamic and All Weather, and the page.</summary>
        static bool AllThere() { return ImageResource.Sent >= 33; }

        static bool Logged(string part) { lock (log) return log.Exists(delegate(string s) { return s.Contains(part); }); }

        [Test]
        public static void TheFilmsOfTheSwitchAreSentAheadAndPlayWithoutSending()
        {
            Widget w = new Widget();
            w.Pops.Feed(DnaMode.Natural, w.Tick);
            Assert.True(w.Go(600000, new Func<bool>(AllThere)), "Dynamic and All Weather: " + string.Join("|", log.ToArray()));
            foreach (DnaMode m in new DnaMode[] { DnaMode.Dynamic, DnaMode.Natural, DnaMode.AllWeather, DnaMode.Natural, DnaMode.Dynamic })
            {
                w.Pops.Feed(m, w.Tick);
                w.Late = 0;
                Assert.True(w.Pops.On, m + " at once");
                w.Go(3000, null);
                Assert.Equal(0, w.Late, m + ": images sent while it played");
                Assert.False(w.Pops.On, m + " is over");
                int sent = ImageResource.Sent;
                w.Go(20000, null);
                Assert.True(ImageResource.Sent - sent <= 32, "the next ones, each once: " + (ImageResource.Sent - sent));
                sent = ImageResource.Sent;
                w.Go(60000, null);
                Assert.Equal(sent, ImageResource.Sent, "and then nothing more");
            }
        }

        [Test]
        public static void TurnedBeforeThePicturesAreReadNothingIsShown()
        {
            Widget w = new Widget();
            w.Pops.Feed(DnaMode.Natural, w.Tick);
            w.Pops.Feed(DnaMode.Dynamic, w.Tick);
            w.Paint();
            Assert.True(!w.Pops.On && w.Films == 0 && Logged("not read yet"), "better none than an empty screen");
        }

        [Test]
        public static void WarmComesWhenItsPicturesAreThereAndItsMemoryIsGivenBack()
        {
            Widget w = new Widget();
            w.Pops.Feed(DnaMode.Natural, w.Tick);
            w.Go(600000, new Func<bool>(AllThere));
            for (int time = 1; time <= 2; time++)
            {
                int began = w.Tick;
                w.Pops.Warm();
                w.Late = 0;
                w.Shown.Clear();
                Assert.True(w.Go(600000, delegate { return w.Pops.On; }) && w.Tick - began < 20000, "comes within some seconds: " + (w.Tick - began));
                w.Go(4000, null);
                Assert.Equal(0, w.Late, "nothing sent while it played");
                Assert.True(!w.Pops.On && w.Shown.Contains("ev_warm_00") && w.Shown.Contains("ev_warm_13a"), "played to its end: " + string.Join(" ", w.Shown.ToArray()));
                w.Pops.Feed(DnaMode.Natural, w.Tick);
                w.Go(30000, null);
                w.Pops.Feed(time == 1 ? DnaMode.Dynamic : DnaMode.AllWeather, w.Tick);
                w.Late = 0;
                w.Go(3000, null);
                Assert.Equal(0, w.Late, "the films of the switch are there again");
                w.Pops.Feed(DnaMode.Natural, w.Tick);
                w.Go(30000, null);
            }
        }

        [Test]
        public static void TheTurboIsReadWhileItIsHotAndThereWithinASecondOrTwo()
        {
            Widget w = new Widget();
            w.Pops.Feed(DnaMode.Natural, w.Tick);
            w.Pops.Cool(true, -1, w.Tick);
            w.Go(600000, delegate { return AllThere() && Logged("film turbo: 18 pictures"); });
            int parked = w.Tick, left = 40;
            Assert.True(w.Go(5000, delegate { w.Pops.Cool(true, 40, w.Tick); return w.Pops.On; }), "comes");
            Assert.True(w.Tick - parked < 2500, "after " + (w.Tick - parked) + " ms");
            w.Late = 0;
            int began = w.Tick;
            w.Go(60000, delegate { left = 40 - (w.Tick - began) / 1000; w.Pops.Cool(left > 0, Math.Max(0, left), w.Tick); return !w.Pops.On; });
            Assert.True(w.Tick - began > 40000 && w.Tick - began < 46000 && w.Late == 0, "until it is cool: " + (w.Tick - began) + " ms, sent meanwhile " + w.Late);
            Assert.True(w.Shown.Contains("ev_turbo_00") && w.Shown.Contains("ev_turbo_17a"), "from orange to dark");
            w.Pops.Cool(false, -1, w.Tick);
            w.Go(30000, null);
            w.Pops.Feed(DnaMode.AllWeather, w.Tick);
            w.Late = 0;
            w.Go(3000, null);
            Assert.Equal(0, w.Late, "the films of the switch are there again");
            w.Pops.Feed(DnaMode.Natural, w.Tick);
            w.Go(5000, null);
            lock (log) log.Clear();
            w.Pops.Cool(true, -1, w.Tick);
            Assert.True(w.Go(600000, delegate { return Logged("film turbo: 18 pictures"); }), "read anew the next time: its memory had been given back");
        }

        [Test]
        public static void ATouchOrAnotherScreenEndsTheTurbosForThisStop()
        {
            Widget w = new Widget();
            w.Pops.Feed(DnaMode.Natural, w.Tick);
            w.Pops.Cool(true, 50, w.Tick);
            Assert.True(w.Go(600000, delegate { w.Pops.Cool(true, 50, w.Tick); return w.Pops.On; }), "comes");
            w.Pops.Close();
            Assert.False(w.Go(10000, delegate { w.Pops.Cool(true, 40, w.Tick); return w.Pops.On; }), "touched: stays away");
            w.Pops.Forget();
            w.Pops.Back(w.Tick);
            ImageResource.Clear();
            Assert.True(w.Go(600000, delegate { w.Pops.Cool(true, 30, w.Tick); return w.Pops.On; }), "DRIVE opened again: it is still hot");
        }

        [Test]
        public static void ParkingRadarTakesPriorityOverDnaAndTouchDismissesForThisEngagement()
        {
            Widget w = new Widget();
            w.Pops.Feed(DnaMode.Natural, w.Tick);
            w.Go(600000, new Func<bool>(AllThere));

            // Turn DNA switch so Dynamic plays, then shift into Reverse: parking radar overrides at once
            w.Pops.Feed(DnaMode.Dynamic, w.Tick);
            Assert.True(w.Pops.FilmOn && !w.Pops.ParkingOn, "DNA playing first");
            w.Pops.Park(new ParkingState(true, true, true, false, true, true, 4, 9), true, "21:34");
            Assert.True(w.Pops.ParkingOn && w.Pops.On && !w.Pops.FilmOn, "parking radar takes priority");
            List<DrawOp> ops = w.Pops.Over(delegate { return page; }, w.Tick);
            Assert.True(ops.Exists(delegate(DrawOp o) { return o.Image == "pk_ground_n"; }), "draws the car from behind");
            Assert.True(ops.Exists(delegate(DrawOp o) { return o.Image == "pk_l4_n"; }), "draws left close");
            Assert.True(ops.Exists(delegate(DrawOp o) { return o.Image == "pk_r9_n"; }), "draws right far");
            Assert.False(w.Pops.Send(w.Tick), "never sends ahead while reversing");

            // Touch dismisses for this reverse engagement
            w.Pops.Close();
            Assert.False(w.Pops.ParkingOn, "dismissed on touch");
            w.Pops.Park(new ParkingState(true, true, true, false, true, true, 1, 1), true, "21:34");
            Assert.False(w.Pops.ParkingOn, "stays dismissed while still in reverse");

            // Leave reverse and re-enter: radar re-arms and opens again
            w.Pops.Park(ParkingState.Off, true, "21:34");
            w.Pops.Park(new ParkingState(true, true, true, false, false, false, 15, 15), true, "21:34");
            Assert.True(w.Pops.ParkingOn, "re-arms on next reverse");
            w.Pops.Park(ParkingState.Off, true, "21:34");
            Assert.False(w.Pops.On, "back to page");
        }

        /// <summary>The films nearly fill the unit's memory for images, so the radar pushes some of them out. They are sent again behind the page.</summary>
        [Test]
        public static void AfterTheRadarTheFilmsAreBackSoonAndPlayWithoutSending()
        {
            Widget w = new Widget();
            w.Pops.Feed(DnaMode.Natural, w.Tick);
            Assert.True(w.Go(600000, new Func<bool>(AllThere)), "pre-warmed");
            Dictionary<string, ImageResource> radar = new Dictionary<string, ImageResource>();
            int first = 0, most = 0;
            foreach (int raw in new int[] { 15, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1, 1, 2, 3 })
            {
                w.Pops.Park(new ParkingState(true, true, true, false, true, true, raw, raw), true, "21:34");
                int spent = ImageResource.SpentMs;
                foreach (DrawOp o in w.Pops.Over(delegate { return page; }, w.Tick))
                {
                    if (o.Kind != DrawKind.Image) continue;
                    Assert.False(w.Pops.Draw(gfx, o), "the radar's pictures are the app's own");
                    if (!radar.ContainsKey(o.Image)) radar[o.Image] = new ImageResource(new System.Drawing.Bitmap(o.W, o.H));
                    radar[o.Image].Draw(gfx, o.X, o.Y);
                }
                spent = ImageResource.SpentMs - spent;
                if (raw == 15) first = spent; else most = Math.Max(most, spent);
                w.Tick += 300;
            }
            Assert.True(first <= 150 && most <= 40, "it comes up in " + first + " ms and follows in " + most);
            w.Pops.Park(ParkingState.Off, true, "21:34");
            int sent = ImageResource.Sent, before = w.Tick, last = w.Tick;
            w.Go(30000, delegate { if (ImageResource.Sent != sent) { sent = ImageResource.Sent; last = w.Tick; } return false; });
            Console.WriteLine("radar: up in " + first + " ms, a step " + most + " ms at most; the films are back after " + (last - before) + " ms");
            Assert.True(last > before, "some were pushed out");
            Assert.True(last - before < 9000, "the films are back after " + (last - before) + " ms");
            w.Pops.Feed(DnaMode.Dynamic, w.Tick);
            w.Late = 0;
            w.Go(3000, null);
            Assert.Equal(0, w.Late, "sent while it played");
        }

        [Test]
        public static void BackWithoutClearingCacheSkipsReUploadAfterFactoryScreen()
        {
            Widget w = new Widget();
            w.Pops.Feed(DnaMode.Natural, w.Tick);
            Assert.True(w.Go(600000, new Func<bool>(AllThere)), "pre-warmed");
            int sentBefore = ImageResource.Sent;

            // Simulated return from Factory Radio/Phone/Settings: CAFE cache stayed intact
            w.Pops.Forget();
            w.Pops.Back(w.Tick, false);
            w.Go(20000, null);
            Assert.Equal(sentBefore, ImageResource.Sent, "zero images re-uploaded");

            // Turning DNA still plays with zero late sends
            w.Pops.Feed(DnaMode.Natural, w.Tick);
            w.Pops.Feed(DnaMode.Dynamic, w.Tick);
            w.Late = 0;
            Assert.True(w.Pops.On, "plays immediately");
            w.Go(3000, null);
            Assert.Equal(0, w.Late, "zero late sends after factory screen return");
        }
    }
}
