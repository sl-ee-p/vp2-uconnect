// Fake Continental.Media for off-car rehearsal of src/SvcProbe/Svc.cs under Mono (docs/58 §5). Same namespace, type and
// member signatures as the 12.00.24.01 reference assembly, for the members Svc uses. Behaviour copies what the unit did
// on 2026-12-25 (docs/03, docs/57 R1b):
//   - the native player is cached per MediaType: the first createInstance decides browsing; later calls reuse it;
//   - browsing calls on a player created without browsing return GENERAL_ERROR;
//   - BrowseCurrentPlaylist starts an asynchronous fill: GetCurrentPlaylistInfo reports NumberOfResults = 0 until the reply is
//     stored (FAKE_FILL_MS, default 1500), then the number of rows asked for; TotalNumberOfResults stays 0 (docs/58 §8);
//   - GetCurrentPlaylist counts the stored rows from 1: Start = 0 (memory before the buffer) or no rows yet ends the process at
//     once with no managed exception (on the unit: a native fault that killed Svc.exe, and the unit reset ~2 min later);
//   - GetAlbumArt returns DATA_PENDING and a new, increasing value on every call; GetAlbumArtData returns DATA_PENDING
//     until FAKE_ART_MS (default 2000) after the first request, then writes a 3 KB JPEG-like block and SUCCESS;
//   - RegisterMediaPlayerClient(hWnd) (R1c, not seen on the unit yet: the message flow is the SDK's WM_MEDIA_* list, the
//     timing is a guess): posts WM_MEDIA_CTRL_DECK_STATUS at once and WM_MEDIA_CTRL_TIME_POSITION once a second until
//     UnregisterMediaPlayerClient; a registered client also gets WM_MEDIA_BROWSE_CURRENT_PLAYLIST when the playlist is
//     filled and WM_MEDIA_CTRL_ALBUM_ART when the cover is ready.
// With Vp2Fake.World.On (FakeWin.cs) the state comes from World instead of the environment, on the virtual clock, and
// World counts native faults, open browse handles and commands.
// Environment: FAKE_FILL_MS, FAKE_ART_MS, FAKE_NEVER_FILL=1 (the list never fills), FAKE_DECK / FAKE_EVENT (enum names),
// FAKE_TRACKS (track count, default 4), FAKE_THROW=1 (every read throws, as a dead service would). Calls are appended to FAKE_CALLS
// (a file path) if set, one "Media.<member>" per line, so tests can check what was called.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Vp2Fake;

namespace Continental.Media
{
    public class MediaPlayerTypes
    {
        public enum MediaType { CD = 0, USB_MTP_IPOD = 1, USB_MTP_IPOD_2 = 2, ANALOGUE = 3, BT_MEDIA = 4, EXT_CD = 5, SD_CARD = 6, UNKNOWN = 0xff }
        public enum DeckStatus { PLAY = 0, STOP = 1, PAUSE = 2, LOAD_CONNECT = 3, UNLOAD_DISCONNECT = 4, SEARCH_FORWARD = 5, SEARCH_BACKWARD = 6,
            FAST_FORWARD = 7, FAST_BACKWARD = 8, STOP_FFRW = 0x22, MEDIA_TIMEOUT = 0x50, READ_ANALYSIS = 0x51 }
        public enum DeckEvent { NORMAL_OPERATION = 0, DECK_ERROR = 1 }
        public enum MediaEvent { NORMAL_OPERATION = 0, END_OF_FILE = 7, END_OF_TRACKLIST = 9, FILE_TRACK_NOT_FOUND = 0x11, FILTER_WITH_NO_MEDIA_FILE_TRACK = 0x12 }
        public enum TrackSelection { EXPLICIT = 0, PREVIOUS = 1, NEXT = 2 }
        public enum RandomMode { OFF = 0, ON = 0x0c }
        public enum RepeatMode { OFF = 0, ON = 1 }
        public enum DeviceClass { NONE = 0, UNKNOWN = 1, DATABASE_DEVICE = 2, MSD = 3 }
        public enum DeviceType { IPOD = 1, MTP = 3, MSD = 0x10, NOT_SET = 0xff }
        public enum AlbumArtReturn { DATA_PENDING = 0, NO_DATA = 1, SUCCESS = 2, ERROR = 3 }
        public enum MediaBrowsingError { NO_ERROR = 0, GENERAL_ERROR = 1, NO_FREE_BUFFER = 2, COULD_NOT_FIND_BUFFER = 3, UNINITIALIZED_BUFFER = 4, WRONG_INPUT_DATA = 5, MEDIA_APPLICATION_NOT_READY = 6 }
        public enum ListType { SORTED_UNKNOWN = 0, SORTED_ALPHA = 1, SORTED_NATURAL = 2 }
        public enum RequestPriority { NORMAL = 0, LOW = 1 }

