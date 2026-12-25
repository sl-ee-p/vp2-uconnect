using System;
using Media.Core;
using NavLink.Tests;

namespace Media.Tests
{
    public static class BluetoothFirstTests
    {
        static MediaReading R(MediaSource s, Deck d, int tracks)
        {
            MediaReading r = new MediaReading();
            r.Source = s; r.Deck = d; r.TrackCount = tracks; r.TrackNo = tracks > 0 ? 1 : 0;
            return r;
        }

        [Test]
        public static void AsksOncePerOpeningAndOnceMoreIfNothingHappens()
        {
            BluetoothFirst b = new BluetoothFirst();
            MediaReading radio = R(MediaSource.Radio, Deck.Unknown, -1);
            Assert.False(b.Pending(radio, 0), "nothing asked yet");
            Assert.True(b.Due(radio, 0), "at once, also at time 0");
            Assert.True(b.Pending(radio, 0) && b.Pending(radio, 2999), "waiting for the unit");
            Assert.False(b.Due(radio, 2999), "not again yet");
            Assert.True(b.Due(radio, 3000), "the second try");
            Assert.False(b.Due(radio, 60000), "no third");
            Assert.False(b.Pending(radio, 60000), "and nothing is awaited");
        }

        [Test]
        public static void WaitsForThePhoneToStart()
        {
            BluetoothFirst b = new BluetoothFirst();
            MediaReading loading = R(MediaSource.Bluetooth, Deck.Loading, 0);
            Assert.False(b.Pending(loading, 0), "Bluetooth was there before: say what it says");
            b.Asked(1000);
            Assert.True(b.Pending(loading, 1200) && b.Pending(loading, 8999), "the unit starts the phone by itself");
            Assert.False(b.Pending(loading, 9000), "no phone");
            Assert.False(b.Pending(R(MediaSource.Bluetooth, Deck.Play, 1), 1200), "the music is there: show it at once");
        }

        [Test]
        public static void LeavesPlayingMusicAlone()
        {
            foreach (MediaReading r in new MediaReading[] { R(MediaSource.Bluetooth, Deck.Pause, 0), R(MediaSource.Usb, Deck.Play, 4), R(MediaSource.Usb, Deck.Pause, 4) })
            {
                BluetoothFirst b = new BluetoothFirst();
                Assert.False(b.Due(r, 0), r.Source + " " + r.Deck);
                Assert.False(b.Due(R(MediaSource.Radio, Deck.Unknown, -1), 100), "the driver went to the radio afterwards");
            }
            Assert.True(new BluetoothFirst().Due(R(MediaSource.Usb, Deck.Loading, 0), 0), "USB with nothing to play (19 min on 2026-12-25)");
        }

        [Test]
        public static void WaitsForAPhoneButNotForEver()
        {
            MediaReading alone = R(MediaSource.Radio, Deck.Unknown, -1), radio = R(MediaSource.Radio, Deck.Unknown, -1);
            alone.NoPhone = true;
            BluetoothFirst b = new BluetoothFirst();
            Assert.False(b.Due(alone, 0) || b.Due(alone, 40000), "no phone: the radio is left alone");
            Assert.True(b.Due(radio, 45000), "the phone has connected");
            b = new BluetoothFirst();
            Assert.False(b.Due(alone, 0) || b.Due(alone, 121000) || b.Due(radio, 125000), "after two minutes the driver is listening to something else");
        }

        [Test]
        public static void WaitsForAGoodReading()
        {
            BluetoothFirst b = new BluetoothFirst();
            MediaReading dead = new MediaReading();
            dead.ServiceOk = false;
            Assert.False(b.Due(null, 0) || b.Due(dead, 0) || b.Due(R(MediaSource.Unknown, Deck.Unknown, -1), 0), "says nothing about the source");
            Assert.True(b.Due(R(MediaSource.Other, Deck.Unknown, -1), 10), "then it does");
        }
    }
}
