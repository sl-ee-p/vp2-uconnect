// Act: first use of the commands of our Media app on the unit (docs/57 R2), from the stick. Separate from Svc.exe, which stays
// read-only. .NET CF 3.5, C# 2.0.
//
//   Act.exe OUT_DIR @ACT.TXT        one step per line
//     state                         source, Bluetooth deck, track time (reads proven on the unit on 2026-12-25)
//     watch:S                       the same every 250 ms for S seconds (at most 40), logged when something changes
//     wait:MS
//     pause | play | next | previous   to the Bluetooth player; not sent unless Bluetooth is the source
//     bluetooth                     IAudio.SetEntertainmentSource(ENTERTAINMENT_BT), as the factory's LIVE app does for STREAMING
//
// tools/vp2shot.py act checks the list before it goes to the stick: one command that is new on the unit per run, after every other
// command (docs/01 rule 9). Log OUT_DIR\ACT_LOG.TXT, "> " before every command. Arms src/Common/Watchdog.cs (120 s).
using System;
using System.IO;
using System.Threading;
using Continental.Audio;
using Continental.Media;

namespace Vp2Act
{
    public static class Act
    {
        static string logPath;
        static int fails;
        static IAudio audio;
        static IMediaPlayer bt;
        const uint MinUptimeMs = 180000;

#if FAKE_WIN
        static uint Uptime()
        {
            string v = Environment.GetEnvironmentVariable("FAKE_UPTIME_MS");
            return v == null || v.Length == 0 ? 3600000 : uint.Parse(v);
        }
#else
        static uint Uptime() { return unchecked((uint)Environment.TickCount); }
#endif

        static void Log(string s)
        {
            try
            {
                using (StreamWriter w = new StreamWriter(logPath, true))
                    w.WriteLine(DateTime.Now.ToString("yyMMdd HH:mm:ss.fff") + " " + s);
            }
            catch (Exception) { }
        }

        static IAudio Audio()
        {
            if (audio == null) audio = AudioCoreFactory.getAudioCoreInterface();
            return audio;
        }

        static IMediaPlayer Bt()
        {
            if (bt == null) bt = MediaPlayer.createInstance(MediaPlayerTypes.MediaType.BT_MEDIA, false);
            return bt;
        }

        static string State(bool time)
        {
            string s = "source=" + Audio().CurrentEntertainmentAudioSource + " deck=" + Bt().GetDeckStatus();
            MediaPlayerTypes.TimeInformation t;
            Bt().GetTimeInformation(out t);
            s += " length=" + t.TotalTrackTime;
            if (!time) return s;
            uint pos;
            Bt().GetTimePosition(out pos);
            return s + " time=" + pos;
        }

        static void Watch(int seconds)
        {
            int t0 = Environment.TickCount, until = Math.Min(seconds, 40) * 1000;
            string last = "";
            while (unchecked(Environment.TickCount - t0) < until)
            {
                string s = State(false);
                if (s != last) Log("+" + unchecked(Environment.TickCount - t0) + " ms " + State(true));
                last = s;
                Thread.Sleep(250);
            }
            Log("+" + until + " ms " + State(true));
        }

        static bool Send(string what)
        {
            switch (what)
            {
                case "pause": return Bt().SetDeckStatus(MediaPlayerTypes.DeckStatus.PAUSE);
                case "play": return Bt().SetDeckStatus(MediaPlayerTypes.DeckStatus.PLAY);
                case "next": return Bt().SetTrackPosition(MediaPlayerTypes.TrackSelection.NEXT, 1);
                case "previous": return Bt().SetTrackPosition(MediaPlayerTypes.TrackSelection.PREVIOUS, 1);
                default: return Audio().SetEntertainmentSource(AudioTypes.AudioSource.ENTERTAINMENT_BT);
            }
        }

        static void Command(string what)
        {
            if (what != "bluetooth" && Audio().CurrentEntertainmentAudioSource != AudioTypes.AudioSource.ENTERTAINMENT_BT)
            {
                fails++;
                Log(what + ": not sent, Bluetooth is not the source");
                return;
            }
            Log("> " + what);
            int t0 = Environment.TickCount;
            bool ok = Send(what);
            Log(what + " (" + unchecked(Environment.TickCount - t0) + " ms) = " + ok);
            if (!ok) fails++;
        }

        public static int Main(string[] args)
        {
            if (args.Length != 2 || !args[1].StartsWith("@")) return 2;
            logPath = Path.Combine(args[0], "ACT_LOG.TXT");
            string text;
            using (StreamReader r = new StreamReader(Path.Combine(args[0], args[1].Substring(1)))) text = r.ReadToEnd();
            string[] steps = text.Split('\n');
            Log("start Act " + text.Replace("\r", "").Replace("\n", " "));
            uint up = Uptime();
            if (up < MinUptimeMs)
            {
                // A reset re-runs the attached stick at boot (docs/56 §6): never call the factory SDK on a booting unit.
                Log("ABORT: uptime " + up / 1000 + " s < " + MinUptimeMs / 1000 + " s (boot re-run of the stick); nothing called");
                return 3;
            }
            Vp2Common.Watchdog.Arm(120, Log);
            for (int i = 0; i < steps.Length; i++)
            {
                string st = steps[i].Trim();
                if (st.Length == 0) continue;
                Log("== " + st);
                try
                {
                    if (st == "state") Log(State(true));
                    else if (st.StartsWith("watch:")) Watch(int.Parse(st.Substring(6)));
                    else if (st.StartsWith("wait:")) Thread.Sleep(int.Parse(st.Substring(5)));
                    else if (st == "pause" || st == "play" || st == "next" || st == "previous" || st == "bluetooth") Command(st);
                    else { Log("unknown step"); fails++; }
                }
                catch (Exception e) { fails++; Log(st + ": ERROR " + e.GetType().Name + ": " + e.Message); }
            }
            Log("end fails=" + fails);
            return fails == 0 ? 0 : 1;
        }
    }
}
