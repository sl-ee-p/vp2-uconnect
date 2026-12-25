// Controls (docs/59 §10): taps and hard keys -> commands -> the worker. OFF: MediaContext.ControlsEnabled is false in the app
// and stays so until the owner has allowed each kind of command on the car (docs/57 R2). With it off no button reacts, keys
// are only logged, and the queue refuses everything. Pure logic, C# 2.0.
using System;
using System.Collections.Generic;

namespace Media.Core
{
    public enum AppCommand { None, Play, Pause, Next, Previous, SeekUp, SeekDown, Preset, PresetNext, PresetPrevious }

    /// <summary>Kinds of command, each allowed separately. Bits.</summary>
    public static class CommandKind
    {
        public const int None = 0, PlayPause = 1, Skip = 2, Seek = 4, Preset = 8, All = 15;

        public static int Of(AppCommand c)
        {
            switch (c)
            {
                case AppCommand.Play: case AppCommand.Pause: return PlayPause;
                case AppCommand.Next: case AppCommand.Previous: return Skip;
                case AppCommand.SeekUp: case AppCommand.SeekDown: return Seek;
                case AppCommand.Preset: case AppCommand.PresetNext: case AppCommand.PresetPrevious: return Preset;
                default: return None;
            }
        }
    }

    public sealed class Command
    {
        public readonly AppCommand What;
        public readonly int Slot;            // Preset: 0..3, as shown from the left
        public MediaSource Source;           // what was playing when it was given
        public int At;                       // tick count
        public Command(AppCommand what, int slot) { What = what; Slot = slot; }
        public override string ToString() { return What.ToString() + (What == AppCommand.Preset ? " " + (Slot + 1).ToString() : ""); }
    }

    /// <summary>The unit's hard keys as Continental.GUI.HardKeys numbers them (docs/47). Which of them the wheel and the bezel send
    /// to a standalone app, and whether the factory acts on them too, is open until A2/A4 (docs/61).</summary>
    public static class HardKey
    {
        public const int Back = 8, Enter = 50, PresetDown = 68, Preset = 80, Voice = 83, PresetUp = 85, SeekDown = 99, SeekUp = 105;

        public static string Name(int code)
        {
            switch (code)
            {
                case Back: return "Back";
                case Enter: return "Enter";
                case PresetDown: return "PresetDown";
                case Preset: return "Preset";
                case Voice: return "Voice";
                case PresetUp: return "PresetUp";
                case SeekDown: return "SeekDown/ScanDown";   // one number for both
                case SeekUp: return "SeekUp/ScanUp";
                default: return "unknown";
            }
        }
    }

    public static class ControlMap
    {
        static readonly Command Nothing = new Command(AppCommand.None, 0);

        static Command Allowed(AppCommand c, int slot, int kinds)
        {
            return c != AppCommand.None && (CommandKind.Of(c) & kinds) != 0 ? new Command(c, slot) : Nothing;
        }

        /// <summary>What the button at (x, y) does; None between buttons, for a disabled kind and on message screens.</summary>
        public static Command Tap(ScreenFrame f, int x, int y)
        {
            if (f.Radio != null)
            {
                int slot;
                switch (RadioLayout.Hit(f.Radio, x, y, out slot))
                {
                    case RadioButton.SeekDown: return Allowed(AppCommand.SeekDown, 0, f.Radio.Allowed);
                    case RadioButton.SeekUp: return Allowed(AppCommand.SeekUp, 0, f.Radio.Allowed);
                    case RadioButton.Preset: return Allowed(f.Radio.HasPreset(slot) ? AppCommand.Preset : AppCommand.None, slot, f.Radio.Allowed);
                    default: return Nothing;
                }
            }
            switch (MediaLayout.Hit(f.Media, x, y))
            {
                case MediaButton.Previous: return Allowed(AppCommand.Previous, 0, f.Media.Allowed);
                case MediaButton.PlayPause: return Allowed(f.Media.Playing ? AppCommand.Pause : AppCommand.Play, 0, f.Media.Allowed);
                case MediaButton.Next: return Allowed(AppCommand.Next, 0, f.Media.Allowed);
                default: return Nothing;
            }
        }

