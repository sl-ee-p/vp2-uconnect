// Covers through the app's own chain (docs/59 §9): the right album's, only after the message, never a repeated request storm.
using System;
using System.Collections.Generic;
using Media.Core;
using NavLink.Tests;
using Vp2Fake;

namespace Rehearsal
{
    public static class ArtRehearsal
    {
        const int TrackInfo = 0x804;

        static Rig New(int albums)
        {
            Rig.Fresh();
            World.FillMs = 200; World.ArtMs = 300;
            FakeDecoder.Calls = 0;
            return new Rig();
        }

        static Song Of(int no, int album) { return new Song("Song " + no, "Band " + album, "Album " + album, 180 + no); }

        /// <summary>Colour byte of the cover on the screen; 0: placeholder.</summary>
        static int Shown(Rig r)
        {
            if (r.Model.ArtId == 0) return 0;
            Pixels p = r.Wiring.Covers.Get(r.Model.ArtId);
            return p == null ? -1 : p.Argb[p.Argb.Length / 2] & 255;
        }

        static void Play(Rig r, int no, int album)
        {
            r.PlayBt(Of(no, album), 0);
            World.Art = FakeDecoder.File(album);
            Rig.Notify(TrackInfo);
        }

        [Test]
        public static void ArtAppearsForItsAlbumAndIsReadOnce()
        {
            Rig r = New(3);
            Play(r, 1, 7);
            r.Run(9000);
            World.PositionS = 9; r.Run(600);                            // the cover alone makes no new picture: nothing draws it
            Assert.Equal(7, Shown(r), "cover of album 7");
            Assert.Equal(140, r.Wiring.Covers.Get(r.Model.ArtId).W, "at drawing size");
            for (int i = 2; i < 8; i++) { Play(r, i, 7); r.Run(3000); Assert.Equal(7, Shown(r), "next song, same album"); }
            Assert.Equal(1, FakeDecoder.Calls, "one cover, one decode");
            Assert.Equal(1, World.ArtRequests, "one request");
        }

        [Test]
        public static void ArtOfTheOldAlbumIsNeverShownForTheNewOne()
        {
            Rig r = New(9);
            r.After = delegate(Rig x)
            {
                int c = Shown(x);
                if (c != 0 && "Album " + c != x.Model.Album) throw new Exception("cover " + c + " on " + x.Model.Album + " at " + FakeClock.Now);
            };
            Random rnd = new Random(5);
            int there = 0;
            for (int i = 1; i < 300; i++)
            {
                int album = rnd.Next(1, 60);
                byte[] art = FakeDecoder.File(album);
                int no = i;
                r.PlayBt(Of(i, album), 0);
                Rig.Notify(TrackInfo);
                FakeClock.After(rnd.Next(3000), delegate { if (no > there) { there = no; World.Art = art; } });   // the old cover stays for a while
                r.Run(rnd.Next(200, 12000));
            }
            Assert.True(FakeDecoder.Calls > 40, "covers were really read: " + FakeDecoder.Calls);
            Assert.True(r.Wiring.Covers.Bytes <= ArtStore.MaxBytes, "memory cap");
        }

        [Test]
        public static void ArtThatIsMissingBrokenOrHugeLeavesThePlaceholder()
        {
            Rig r = New(4);
            Play(r, 1, 1);
            World.Art = null;                                                     // the SDK says NO_DATA
            r.Run(30000);
            Assert.Equal(0, Shown(r), "placeholder");
            Assert.True(World.ArtRequests <= 3, "not asked over and over: " + World.ArtRequests);
            int no = 2;
            foreach (byte[] bad in new byte[][] { new byte[] { 1, 2, 3 }, FakeDecoder.File(255), new byte[2000] })
            {
                World.ArtRequests = 0;
                Play(r, no, no);
                World.Art = bad;
                r.Run(30000);
                Assert.Equal(0, Shown(r), "placeholder for bad cover " + no);
                Assert.True(World.ArtRequests <= 3, "requests: " + World.ArtRequests);
                Assert.Equal("Song " + no, r.Model.Title, "the title is there all the same");
                no++;
            }
        }

        [Test]
        public static void ArtDataIsNotReadWithoutItsMessage()
        {
            Rig r = New(2);
            Play(r, 1, 1);
            World.ArtMs = 1000000;                                                // the message never comes
            r.Run(60000);
            Assert.Equal(0, World.ArtReads, "GetAlbumArtData not called");
            Assert.True(World.ArtRequests >= 1 && World.ArtRequests <= 5, "backs off: " + World.ArtRequests);
        }

        [Test]
        public static void ArtForAnUntaggedTrackIsNotAskedFor()
        {
            Rig r = New(1);
            World.NeverFill = true;
            r.PlayUsb(Rig.Album(4), 1);
            World.Art = FakeDecoder.File(3);
            r.Run(20000);
            Assert.Equal(0, World.ArtRequests, "no album name, no request");
            Assert.Equal("1", r.Model.DialNumber, "the dial");
        }
    }
}
