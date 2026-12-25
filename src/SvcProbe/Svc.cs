// Svc: READ-ONLY probe of the factory radio, media and audio services (Windows CE 6.0, .NET CF 3.5). Plan: docs/57 R1.
//
//   Svc.exe OUT_DIR STEP...   or   Svc.exe OUT_DIR @FILE   (one step per line in OUT_DIR\FILE)
//
// Steps:
//   audio          IAudio: entertainment/information source and state, volume, mute, max volumes, source availability
//   radio          IAmFmTuner: tuner state, station info, signal, RDS text, RDS date/time, preset and station list sizes
//   lists          IAmFmTuner: AM/FM preset lists and the FM station list (at most 40 entries each)
//   media:TYPE     IMediaPlayer for MediaType TYPE (USB_MTP_IPOD, BT_MEDIA, ...), created WITHOUT browsing: device info,
//                  deck status/event, media event, track and time information, time position, random/repeat mode
//   meta:TYPE      IMediaPlayer for TYPE created WITH browsing (docs/57 R1b): browsing capabilities, the current playlist
//                  (BrowseCurrentPlaylist -> GetCurrentPlaylistInfo until ready -> GetCurrentPlaylist, at most 20 items;
//                  GetCurrentPlaylist closes the handle itself), then album art (one GetAlbumArt request, then
//                  GetAlbumArtData polled once a second, up to 8 times, into a 1 MB buffer pre-filled with 0xA5; the
//                  written length is logged and the bytes are saved to OUT_DIR\ART_<TYPE>.BIN). The buffer size of GetAlbumArtData is undocumented: only run it
//                  with covers far below 1 MB (our test files: ~20 KB).
//                  meta:TYPE:list / meta:TYPE:art: only the playlist / only the cover (docs/01 rule 9: one new call per run).
//   listen:WHAT:S  R1c (docs/57): a hidden window of our own registers ONE client, WHAT = audio (IAudio.RegisterAudioClient)
//                  or a MediaType (IMediaPlayer.RegisterMediaPlayerClient on a player created WITH browsing), logs every
//                  WM_AUDIO_* / WM_MEDIA_* / WM_BC_* message for S seconds (at most 60), then unregisters (in finally)
//                  and destroys the window. One registration per step; run one listen step per run (docs/01 rule 9).
//   evmeta:TYPE:S[:list|:art]  R1c run 4 (docs/57, docs/61): meta driven by messages instead of polling. Registers like listen:, asks for
//                  the playlist, and reads it only after WM_MEDIA_BROWSE_CURRENT_PLAYLIST has arrived AND
//                  GetCurrentPlaylistInfo reports TotalNumberOfResults > 0; then one GetAlbumArt request and one
//                  GetAlbumArtData after WM_MEDIA_CTRL_ALBUM_ART. Whatever does not arrive within S seconds (at most 30
//                  each) is skipped, never read. To be reviewed against what run 2 shows before it goes to the car.
//   wait:MS
// Only Get*/Current* members and the read-only browse requests above are called: no Seek, SetPreset, SetFrequency,
// SetWaveband, SetDeckStatus, SetTrackPosition, SetVolume, SetMute, SetEntertainmentSource, PlaySelectedBrowsedItem;
// client registration only in listen: and evmeta:, always undone before the step ends. Built with -define:FAKE_WIN for the Mono
// rehearsal (src/SvcProbe/fake/FakeWin.cs replaces coredll's window functions). Every call is timed and logged with
// all struct fields to OUT_DIR\SVC_LOG.TXT. Arms src/Common/Watchdog.cs (120 s). The native clients these classes create
// live in this process and end when it exits.
using System;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using Continental.Audio;
using Continental.Broadcast;
using Continental.Media;

namespace Vp2Svc
{
    public static class Svc
    {
        static string logPath;
        static int fails;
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

        delegate object Call();

        /** Run one read, log its duration and result (structs field by field). */
        static object Try(string name, Call c)
        {
            Log("> " + name);  // before the call: a native fault kills the process without a trace (docs/58)
            int t0 = Environment.TickCount;
            try
            {
                object r = c();
                Log(name + " (" + (Environment.TickCount - t0) + " ms) = " + Show(r));
                return r;
            }
            catch (Exception e)
            {
                fails++;
                Log(name + " (" + (Environment.TickCount - t0) + " ms) EXCEPTION " + e.GetType().Name + ": " + e.Message);
                return null;
            }
        }

