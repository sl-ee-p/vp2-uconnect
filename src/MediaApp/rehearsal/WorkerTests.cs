// MediaWorker with real threads and real time (docs/59 §8): starts, stops, hung factory calls, exit.
using System;
using System.Collections.Generic;
using System.Threading;
using Media.Core;
using NavLink.Tests;
using Vp2Fake;
using Vp2Media;

namespace Rehearsal
{
    public static class WorkerTests
    {
        static List<string> log;

        static MediaWorker New()
        {
            Rig.Fresh();
            FakeClock.Manual = false;
            World.Tracks = 9; World.TrackNo = 1;
            log = new List<string>();
            return new MediaWorker(FakeWin.Create(), new LogLine(delegate(string s) { lock (log) log.Add(s); }), new FakeDecoder());
        }

        static bool Within(int ms, Func<bool> done)
        {
            int t0 = Environment.TickCount;
            while (Environment.TickCount - t0 < ms) { if (done()) return true; Thread.Sleep(10); }
            return done();
        }

        [Test]
        public static void WorkerShowsWaitingWhenItHadToBeStartedAnew()
        {
            MediaWorker w = New();
            w.Start();
            Assert.True(Within(2000, delegate { return w.Frame.Media.Counter == "1 di 9"; }), "track 1");
            w.Stop("test");
            Assert.True(w.Join(2000), "ends");
            World.TrackNo = 5;
            World.HangMs = 300;                                         // the first call after reopening is slow
            w.Start();
            Assert.Equal(MediaScreen.Waiting, w.Frame.Media.Kind, "not track 1 while track 5 plays");
            Assert.True(Within(2000, delegate { return w.Frame.Media.Counter == "5 di 9"; }), "track 5");
            w.Stop("test");
            w.Join(2000);
        }

        /// <summary>The focus goes to a popup and comes back (MediaApp: OnDeactivate, timer, OnActivated).</summary>
        [Test]
        public static void WorkerWaitsWhileAwayAndKeepsTheSong()
        {
            MediaWorker w = New();
            w.Start();
            Assert.True(Within(2000, delegate { return w.Frame.Media.Counter == "1 di 9" && World.Clients == 2; }), "track 1");
            w.PauseSoon(Environment.TickCount);
            w.Start();
            w.Check(unchecked(Environment.TickCount + MediaWorker.LeaveMs));
            World.TrackNo = 2;
            Assert.True(Within(2000, delegate { return w.Frame.Media.Counter == "2 di 9"; }), "a short flap changes nothing");
            w.PauseSoon(Environment.TickCount);
            w.Check(unchecked(Environment.TickCount + MediaWorker.LeaveMs));
            Thread.Sleep(700);                                          // the turn that was under way
            int reads = World.Reads;
            World.TrackNo = 5;
            Thread.Sleep(1500);
            Assert.Equal(reads, World.Reads, "nothing is read while another screen is there");
            w.Check(unchecked(Environment.TickCount + Heartbeat.StallMs * 2));
            Assert.Equal("Track 2 di 9", w.Frame.Media.Kind + " " + w.Frame.Media.Counter, "the picture stays, and waiting is not hanging");
            Assert.False(w.Post(new Command(AppCommand.Next, 0)), "no commands from behind");
            Assert.Equal(2, World.Clients, "still registered");
            int t0 = Environment.TickCount;
            w.Start();
            Assert.Equal(MediaScreen.Track, w.Frame.Media.Kind, "no loading screen");
            Assert.True(Within(400, delegate { return w.Frame.Media.Counter == "5 di 9"; }), "and what plays now follows at once");
            w.PauseSoon(Environment.TickCount);
            w.Check(unchecked(Environment.TickCount + MediaWorker.LeaveMs));
            Thread.Sleep(700);
            w.Stop("exit");
            Assert.True(w.Join(2000), "ends from the pause too");
            Assert.Equal(0, World.Clients, "nothing left registered");
        }

