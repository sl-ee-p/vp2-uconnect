// Track 3.2 Subtle Non-Spoken Acoustic Feedback (SGA1: JT 1..7 / JT 17; Rule-9 gated, NOT in shipped build):
// Strictly zero TTS. Suppresses all chimes whenever hands-free phone call is active (CVTOSDKAPPACCESS.DLL!PSDK_getCallState).
// Enforces the <255-char path limit on NativePlayMp3Jingle (JT 17, docs/69 A23 & A25). Pure logic, C# 2.0.
using System;
using System.Runtime.InteropServices;

namespace Vp2Pending
{
    public enum SystemChime { Conf1 = 1, Conf2 = 2, Conf3 = 3, Alert1 = 4, Alert2 = 5, Alert3 = 6, Alert4 = 7 }

    public interface IChimeHost
    {
        bool IsCallActive();
        bool PlaySystemJingle(int jingleType);
        bool PlayMp3Jingle(string path);
    }

    public sealed class ChimePlayer
    {
        public const int MinGapMs = 1200;
        public const int MaxMp3PathChars = 254; // NativePlayMp3Jingle <255 char buffer (docs/69 A23)

        private readonly IChimeHost host;
        private long lastAt = long.MinValue;
        public bool Muted;

        public ChimePlayer(IChimeHost host) { this.host = host; }

        private bool CanPlay(long nowMs)
        {
            if (Muted || host.IsCallActive()) return false;
            return lastAt == long.MinValue || nowMs - lastAt >= MinGapMs;
        }

        /// <summary>Plays a zero-file, zero-RAM C64x+ DSP sine chime (JT 1..7) if unmuted, not in a call, and past debounce gap.</summary>
        public bool Play(SystemChime chime, long nowMs)
        {
            if (!CanPlay(nowMs)) return false;
            if (!host.PlaySystemJingle((int)chime)) return false;
            lastAt = nowMs;
            return true;
        }

        /// <summary>Plays a 44.1 kHz stereo-panned MP3 click (JT 17) after checking call state, debounce, and the 254-char path cap.</summary>
        public bool PlayMp3(string path, long nowMs)
        {
            if (path == null || path.Length == 0 || path.Length > MaxMp3PathChars) return false;
            if (!CanPlay(nowMs)) return false;
            if (!host.PlayMp3Jingle(path)) return false;
            lastAt = nowMs;
            return true;
        }
    }

#if VP2_CHIME
    /// <summary>Pure-C chime and call-guard exports (STATIC, docs/69 A23 &amp; A25; live ducking UNKNOWN until rehearsed).</summary>
    internal static class ChimeNative
    {
        [DllImport("CVTOSDKAPPACCESS.DLL")] internal static extern int PSDK_getCallState(out int state);
        [DllImport("ENTAUDIOSDK_API.DLL")] internal static extern int NativePlayJingle(int jingleType, int priority);
        [DllImport("ENTAUDIOSDK_API.DLL", CharSet = CharSet.Unicode)] internal static extern int NativePlayMp3Jingle(string path, int priority);
    }
#endif
}