        public static string Show(object o)
        {
            if (o == null) return "null";
            Type t = o.GetType();
            if (t.IsPrimitive || t.IsEnum || o is string) return o is string ? "\"" + o + "\"" : o.ToString();
            if (t.IsArray)
            {
                Array a = (Array)o;
                StringBuilder sb = new StringBuilder("[" + a.Length + "]");
                for (int i = 0; i < a.Length; i++) sb.Append("\n    #").Append(i).Append(' ').Append(Show(a.GetValue(i)));
                return sb.ToString();
            }
            StringBuilder b = new StringBuilder("{");
            FieldInfo[] fs = t.GetFields(BindingFlags.Public | BindingFlags.Instance);
            for (int i = 0; i < fs.Length; i++)
            {
                if (i > 0) b.Append(", ");
                b.Append(fs[i].Name).Append('=').Append(Show(fs[i].GetValue(o)));
            }
            return b.Append('}').ToString();
        }

        public static int Main(string[] args)
        {
            if (args.Length < 2) return 2;
            logPath = Path.Combine(args[0], "SVC_LOG.TXT");
            string[] steps = args;
            if (args[1].StartsWith("@"))
            {
                string text;
                using (StreamReader r = new StreamReader(Path.Combine(args[0], args[1].Substring(1)))) text = r.ReadToEnd();
                string[] lines = text.Split('\n');
                steps = new string[lines.Length + 1];
                for (int i = 0; i < lines.Length; i++) steps[i + 1] = lines[i].Trim();
            }
            Log("start Svc (read-only) " + string.Join(" ", steps, 1, steps.Length - 1));
            // A reset re-runs the attached stick at boot (docs/56 §6): never call the factory SDK on a booting unit.
            uint up = Uptime();
            if (up < MinUptimeMs)
            {
                Log("ABORT: uptime " + up / 1000 + " s < " + MinUptimeMs / 1000 + " s (boot re-run of the stick); nothing called");
                return 3;
            }
            Vp2Common.Watchdog.Arm(120, Log);
            for (int i = 1; i < steps.Length; i++)
            {
                string st = steps[i];
                if (st == null || st.Length == 0) continue;
                Log("== " + st);
                try
                {
                    if (st == "audio") Audio();
                    else if (st == "radio") Radio();
                    else if (st == "lists") Lists();
                    else if (st.StartsWith("media:")) Media((MediaPlayerTypes.MediaType)Enum.Parse(typeof(MediaPlayerTypes.MediaType), st.Substring(6), false));
                    else if (st.StartsWith("listen:")) Listen(st.Substring(7));
                    else if (st.StartsWith("evmeta:"))
                    {
                        string part = Part(ref st);
                        EventMeta(args[0], st.Substring(7), part);
                    }
                    else if (st.StartsWith("meta:"))
                    {
                        string part = Part(ref st);
                        Meta(args[0], (MediaPlayerTypes.MediaType)Enum.Parse(typeof(MediaPlayerTypes.MediaType), st.Substring(5), false), part);
                    }
                    else if (st.StartsWith("wait:")) System.Threading.Thread.Sleep(int.Parse(st.Substring(5)));
                    else { Log("unknown step"); fails++; }
                }
                catch (Exception e) { fails++; Log(st + ": ERROR " + e.GetType().Name + ": " + e.Message); }
            }
            Log("end fails=" + fails);
            return fails == 0 ? 0 : 1;
        }

        /** ":list" or ":art" at the end of a meta step: only that half, so one run makes one new call (docs/01 rule 9). */
        static string Part(ref string step)
        {
            foreach (string p in new string[] { "list", "art" })
                if (step.EndsWith(":" + p)) { step = step.Substring(0, step.Length - p.Length - 1); return p; }
            return "";
        }

