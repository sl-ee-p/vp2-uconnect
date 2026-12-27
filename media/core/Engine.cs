// MediaEngine: one step of the app's worker, without threads, windows or factory types (docs/59 §7). The unit's worker
// (src/MediaApp/MediaApp.cs) and the off-car soak tests (src/MediaApp/rehearsal/) drive the same code: the caller gives the
// time, the feeds give the readings.
//   reading -> Stabilizer -> TrackTracker (+ titles, covers) -> PlaybackClock -> MediaDisplay -> Steady -> TrackMotion -> Frame.Media
// and while the AM/FM tuner plays, if a radio feed is there (docs/60):
//   reading -> RadioStabilizer -> StationTracker -> RadioDisplay -> RadioMotion -> Frame.Radio
// Pure logic, C# 2.0.
using System;
using NavLink.Core;

namespace Media.Core
{
    public delegate void LogLine(string s);
    public delegate void AfterPoll();

    /// <summary>One poll of the factory services; never throws.</summary>
    public interface IMediaFeed
    {
        MediaReading Poll();
        string LastError { get; }
    }

    /// <summary>One poll of the tuner; never throws. Asked only while AM/FM is the entertainment source.</summary>
    public interface IRadioFeed
    {
        RadioReading Poll(bool radioActive);
        string LastError { get; }
    }

    /// <summary>What to draw: the Radio screen when there is one, else the Media screen.</summary>
    public sealed class ScreenFrame
    {
        public MediaModel Media;      // never null
        public RadioModel Radio;      // null: the Media screen
        public string Name { get { return Radio != null ? "Radio" + Radio.Kind.ToString() : Media.Kind.ToString(); } }
        public ScreenFrame(MediaModel media, RadioModel radio) { Media = media; Radio = radio; }
    }

    public sealed class MetadataAnswer
    {
        public int Generation;                 // TrackTracker.Generation when it was requested
        public string Title, Artist, Album;
        public bool Exact;                     // looked up by track number: cannot be the previous track's
    }

    /// <summary>Asynchronous metadata source. Request may be called again while one is running (it is then ignored).</summary>
    public interface IMetadataFeed
    {
        void Reset();                          // a new engine: answers to older requests are void
        void Resume(long nowMs);               // the app was away: the answer to a request from before is void too
        void Request(int generation, MediaReading track, long nowMs);
        void Hint(int hints, long nowMs);
        MetadataAnswer Take(long nowMs);       // null: nothing (more) has arrived
    }

    /// <summary>Milliseconds that only go up, from a 32-bit tick count that wraps after 24.9 days of uptime.</summary>
    public sealed class MonoClock
    {
        private long total;
        private int last;
        private bool started;

        public long Read(int tick)
        {
            if (!started) { started = true; last = tick; return total; }
            int d = unchecked(tick - last);
            if (d > 0) { total += d; last = tick; }
            return total;
        }
    }

    public sealed class MediaEngine
    {
        public const int PollMs = 500, TickMs = 200, FailPollMs = 2000;
        /// <summary>While the unit announces every second (EventHint.Time), a poll follows each message, and the regular one is only a net.</summary>
        public const int BeatPollMs = 1400, BeatLostMs = 1600;
        /// <summary>After a hint: read at once, then twice more, since the message may come before the SDK's data.</summary>
        const int EventGapMs = 50, FollowUp1Ms = 120, FollowUp2Ms = 300;

        private readonly IMediaFeed feed;
        private readonly IMetadataFeed metadata;   // null until metadata reads are proven
        private ArtLoader art;                     // null until cover reads are proven
        private ArtStore covers;
        private readonly IRadioFeed radio;         // null until tuner reads are proven: "the radio is playing" is shown instead
        private readonly MediaEvents events;
        private readonly LogLine log;
        private readonly Stabilizer stable = new Stabilizer();
        private readonly TrackTracker tracker = new TrackTracker();
        private readonly PlaybackClock clock = new PlaybackClock();
        private readonly Steady steady;
        private readonly TrackMotion motion = new TrackMotion(new UnitFont());
        private readonly MediaContext ctx = new MediaContext();

        private MediaReading tracked;
        private readonly RadioStabilizer radioStable = new RadioStabilizer();
        private readonly StationTracker stations = new StationTracker();
        private readonly RadioMotion radioMotion = new RadioMotion(new UnitFont());
        private RadioReading station;              // null: AM/FM is not playing
        private ScreenFrame frame;
        private string key, lastError = "", radioError = "";
        private long nextPoll, lastPoll = -EventGapMs, hintAt = -1;
        private int followUps, polls, lastGeneration, titled;
        private MediaScreen kind = MediaScreen.Waiting;
        private long readingSince;
        private BluetoothFirst first = new BluetoothFirst();
        private bool askBluetooth;
        private long beatAt = -BeatLostMs;
        private bool beat, moving = true;          // moving: something on the screen changes between polls
        private long animation;                    // moves one step per regular poll, so that squares and clock share a repaint