        public struct DeviceInfo { public DeviceClass DeviceClass; public string DeviceName; public byte DeviceNumber; public DeviceType DeviceType; }
        public struct TimeInformation { public uint TotalDiskTime; public uint TotalTitleTime; public uint TotalTrackTime; }
        public struct TrackInformation { public uint CurrentNumberOfTracks; public uint CurrentRelativeTrackPosition; }
        public struct RequestElements { public ushort Handle; public ushort NumberOfResults; public uint Start; }
        public struct RequestInfo { public ListType ListType; public ushort NumberOfResults; public uint Start; public uint TotalNumberOfResults; }
        public struct BrowsingCapabilities { public bool Title; public bool Artist; public bool Album; public bool Genre; public bool Composer; public bool File; public bool Playlist; public bool Audiobook; public bool Podcast; }
        public struct MetaDataItem { public string AlbumName; public string ArtistName; public string AudioBook; public string GenreName; public string PlaylistName; public string Podcast; public string Tag; public string TitleName; }
        public struct BrowseTypeValues
        {
            public bool Album; public bool Artist; public bool AudioBook; public bool Composer; public bool DiretoryName; public bool FileFormat;
            public bool Filename; public bool Genre; public bool Grouping; public bool InfoBitrate; public bool MediaType; public bool PlayListName;
            public bool PlayTime; public bool Podcast; public bool SampleRate; public bool Tag; public bool Title; public bool TrackNumber; public bool Year;
        }
    }

    public interface IMediaPlayerContentBrowser
    {
        MediaPlayerTypes.MediaBrowsingError GetBrowsingCapabilities(out MediaPlayerTypes.BrowsingCapabilities BrowsingCapabilities);
        MediaPlayerTypes.MediaBrowsingError BrowseCurrentPlaylist(ref MediaPlayerTypes.RequestElements RequestElements, MediaPlayerTypes.BrowseTypeValues MetaDataFilter);
        MediaPlayerTypes.MediaBrowsingError GetCurrentPlaylistInfo(ushort Handle, out MediaPlayerTypes.RequestInfo RequestInfo);
        MediaPlayerTypes.MediaBrowsingError GetCurrentPlaylist(ref MediaPlayerTypes.RequestElements RequestElements, out MediaPlayerTypes.MetaDataItem[] MetaDataList);
    }

    public interface IMediaPlayer
    {
        bool RegisterMediaPlayerClient(IntPtr hWnd);
        bool UnregisterMediaPlayerClient(IntPtr hWnd);
        void GetDeviceInfo(out MediaPlayerTypes.DeviceInfo DeviceInfo);
        MediaPlayerTypes.DeckStatus GetDeckStatus();
        MediaPlayerTypes.DeckEvent GetDeckEvent();
        bool SetDeckStatus(MediaPlayerTypes.DeckStatus DeckStatus);
        bool SetTrackPosition(MediaPlayerTypes.TrackSelection TrackSelection, uint TrackPosition);
        MediaPlayerTypes.MediaEvent GetMediaEvent();
        void GetTrackInformation(out MediaPlayerTypes.TrackInformation TrackInformation);
        uint GetTrackPosition();
        void GetTimeInformation(out MediaPlayerTypes.TimeInformation TimeInformation);
        void GetTimePosition(out uint TimePosition);
        MediaPlayerTypes.RandomMode GetRandomMode();
        MediaPlayerTypes.RepeatMode GetRepeatMode();
        IMediaPlayerContentBrowser GetBrowsingControl();
        MediaPlayerTypes.AlbumArtReturn GetAlbumArt(ref ushort Handle);
        MediaPlayerTypes.AlbumArtReturn GetAlbumArtData(IntPtr ImageData);
    }

    static class Fake
    {
        public static int Env(string name, int def)
        {
            string v = Environment.GetEnvironmentVariable(name);
            return v == null || v.Length == 0 ? def : int.Parse(v);
        }