        static void Audio()
        {
            IAudio a = (IAudio)Try("AudioCoreFactory.getAudioCoreInterface", delegate { return AudioCoreFactory.getAudioCoreInterface(); });
            if (a == null) return;
            Try("CurrentEntertainmentAudioSource", delegate { return a.CurrentEntertainmentAudioSource; });
            Try("CurrentEntertainmentSourceState", delegate { return a.CurrentEntertainmentSourceState; });
            Try("CurrentInformationAudioSource", delegate { return a.CurrentInformationAudioSource; });
            Try("CurrentInformationSourceState", delegate { return a.CurrentInformationSourceState; });
            Try("CurrentMuteState", delegate { return a.CurrentMuteState; });
            Try("CurrentVolume", delegate { return a.CurrentVolume; });
            Try("MaxVolume", delegate { return a.MaxVolume; });
            Try("MaxVolumeForApps", delegate { return a.MaxVolumeForApps; });
            // Filled one by one: an array initializer compiles to RuntimeHelpers.InitializeArray, which .NET CF
            // rejects for enum element types (ArgumentException on the unit, 2026-12-25).
            AudioTypes.AudioSource[] srcs = new AudioTypes.AudioSource[4];
            srcs[0] = AudioTypes.AudioSource.ENTERTAINMENT_TUNER_FM;
            srcs[1] = AudioTypes.AudioSource.ENTERTAINMENT_TUNER_AM;
            srcs[2] = AudioTypes.AudioSource.ENTERTAINMENT_USB;
            srcs[3] = AudioTypes.AudioSource.ENTERTAINMENT_BT;
            foreach (AudioTypes.AudioSource s in srcs)
            {
                AudioTypes.AudioSource src = s;
                Try("GetEntertainmentSourceAvailability(" + src + ")", delegate { return a.GetEntertainmentSourceAvailability(src); });
            }
        }

        static void Radio()
        {
            AmFmTuner t = (AmFmTuner)Try("new AmFmTuner", delegate { return new AmFmTuner(); });
            if (t == null) return;
            Try("AmFmTunerState", delegate { return t.AmFmTunerState; });
            Try("GetStationInfo", delegate { AmFmTypes.AmFmStationInfo v = new AmFmTypes.AmFmStationInfo(); bool ok = t.GetStationInfo(out v); return ok + " " + Show(v); });
            Try("GetSignalInfo", delegate { AmFmTypes.AmFmSignalInfo v = new AmFmTypes.AmFmSignalInfo(); bool ok = t.GetSignalInfo(out v); return ok + " " + Show(v); });
            Try("GetRdsRadioText", delegate { string v = ""; bool ok = t.GetRdsRadioText(out v); return ok + " \"" + v + "\""; });
            Try("GetRdsDateTime", delegate { AmFmTypes.AmFmDateTime v = new AmFmTypes.AmFmDateTime(); bool ok = t.GetRdsDateTime(out v); return ok + " " + Show(v); });
            Try("GetAmPresetListSize", delegate { return t.GetAmPresetListSize(); });
            Try("GetFmPresetListSize", delegate { return t.GetFmPresetListSize(); });
            Try("GetFmStationListSize", delegate { return t.GetFmStationListSize(); });
        }

        static void Lists()
        {
            AmFmTuner t = new AmFmTuner();
            ushort am = (ushort)Math.Min(40, (int)t.GetAmPresetListSize());
            ushort fm = (ushort)Math.Min(40, (int)t.GetFmPresetListSize());
            ushort st = (ushort)Math.Min(40, (int)t.GetFmStationListSize());
            Log("sizes am=" + am + " fm=" + fm + " stations=" + st);
            if (am > 0) Try("GetAmPresetList", delegate { AmFmTypes.AmFmPreset[] v = new AmFmTypes.AmFmPreset[am]; bool ok = t.GetAmPresetList(ref v, 0, am); return ok + " " + Show(v); });
            if (fm > 0) Try("GetFmPresetList", delegate { AmFmTypes.AmFmPreset[] v = new AmFmTypes.AmFmPreset[fm]; bool ok = t.GetFmPresetList(ref v, 0, fm); return ok + " " + Show(v); });
            if (st > 0) Try("GetFmStationList", delegate { AmFmTypes.FmStationListEntry[] v = new AmFmTypes.FmStationListEntry[st]; bool ok = t.GetFmStationList(ref v, 0, st); return ok + " " + Show(v); });
        }

        static void Media(MediaPlayerTypes.MediaType type)
        {
            IMediaPlayer p = (IMediaPlayer)Try("MediaPlayer.createInstance(" + type + ", browsing=false)", delegate { return MediaPlayer.createInstance(type, false); });
            if (p == null) return;
            Try("GetDeviceInfo", delegate { MediaPlayerTypes.DeviceInfo v = new MediaPlayerTypes.DeviceInfo(); p.GetDeviceInfo(out v); return v; });
            Try("GetDeckStatus", delegate { return p.GetDeckStatus(); });
            Try("GetDeckEvent", delegate { return p.GetDeckEvent(); });
            Try("GetMediaEvent", delegate { return p.GetMediaEvent(); });
            Try("GetTrackInformation", delegate { MediaPlayerTypes.TrackInformation v = new MediaPlayerTypes.TrackInformation(); p.GetTrackInformation(out v); return v; });
            Try("GetTrackPosition", delegate { return p.GetTrackPosition(); });
            Try("GetTimeInformation", delegate { MediaPlayerTypes.TimeInformation v = new MediaPlayerTypes.TimeInformation(); p.GetTimeInformation(out v); return v; });
            Try("GetTimePosition", delegate { uint v = 0; p.GetTimePosition(out v); return v; });
            Try("GetRandomMode", delegate { return p.GetRandomMode(); });
            Try("GetRepeatMode", delegate { return p.GetRepeatMode(); });
        }
        const int ArtBuffer = 1 << 20;

