// Client state machine: handshake, sequence handling, staleness, reconnection, versions.
// Uses a scripted in-process phone and a virtual millisecond clock.
using System;
using System.Text;
using NavLink.Core;

namespace NavLink.Tests
{
    sealed class Rig
    {
        public readonly NavLinkClient C;
        public long Now;
        public Request Last;

        public Rig() : this(new ClientConfig()) { }
        public Rig(ClientConfig cfg) { C = new NavLinkClient(cfg); C.Start(0); }

        public Request Tick() { Last = C.Tick(Now); return Last; }

        /// <summary>Advance in 10 ms steps until a request is issued (or limit).</summary>
        public Request NextRequest(long limitMs)
        {
            long end = Now + limitMs;
            while (Now <= end)
            {
                Request r = Tick();
                if (r != null) return r;
                Now += 10;
            }
            return null;
        }

        public void Reply(int status, string body)
        {
            C.OnResponse(Last.Id, Now, status, body == null ? null : Encoding.UTF8.GetBytes(body));
        }

        public static string Hello(string sid) { return "{\"t\":\"hello\",\"v\":1,\"sid\":\"" + sid + "\",\"poll\":1000}"; }

        public static string State(string sid, int seq, int age, int dist)
        {
            return "{\"t\":\"state\",\"v\":1,\"sid\":\"" + sid + "\",\"seq\":" + seq + ",\"age\":" + age
                + ",\"st\":1,\"man\":7,\"dist\":" + dist + ",\"road\":\"Via Roma\",\"rd\":5000,\"rt\":600,\"eta\":700}";
        }

        public void Handshake(string sid)
        {
            Request r = NextRequest(10000);
            Assert.True(r != null && r.IsHello, "hello request");
            Reply(200, Hello(sid));
        }

        public ClientSnapshot Snap() { return C.Snapshot(Now); }
    }

    public static class ClientTests
    {
        const string Sid = "a1b2c3d4";

        [Test]
        public static void HandshakeThenPollsAtInterval()
        {
            Rig r = new Rig();
            Request h = r.Tick();
            Assert.True(h.IsHello, "first request is hello");
            Assert.Equal("/navlink/hello?min=1&max=1", h.PathAndQuery, "hello path");
            Assert.Equal(LinkState.Connecting, r.Snap().Link, "connecting before reply");
            r.Now = 40; r.Reply(200, Rig.Hello(Sid));
            Assert.Equal(LinkState.Connected, r.Snap().Link, "connected after hello");
            Request s1 = r.Tick();
            Assert.Equal("/navlink/state?v=1&sid=" + Sid, s1.PathAndQuery, "state path, sent at once");
            r.Now = 60; r.Reply(200, Rig.State(Sid, 1, 0, 500));
            r.Now = 1030; Assert.Null(r.Tick(), "no request before poll interval");
            r.Now = 1040; Assert.NotNull(r.Tick(), "request at sent+poll");
            Assert.Equal(1, r.C.Counters.SessionsStarted, "one session");
        }

        [Test]
        public static void OnlyOneOutstandingRequest()
        {
            Rig r = new Rig();
            r.Tick();
            for (int i = 0; i < 20; i++) { r.Now += 100; Assert.Null(r.C.Tick(r.Now), "no second request while waiting"); }
        }

        [Test]
        public static void SequenceDuplicatesAndOutOfOrder()
        {
            Rig r = new Rig();
            r.Handshake(Sid);
            r.NextRequest(2000); r.Reply(200, Rig.State(Sid, 10, 0, 500));
            r.NextRequest(2000); r.Reply(200, Rig.State(Sid, 10, 900, 500));   // duplicate, later sample of same seq
            r.NextRequest(2000); r.Reply(200, Rig.State(Sid, 8, 0, 900));     // out of order
            r.NextRequest(2000); r.Reply(200, Rig.State(Sid, 10, 0, 123));    // duplicate seq with different payload
            ClientSnapshot s = r.Snap();
            Assert.Equal(10, s.State.Seq, "kept seq 10");
            Assert.Equal(500, s.State.DistM, "payload of seq 10 kept");
            Assert.Equal(1, r.C.Counters.Accepted, "accepted");
            Assert.Equal(2, r.C.Counters.Duplicates, "duplicates");
            Assert.Equal(1, r.C.Counters.OutOfOrder, "out of order");
            Assert.Equal(1, r.C.Counters.PayloadConflicts, "conflict");
            r.NextRequest(2000); r.Reply(200, Rig.State(Sid, 15, 0, 300));    // gap is fine
            Assert.Equal(300, r.Snap().State.DistM, "gap accepted");
        }

