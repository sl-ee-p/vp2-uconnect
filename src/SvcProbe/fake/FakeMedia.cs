// Fake Continental.Media for off-car rehearsal of src/SvcProbe/Svc.cs under Mono (docs/58 §5). Same namespace, type and
// member signatures as the 12.00.24.01 reference assembly, for the members Svc uses. Behaviour copies what the unit did
// on 2026-12-25 (docs/03, docs/57 R1b):
//   - the native player is cached per MediaType: the first createInstance decides browsing; later calls reuse it;
//   - browsing calls on a player created without browsing return GENERAL_ERROR;
//   - BrowseCurrentPlaylist starts an asynchronous fill: GetCurrentPlaylistInfo echoes NumberOfResults and reports
//     TotalNumberOfResults = 0 until FAKE_FILL_MS (default 1500) have passed;
//   - GetCurrentPlaylist before the list is filled ends the process at once with no managed exception (on the unit it
//     was a native fault that killed Svc.exe, and the unit reset ~2 min later);
//   - GetAlbumArt returns DATA_PENDING and a new, increasing value on every call; GetAlbumArtData returns DATA_PENDING
//     until FAKE_ART_MS (default 2000) after the first request, then writes a 3 KB JPEG-like block and SUCCESS;
//   - RegisterMediaPlayerClient(hWnd) (R1c, not seen on the unit yet: the message flow is the SDK's WM_MEDIA_* list, the
//     timing is a guess): posts WM_MEDIA_CTRL_DECK_STATUS at once and WM_MEDIA_CTRL_TIME_POSITION once a second until
//     UnregisterMediaPlayerClient; a registered client also gets WM_MEDIA_BROWSE_CURRENT_PLAYLIST when the playlist is
//     filled and WM_MEDIA_CTRL_ALBUM_ART when the cover is ready.
// Environment: FAKE_FILL_MS, FAKE_ART_MS, FAKE_NEVER_FILL=1 (the list never fills), FAKE_DECK / FAKE_EVENT (enum names),
// FAKE_TRACKS (track count, default 4), FAKE_THROW=1 (every read throws, as a dead service would). Calls are appended to FAKE_CALLS
// (a file path) if set, one "Media.<member>" per line, so tests can check what was called.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace Continental.Media
{
    public class MediaPlayerTypes
    {
        public enum MediaType { CD = 0, USB_MTP_IPOD = 1, USB_MTP_IPOD_2 = 2, ANALOGUE = 3, BT_MEDIA = 4, EXT_CD = 5, SD_CARD = 6, UNKNOWN = 0xff }
        public enum DeckStatus { PLAY = 0, STOP = 1, PAUSE = 2, LOAD_CONNECT = 3, UNLOAD_DISCONNECT = 4, SEARCH_FORWARD = 5, SEARCH_BACKWARD = 6,
            FAST_FORWARD = 7, FAST_BACKWARD = 8, STOP_FFRW = 0x22, MEDIA_TIMEOUT = 0x50, READ_ANALYSIS = 0x51 }
        public enum DeckEvent { NORMAL_OPERATION = 0, DECK_ERROR = 1 }
        public enum MediaEvent { NORMAL_OPERATION = 0, END_OF_FILE = 7, END_OF_TRACKLIST = 9, FILE_TRACK_NOT_FOUND = 0x11, FILTER_WITH_NO_MEDIA_FILE_TRACK = 0x12 }
        public enum RandomMode { OFF = 0, ON = 0x0c }
        public enum RepeatMode { OFF = 0 }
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
            string v = Environment.GetEnvironmentVariable(env);
            return v == null || v.Length == 0 ? def : (T)Enum.Parse(typeof(T), v, false);
        }

        public static void Called(string member)
        {
            if (Environment.GetEnvironmentVariable("FAKE_THROW") == "1") throw new InvalidOperationException("fake: service down");
            string p = Environment.GetEnvironmentVariable("FAKE_CALLS");
            if (p != null && p.Length > 0) File.AppendAllText(p, "Media." + member + "\n");
        }

        public const int WM_MEDIA_CTRL_DECK_STATUS = 0x801, WM_MEDIA_CTRL_TIME_POSITION = 0x808,
            WM_MEDIA_CTRL_ALBUM_ART = 0x80e, WM_MEDIA_BROWSE_CURRENT_PLAYLIST = 0x812;
        public static IntPtr Client = IntPtr.Zero;  // one registered client window (the SDK's list, simplified)

        public static void Notify(int msg, int w)
        {
            IntPtr h = Client;
            if (h != IntPtr.Zero) Vp2Fake.FakeWin.Post(h, msg, w, 0);
        }

        public static readonly string[] Titles = { "Prova Uno", "Prova Due è", "Prova Tre", "Prova Quattro" };
    }

    public class MediaPlayer : IMediaPlayer
    {
        static readonly Dictionary<MediaPlayerTypes.MediaType, bool> native = new Dictionary<MediaPlayerTypes.MediaType, bool>();
        readonly Browser browser;
        ushort artCounter;
        int artFirst = -1;

        MediaPlayer(bool b) { browser = new Browser(b); }

        public static IMediaPlayer createInstance(MediaPlayerTypes.MediaType MediaType, bool IsBrowsingRequested)
        {
            Fake.Called("createInstance(" + MediaType + "," + IsBrowsingRequested + ")");
            bool b;
            if (!native.TryGetValue(MediaType, out b)) { b = IsBrowsingRequested; native[MediaType] = b; }
            return new MediaPlayer(b);
        }

        public void GetDeviceInfo(out MediaPlayerTypes.DeviceInfo v)
        {
            Fake.Called("GetDeviceInfo");
            v = new MediaPlayerTypes.DeviceInfo();
            v.DeviceClass = MediaPlayerTypes.DeviceClass.MSD; v.DeviceName = "fake (00000000:07e03c00)"; v.DeviceType = MediaPlayerTypes.DeviceType.MSD;
        }
        public MediaPlayerTypes.DeckStatus GetDeckStatus() { Fake.Called("GetDeckStatus"); return Fake.Pick("FAKE_DECK", MediaPlayerTypes.DeckStatus.PLAY); }
        public MediaPlayerTypes.DeckEvent GetDeckEvent() { Fake.Called("GetDeckEvent"); return MediaPlayerTypes.DeckEvent.NORMAL_OPERATION; }
        public MediaPlayerTypes.MediaEvent GetMediaEvent() { Fake.Called("GetMediaEvent"); return Fake.Pick("FAKE_EVENT", MediaPlayerTypes.MediaEvent.NORMAL_OPERATION); }
        public void GetTrackInformation(out MediaPlayerTypes.TrackInformation v)
        {
            Fake.Called("GetTrackInformation");
            v = new MediaPlayerTypes.TrackInformation(); v.CurrentNumberOfTracks = (uint)Fake.Env("FAKE_TRACKS", 4);
            v.CurrentRelativeTrackPosition = v.CurrentNumberOfTracks > 0 ? 1u : 0u;
        }
        public uint GetTrackPosition() { Fake.Called("GetTrackPosition"); return 1; }
        public void GetTimeInformation(out MediaPlayerTypes.TimeInformation v)
        {
            Fake.Called("GetTimeInformation");
            v = new MediaPlayerTypes.TimeInformation(); v.TotalTrackTime = 120;
        }
        public void GetTimePosition(out uint v) { Fake.Called("GetTimePosition"); v = 28; }
        public MediaPlayerTypes.RandomMode GetRandomMode() { Fake.Called("GetRandomMode"); return MediaPlayerTypes.RandomMode.OFF; }
        public MediaPlayerTypes.RepeatMode GetRepeatMode() { Fake.Called("GetRepeatMode"); return MediaPlayerTypes.RepeatMode.OFF; }
        public IMediaPlayerContentBrowser GetBrowsingControl() { Fake.Called("GetBrowsingControl"); return browser; }

        public bool RegisterMediaPlayerClient(IntPtr hWnd)
        {
            Fake.Called("RegisterMediaPlayerClient");
            if (hWnd == IntPtr.Zero) return false;
            Fake.Client = hWnd;
            Fake.Notify(Fake.WM_MEDIA_CTRL_DECK_STATUS, (int)MediaPlayerTypes.DeckStatus.PLAY);
            int t0 = Environment.TickCount;
            Vp2Fake.FakeWin.Every(1000, delegate { return Fake.Client != hWnd; },
                delegate { Fake.Notify(Fake.WM_MEDIA_CTRL_TIME_POSITION, 28 + (Environment.TickCount - t0) / 1000); });
            return true;
        }

        public bool UnregisterMediaPlayerClient(IntPtr hWnd)
        {
            Fake.Called("UnregisterMediaPlayerClient");
            if (Fake.Client != hWnd) return false;
            Fake.Client = IntPtr.Zero;
            return true;
        }

        public MediaPlayerTypes.AlbumArtReturn GetAlbumArt(ref ushort Handle)
        {
            Fake.Called("GetAlbumArt");
            if (artFirst < 0)
            {
                artFirst = Environment.TickCount;
                int wait = Fake.Env("FAKE_ART_MS", 2000);
                Vp2Fake.FakeWin.Every(wait, delegate { return Environment.TickCount - artFirst > wait + 50; },
                    delegate { if (Environment.TickCount - artFirst >= wait) Fake.Notify(Fake.WM_MEDIA_CTRL_ALBUM_ART, 0); });
            }
            Handle = ++artCounter;
            return MediaPlayerTypes.AlbumArtReturn.DATA_PENDING;
        }

        public MediaPlayerTypes.AlbumArtReturn GetAlbumArtData(IntPtr ImageData)
        {
            Fake.Called("GetAlbumArtData");
            if (artFirst < 0) return MediaPlayerTypes.AlbumArtReturn.NO_DATA;
            if (Environment.TickCount - artFirst < Fake.Env("FAKE_ART_MS", 2000)) return MediaPlayerTypes.AlbumArtReturn.DATA_PENDING;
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

        public Browser(bool enabled) { this.enabled = enabled; }

        bool Filled()
        {
            return started >= 0 && Environment.GetEnvironmentVariable("FAKE_NEVER_FILL") != "1"
                && Environment.TickCount - started >= Fake.Env("FAKE_FILL_MS", 1500);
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
            if (!enabled) { req.Handle = 0; return MediaPlayerTypes.MediaBrowsingError.GENERAL_ERROR; }
            started = Environment.TickCount;
            handle = 64201;
            if (Environment.GetEnvironmentVariable("FAKE_NEVER_FILL") != "1")
            {
                int wait = Fake.Env("FAKE_FILL_MS", 1500), t0 = started;
                Vp2Fake.FakeWin.Every(wait, delegate { return Environment.TickCount - t0 > wait + 50; },
                    delegate { if (Environment.TickCount - t0 >= wait) Fake.Notify(Fake.WM_MEDIA_BROWSE_CURRENT_PLAYLIST, 4); });
            }
            req.Handle = handle;
            return MediaPlayerTypes.MediaBrowsingError.NO_ERROR;
        }

        public MediaPlayerTypes.MediaBrowsingError GetCurrentPlaylistInfo(ushort Handle, out MediaPlayerTypes.RequestInfo v)
        {
            Fake.Called("GetCurrentPlaylistInfo");
            v = new MediaPlayerTypes.RequestInfo();
            if (Handle != handle || started < 0) return MediaPlayerTypes.MediaBrowsingError.COULD_NOT_FIND_BUFFER;
            v.NumberOfResults = 20;  // echoes the request, as on the unit
            v.TotalNumberOfResults = Filled() ? 4u : 0u;
            return MediaPlayerTypes.MediaBrowsingError.NO_ERROR;
        }

        public MediaPlayerTypes.MediaBrowsingError GetCurrentPlaylist(ref MediaPlayerTypes.RequestElements req, out MediaPlayerTypes.MetaDataItem[] list)
        {
            Fake.Called("GetCurrentPlaylist");
            if (!Filled() || req.NumberOfResults > 4)
            {
                // The unit: native fault, process gone, no managed exception (docs/58).
                Console.Error.WriteLine("FAKE: native fault in GetCurrentPlaylist (list not ready or request past its end)");
                Environment.Exit(139);
            }
            list = new MediaPlayerTypes.MetaDataItem[req.NumberOfResults];
            for (int i = 0; i < list.Length; i++)
            {
                list[i].TitleName = Fake.Titles[(int)req.Start + i];
                list[i].ArtistName = "VP2 Probe";
                list[i].AlbumName = "R1b Test";
            }
            handle = 0;  // the real wrapper closes the handle (NativeCloseHandle) at the end
            return MediaPlayerTypes.MediaBrowsingError.NO_ERROR;
        }
    }
}