        static void Meta(string outDir, MediaPlayerTypes.MediaType type, string part)
        {
            IMediaPlayer p = (IMediaPlayer)Try("MediaPlayer.createInstance(" + type + ", browsing=true)", delegate { return MediaPlayer.createInstance(type, true); });
            if (p == null) return;
            IMediaPlayerContentBrowser br = part == "art" ? null : (IMediaPlayerContentBrowser)Try("GetBrowsingControl", delegate { return p.GetBrowsingControl(); });
            Try("GetTrackInformation", delegate { MediaPlayerTypes.TrackInformation v = new MediaPlayerTypes.TrackInformation(); p.GetTrackInformation(out v); return v; });
            if (br != null)
            {
                Try("GetBrowsingCapabilities", delegate { MediaPlayerTypes.BrowsingCapabilities v = new MediaPlayerTypes.BrowsingCapabilities(); return br.GetBrowsingCapabilities(out v) + " " + Show(v); });
                MediaPlayerTypes.BrowseTypeValues want = new MediaPlayerTypes.BrowseTypeValues();
                Wanted(ref want, type);
                MediaPlayerTypes.RequestElements req = new MediaPlayerTypes.RequestElements();
                req.Start = 1; req.NumberOfResults = Rows(p, type);
                if (req.NumberOfResults == 0) { Log("no tracks: playlist not requested"); fails++; return; }
                object e = Try("BrowseCurrentPlaylist", delegate { MediaPlayerTypes.MediaBrowsingError r = br.BrowseCurrentPlaylist(ref req, want); return r + " handle=" + req.Handle; });
                if (e != null && ((string)e).StartsWith("NO_ERROR"))
                {
                    MediaPlayerTypes.RequestInfo info = new MediaPlayerTypes.RequestInfo();
                    int t0 = Environment.TickCount;
                    for (int i = 0; i < 30; i++)
                    {
                        Try("GetCurrentPlaylistInfo #" + i, delegate { return br.GetCurrentPlaylistInfo(req.Handle, out info) + " " + Show(info); });
                        // NumberOfResults = rows in the SDK's buffer: 0 until the reply is stored (docs/58 §8). Total stays 0.
                        if (info.NumberOfResults > 0) break;
                        System.Threading.Thread.Sleep(500);
                    }
                    Log("playlist info after " + (Environment.TickCount - t0) + " ms");
                    // 2026-12-25: GetCurrentPlaylist with Start = 0 killed this process at once, and the unit reset ~2 min
                    // later: rows count from 1, row 0 lies before the buffer. Never call it before rows are there.
                    if (info.NumberOfResults == 0) { Log("playlist not ready: GetCurrentPlaylist skipped"); fails++; }
                    else
                    {
                        req.Start = 1; req.NumberOfResults = Math.Min(req.NumberOfResults, info.NumberOfResults);
                        Try("GetCurrentPlaylist", delegate { MediaPlayerTypes.MetaDataItem[] v; MediaPlayerTypes.MediaBrowsingError r = br.GetCurrentPlaylist(ref req, out v); return r + " " + Show(v); });
                    }
                }
            }
            if (part == "list") return;
            // One GetAlbumArt request only: each call returns a new, increasing value (1, 2, 3 ... on 2026-12-25), so it
            // starts a new request instead of polling. Then GetAlbumArtData is polled once a second.
            ushort h = 0;
            object r0 = Try("GetAlbumArt", delegate { MediaPlayerTypes.AlbumArtReturn v = p.GetAlbumArt(ref h); return v; });
            Log("  handle=" + h);
            if (r0 == null || (MediaPlayerTypes.AlbumArtReturn)r0 == MediaPlayerTypes.AlbumArtReturn.NO_DATA
                || (MediaPlayerTypes.AlbumArtReturn)r0 == MediaPlayerTypes.AlbumArtReturn.ERROR) return;
            ReadArt(outDir, type, p, 8);
        }