        [Test]
        public static void AgeUsesRoundTripNoClockSync()
        {
            Rig r = new Rig();
            r.Handshake(Sid);
            r.NextRequest(2000);
            r.Now += 400;                                   // slow response: rtt 400
            r.Reply(200, Rig.State(Sid, 1, 250, 500));      // phone says sample is 250 ms old
            Assert.Equal(650L, r.Snap().DataAgeMs, "age bound = age + rtt");
            r.Now += 1000;
            Assert.Equal(1650L, r.Snap().DataAgeMs, "ages with local clock");
            Assert.Equal(Freshness.Fresh, r.Snap().Freshness, "fresh");
            // a duplicate (same seq) claiming a younger age must not refresh the data
            r.NextRequest(2000);
            long before = r.Snap().DataAgeMs;
            r.Now += 20;
            r.Reply(200, Rig.State(Sid, 1, 0, 500));
            Assert.Equal(before + 20, r.Snap().DataAgeMs, "replayed copy does not make data younger");
        }

        [Test]
        public static void StaleThenExpiredWhileLinkAlive()
        {
            Rig r = new Rig();
            r.Handshake(Sid);
            int age = 0;
            for (int i = 0; i < 15; i++)
            {
                r.NextRequest(2000);
                r.Reply(200, Rig.State(Sid, 1, age, 500));  // same sample again and again: navigation app frozen
                age += 1000;
            }
            ClientSnapshot s = r.Snap();
            Assert.Equal(LinkState.Connected, s.Link, "link stays up");
            Assert.Equal(Freshness.Expired, s.Freshness, "data expired");
            Assert.Equal(ScreenKind.DataStale, DisplayBuilder.Build(s, new DisplayConfig()).Kind, "stale screen");
        }

        [Test]
        public static void AgingMarkedBetweenThresholds()
        {
            Rig r = new Rig();
            r.Handshake(Sid);
            r.NextRequest(2000); r.Reply(200, Rig.State(Sid, 1, 3500, 500));
            Assert.Equal(Freshness.Aging, r.Snap().Freshness, "aging after 3 s");
            DisplayModel d = DisplayBuilder.Build(r.Snap(), new DisplayConfig());
            Assert.Equal(ScreenKind.Guidance, d.Kind, "guidance still shown");
            Assert.True(d.Dimmed, "dimmed");
            Assert.Equal(LinkIndicator.Stale, d.Indicator, "stale indicator");
        }

        [Test]
        public static void DisconnectBackoffAndResumeSameSession()
        {
            Rig r = new Rig();
            r.Handshake(Sid);
            r.NextRequest(2000); r.Reply(200, Rig.State(Sid, 5, 0, 500));
            long lastGood = r.Now;
            long[] gaps = new long[5];
            long prev = -1;
            for (int i = 0; i < 5; i++)
            {
                Request q = r.NextRequest(10000);
                Assert.False(q.IsHello, "resume with same sid, no re-hello");
                if (prev >= 0) gaps[i] = r.Now - prev;
                prev = r.Now;
                r.C.OnTransportError(q.Id, r.Now, "connection refused");
            }
            Assert.Equal(1000L, gaps[1], "backoff 1 s");
            Assert.Equal(2000L, gaps[2], "backoff 2 s");
            Assert.Equal(3000L, gaps[3], "backoff 3 s");
            Assert.Equal(3000L, gaps[4], "backoff capped at 3 s");
            Assert.Equal(LinkState.Lost, r.Snap().Link, "link lost");
            for (int i = 0; i < 2; i++) { Request q = r.NextRequest(10000); r.C.OnTransportError(q.Id, r.Now, "x"); }
            Assert.True(r.Now - lastGood > 10000, "long outage");
            Assert.Equal(ScreenKind.Disconnected, DisplayBuilder.Build(r.Snap(), new DisplayConfig()).Kind, "disconnected screen");
            Request back = r.NextRequest(10000);
            r.Reply(200, Rig.State(Sid, 9, 0, 200));
            Assert.Equal(LinkState.Connected, r.Snap().Link, "reconnected");
            Assert.Equal(1, r.C.Counters.SessionsStarted, "same session resumed");
            Assert.Equal(ScreenKind.Guidance, DisplayBuilder.Build(r.Snap(), new DisplayConfig()).Kind, "guidance again");
            Request after = r.NextRequest(2000);
            Assert.True(after.Id == back.Id + 1, "normal cadence after recovery");
        }

