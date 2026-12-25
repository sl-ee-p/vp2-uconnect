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
//   wait:MS
// Only Get*/Current* members and the read-only browse requests above are called: no Seek, SetPreset, SetFrequency,
// SetWaveband, SetDeckStatus, SetTrackPosition, SetVolume, SetMute, SetEntertainmentSource, PlaySelectedBrowsedItem,
// no client registration. Every call is timed and logged with
// all struct fields to OUT_DIR\SVC_LOG.TXT. Arms src/Common/Watchdog.cs (120 s). The native clients these classes create
// live in this process and end when it exits.
using System;
using System.IO;
using System.Reflection;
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
                    else if (st.StartsWith("meta:")) Meta(args[0], (MediaPlayerTypes.MediaType)Enum.Parse(typeof(MediaPlayerTypes.MediaType), st.Substring(5), false));
                    else if (st.StartsWith("wait:")) System.Threading.Thread.Sleep(int.Parse(st.Substring(5)));
                    else { Log("unknown step"); fails++; }
                }
                catch (Exception e) { fails++; Log(st + ": ERROR " + e.GetType().Name + ": " + e.Message); }
            }
            Log("end fails=" + fails);
            return fails == 0 ? 0 : 1;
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

        static void Meta(string outDir, MediaPlayerTypes.MediaType type)
        {
            IMediaPlayer p = (IMediaPlayer)Try("MediaPlayer.createInstance(" + type + ", browsing=true)", delegate { return MediaPlayer.createInstance(type, true); });
            if (p == null) return;
            IMediaPlayerContentBrowser br = (IMediaPlayerContentBrowser)Try("GetBrowsingControl", delegate { return p.GetBrowsingControl(); });
            Try("GetTrackInformation", delegate { MediaPlayerTypes.TrackInformation v = new MediaPlayerTypes.TrackInformation(); p.GetTrackInformation(out v); return v; });
            if (br != null)
            {
                Try("GetBrowsingCapabilities", delegate { MediaPlayerTypes.BrowsingCapabilities v = new MediaPlayerTypes.BrowsingCapabilities(); return br.GetBrowsingCapabilities(out v) + " " + Show(v); });
                MediaPlayerTypes.BrowseTypeValues want = new MediaPlayerTypes.BrowseTypeValues();
                want.Title = true; want.Artist = true; want.Album = true; want.TrackNumber = true; want.PlayTime = true; want.Filename = true;
                MediaPlayerTypes.RequestElements req = new MediaPlayerTypes.RequestElements();
                req.Start = 0; req.NumberOfResults = 20;
                object e = Try("BrowseCurrentPlaylist", delegate { MediaPlayerTypes.MediaBrowsingError r = br.BrowseCurrentPlaylist(ref req, want); return r + " handle=" + req.Handle; });
                if (e != null && ((string)e).StartsWith("NO_ERROR"))
                {
                    MediaPlayerTypes.RequestInfo info = new MediaPlayerTypes.RequestInfo();
                    int t0 = Environment.TickCount;
                    for (int i = 0; i < 30; i++)
                    {
                        Try("GetCurrentPlaylistInfo #" + i, delegate { return br.GetCurrentPlaylistInfo(req.Handle, out info) + " " + Show(info); });
                        // Only TotalNumberOfResults says the list is ready: NumberOfResults echoes the request (20).
                        if (info.TotalNumberOfResults > 0) break;
                        System.Threading.Thread.Sleep(500);
                    }
                    Log("playlist info after " + (Environment.TickCount - t0) + " ms");
                    // 2026-12-25: GetCurrentPlaylist on a list that was not ready (Total 0) killed this process at
                    // once, and the unit reset ~2 min later. Never call it before the list is ready.
                    if (info.TotalNumberOfResults == 0) { Log("playlist not ready: GetCurrentPlaylist skipped"); fails++; }
                    else
                    {
                        req.NumberOfResults = (ushort)Math.Min(20, (int)info.TotalNumberOfResults);
                        Try("GetCurrentPlaylist", delegate { MediaPlayerTypes.MetaDataItem[] v; MediaPlayerTypes.MediaBrowsingError r = br.GetCurrentPlaylist(ref req, out v); return r + " " + Show(v); });
                    }
                }
            }
            // One GetAlbumArt request only: each call returns a new, increasing value (1, 2, 3 ... on 2026-12-25), so it
            // starts a new request instead of polling. Then GetAlbumArtData is polled once a second.
            ushort h = 0;
            object r0 = Try("GetAlbumArt", delegate { MediaPlayerTypes.AlbumArtReturn v = p.GetAlbumArt(ref h); return v; });
            Log("  handle=" + h);
            if (r0 == null || (MediaPlayerTypes.AlbumArtReturn)r0 == MediaPlayerTypes.AlbumArtReturn.NO_DATA
                || (MediaPlayerTypes.AlbumArtReturn)r0 == MediaPlayerTypes.AlbumArtReturn.ERROR) return;
            IntPtr buf = System.Runtime.InteropServices.Marshal.AllocHGlobal(ArtBuffer);
            try
            {
                byte[] fill = new byte[ArtBuffer];
                int a0 = Environment.TickCount;
                for (int k = 0; k < 8; k++)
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
    }
}