        /** Bluetooth answers with the texts of the track that plays, one for each of these three. USB answers with one text per
            row, the title: every field beyond it is read out of the next bytes and comes back wrong (docs/58 §9). */
        static void Wanted(ref MediaPlayerTypes.BrowseTypeValues want, MediaPlayerTypes.MediaType type)
        {
            want.Title = true;
            want.Artist = want.Album = type == MediaPlayerTypes.MediaType.BT_MEDIA;
        }

        /** Rows to ask for: the tracks there are, at most 20 (the reply reports as many rows as were asked for). Bluetooth sends
            ONE row whatever was asked for: a second one would be read past the end of the answer. */
        static ushort Rows(IMediaPlayer p, MediaPlayerTypes.MediaType type)
        {
            if (type == MediaPlayerTypes.MediaType.BT_MEDIA) return 1;
            MediaPlayerTypes.TrackInformation t = new MediaPlayerTypes.TrackInformation();
            Try("GetTrackInformation (rows)", delegate { p.GetTrackInformation(out t); return t; });
            return (ushort)Math.Min(20, (int)t.CurrentNumberOfTracks);
        }

        /** GetAlbumArtData, at most `tries` times once a second while it says DATA_PENDING; the bytes go to OUT_DIR. */
        static void ReadArt(string outDir, MediaPlayerTypes.MediaType type, IMediaPlayer p, int tries)
        {
            IntPtr buf = System.Runtime.InteropServices.Marshal.AllocHGlobal(ArtBuffer);
            try
            {
                byte[] fill = new byte[ArtBuffer];
                int a0 = Environment.TickCount;
                for (int k = 0; k < tries; k++)
                {
                    for (int i = 0; i < fill.Length; i++) fill[i] = 0xA5;
                    System.Runtime.InteropServices.Marshal.Copy(fill, 0, buf, ArtBuffer);
                    object r = Try("GetAlbumArtData #" + k, delegate { return p.GetAlbumArtData(buf); });
                    System.Runtime.InteropServices.Marshal.Copy(buf, fill, 0, ArtBuffer);
                    int n = ArtBuffer;
                    while (n > 0 && fill[n - 1] == 0xA5) n--;
                    Log("  bytes written (last non-0xA5) = " + n + (n > 0 ? ", first bytes " + BitConverter.ToString(fill, 0, Math.Min(16, n)) : "")
                        + " after " + (Environment.TickCount - a0) + " ms");
                    if (n > 0)
                        using (FileStream f = new FileStream(Path.Combine(outDir, "ART_" + type + ".BIN"), FileMode.Create)) f.Write(fill, 0, n);
                    if (r == null || (MediaPlayerTypes.AlbumArtReturn)r != MediaPlayerTypes.AlbumArtReturn.DATA_PENDING) break;
                    System.Threading.Thread.Sleep(1000);
                }
            }
            finally { System.Runtime.InteropServices.Marshal.FreeHGlobal(buf); }
        }
        // ---- R1c: notifications to our own window ----

        static readonly Dictionary<int, string> WmNames = new Dictionary<int, string>();

        static string WmName(int m)
        {
            if (WmNames.Count == 0)
            {
                string[] names = {
                    "750 WM_AUDIO_NEW_JINGLE_STATUS", "751 WM_AUDIO_ENT_SRC_CHANGED", "752 WM_AUDIO_ENT_SRC_NOT_CHANGED",
                    "753 WM_AUDIO_ENT_SRC_STATE_CHANGED", "754 WM_AUDIO_INFO_SRC_CHANGED", "755 WM_AUDIO_INFO_SRC_STATE_CHANGED",
                    "756 WM_AUDIO_VOLUME_CHANGED", "757 WM_AUDIO_MUTE_STATE_CHANGED",
                    "800 WM_MEDIA_CTRL_DEVICE_STATUS", "801 WM_MEDIA_CTRL_DECK_STATUS", "802 WM_MEDIA_CTRL_DECK_EVENT",
                    "803 WM_MEDIA_CTRL_TRACK_POSITION", "804 WM_MEDIA_CTRL_TRACK_INFORMATION", "805 WM_MEDIA_CTRL_RANDOM_MODE",
                    "806 WM_MEDIA_CTRL_REPEAT_MODE", "807 WM_MEDIA_CTRL_TIME_INFORMATION", "808 WM_MEDIA_CTRL_TIME_POSITION",
                    "809 WM_MEDIA_CTRL_MEDIA_EVENT", "80a WM_MEDIA_CTRL_ERROR", "80b WM_MEDIA_CTRL_DEVICE_ERROR",
                    "80c WM_MEDIA_CTRL_SCAN_MODE", "80d WM_MEDIA_CTRL_SELECT_AUX_PLAYER", "80e WM_MEDIA_CTRL_ALBUM_ART",
                    "80f WM_MEDIA_BROWSE_CAPABILITIES", "810 WM_MEDIA_BROWSE_FOLDER_DATA", "811 WM_MEDIA_BROWSE_META_DATA",
                    "812 WM_MEDIA_BROWSE_CURRENT_PLAYLIST", "813 WM_MEDIA_BROWSE_SELECTED_ITEM", "814 WM_MEDIA_BROWSE_SORTING_ORDER",
                    "815 WM_MEDIA_BROWSE_ERROR", "81a WM_MEDIA_CTRL_SET_TIME_POSITION" };
                foreach (string n in names) WmNames[Convert.ToInt32(n.Substring(0, 3), 16)] = n.Substring(4);
            }
            string name;
            return WmNames.TryGetValue(m, out name) ? name : "0x" + m.ToString("x");
        }