        [Test]
        public static void ShortOutageKeepsGuidanceDimmed()
        {
            Rig r = new Rig();
            r.Handshake(Sid);
            r.NextRequest(2000); r.Reply(200, Rig.State(Sid, 5, 0, 500));
            long t = r.Now;
            while (r.Now - t < 6000) { Request q = r.NextRequest(10000); r.C.OnTransportError(q.Id, r.Now, "x"); }
            DisplayModel d = DisplayBuilder.Build(r.Snap(), new DisplayConfig());
            Assert.Equal(LinkState.Lost, r.Snap().Link, "lost");
            Assert.Equal(ScreenKind.Guidance, d.Kind, "still guidance (data < 10 s)");
            Assert.True(d.Dimmed, "dimmed");
            Assert.Equal(LinkIndicator.Lost, d.Indicator, "lost indicator");
        }

        [Test]
        public static void TimeoutCountsAsFailureAndLateReplyIgnored()
        {
            Rig r = new Rig();
            r.Handshake(Sid);
            Request q = r.NextRequest(2000);
            r.Now += 2500;
            Assert.Null(r.Tick(), "timeout fires, then backoff");
            Assert.Equal(1, r.C.Counters.Timeouts, "timeout counted");
            r.C.OnResponse(q.Id, r.Now, 200, Encoding.UTF8.GetBytes(Rig.State(Sid, 3, 0, 100)));
            Assert.Equal(1, r.C.Counters.LateResponses, "late reply ignored");
            Assert.Null(r.Snap().State, "late data not used");
        }

        [Test]
        public static void PhoneRestartNewSession()
        {
            Rig r = new Rig();
            r.Handshake(Sid);
            r.NextRequest(2000); r.Reply(200, Rig.State(Sid, 500, 0, 500));
            r.NextRequest(2000);
            r.Reply(410, "{\"t\":\"err\",\"code\":\"SESSION\",\"msg\":\"unknown sid\"}");
            Request h = r.Tick();
            Assert.True(h != null && h.IsHello, "immediate re-hello");
            r.Reply(200, Rig.Hello("0badc0de"));
            r.NextRequest(2000); r.Reply(200, Rig.State("0badc0de", 1, 0, 450));
            Assert.Equal(1, r.Snap().State.Seq, "seq restarted at 1 accepted");
            Assert.Equal("0badc0de", r.Snap().Sid, "new sid");
            Assert.Equal(2, r.C.Counters.SessionsStarted, "two sessions");
            Assert.Equal(LinkState.Connected, r.Snap().Link, "link stayed up");
        }

        [Test]
        public static void SessionErrorFromStatusOnly()
        {
            Rig r = new Rig();
            r.Handshake(Sid);
            r.NextRequest(2000); r.Reply(410, null);   // body lost by a proxy
            Assert.True(r.Tick().IsHello, "410 without body still re-handshakes");
        }

        [Test]
        public static void StateFromOtherSessionIsInvalid()
        {
            Rig r = new Rig();
            r.Handshake(Sid);
            r.NextRequest(2000); r.Reply(200, Rig.State("ffffffff", 99, 0, 1));
            Assert.Null(r.Snap().State, "foreign state not shown");
            Assert.Equal(1, r.C.Counters.Invalid, "invalid counted");
        }

        [Test]
        public static void ThreeInvalidRepliesForceReHandshake()
        {
            Rig r = new Rig();
            r.Handshake(Sid);
            r.NextRequest(2000); r.Reply(200, "{\"t\":\"state\"");
            r.NextRequest(2000); r.Reply(200, "garbage");
            Request q = r.NextRequest(2000);
            Assert.False(q.IsHello, "still polling after 2");
            r.Reply(200, "");
            Request h = r.NextRequest(10000);
            Assert.True(h.IsHello, "re-hello after 3 invalid");
        }

