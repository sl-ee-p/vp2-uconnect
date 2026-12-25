// Fake Continental.Audio and Continental.Broadcast for the off-car rehearsal of src/SvcProbe/Svc.cs (docs/58 §5). Built
// twice, once per assembly name (-define:FAKE_AUDIO / -define:FAKE_BROADCAST). Values copy the unit's reads of
// 2026-12-25 (docs/03); only the members Svc uses exist. The audio part needs FakeWin.dll (-r:).
using System;

#if FAKE_AUDIO
namespace Continental.Audio
{
    public class AudioTypes
    {
        public enum MuteState { MUTE_INACTIVE = 0, MUTE_ACTIVE = 1 }
        public enum AudioSource
        {
            UNKNOWN = 0, JINGLE = 1, PDC = 2, TA = 3, TEL = 4, TEL_RING = 5, SPEECH_PROMPT = 6, ENTERTAINMENT_DAB = 7,
            ENTERTAINMENT_SDARS = 8, ENTERTAINMENT_USB = 9, ENTERTAINMENT_CD = 10, ENTERTAINMENT_BT = 11, ENTERTAINMENT_AUXIN = 12,
            ENTERTAINMENT_USB_2 = 13, ENTERTAINMENT_TUNER_AM = 14, ENTERTAINMENT_TUNER_FM = 15, ENTERTAINMENT_STREAMING = 16,
            ENTERTAINMENT_SD_CARD = 17, ENTERTAINMENT_VIA_MOBILE = 18
        }
        public enum AudioSourceState { UNKNOWN = 0, SOURCE_STOPPED = 1, SOURCE_PAUSED = 2, SOURCE_ACTIVE = 3, SOURCE_INACTIVE = 4, SOURCE_PENDING = 5 }
        public enum AudioSourceAvailability { UNKNOWN = 0, NOT_AVAILABLE = 1, AVAILABLE_NOT_READY = 2, AVAILABLE = 3 }
    }

    public interface IAudio
    {
        AudioTypes.AudioSource CurrentEntertainmentAudioSource { get; }
        AudioTypes.AudioSourceState CurrentEntertainmentSourceState { get; }
        AudioTypes.AudioSource CurrentInformationAudioSource { get; }
        AudioTypes.AudioSourceState CurrentInformationSourceState { get; }
        AudioTypes.MuteState CurrentMuteState { get; }
        int CurrentVolume { get; }
        byte MaxVolume { get; }
        byte MaxVolumeForApps { get; }
        AudioTypes.AudioSourceAvailability GetEntertainmentSourceAvailability(AudioTypes.AudioSource source);
        bool SetEntertainmentSource(AudioTypes.AudioSource audioSource);
        bool RegisterAudioClient(IntPtr hWnd);
        bool UnregisterAudioClient(IntPtr hWnd);
    }

    public class AudioCoreFactory
    {
        /** Test hook (World): post a WM_AUDIO_* message to the registered client. */
        public static void FakeNotify(int msg) { FakeAudio.Notify(msg); }
        public static IAudio getAudioCoreInterface() { return new FakeAudio(); }
    }

    class FakeAudio : IAudio
    {
        public AudioTypes.AudioSource CurrentEntertainmentAudioSource
        {
            get
            {
                if (Vp2Fake.World.On)
                {
                    Vp2Fake.World.Enter();
                    return (AudioTypes.AudioSource)Enum.Parse(typeof(AudioTypes.AudioSource), Vp2Fake.World.Source, false);
                }
                if (Environment.GetEnvironmentVariable("FAKE_THROW") == "1") throw new InvalidOperationException("fake: service down");
                string v = Environment.GetEnvironmentVariable("FAKE_SOURCE");
                return v == null || v.Length == 0 ? AudioTypes.AudioSource.ENTERTAINMENT_USB : (AudioTypes.AudioSource)Enum.Parse(typeof(AudioTypes.AudioSource), v, false);
            }
        }
        public AudioTypes.AudioSourceState CurrentEntertainmentSourceState { get { return AudioTypes.AudioSourceState.SOURCE_ACTIVE; } }
        public AudioTypes.AudioSource CurrentInformationAudioSource { get { return AudioTypes.AudioSource.UNKNOWN; } }
        public AudioTypes.AudioSourceState CurrentInformationSourceState { get { return AudioTypes.AudioSourceState.SOURCE_INACTIVE; } }
        public AudioTypes.MuteState CurrentMuteState { get { return AudioTypes.MuteState.MUTE_INACTIVE; } }
        public int CurrentVolume { get { return 8; } }
        public byte MaxVolume { get { return 38; } }
        public byte MaxVolumeForApps { get { return 28; } }
        public AudioTypes.AudioSourceAvailability GetEntertainmentSourceAvailability(AudioTypes.AudioSource source)
        {
            return AudioTypes.AudioSourceAvailability.AVAILABLE;
        }

