// Track 2.3 ILM1: Dimming, Read-Only Headlight/Dimmer Poll & Failsafe Night Black Panel / "Notte Pura" (Rule-9 gated, NOT in shipped build):
//   - ssw_Illu.dll (ILM1:, image_0019.bin 0x4030b8d0..0x4030bccc, STATIC, docs/69 H1 & §4.4):
//       Read-only IOCTLs: 3 GetControlMode, 5 GetDimming, 7 GetDimmingPercentage, 8 GetDutyForIllu, 12 GetHeadlightState
//       Write IOCTLs:     4 SetDimming, 6 SetDimmingPercentage, 10 SwitchDisplayIllumination (0=off, 1=on)
//   - NEVER wait on auto-reset LTC_EVENT_HEADLIGHT_STATE_CHANGE (owned by factory HMI); poll opcode 12 every 1-2 s instead.
//   - SAFETY INVARIANT (docs/69 §4.4): Restore() MUST run on deactivate, dispose, parking radar entry, and process exit so
//     the LCD backlight can never be left stuck off after our app exits.
// Pure logic, C# 2.0.
using System;
using System.Runtime.InteropServices;

namespace Vp2Pending
{
    public static class IlmIoctl
    {
        public const string DeviceName = "ILM1:";
        // Read-only opcodes
        public const int GetControlMode = 3;
        public const int GetDimming = 5;
        public const int GetDimmingPercentage = 7;
        public const int GetDutyForIllu = 8;
        public const int GetHeadlightState = 12;
        // Write opcodes (Rule-9 gated; require Restore() failsafe)
        public const int SetDimming = 4;
        public const int SetDimmingPercentage = 6;
        public const int SwitchDisplayIllumination = 10;
    }

    public enum NightPanelMode { Off, SaabBlackPanel, NottePura }

    public interface IIllumHost
    {
        bool ReadHeadlightNight();
        int ReadDimmingPct();
        bool SetDimmingPct(int pct);
        bool SetBacklight(bool on);
    }

    /// <summary>Failsafe controller for Saab-style Black Panel (minimum non-zero dimming) and "Notte Pura" (auto-wake 5 s on real events).</summary>
    public sealed class BlackPanelController
    {
        public const int MinSafeDimmingPct = 8;
        public const int WakeMs = 5000;

        private readonly IIllumHost host;
        private NightPanelMode mode = NightPanelMode.Off;
        private int savedDimming = -1;
        private bool backlightOff;
        private long wakeUntil = long.MinValue;

        public BlackPanelController(IIllumHost host) { this.host = host; }

        public NightPanelMode Mode { get { return mode; } }
        public bool BacklightOff { get { return backlightOff; } }

        public bool Enter(NightPanelMode target)
        {
            if (target == NightPanelMode.Off) { Restore(); return true; }
            if (savedDimming < 0) savedDimming = Math.Max(MinSafeDimmingPct, Math.Min(100, host.ReadDimmingPct()));
            mode = target;
            wakeUntil = long.MinValue;
            if (target == NightPanelMode.SaabBlackPanel)
            {
                if (backlightOff) { host.SetBacklight(true); backlightOff = false; }
                return host.SetDimmingPct(MinSafeDimmingPct);
            }
            // Notte Pura: full backlight off until an event wakes it for 5 s
            backlightOff = host.SetBacklight(false);
            return backlightOff;
        }

        /// <summary>Wakes the display for 5 s on a real event (DNA flip, parking radar, warm-up, DPF regen, track change, touch).</summary>
        public void WakeOnEvent(long nowMs)
        {
            if (mode != NightPanelMode.NottePura) return;
            if (backlightOff) { host.SetBacklight(true); backlightOff = false; }
            wakeUntil = nowMs + WakeMs;
        }

        /// <summary>Returns display to Notte Pura dark state once the 5 s wake window expires.</summary>
        public void Tick(long nowMs)
        {
            if (mode == NightPanelMode.NottePura && !backlightOff && wakeUntil != long.MinValue && nowMs >= wakeUntil)
            {
                wakeUntil = long.MinValue;
                backlightOff = host.SetBacklight(false);
            }
        }

        /// <summary>Mandatory failsafe: always restores backlight ON and exact prior cabin dimming on deactivate/exit/fault.</summary>
        public void Restore()
        {
            if (backlightOff) { host.SetBacklight(true); backlightOff = false; }
            if (savedDimming >= 0) { host.SetDimmingPct(savedDimming); savedDimming = -1; }
            mode = NightPanelMode.Off;
            wakeUntil = long.MinValue;
        }
    }

#if VP2_ILM
    internal static class IlmNative
    {
        [DllImport("coredll.dll", SetLastError = true)]
        internal static extern IntPtr CreateFile(string name, uint access, uint share, IntPtr sec, uint disp, uint flags, IntPtr tmpl);
        [DllImport("coredll.dll", SetLastError = true)]
        internal static extern bool DeviceIoControl(IntPtr h, uint code, byte[] inBuf, int inLen, byte[] outBuf, int outLen, out int ret, IntPtr ovl);
        [DllImport("coredll.dll", SetLastError = true)]
        internal static extern bool CloseHandle(IntPtr h);
    }
#endif
}
