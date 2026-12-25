// RadioCommands: seek and presets (docs/57 R2, docs/60). PENDING: compiled only with VP2_RADIO_COMMANDS, and even then nothing is
// sent while MediaContext.ControlsEnabled is false. Each kind needs the owner's go before its first use. Open: whether
// SetPreset(Position, n) counts from 0, as GetFmPresetList does, or from 1.
using Continental.Broadcast;
using Media.Core;

namespace Vp2Media
{
    public sealed class RadioCommands
    {
        private AmFmTuner tuner;

        public bool Send(Command c)
        {
            if (tuner == null) tuner = new AmFmTuner();
            switch (c.What)
            {
                case AppCommand.SeekUp: return tuner.Seek(AmFmTypes.SeekDirection.SeekUp);
                case AppCommand.SeekDown: return tuner.Seek(AmFmTypes.SeekDirection.SeekDown);
                case AppCommand.Preset: return tuner.SetPreset(AmFmTypes.PresetSelection.Position, (ushort)c.Slot);
                case AppCommand.PresetNext: return tuner.SetPreset(AmFmTypes.PresetSelection.NextPreset, 0);
                case AppCommand.PresetPrevious: return tuner.SetPreset(AmFmTypes.PresetSelection.PreviousPreset, 0);
                default: return false;
            }
        }
    }
}