        // Command: recorded, and World.OnCommand plays the unit's part. The managed SDK sends only 7..18, asynchronously.
        public bool SetEntertainmentSource(AudioTypes.AudioSource audioSource)
        {
            if ((int)audioSource < 7 || (int)audioSource > 18) return false;
            string p = Environment.GetEnvironmentVariable("FAKE_CALLS");
            if (!Vp2Fake.World.On && p != null && p.Length > 0) System.IO.File.AppendAllText(p, "Audio.SetEntertainmentSource(" + audioSource + ")\n");
            return Vp2Fake.World.Command("SetEntertainmentSource " + audioSource);
        }

        // R1c guess (not seen on the unit): one WM_AUDIO_ENT_SRC_STATE_CHANGED right after registration.
        static IntPtr client = IntPtr.Zero;
        internal static void Notify(int msg) { if (client != IntPtr.Zero) Vp2Fake.FakeWin.Post(client, msg, 0, 0); }
        public bool RegisterAudioClient(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero || (Vp2Fake.World.On && Vp2Fake.World.RefuseClients)) return false;
            client = hWnd;
            Vp2Fake.World.Clients++;
            Vp2Fake.FakeWin.Post(hWnd, 0x753, (int)AudioTypes.AudioSourceState.SOURCE_ACTIVE, 0);
            return true;
        }
        public bool UnregisterAudioClient(IntPtr hWnd)
        {
            if (client != hWnd) return false;
            client = IntPtr.Zero;
            Vp2Fake.World.Clients--;
            return true;
        }
    }
}
#endif

#if FAKE_BROADCAST
namespace Continental.Broadcast
{
    public class AmFmTypes
    {
        public enum TunerState { Tuning = 0, Tuned = 1 }
        public enum SeekDirection { SeekUp = 0, SeekDown = 1 }
        public enum PresetSelection { NextPreset = 0, PreviousPreset = 1, Position = 2 }
        public enum Waveband { Unknown = 0, FM = 1, LW = 2, MW = 3, SW = 4 }
        public struct AmFmStationInfo { public string PsName; public Waveband Waveband; public ushort ProgramID; public uint Frequency; public byte Pty; }
        public struct AmFmSignalInfo { public int SignalStrength; public int Quality; }
        public struct AmFmDateTime { public byte Hour; public byte Minutes; public byte Day; public byte Month; public ushort Year; }
        public struct AmFmPreset { public string PsName; public Waveband Waveband; public uint Frequency; public byte Empty; public byte Selection; }
        public struct FmStationListEntry { public uint Index; public string PsName; public uint Frequency; }
    }

    /// <summary>Default: the unit's AM 576 kHz with three empty presets (2026-12-25). FAKE_FM=1: an FM station with RDS
    /// and presets (FAKE_FM_KHZ frequency value as the SDK would report it, default 102500); FAKE_TUNING=1: tuning.</summary>
    public class AmFmTuner
    {
        /** World: the scripted tuner; AM or FM by the entertainment source. */
        static bool W
        {
            get
            {
                if (!Vp2Fake.World.On) return false;
                Vp2Fake.World.TunerCalls++;
                Vp2Fake.World.Enter();
                if (Vp2Fake.World.TunerThrow) throw new InvalidOperationException("fake: tuner down");
                return true;
            }
        }
        static bool Fm { get { if (Vp2Fake.World.On) { if (Vp2Fake.World.Source.StartsWith("ENTERTAINMENT_TUNER")) fm = Vp2Fake.World.Source.EndsWith("FM"); return fm; } return Environment.GetEnvironmentVariable("FAKE_FM") == "1"; } }
        static uint FmFreq { get { string v = Environment.GetEnvironmentVariable("FAKE_FM_KHZ"); return v == null || v.Length == 0 ? 102500u : uint.Parse(v); } }