        /** Messages of the factory SDKs: WM_AUDIO 0x750-0x799, WM_MEDIA 0x800-0x849, WM_BC 0xB00-0xB4F. */
        static bool SdkMessage(int m)
        {
            return (m >= 0x750 && m <= 0x799) || (m >= 0x800 && m <= 0x849) || (m >= 0xB00 && m <= 0xB4F);
        }

        static int heard;
        static readonly Dictionary<long, bool> arrived = new Dictionary<long, bool>();   // message, and message with its wParam

        static long Key(int m, int w) { return ((long)(w & 0xFFFF) + 1) << 16 | (long)m; }

        static void Heard(int m, IntPtr w, IntPtr l, string via)
        {
            heard++;
            lock (arrived) { arrived[m] = true; arrived[Key(m, w.ToInt32())] = true; }
            Log("msg " + WmName(m) + " w=0x" + w.ToInt32().ToString("x") + " l=0x" + l.ToInt32().ToString("x") + " (" + via + ")");
        }

        static void Listen(string arg)
        {
            int c = arg.LastIndexOf(':');
            string what = arg.Substring(0, c);
            int seconds = Math.Min(60, int.Parse(arg.Substring(c + 1)));
            IntPtr h = Win.Create();
            Log("window 0x" + h.ToInt32().ToString("x"));
            if (h == IntPtr.Zero) { fails++; return; }
            IAudio a = null;
            IMediaPlayer p = null;
            bool registered = false;
            heard = 0;
            try
            {
                if (what == "audio")
                {
                    a = (IAudio)Try("AudioCoreFactory.getAudioCoreInterface", delegate { return AudioCoreFactory.getAudioCoreInterface(); });
                    if (a == null) return;
                    registered = Equals(Try("RegisterAudioClient", delegate { return a.RegisterAudioClient(h); }), true);
                }
                else
                {
                    MediaPlayerTypes.MediaType type = (MediaPlayerTypes.MediaType)Enum.Parse(typeof(MediaPlayerTypes.MediaType), what, false);
                    p = (IMediaPlayer)Try("MediaPlayer.createInstance(" + type + ", browsing=true)", delegate { return MediaPlayer.createInstance(type, true); });
                    if (p == null) return;
                    registered = Equals(Try("RegisterMediaPlayerClient", delegate { return p.RegisterMediaPlayerClient(h); }), true);
                }
                if (!registered) { fails++; return; }
                int t0 = Environment.TickCount;
                Win.Pump(h, seconds * 1000);
                Log("listened " + (Environment.TickCount - t0) + " ms, " + heard + " SDK messages");
            }
            finally
            {
                if (registered && a != null) Try("UnregisterAudioClient", delegate { return a.UnregisterAudioClient(h); });
                if (registered && p != null) Try("UnregisterMediaPlayerClient", delegate { return p.UnregisterMediaPlayerClient(h); });
                Win.Destroy(h);
            }
        }

        /** Pump until message m has arrived (since the last Forget) or ms have passed. key: m, or Key(m, wParam). */
        static bool WaitFor(IntPtr h, int m, long key, int ms)
        {
            int t0 = Environment.TickCount;
            while (true)
            {
                lock (arrived) if (arrived.ContainsKey(key)) { Log(WmName(m) + " after " + (Environment.TickCount - t0) + " ms"); return true; }
                if (Environment.TickCount - t0 >= ms) { Log(WmName(m) + " did not arrive in " + ms + " ms"); return false; }
                Win.Pump(h, 100);
            }
        }