        [Test]
        public static void RepeatedOutOfOrderForcesReHandshake()
        {
            Rig r = new Rig();
            r.Handshake(Sid);
            r.NextRequest(2000); r.Reply(200, Rig.State(Sid, 100, 0, 1));
            for (int i = 0; i < 5; i++) { r.NextRequest(2000); r.Reply(200, Rig.State(Sid, 1 + i, 0, 1)); }
            Assert.True(r.NextRequest(2000).IsHello, "phone that reset seq without new sid is re-handshaken");
        }

        [Test]
        public static void VersionMismatchByError()
        {
            Rig r = new Rig();
            r.Tick();
            r.Reply(426, "{\"t\":\"err\",\"code\":\"VERSION\",\"min\":2,\"max\":3}");
            ClientSnapshot s = r.Snap();
            Assert.Equal(LinkState.Incompatible, s.Link, "incompatible");
            Assert.Equal(2, s.PhoneMinVersion, "phone min");
            Assert.Equal(ScreenKind.Incompatible, DisplayBuilder.Build(s, new DisplayConfig()).Kind, "screen");
            r.Now += 29000; Assert.Null(r.Tick(), "no retry before 30 s");
            r.Now += 1000; Request h = r.Tick();
            Assert.True(h != null && h.IsHello, "hello retried after 30 s");
            r.Reply(200, Rig.Hello(Sid));
            Assert.Equal(LinkState.Connected, r.Snap().Link, "recovers once the phone app is updated");
        }

        [Test]
        public static void VersionMismatchByHelloChoice()
        {
            Rig r = new Rig();
            r.Tick();
            r.Reply(200, "{\"t\":\"hello\",\"v\":2,\"sid\":\"a1b2c3d4\"}");
            Assert.Equal(LinkState.Incompatible, r.Snap().Link, "phone picked v2 which the unit does not speak");
            Assert.Null(r.Snap().Sid, "no session");
        }

        [Test]
        public static void NotFoundMeansNoService()
        {
            Rig r = new Rig();
            r.Tick();
            r.Reply(404, "<html>not found</html>");
            Assert.Equal(LinkState.NoService, r.Snap().Link, "no service");
            Assert.Equal(ScreenKind.NoService, DisplayBuilder.Build(r.Snap(), new DisplayConfig()).Kind, "screen");
        }

        [Test]
        public static void BusyHonoursRetry()
        {
            Rig r = new Rig();
            r.Handshake(Sid);
            r.NextRequest(2000);
            long t = r.Now;
            r.Reply(503, "{\"t\":\"err\",\"code\":\"BUSY\",\"retry\":3000}");
            Request q = r.NextRequest(10000);
            Assert.Equal(3000L, r.Now - t, "retry after 3 s");
            Assert.False(q.IsHello, "session kept");
        }

        [Test]
        public static void ServerErrorBacksOffKeepsSession()
        {
            Rig r = new Rig();
            r.Handshake(Sid);
            r.NextRequest(2000); r.Reply(500, null);
            Request q = r.NextRequest(10000);
            Assert.False(q.IsHello, "500 keeps session");
        }

        [Test]
        public static void LinkDownEventTriggersBackoff()
        {
            Rig r = new Rig();
            r.Handshake(Sid);
            r.NextRequest(2000);
            r.C.OnLinkDown(r.Now);
            long t = r.Now;
            r.NextRequest(10000);
            Assert.Equal(1000L, r.Now - t, "first backoff step");
        }

        [Test]
        public static void PollIntervalClampedToClientMinimum()
        {
            Rig r = new Rig();
            r.Tick();
            r.Reply(200, "{\"t\":\"hello\",\"v\":1,\"sid\":\"a1b2c3d4\",\"poll\":250}");
            Assert.Equal(500, r.C.PollIntervalMs, "clamped to 500");
        }

        [Test]
        public static void StopSilencesClient()
        {
            Rig r = new Rig();
            r.C.Stop();
            Assert.Null(r.Tick(), "no requests");
            Assert.Equal(LinkState.Stopped, r.Snap().Link, "stopped");
        }
    }
}