        public AmFmTypes.TunerState AmFmTunerState
        {
            get { if (W) return Vp2Fake.World.Tuning ? AmFmTypes.TunerState.Tuning : AmFmTypes.TunerState.Tuned; return Environment.GetEnvironmentVariable("FAKE_TUNING") == "1" ? AmFmTypes.TunerState.Tuning : AmFmTypes.TunerState.Tuned; }
        }
        public bool GetStationInfo(out AmFmTypes.AmFmStationInfo v)
        {
            v = new AmFmTypes.AmFmStationInfo();
            if (W)
            {
                if (Vp2Fake.World.TunerRefuse) return false;
                v.Waveband = Fm ? AmFmTypes.Waveband.FM : AmFmTypes.Waveband.MW; v.Frequency = (uint)Vp2Fake.World.Frequency;
                v.PsName = Vp2Fake.World.Ps; v.Pty = (byte)Vp2Fake.World.Pty;
                return true;
            }
            if (Fm) { v.Waveband = AmFmTypes.Waveband.FM; v.Frequency = FmFreq; v.PsName = "RTL102.5"; v.Pty = 10; }
            else { v.Waveband = AmFmTypes.Waveband.MW; v.Frequency = 576; }
            return true;
        }
        public bool Seek(AmFmTypes.SeekDirection d) { return W && Vp2Fake.World.Command("Seek " + d); }
        public bool SetPreset(AmFmTypes.PresetSelection s, ushort n) { return W && Vp2Fake.World.Command("SetPreset " + s + " " + n); }
        public bool GetSignalInfo(out AmFmTypes.AmFmSignalInfo v) { v = new AmFmTypes.AmFmSignalInfo(); if (W && Vp2Fake.World.TunerRefuse) return false; v.SignalStrength = 80; v.Quality = 70; return true; }
        public bool GetRdsRadioText(out string v) { if (W) { v = Vp2Fake.World.TunerRefuse ? null : Vp2Fake.World.RadioText; return v != null; } v = Fm ? "Ora in onda: Vasco Rossi" : ""; return Fm; }
        public bool GetRdsDateTime(out AmFmTypes.AmFmDateTime v) { v = new AmFmTypes.AmFmDateTime(); return false; }
        public ushort GetAmPresetListSize() { return W ? (ushort)Vp2Fake.World.Presets.Count : (ushort)3; }
        public ushort GetFmPresetListSize() { return W ? (ushort)Vp2Fake.World.Presets.Count : (ushort)2; }
        public ushort GetFmStationListSize() { return 0; }
        static bool fm = true;   // the tuner keeps its band while another source plays
        static bool WorldPresets(AmFmTypes.AmFmPreset[] v, int start, int count)
        {
            if (Vp2Fake.World.PresetsRefuse) return false;
            for (int i = 0; i < count; i++)
            {
                object[] p = Vp2Fake.World.Presets[start + i];
                v[i] = new AmFmTypes.AmFmPreset(); v[i].PsName = (string)p[0]; v[i].Frequency = (uint)(int)p[1]; v[i].Empty = (byte)((int)p[1] == 0 ? 1 : 0);
            }
            return true;
        }
        public bool GetAmPresetList(ref AmFmTypes.AmFmPreset[] v, ushort start, ushort count)
        {
            if (W) return WorldPresets(v, start, count);
            for (int i = 0; i < count && i < v.Length; i++) { v[i] = new AmFmTypes.AmFmPreset(); v[i].Empty = 1; }
            return true;
        }
        public bool GetFmPresetList(ref AmFmTypes.AmFmPreset[] v, ushort start, ushort count)
        {
            if (W) return WorldPresets(v, start, count);
            string[] names = { "Deejay", "RTL102.5" }; uint[] f = { 99700, FmFreq };
            for (int i = 0; i < count && i < v.Length && i < 2; i++)
            {
                v[i] = new AmFmTypes.AmFmPreset(); v[i].PsName = names[i]; v[i].Frequency = f[i]; v[i].Waveband = AmFmTypes.Waveband.FM; v[i].Empty = 0;
            }
            return true;
        }
        public bool GetFmStationList(ref AmFmTypes.FmStationListEntry[] v, ushort start, ushort count) { return false; }
    }
}
#endif