        public static T Pick<T>(string env, T def)
        {
            if (World.On) return (T)Enum.Parse(typeof(T), env == "FAKE_DECK" ? World.Deck : World.Event, false);
            string v = Environment.GetEnvironmentVariable(env);
            return v == null || v.Length == 0 ? def : (T)Enum.Parse(typeof(T), v, false);
        }

        public static void Called(string member)
        {
            if (World.On)
            {
                World.Enter();
                return;
            }
            if (Environment.GetEnvironmentVariable("FAKE_THROW") == "1") throw new InvalidOperationException("fake: service down");
            string p = Environment.GetEnvironmentVariable("FAKE_CALLS");
            if (p != null && p.Length > 0) File.AppendAllText(p, "Media." + member + "\n");
        }

        public const int WM_MEDIA_CTRL_DECK_STATUS = 0x801, WM_MEDIA_CTRL_TIME_POSITION = 0x808,
            WM_MEDIA_CTRL_ALBUM_ART = 0x80e, WM_MEDIA_BROWSE_CURRENT_PLAYLIST = 0x812;
        public static IntPtr Client = IntPtr.Zero;  // one registered client window (the SDK's list, simplified)
        static readonly Dictionary<IntPtr, int> clients = new Dictionary<IntPtr, int>();   // registrations per window

        public static void Notify(int msg, int w)
        {
            IntPtr h = Client;
            if (h != IntPtr.Zero) FakeWin.Post(h, msg, w, 0);
        }

        public static void Add(IntPtr h)
        {
            int n;
            clients.TryGetValue(h, out n);
            clients[h] = n + 1;
            Client = h;
            World.Clients++;
        }

        public static bool Remove(IntPtr h)
        {
            int n;
            if (!clients.TryGetValue(h, out n)) return false;
            if (n > 1) clients[h] = n - 1; else { clients.Remove(h); if (Client == h) Client = IntPtr.Zero; }
            World.Clients--;
            return true;
        }

        /** The unit: a native fault, process gone, no managed exception (docs/58). */
        public static void Fault(string what)
        {
            World.NativeFaults++;
            Console.Error.WriteLine("FAKE: native fault in " + what);
            Environment.Exit(139);
        }

        /** What a track change, a new list or a source switch posts (World only; the unit's real order is unknown). */
        public static void Changed(int msg) { Notify(msg, 0); }

        public static readonly string[] Titles = { "Prova Uno", "Prova Due è", "Prova Tre", "Prova Quattro" };
    }

    public class MediaPlayer : IMediaPlayer
    {
        /** Test hook (World): post a WM_MEDIA_* message to the registered client; forget the process-wide native players. */
        public static void FakeNotify(int msg) { Fake.Changed(msg); }
        public static void FakeForget() { native.Clear(); }
        static readonly Dictionary<MediaPlayerTypes.MediaType, bool> native = new Dictionary<MediaPlayerTypes.MediaType, bool>();
        readonly Browser browser;
        ushort artCounter;
        int artFirst = -1;

        MediaPlayer(MediaPlayerTypes.MediaType t, bool b) { type = t; browser = new Browser(t, b); }
        readonly MediaPlayerTypes.MediaType type;

        public static IMediaPlayer createInstance(MediaPlayerTypes.MediaType MediaType, bool IsBrowsingRequested)
        {
            Fake.Called("createInstance(" + MediaType + "," + IsBrowsingRequested + ")");
            if (World.On && World.CreateThrows > 0) { World.CreateThrows--; throw new InvalidOperationException("fake: no player"); }
            if (World.On && World.CreateNulls > 0) { World.CreateNulls--; return null; }
            bool b;
            if (!native.TryGetValue(MediaType, out b)) { b = IsBrowsingRequested; native[MediaType] = b; }
            return new MediaPlayer(MediaType, b);
        }