        static void Forget(int m) { lock (arrived) arrived.Remove(m); }

        const int WM_PLAYLIST = 0x812, WM_ART = 0x80E;

        static void EventMeta(string outDir, string arg, string part)
        {
            int c = arg.LastIndexOf(':');
            MediaPlayerTypes.MediaType type = (MediaPlayerTypes.MediaType)Enum.Parse(typeof(MediaPlayerTypes.MediaType), arg.Substring(0, c), false);
            int ms = Math.Min(30, int.Parse(arg.Substring(c + 1))) * 1000;
            IntPtr h = Win.Create();
            if (h == IntPtr.Zero) { Log("no window"); fails++; return; }
            IMediaPlayer p = null;
            bool registered = false;
            try
            {
                p = (IMediaPlayer)Try("MediaPlayer.createInstance(" + type + ", browsing=true)", delegate { return MediaPlayer.createInstance(type, true); });
                if (p == null) return;
                registered = Equals(Try("RegisterMediaPlayerClient", delegate { return p.RegisterMediaPlayerClient(h); }), true);
                if (!registered) { fails++; return; }
                IMediaPlayerContentBrowser br = part == "art" ? null : (IMediaPlayerContentBrowser)Try("GetBrowsingControl", delegate { return p.GetBrowsingControl(); });
                if (br != null) EventPlaylist(type, p, br, h, ms);
                if (part != "list") EventArt(outDir, type, p, h, ms);
            }
            finally
            {
                if (registered) Try("UnregisterMediaPlayerClient", delegate { return p.UnregisterMediaPlayerClient(h); });
                Win.Destroy(h);
            }
        }

        static void EventPlaylist(MediaPlayerTypes.MediaType type, IMediaPlayer p, IMediaPlayerContentBrowser br, IntPtr h, int ms)
        {
            MediaPlayerTypes.BrowseTypeValues want = new MediaPlayerTypes.BrowseTypeValues();
            Wanted(ref want, type);
            MediaPlayerTypes.RequestElements req = new MediaPlayerTypes.RequestElements();
            req.Start = 1; req.NumberOfResults = Rows(p, type);
            if (req.NumberOfResults == 0) { Log("no tracks: playlist not requested"); fails++; return; }
            object e = Try("BrowseCurrentPlaylist", delegate { MediaPlayerTypes.MediaBrowsingError r = br.BrowseCurrentPlaylist(ref req, want); return r + " handle=" + req.Handle; });
            if (e == null || !((string)e).StartsWith("NO_ERROR")) { fails++; return; }
            if (!WaitFor(h, WM_PLAYLIST, Key(WM_PLAYLIST, req.Handle), ms))  // wParam = our handle (seen 2026-12-25)
                { Log("no ready message: GetCurrentPlaylist skipped"); fails++; return; }
            MediaPlayerTypes.RequestInfo info = new MediaPlayerTypes.RequestInfo();
            Try("GetCurrentPlaylistInfo", delegate { return br.GetCurrentPlaylistInfo(req.Handle, out info) + " " + Show(info); });
            if (info.NumberOfResults == 0) { Log("ready message but an empty list: GetCurrentPlaylist skipped"); fails++; return; }
            req.Start = 1; req.NumberOfResults = Math.Min(req.NumberOfResults, info.NumberOfResults);   // rows count from 1
            Try("GetCurrentPlaylist", delegate { MediaPlayerTypes.MetaDataItem[] v; MediaPlayerTypes.MediaBrowsingError r = br.GetCurrentPlaylist(ref req, out v); return r + " " + Show(v); });
        }

