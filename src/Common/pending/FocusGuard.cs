// Track 1B & Track 2.3 (Rule-9 gated, NOT compiled into shipped apps until rehearsed + owner go):
//   - FocusGuard: Mandatory Phone-Call Safety Guard for APP_PRIO3 parking radar popups over Radio/Settings (docs/69 H15, docs/71 Track 1B)
//   - FocusCacheTracker: Tracks whether a 3rd-party app took focus so PopupPlayer.Back(tick, clearCache) skips 7-9 s re-upload after Radio/Phone/Settings (Track 2.3)
//   - ReverseDucking: Reverse volume auto-ducking (~35% dip) with exact restore unless user turned the volume knob manually (Track 1B)
// Pure logic, C# 2.0.
using System;
using System.Runtime.InteropServices;

namespace Vp2Pending
{
    /// <summary>Active HMI context codes from HS_APPFOCUSMANAGERDLL!hs_getActiveContext() (STATIC, docs/69 H15).</summary>
    public static class HmiContext
    {
        public const int Unknown = 0, Media = 1, System = 2, Radio = 3, Settings = 4, Phone = 5, ThirdParty = 6;
        public const int FlrPopupQueued = 2;
    }

    public interface IFocusHost
    {
        int ActiveContext();
        bool RequestPrio3();
        void ReleaseFocus();
    }

    /// <summary>Mandatory Phone-Call Safety Guard for APP_PRIO3 popups (docs/71 Track 1B).</summary>
    public sealed class FocusGuard
    {
        private readonly IFocusHost host;
        private bool holding;

        public FocusGuard(IFocusHost host) { this.host = host; }
        public bool Holding { get { return holding; } }

        /// <summary>Requests APP_PRIO3 only when safe (NEVER over NATIVE_CONTEXT_PHONE or SYSTEM).</summary>
        public bool TryAcquire()
        {
            if (holding) return true;
            int ctx = host.ActiveContext();
            if (ctx == HmiContext.Phone || ctx == HmiContext.System) return false;
            holding = host.RequestPrio3();
            return holding;
        }

        /// <summary>Immediately yields focus if a phone call or system overlay becomes active.</summary>
        public void OnContextChanged(int ctx)
        {
            if (holding && (ctx == HmiContext.Phone || ctx == HmiContext.System)) Release();
        }

        /// <summary>Immediately yields focus when FLR_POPUP_QUEUED (2) arrives (e.g., incoming phone call).</summary>
        public void OnFocusLostReason(int reason)
        {
            if (holding && reason == HmiContext.FlrPopupQueued) Release();
        }

        public void Release()
        {
            if (!holding) return;
            holding = false;
            host.ReleaseFocus();
        }
    }

    /// <summary>PopupPlayer.Back(tick, clearCache) 0 s re-warm optimization (docs/71 Track 2.3): clears CAFE cache mirror ONLY if another 3rd-party app drew.</summary>
    public sealed class FocusCacheTracker
    {
        private bool cacheDirty;

        public void OnFocusedAppChanged(int appContext)
        {
            if (appContext == HmiContext.ThirdParty) cacheDirty = true;
        }

        /// <summary>True when PopupPlayer.Back() must call unit.Clear(); false to skip 7-9 s re-warm after Radio/Phone/Settings.</summary>
        public bool TakeMustClear()
        {
            bool r = cacheDirty;
            cacheDirty = false;
            return r;
        }
    }

    public interface IVolumeHost
    {
        int GetVolume();
        void SetVolume(int volume);
    }

    /// <summary>Reverse volume auto-ducking (~35% dip, restores exact prior level only if user didn't turn the knob manually).</summary>
    public sealed class ReverseDucking
    {
        public const int DuckPercent = 35, MinVolume = 4;

        private readonly IVolumeHost audio;
        private bool ducked;
        private int savedVolume, duckedVolume;

        public ReverseDucking(IVolumeHost audio) { this.audio = audio; }
        public bool Ducked { get { return ducked; } }

        public void EnterReverse()
        {
            if (ducked) return;
            int cur = audio.GetVolume();
            if (cur <= MinVolume) return;
            savedVolume = cur;
            duckedVolume = Math.Max(MinVolume, cur - (cur * DuckPercent + 50) / 100);
            if (duckedVolume >= cur) return;
            audio.SetVolume(duckedVolume);
            ducked = true;
        }

        public void ExitReverse()
        {
            if (!ducked) return;
            ducked = false;
            // Restore ONLY if user did not manually adjust the volume knob while reversing.
            if (audio.GetVolume() == duckedVolume) audio.SetVolume(savedVolume);
        }
    }

#if VP2_FOCUS_GUARD
    /// <summary>Pure-C focus introspection exports from HS_APPFOCUSMANAGERDLL.DLL (STATIC, docs/69 H15 &amp; H17).</summary>
    internal static class FocusNative
    {
        [DllImport("HS_APPFOCUSMANAGERDLL.DLL")] internal static extern int hs_getActiveContext();
        [DllImport("HS_APPFOCUSMANAGERDLL.DLL")] internal static extern int hs_getFocusedAppType();
    }
#endif
}