        /// <summary>The unit starts the app with itself (AUTO): the radio plays, then the phone connects. On 2026-12-25 the app went to
        /// Bluetooth then, without having been on the screen.</summary>
        [Test]
        public static void WorkerStartedByTheUnitLeavesTheRadioAloneUntilItIsSeen()
        {
            MediaWorker w = New();
            World.Source = Rig.Fm;
            w.WaitUntilSeen();
            w.Start();
            w.Start();                                                  // "activated", though nothing is on the screen
            w.PauseSoon(Environment.TickCount);
            w.Start();
            w.Check(unchecked(Environment.TickCount + MediaWorker.LeaveMs));
            Thread.Sleep(1500);
            w.Check(unchecked(Environment.TickCount + Heartbeat.StallMs * 2));
            Assert.Equal(0, World.Reads, "nothing is read");
            Assert.Equal(0, World.Commands.Count, "nothing is sent");
            Assert.Equal(MediaScreen.Waiting, w.Frame.Media.Kind, "waiting is not hanging");
            w.Start();                                                  // the driver opens it: activated, then painted
            w.Seen();
            w.Seen();
            Assert.True(Within(2000, delegate { return World.Commands.Count > 0; }), "now it goes to Bluetooth");
            Assert.True(Within(2000, delegate { return World.Clients == 2; }), "and registers");
            w.Stop("exit");
            Assert.True(w.Join(2000), "ends");
            w = New();
            w.WaitUntilSeen();
            w.Start();
            Thread.Sleep(100);
            w.Stop("exit");                                             // LIVE is opened before the app ever was
            Assert.True(w.Join(2000), "ends unseen");
            Assert.Equal(0, World.Clients, "nothing left registered");
        }

        [Test]
        public static void WorkerNeverPutsTwoThreadsIntoTheSdk()
        {
            MediaWorker w = New();
            for (int i = 0; i < 40; i++)
            {
                if (i % 5 == 0) World.HangMs = 60;
                w.Start();
                Thread.Sleep(i % 7 * 5);
                w.Stop("test");
            }
            w.Start();
            Assert.True(Within(4000, delegate { return w.Frame.Media.Kind == MediaScreen.Track; }), "works after 40 quick restarts");
            w.Stop("test");
            Assert.True(w.Join(2000), "ends");
            Assert.Equal(1, World.MaxThreads, "one thread at a time");
            Assert.Equal(0, World.Clients, "nothing left registered");
        }

        [Test]
        public static void WorkerThatHangsIsReportedAndRecovers()
        {
            MediaWorker w = New();
            w.Start();
            Assert.True(Within(2000, delegate { return w.Frame.Media.Kind == MediaScreen.Track; }), "playing");
            w.Check(Environment.TickCount);
            Assert.Equal(MediaScreen.Track, w.Frame.Media.Kind, "healthy");
            World.HangMs = 1500;
            Thread.Sleep(700);                                          // now inside the hung call
            w.Check(unchecked(Environment.TickCount + Heartbeat.StallMs + 1));   // the GUI timer, 8 s on
            Assert.Equal(MediaScreen.NoService, w.Frame.Media.Kind, "says so, with the MEDIA key hint, instead of an old song");
            Assert.False(w.Join(100), "a hung call is not waited for longer than asked");
            Assert.True(Within(3000, delegate { return w.Frame.Media.Kind == MediaScreen.Track; }), "back by itself when the call returns");
            w.Stop("test");
            Assert.True(w.Join(2000), "ends");
        }

        [Test]
        public static void WorkerJoinWaitsForARunningFactoryCall()
        {
            MediaWorker w = New();
            w.Start();
            Within(2000, delegate { return w.Frame.Media.Kind == MediaScreen.Track; });
            World.HangMs = 800;
            Thread.Sleep(600);
            w.Stop("exit");
            Assert.True(w.Join(3000), "the call returned before the process may end");
            Assert.True(log[log.Count - 1].StartsWith("worker end"), log[log.Count - 1]);
        }
    }
}