        public void GetDeviceInfo(out MediaPlayerTypes.DeviceInfo v)
        {
            Fake.Called("GetDeviceInfo");
            v = new MediaPlayerTypes.DeviceInfo();
            v.DeviceClass = MediaPlayerTypes.DeviceClass.MSD; v.DeviceName = "fake (00000000:07e03c00)"; v.DeviceType = MediaPlayerTypes.DeviceType.MSD;
        }
        public MediaPlayerTypes.DeckStatus GetDeckStatus() { Fake.Called("GetDeckStatus");
            // While another source plays, the Bluetooth player only says whether a phone is connected (unit, 2026-12-25).
            if (World.On && type == MediaPlayerTypes.MediaType.BT_MEDIA && World.Source != "ENTERTAINMENT_BT")
                return World.Phone ? MediaPlayerTypes.DeckStatus.LOAD_CONNECT : MediaPlayerTypes.DeckStatus.UNLOAD_DISCONNECT;
            return Fake.Pick("FAKE_DECK", MediaPlayerTypes.DeckStatus.PLAY); }
        public MediaPlayerTypes.DeckEvent GetDeckEvent() { Fake.Called("GetDeckEvent"); return MediaPlayerTypes.DeckEvent.NORMAL_OPERATION; }
        public MediaPlayerTypes.MediaEvent GetMediaEvent() { Fake.Called("GetMediaEvent"); return Fake.Pick("FAKE_EVENT", MediaPlayerTypes.MediaEvent.NORMAL_OPERATION); }
        public void GetTrackInformation(out MediaPlayerTypes.TrackInformation v)
        {
            Fake.Called("GetTrackInformation");
            v = new MediaPlayerTypes.TrackInformation();
            if (World.On) { v.CurrentNumberOfTracks = (uint)World.Tracks; v.CurrentRelativeTrackPosition = (uint)World.TrackNo; return; }
            v.CurrentNumberOfTracks = (uint)Fake.Env("FAKE_TRACKS", 4);
            v.CurrentRelativeTrackPosition = v.CurrentNumberOfTracks > 0 ? 1u : 0u;
        }
        public uint GetTrackPosition() { Fake.Called("GetTrackPosition"); return 1; }
        public void GetTimeInformation(out MediaPlayerTypes.TimeInformation v)
        {
            Fake.Called("GetTimeInformation");
            v = new MediaPlayerTypes.TimeInformation(); v.TotalTrackTime = World.On ? (uint)World.DurationS : 120;
        }
        public void GetTimePosition(out uint v) { Fake.Called("GetTimePosition"); v = World.On ? (uint)World.PositionS : 28; }
        public MediaPlayerTypes.RandomMode GetRandomMode() { Fake.Called("GetRandomMode"); return type == MediaPlayerTypes.MediaType.BT_MEDIA ? (MediaPlayerTypes.RandomMode)11 : MediaPlayerTypes.RandomMode.OFF; }
        public MediaPlayerTypes.RepeatMode GetRepeatMode() { Fake.Called("GetRepeatMode"); return type == MediaPlayerTypes.MediaType.BT_MEDIA ? (MediaPlayerTypes.RepeatMode)2 : MediaPlayerTypes.RepeatMode.OFF; }
        public IMediaPlayerContentBrowser GetBrowsingControl() { Fake.Called("GetBrowsingControl"); return browser; }

        // Commands (docs/57 R2, never run on the unit): recorded, and World.OnCommand plays the unit's part.
        public bool SetDeckStatus(MediaPlayerTypes.DeckStatus s)
        {
            Fake.Called("SetDeckStatus(" + s + ")");
            return World.Command(type + " SetDeckStatus " + s);
        }

        public bool SetTrackPosition(MediaPlayerTypes.TrackSelection s, uint n)
        {
            Fake.Called("SetTrackPosition(" + s + "," + n + ")");
            return World.Command(type + " SetTrackPosition " + s);
        }

        public bool RegisterMediaPlayerClient(IntPtr hWnd)
        {
            Fake.Called("RegisterMediaPlayerClient");
            if (hWnd == IntPtr.Zero || (World.On && World.RefuseClients)) return false;
            Fake.Add(hWnd);
            Fake.Notify(Fake.WM_MEDIA_CTRL_DECK_STATUS, (int)MediaPlayerTypes.DeckStatus.PLAY);
            if (World.On) return true;   // World posts what the test says
            int t0 = FakeClock.Now;
            FakeWin.Every(1000, delegate { return Fake.Client != hWnd; },
                delegate { Fake.Notify(Fake.WM_MEDIA_CTRL_TIME_POSITION, 28 + (FakeClock.Now - t0) / 1000); });
            return true;
        }

        public bool UnregisterMediaPlayerClient(IntPtr hWnd)
        {
            Fake.Called("UnregisterMediaPlayerClient");
            return Fake.Remove(hWnd);
        }