        static void EventArt(string outDir, MediaPlayerTypes.MediaType type, IMediaPlayer p, IntPtr wnd, int ms)
        {
            ushort h = 0;
            Forget(WM_ART);
            object r0 = Try("GetAlbumArt", delegate { MediaPlayerTypes.AlbumArtReturn v = p.GetAlbumArt(ref h); return v; });
            Log("  handle=" + h);
            if (r0 == null || (MediaPlayerTypes.AlbumArtReturn)r0 == MediaPlayerTypes.AlbumArtReturn.NO_DATA
                || (MediaPlayerTypes.AlbumArtReturn)r0 == MediaPlayerTypes.AlbumArtReturn.ERROR) return;
            if (!WaitFor(wnd, WM_ART, WM_ART, ms)) { Log("no art message: GetAlbumArtData skipped"); fails++; return; }
            ReadArt(outDir, type, p, 1);
        }

#if FAKE_WIN
        static class Win
        {
            public static IntPtr Create() { return Vp2Fake.FakeWin.Create(); }
            public static void Destroy(IntPtr h) { Vp2Fake.FakeWin.Destroy(h); }
            public static void Pump(IntPtr h, int ms)
            {
                int end = Environment.TickCount + ms;
                while (Environment.TickCount - end < 0)
                {
                    Vp2Fake.FakeWin.Msg m;
                    while (Vp2Fake.FakeWin.Take(h, out m)) if (SdkMessage(m.Message)) Heard(m.Message, m.WParam, m.LParam, "posted");
                    System.Threading.Thread.Sleep(20);
                }
            }
        }
#else
        /** A hidden 1x1 popup window (never shown, so it cannot take focus or touches) with a pump on this thread. Window
            calls as in src/TapTool/Tap.cs (VERIFIED on the unit 2026-12-24). Sent messages arrive in WndProc, posted
            ones in the pump; both are logged. */
        static class Win
        {
            const int WS_POPUP = unchecked((int)0x80000000);
            delegate int WndProcFn(IntPtr h, int m, IntPtr w, IntPtr l);

            [StructLayout(LayoutKind.Sequential)]
            struct WNDCLASS
            {
                public int style; public IntPtr lpfnWndProc; public int cbClsExtra, cbWndExtra;
                public IntPtr hInstance, hIcon, hCursor, hbrBackground, lpszMenuName, lpszClassName;
            }

            [StructLayout(LayoutKind.Sequential)]
            struct MSG { public IntPtr hwnd; public int message; public IntPtr wParam, lParam; public int time, x, y; }

            [DllImport("coredll.dll")] static extern short RegisterClassW(ref WNDCLASS wc);
            [DllImport("coredll.dll")]
            static extern IntPtr CreateWindowExW(int ex, string cls, string title, int style, int x, int y, int w, int h,
                                                 IntPtr parent, IntPtr menu, IntPtr inst, IntPtr param);
            [DllImport("coredll.dll")] static extern bool DestroyWindow(IntPtr h);
            [DllImport("coredll.dll")] static extern int DefWindowProcW(IntPtr h, int m, IntPtr w, IntPtr l);
            [DllImport("coredll.dll")] static extern bool PeekMessageW(out MSG m, IntPtr h, int min, int max, int remove);
            [DllImport("coredll.dll")] static extern int DispatchMessageW(ref MSG m);
            [DllImport("coredll.dll")] static extern IntPtr GetModuleHandleW(IntPtr name);

            static WndProcFn proc;   // kept alive: the native side holds a pointer to it
            static bool pumping;     // messages seen by WndProc while Pump is dispatching were posted, else sent

            static int Proc(IntPtr h, int m, IntPtr w, IntPtr l)
            {
                if (SdkMessage(m)) { Heard(m, w, l, pumping ? "posted" : "sent"); return 0; }
                return DefWindowProcW(h, m, w, l);
            }

            public static IntPtr Create()
            {
                proc = new WndProcFn(Proc);
                WNDCLASS wc = new WNDCLASS();
                wc.lpfnWndProc = Marshal.GetFunctionPointerForDelegate(proc);
                wc.hInstance = GetModuleHandleW(IntPtr.Zero);
                wc.lpszClassName = Marshal.StringToBSTR("Vp2SvcListen");  // as Tap.cs: CF has no StringToHGlobalUni
                if (RegisterClassW(ref wc) == 0) Log("RegisterClass failed (may already exist)");
                return CreateWindowExW(0, "Vp2SvcListen", "", WS_POPUP, 0, 0, 1, 1, IntPtr.Zero, IntPtr.Zero, wc.hInstance, IntPtr.Zero);
            }

            public static void Destroy(IntPtr h) { if (h != IntPtr.Zero) DestroyWindow(h); }

            public static void Pump(IntPtr h, int ms)
            {
                int end = Environment.TickCount + ms;
                MSG msg;
                while (Environment.TickCount - end < 0)
                {
                    while (PeekMessageW(out msg, IntPtr.Zero, 0, 0, 1))
                    {
                        pumping = true;
                        DispatchMessageW(ref msg);
                        pumping = false;
                    }
                    System.Threading.Thread.Sleep(20);
                }
            }
        }
#endif
    }
}
