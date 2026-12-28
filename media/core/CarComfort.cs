// Track 2.3 & 3.1 DEVICE-verified comfort helpers (docs/71):
//   - Instant Headlight/Tunnel Day<->Night sync from LowBeamSts (286 == 1 -> Night, clock fallback otherwise)
//   - Auto-Pause Bluetooth music on DriverDoorSts (191: 0 -> 1) or EngineSts (150: 2 -> 0) while ShiftLeverPosition (234) == 1 (P)
// Pure logic, C# 2.0, zero new factory APIs.
using System;

namespace Media.Core
{
    public static class ComfortSignals
    {
        public const int EngineSts = 150, DriverDoorSts = 191, KeySts = 199, ShiftModeSts = 232, ShiftLeverPosition = 234, LowBeamSts = 286;
        public const int EngineRunning = 2, EngineOff = 0, LeverParked = 1, ManualMode = 0;
    }

    /// <summary>One-shot auto-pause detector on driver door opening or engine shutdown in P.</summary>
    public sealed class AutoPauseTracker
    {
        private bool doorKnown, doorOpen;
        private bool engineKnown, engineRunning;
        private int sequence;

        public int Sequence { get { return sequence; } }

        public void Reset()
        {
            doorKnown = doorOpen = false;
            engineKnown = engineRunning = false;
        }

        /// <summary>Feeds latest raw values. Returns true on the single transition that should pause playback.</summary>
        public bool Update(bool hasDoor, ulong rawDoor, bool hasEngine, ulong rawEngine, bool hasLever, ulong rawLever)
        {
            bool trigger = false;
            if (hasDoor)
            {
                bool open = rawDoor == 1;
                if (doorKnown && !doorOpen && open) trigger = true;
                doorKnown = true;
                doorOpen = open;
            }
            if (hasEngine)
            {
                bool running = rawEngine == ComfortSignals.EngineRunning;
                bool off = rawEngine == ComfortSignals.EngineOff;
                bool parked = hasLever && rawLever == ComfortSignals.LeverParked;
                if (engineKnown && engineRunning && off && parked) trigger = true;
                engineKnown = true;
                engineRunning = running;
            }
            if (trigger) sequence++;
            return trigger;
        }
    }
}