        public MediaPlayerTypes.AlbumArtReturn GetAlbumArt(ref ushort Handle)
        {
            Fake.Called("GetAlbumArt");
            World.ArtRequests++;
            if (World.On && World.ArtError == "GetAlbumArt ERROR") return MediaPlayerTypes.AlbumArtReturn.ERROR;
            if (World.On && World.Art == null) return MediaPlayerTypes.AlbumArtReturn.NO_DATA;
            if (artFirst < 0 || World.On)
            {
                artFirst = FakeClock.Now;
                int wait = World.On ? World.ArtMs : Fake.Env("FAKE_ART_MS", 2000);
                FakeWin.Every(wait, delegate { return FakeClock.Now - artFirst > wait + 50; },
                    delegate { if (FakeClock.Now - artFirst >= wait) Fake.Notify(Fake.WM_MEDIA_CTRL_ALBUM_ART, 0); });
            }
            Handle = ++artCounter;
            return MediaPlayerTypes.AlbumArtReturn.DATA_PENDING;
        }

        public MediaPlayerTypes.AlbumArtReturn GetAlbumArtData(IntPtr ImageData)
        {
            Fake.Called("GetAlbumArtData");
            World.ArtReads++;
            if (World.On && World.ArtError != null && World.ArtError.StartsWith("GetAlbumArtData "))
                return (MediaPlayerTypes.AlbumArtReturn)Enum.Parse(typeof(MediaPlayerTypes.AlbumArtReturn), World.ArtError.Substring(16), false);
            if (artFirst < 0) return MediaPlayerTypes.AlbumArtReturn.NO_DATA;
            if (FakeClock.Now - artFirst < (World.On ? World.ArtMs : Fake.Env("FAKE_ART_MS", 2000))) return MediaPlayerTypes.AlbumArtReturn.DATA_PENDING;
            if (World.On)
            {
                if (World.Art == null) return MediaPlayerTypes.AlbumArtReturn.NO_DATA;
                Marshal.Copy(World.Art, 0, ImageData, World.Art.Length);
                return MediaPlayerTypes.AlbumArtReturn.SUCCESS;
            }
            byte[] jpg = new byte[3091];
            for (int i = 0; i < jpg.Length; i++) jpg[i] = (byte)(i * 7 + 1);
            jpg[0] = 0xFF; jpg[1] = 0xD8; jpg[jpg.Length - 2] = 0xFF; jpg[jpg.Length - 1] = 0xD9;
            Marshal.Copy(jpg, 0, ImageData, jpg.Length);
            return MediaPlayerTypes.AlbumArtReturn.SUCCESS;
        }
    }

    class Browser : IMediaPlayerContentBrowser
    {
        readonly bool enabled;
        int started = -1;
        ushort handle;

        readonly MediaPlayerTypes.MediaType type;
        bool open;
        uint first;      // item asked for, from 1
        ushort rows;
        bool more;       // more than the title was asked for

        public Browser(MediaPlayerTypes.MediaType type, bool enabled) { this.type = type; this.enabled = enabled; }

        int Total { get { return !World.On ? 4 : type == MediaPlayerTypes.MediaType.BT_MEDIA ? (World.Bt == null ? 0 : 1) : World.Playlist.Count; } }

        bool Filled()
        {
            if (World.On) return started >= 0 && !World.NeverFill && Total > 0 && FakeClock.Now - started >= World.FillMs;
            return started >= 0 && Environment.GetEnvironmentVariable("FAKE_NEVER_FILL") != "1"
                && FakeClock.Now - started >= Fake.Env("FAKE_FILL_MS", 1500);
        }

        static string Swapped(string s)
        {
            char[] c = s.ToCharArray();
            for (int i = 0; i < c.Length; i++) c[i] = (char)((c[i] & 0xFF) << 8 | c[i] >> 8);
            return new string(c);
        }

        public MediaPlayerTypes.MediaBrowsingError GetBrowsingCapabilities(out MediaPlayerTypes.BrowsingCapabilities v)
        {
            Fake.Called("GetBrowsingCapabilities");
            v = new MediaPlayerTypes.BrowsingCapabilities();
            if (!enabled) return MediaPlayerTypes.MediaBrowsingError.GENERAL_ERROR;
            v.Title = true; v.Artist = true; v.Album = true; v.File = true;
            return MediaPlayerTypes.MediaBrowsingError.NO_ERROR;
        }