        public MediaEngine(IMediaFeed feed, IMetadataFeed metadata, IRadioFeed radio, MediaEvents events, LogLine log) : this(feed, metadata, radio, events, log, null) { }

        /// <summary>last: the song to show while nothing is known yet; null: "reading" then.</summary>
        public MediaEngine(IMediaFeed feed, IMetadataFeed metadata, IRadioFeed radio, MediaEvents events, LogLine log, LastSong last)
        {
            steady = new Steady(last);
            this.feed = feed;
            this.metadata = metadata;
            this.radio = radio;
            this.events = events;
            this.log = log;
            frame = new ScreenFrame(MediaDisplay.Build(null, ctx), null);
        }

        /// <summary>Album covers (docs/59 §9): only in builds that can read them.</summary>
        public void UseArt(IArtFeed feed, IImageDecoder decoder, ArtStore store)
        {
            covers = store;
            art = new ArtLoader(feed, decoder, store, new LogLine(Log));
        }

        /// <summary>Go to Bluetooth when this engine starts (BluetoothFirst). The caller sends the command.</summary>
        public bool GoToBluetooth;

        /// <summary>After every poll and before a title is asked for: the caller sends what is due and registers for messages (Session.cs).
        /// In this order, because at the start each of these steps costs the driver time (docs/59 §12).</summary>
        public AfterPoll Polled;

        /// <summary>True once per request: send AppCommand.Bluetooth now.</summary>
        public bool TakeBluetooth() { bool b = askBluetooth; askBluetooth = false; return b; }

        /// <summary>A tap asked for Bluetooth: say "reading" until the unit has followed.</summary>
        public void BluetoothAsked(long nowMs) { first.Asked(nowMs); }

        /// <summary>What plays, as last read.</summary>
        public MediaSource Playing { get { return tracked == null ? MediaSource.Unknown : tracked.Source; } }

        /// <summary>Our own button for the next song or the one before was sent: the side from which the next one comes.</summary>
        public void Skipped(bool back, long nowMs) { motion.Asked(back, nowMs); }

        /// <summary>Something was just changed on purpose: read as after a message.</summary>
        public void Hurry(long nowMs) { hintAt = nowMs; followUps = 3; }

        /// <summary>Away for longer than this counts as opening the app again.</summary>
        public const int OpenedAgainMs = 30000;

        /// <summary>The app has the screen again after another one (volume, phone, a factory screen); nothing was read meanwhile. What was on
        /// the screen stays until the first read, and what the unit was left on tells whether to go to Bluetooth: not when it was the radio
        /// just before a volume popup, but when somebody changed to the radio in between.</summary>
        public void Resume(long awayMs, long nowMs)
        {
            if (awayMs >= OpenedAgainMs || (Playing != MediaSource.Radio && Playing != MediaSource.Other)) first = new BluetoothFirst();
            tracker.Doubt();
            if (metadata != null) metadata.Resume(nowMs);
            Hurry(nowMs);
        }

        public ScreenFrame Frame { get { return frame; } }
        public MediaContext Context { get { return ctx; } }
        public int Polls { get { return polls; } }
        public int Generation { get { return tracker.Generation; } }

        /// <summary>One worker turn; true when the screen changed.</summary>
        public bool Step(long nowMs, DateTime local)
        {
            int hints = events == null ? EventHint.None : events.Take();
            if ((hints & (EventHint.State | EventHint.Radio)) != 0) Hurry(nowMs);
            if ((hints & EventHint.Time) != 0) { beat = true; beatAt = nowMs; }
            bool regular = nowMs >= nextPoll && !motion.Gliding;       // a read can take longer than a picture (docs/59 §5)
            if (regular) animation += MediaDisplay.EqStepMs;
            if (regular || EventDue(nowMs))
            {
                Poll(nowMs);
                if (GoToBluetooth && first.Due(tracked, nowMs)) askBluetooth = true;
                if (Polled != null) Polled();
            }
            if ((hints & EventHint.Track) != 0) tracker.Doubt();
            if (metadata != null && (events == null || events.Enabled)) Metadata(hints, nowMs);

            ctx.Switching = first.Pending(tracked, nowMs);
            ctx.NowMs = animation;
            ctx.Clock = local.ToString("HH:mm");
            ctx.Night = SunClock.IsNight(local);
            MediaReading shown = tracked == null ? null : tracker.Show(tracked, nowMs);
            if (art != null) art.Step(shown, tracker.Generation, tracker.Settled(nowMs), hints, nowMs);
            bool reading = shown != null && shown.Source == MediaSource.Usb && shown.Deck == Deck.Loading && shown.TrackCount <= 0;
            if (!reading) readingSince = nowMs;
            ctx.ReadingMs = nowMs - readingSince;
            MediaModel m = MediaDisplay.Build(clock.Apply(shown, nowMs), ctx);
            if (m.Kind != kind) { kind = m.Kind; Log("reads as " + kind); }
            if (shown != null && shown.Title != null && titled != tracker.Generation)
            {
                titled = tracker.Generation;
                Log("title gen=" + titled.ToString() + " after " + (nowMs - tracker.ChangedAt).ToString() + " ms");
            }
            m = motion.Apply(steady.Apply(m, ctx, nowMs), tracker.Generation, nowMs);
            moving = motion.Moving || steady.Bridging || m.BusyPhase >= 0 || station != null || (m.Kind == MediaScreen.Track && !tracker.Settled(nowMs));
            if (covers != null && m.Kind == MediaScreen.Track && m.Title.Length > 0 && !m.TitleIsFallback) m.ArtId = covers.Find(ArtStore.Key(m.Album, m.Artist));
            RadioModel s = station == null ? null : radioMotion.Apply(RadioDisplay.Build(station, ctx), nowMs);
            string k = s == null ? MediaDisplay.Key(m) : "radio|" + RadioDisplay.Key(s);
            if (k == key) return false;
            key = k;
            frame = new ScreenFrame(m, s);
            return true;
        }