        /// <summary>What a key would do on this screen, allowed or not (for the log).</summary>
        public static AppCommand KeyMeaning(ScreenFrame f, int code)
        {
            if (f.Radio != null)
            {
                if (!f.Radio.HasControls) return AppCommand.None;
                switch (code)
                {
                    case HardKey.SeekUp: return AppCommand.SeekUp;
                    case HardKey.SeekDown: return AppCommand.SeekDown;
                    case HardKey.PresetUp: return AppCommand.PresetNext;
                    case HardKey.PresetDown: return AppCommand.PresetPrevious;
                    default: return AppCommand.None;
                }
            }
            if (!f.Media.ControlsShown) return AppCommand.None;
            switch (code)
            {
                case HardKey.SeekUp: case HardKey.PresetUp: return AppCommand.Next;
                case HardKey.SeekDown: case HardKey.PresetDown: return AppCommand.Previous;
                case HardKey.Enter: return f.Media.Playing ? AppCommand.Pause : AppCommand.Play;
                default: return AppCommand.None;   // Back, Voice and Preset stay with the unit
            }
        }

        public static Command Key(ScreenFrame f, int code)
        {
            return Allowed(KeyMeaning(f, code), 0, f.Radio != null ? f.Radio.Allowed : f.Media.Allowed);
        }

        /// <summary>One log line per key: number, name, and what it meant here.</summary>
        public static string Describe(ScreenFrame f, int code)
        {
            AppCommand c = KeyMeaning(f, code);
            string s = "hard key " + code.ToString() + " " + HardKey.Name(code) + " on " + f.Name;
            if (c == AppCommand.None) return s + ": no command";
            return s + ": " + c.ToString() + (Key(f, code).What == AppCommand.None ? " (not sent: controls off)" : "");
        }
    }

    /// <summary>A tap is a press and a release on the same button; sliding off cancels it.</summary>
    public sealed class TapTracker
    {
        private Command down;

        public void Press(ScreenFrame f, int x, int y) { down = ControlMap.Tap(f, x, y); }

        public Command Release(ScreenFrame f, int x, int y)
        {
            Command d = down;
            down = null;
            Command u = ControlMap.Tap(f, x, y);
            return d != null && d.What == u.What && d.Slot == u.Slot ? u : ControlMap.Tap(f, -1, -1);
        }
    }

    /// <summary>Sends one command to the unit; never throws. Runs on the worker thread.</summary>
    public interface ICommandFeed
    {
        bool Send(Command c);
        string LastError { get; }
    }

    /// <summary>From the GUI thread to the worker. Refuses bounces, drops what has waited too long or was meant for a source that
    /// no longer plays: a late "next" must not hit something else.</summary>
    public sealed class CommandQueue
    {
        public const int BounceMs = 250, ExpireMs = 2000, MaxWaiting = 4;

        private readonly object gate = new object();
        private readonly Queue<Command> waiting = new Queue<Command>();
        private AppCommand last = AppCommand.None;
        private int lastSlot;
        private int lastAt;

        /// <summary>False: refused.</summary>
        public bool Post(Command c, MediaSource source, int tick)
        {
            if (c == null || c.What == AppCommand.None) return false;
            lock (gate)
            {
                if (c.What == last && c.Slot == lastSlot && unchecked(tick - lastAt) < BounceMs) return false;
                if (waiting.Count >= MaxWaiting) return false;
                last = c.What; lastSlot = c.Slot; lastAt = tick;
                c.Source = source;
                c.At = tick;
                waiting.Enqueue(c);
                return true;
            }
        }

        /// <summary>The next one still worth sending, or null.</summary>
        public Command Take(MediaSource playing, int allowed, int tick)
        {
            lock (gate)
            {
                while (waiting.Count > 0)
                {
                    Command c = waiting.Dequeue();
                    if (unchecked(tick - c.At) <= ExpireMs && c.Source == playing && (CommandKind.Of(c.What) & allowed) != 0) return c;
                }
                return null;
            }
        }

        public void Clear() { lock (gate) { waiting.Clear(); } }
    }
}