        public MediaPlayerTypes.MediaBrowsingError BrowseCurrentPlaylist(ref MediaPlayerTypes.RequestElements req, MediaPlayerTypes.BrowseTypeValues filter)
        {
            Fake.Called("BrowseCurrentPlaylist");
            if (World.On && World.BrowseError == "BrowseCurrentPlaylist") return MediaPlayerTypes.MediaBrowsingError.GENERAL_ERROR;
            if (!enabled) { req.Handle = 0; return MediaPlayerTypes.MediaBrowsingError.GENERAL_ERROR; }
            started = FakeClock.Now;
            first = Math.Max(1u, req.Start); rows = req.NumberOfResults; more = filter.Artist || filter.Album;
            handle = World.On ? (ushort)(handle == 0 ? 64201 : handle + 1) : (ushort)64201;
            if (World.On && !open) { open = true; World.OpenHandles++; World.MaxOpenHandles = Math.Max(World.MaxOpenHandles, World.OpenHandles); }
            if (World.On ? !World.NeverFill : Environment.GetEnvironmentVariable("FAKE_NEVER_FILL") != "1")
            {
                int wait = World.On ? World.FillMs : Fake.Env("FAKE_FILL_MS", 1500), t0 = started, h0 = handle;
                FakeWin.Every(wait, delegate { return FakeClock.Now - t0 > wait + 50; },
                    delegate { if (FakeClock.Now - t0 >= wait) Fake.Notify(Fake.WM_MEDIA_BROWSE_CURRENT_PLAYLIST, h0); });
            }
            req.Handle = handle;
            return MediaPlayerTypes.MediaBrowsingError.NO_ERROR;
        }

        public MediaPlayerTypes.MediaBrowsingError GetCurrentPlaylistInfo(ushort Handle, out MediaPlayerTypes.RequestInfo v)
        {
            Fake.Called("GetCurrentPlaylistInfo");
            v = new MediaPlayerTypes.RequestInfo();
            if (Handle != handle || started < 0) return MediaPlayerTypes.MediaBrowsingError.COULD_NOT_FIND_BUFFER;
            v.NumberOfResults = Filled() ? rows : (ushort)0;
            return MediaPlayerTypes.MediaBrowsingError.NO_ERROR;
        }

        public MediaPlayerTypes.MediaBrowsingError GetCurrentPlaylist(ref MediaPlayerTypes.RequestElements req, out MediaPlayerTypes.MetaDataItem[] list)
        {
            Fake.Called("GetCurrentPlaylist");
            if (!Filled() || req.Start == 0 || req.Start - 1 + req.NumberOfResults > rows || req.Handle != handle)
                Fake.Fault("GetCurrentPlaylist (no rows yet, row 0, rows past the end, or a closed handle)");
            if (type == MediaPlayerTypes.MediaType.BT_MEDIA && rows != 1) Fake.Fault("GetCurrentPlaylist (Bluetooth sends one row)");
            list = new MediaPlayerTypes.MetaDataItem[req.NumberOfResults];
            if (World.On && World.BrowseError == "GetCurrentPlaylist")
            {
                if (open) { open = false; World.OpenHandles--; }
                started = -1;
                return MediaPlayerTypes.MediaBrowsingError.GENERAL_ERROR;
            }
            for (int i = 0; i < list.Length; i++)
            {
                int item = (int)(first + req.Start) - 2 + i;
                if (item >= Total) continue;     // rows past the last track stay empty
                string[] t = !World.On ? new string[] { Fake.Titles[item], "VP2 Probe", "R1b Test" }
                    : type == MediaPlayerTypes.MediaType.BT_MEDIA ? World.Bt : World.Playlist[item];
                list[i].TitleName = t[0];
                if (!more) continue;
                bool bt = type == MediaPlayerTypes.MediaType.BT_MEDIA;      // USB sends the title only (unit, 2026-12-25; docs/58 §9)
                list[i].ArtistName = bt ? t[1] : Swapped(t[0]); list[i].AlbumName = bt ? t[2] : t[0];
            }
            if (open) { open = false; World.OpenHandles--; }
            started = -1;
            if (!World.On) handle = 0;  // the real wrapper closes the handle (NativeCloseHandle) at the end
            return MediaPlayerTypes.MediaBrowsingError.NO_ERROR;
        }
    }
}