        /// <summary>How long the worker may sleep after a step (a hint wakes it earlier).</summary>
        public int SleepMs(long nowMs)
        {
            if (motion.Gliding) return (int)Math.Max(10, (followUps == 3 ? Math.Min(EventPollAt(), nowMs + TrackMotion.FrameMs) : nowMs + TrackMotion.FrameMs) - nowMs);
            long until = moving ? Math.Min(nextPoll, nowMs + TickMs) : nextPoll;
            if (beat) until = Math.Min(until, lastPoll + EventGapMs);
            if (followUps > 0) until = Math.Min(until, EventPollAt());
            return (int)Math.Max(10, Math.Min(FailPollMs, until - nowMs));
        }

        private long EventPollAt()
        {
            long at = hintAt + (followUps == 3 ? 0 : followUps == 2 ? FollowUp1Ms : FollowUp2Ms);
            return Math.Max(at, lastPoll + EventGapMs);   // a storm of messages cannot turn into a storm of reads
        }

        private bool EventDue(long nowMs)
        {
            if (motion.Gliding && followUps < 3) return false;          // only news is read while a song is changing on the screen
            if (beat && nowMs >= lastPoll + EventGapMs) return true;
            if (followUps == 0 || nowMs < EventPollAt()) return false;
            followUps--;
            return true;
        }

        private void Poll(long nowMs)
        {
            lastPoll = nowMs;
            beat = false;
            nextPoll = nowMs + (moving || nowMs - beatAt > BeatLostMs ? PollMs : BeatPollMs);
            MediaReading r = feed.Poll();
            polls++;
            if (feed.LastError != lastError) { Log("poll error: " + feed.LastError); lastError = feed.LastError; }
            if (polls <= 3 && r != null) Log("poll #" + polls.ToString() + " source=" + r.Source + " deck=" + r.Deck + " track=" + r.TrackNo
                + "/" + r.TrackCount + " time=" + r.PositionS + "/" + r.DurationS);
            if (r != null && !r.ServiceOk) nextPoll = nowMs + FailPollMs;   // a dead service is not asked twice a second
            tracked = tracker.Apply(stable.Apply(r, nowMs), nowMs);
            if (tracker.Generation != lastGeneration)
            {
                lastGeneration = tracker.Generation;
                Log("track change gen=" + lastGeneration.ToString() + " id=" + TrackTracker.Identity(tracked));
            }
            PollRadio(nowMs);
        }

        private void PollRadio(long nowMs)
        {
            bool on = tracked != null && tracked.ServiceOk && tracked.Source == MediaSource.Radio && tracked.AmFm;
            if (radio == null || !on)
            {
                station = null;
                radioStable.Reset();
                stations.Away();
                return;
            }
            RadioReading r = radio.Poll(true);
            if (radio.LastError != radioError) { Log("radio poll error: " + radio.LastError); radioError = radio.LastError; }
            station = stations.Apply(radioStable.Apply(r, nowMs), nowMs);
        }

        private void Metadata(int hints, long nowMs)
        {
            if (hints != EventHint.None) metadata.Hint(hints, nowMs);
            for (MetadataAnswer a = metadata.Take(nowMs); a != null; a = metadata.Take(nowMs))
            {
                if (a.Exact) tracker.OnExactMetadata(a.Generation, a.Title, a.Artist, a.Album, nowMs);
                else tracker.OnMetadata(a.Generation, a.Title, a.Artist, a.Album, nowMs);
            }
            if (tracked != null && tracked.ServiceOk && tracker.NeedsMetadata(nowMs)) metadata.Request(tracker.Generation, tracked, nowMs);
        }

        private void Log(string s) { if (log != null) log(s); }
    }
}
