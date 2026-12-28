// Tests for Track 2.3 & 3.1 zero-risk comfort features (docs/71):
//   - SavedTracks ("Salva Brano") formatting, deduplication, toast expiry, and CofanoLayout.HitSave
//   - AutoPauseTracker (DriverDoorSts 0->1, EngineSts 2->0 in P)
//   - Instant Headlight/Tunnel Day<->Night sync (LowBeamSts 286 == 1)
using System;
using System.Collections.Generic;
using Media.Core;
using NavLink.Core;

namespace NavLink.Tests
{
    public static class ComfortTests
    {
        sealed class MemStore : IBookmarkStore
        {
            public readonly List<string> Lines = new List<string>();
            public void Append(string name, string line) { Lines.Add(line); }
        }

        sealed class Car : ICarSource
        {
            public readonly Dictionary<int, ulong> Raw = new Dictionary<int, ulong>();
            public bool Open() { return true; }
            public bool Read(int signal, out ulong raw) { return Raw.TryGetValue(signal, out raw); }
        }

        [Test]
        public static void SavedTracksAppendsOncePerSongAndShowsToast()
        {
            MemStore store = new MemStore();
            SavedTracks st = new SavedTracks(store, delegate(string s) { });
            MediaModel m = new MediaModel();
            m.Kind = MediaScreen.Track;
            m.Title = "Con te partiro";
            m.Artist = "Andrea Bocelli";
            DateTime when = new DateTime(2026, 12, 28, 14, 22, 0);

            Assert.True(CofanoLayout.HitSave(m, 200, 90), "title band hits save");
            Assert.False(CofanoLayout.HitSave(m, 200, 190), "transport buttons do not hit save");
            Assert.True(st.Save(m, when, 1000), "first save appends");
            Assert.Equal("2026-12-28 14:22 | Andrea Bocelli — Con te partiro", store.Lines[0], "formatted line");
            Assert.Equal("Brano salvato", st.Toast(2000, Lang.It), "Italian toast");
            Assert.Equal("Track saved", st.Toast(2000, Lang.En), "English toast");
            Assert.Equal("", st.Toast(1000 + SavedTracks.ToastMs, Lang.It), "toast expires");

            // Double tap on same song deduplicates
            Assert.False(st.Save(m, when, 3000), "duplicate skipped");
            Assert.Equal(1, store.Lines.Count, "still one line");

            // Fallback title is never bookmarked
            m.TitleIsFallback = true;
            Assert.False(st.Save(m, when, 4000), "fallback ignored");
        }

        [Test]
        public static void AutoPauseFiresOnceOnDoorOpenOrEngineOffInP()
        {
            AutoPauseTracker ap = new AutoPauseTracker();
            // Baseline: door closed, engine running, lever D
            Assert.False(ap.Update(true, 0, true, 2, true, 4), "baseline");
            Assert.Equal(0, ap.Sequence, "no pause");

            // Driver opens door: triggers once
            Assert.True(ap.Update(true, 1, true, 2, true, 4), "door opened");
            Assert.Equal(1, ap.Sequence, "seq 1");
            Assert.False(ap.Update(true, 1, true, 2, true, 4), "stays open: no repeat pause");

            // Door closes, shifts to P, switches engine off: triggers once
            Assert.False(ap.Update(true, 0, true, 2, true, 1), "parked running");
            Assert.True(ap.Update(true, 0, true, 0, true, 1), "engine off in P");
            Assert.Equal(2, ap.Sequence, "seq 2");

            // Engine off while in N (not P) does not trigger
            Assert.False(ap.Update(true, 0, true, 2, true, 3), "running in N");
            Assert.False(ap.Update(true, 0, true, 0, true, 3), "off in N ignored");
        }

        [Test]
        public static void CarGlancerExposesLowBeamTunnelSyncAndAutoPause()
        {
            Car c = new Car();
            c.Raw[CarScale.DnaSignal] = 0;
            c.Raw[CarScale.WaterSignal] = 120;
            c.Raw[ComfortSignals.LowBeamSts] = 0;
            c.Raw[ComfortSignals.DriverDoorSts] = 0;
            c.Raw[ComfortSignals.EngineSts] = 2;
            c.Raw[ComfortSignals.ShiftLeverPosition] = 4;
            CarGlancer g = new CarGlancer(c, delegate(string s) { });

            Assert.True(g.Step(0), "initial");
            Assert.False(g.Glance.LowBeam, "daylight");
            Assert.Equal(0, g.Glance.AutoPauseSeq, "no auto-pause");

            // Enter tunnel (low beams on)
            c.Raw[ComfortSignals.LowBeamSts] = 1;
            Assert.True(g.Step(1000), "tunnel dark mode");
            Assert.True(g.Glance.LowBeam, "low beam active");

            // Open driver door
            c.Raw[ComfortSignals.DriverDoorSts] = 1;
            Assert.True(g.Step(2000), "door opened");
            Assert.Equal(1, g.Glance.AutoPauseSeq, "auto-pause fired");
        }
    }
}
