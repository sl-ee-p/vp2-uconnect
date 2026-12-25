// RadioReader: one poll of the factory tuner -> Media.Core.RadioReading (docs/60). PENDING: NOT in the app build
// (it needs the switch VP2_RADIO, see src/MediaApp/Wiring.cs) until these reads are proven on the unit (docs/01 rule 9):
//   new AmFmTuner(), AmFmTunerState, GetStationInfo, GetSignalInfo, GetRdsRadioText, Get{Am,Fm}PresetListSize/List
// (all in Svc.exe's `radio` and `lists` steps, never run). Rehearsed against the fake SDK and compiled against the
// unit's Continental.Broadcast in tools/tests/test_media_app.py.
// INFERRED until the first read: the FM frequency unit (RadioDisplay.Frequency recognises kHz, 10 kHz, 100 kHz and
// MHz by range), the signal scale (clamped to 0..100 here), and that presets come back in slot order.
using System;
using System.Collections.Generic;
using Continental.Broadcast;
using Media.Core;

namespace Vp2Media
{
    public sealed class RadioReader : IRadioFeed
    {
        public const int MaxPresets = 6;
        private AmFmTuner tuner;
        private int failures;

        public int Failures { get { return failures; } }
        private string lastError = "";
        public string LastError { get { return lastError; } }

        // Presets change rarely and cost two calls: read on a band change and every PresetPolls polls (about 10 s).
        public const int PresetPolls = 20;
        private List<Preset> presets = new List<Preset>();
        private Band presetBand = Band.Unknown;
        private int presetAge;

        /// <summary>radioActive: from IAudio (FactoryReader's source read); no tuner call while another source plays.</summary>
        public RadioReading Poll(bool radioActive)
        {
            RadioReading r = new RadioReading();
            r.RadioActive = radioActive;
            if (!radioActive) return r;
            try
            {
                if (tuner == null) tuner = new AmFmTuner();
                r.Tuning = tuner.AmFmTunerState == AmFmTypes.TunerState.Tuning;
                AmFmTypes.AmFmStationInfo si;
                if (tuner.GetStationInfo(out si))
                {
                    r.Band = si.Waveband == AmFmTypes.Waveband.FM ? Band.FM : si.Waveband == AmFmTypes.Waveband.Unknown ? Band.Unknown : Band.AM;
                    r.Frequency = (int)si.Frequency;
                    r.Ps = si.PsName;
                    r.Pty = si.Pty;
                }
                AmFmTypes.AmFmSignalInfo sg;
                if (tuner.GetSignalInfo(out sg)) r.Signal = Math.Max(0, Math.Min(100, sg.SignalStrength));
                string rt;
                if (tuner.GetRdsRadioText(out rt)) r.RadioText = rt;
                if (r.Band != presetBand || ++presetAge >= PresetPolls)
                {
                    presets = Presets(r.Band);
                    presetBand = r.Band;
                    presetAge = 0;
                }
                r.Presets = presets;
                failures = 0;
                lastError = "";
            }
            catch (Exception ex)
            {
                failures++;
                lastError = ex.GetType().Name + ": " + ex.Message;
                r = new RadioReading();
                r.ServiceOk = failures < 3;
            }
            return r;
        }

        private List<Preset> Presets(Band band)
        {
            List<Preset> list = new List<Preset>();
            if (band == Band.Unknown) return list;
            ushort n = (ushort)Math.Min(MaxPresets, (int)(band == Band.FM ? tuner.GetFmPresetListSize() : tuner.GetAmPresetListSize()));
            if (n == 0) return list;
            AmFmTypes.AmFmPreset[] raw = new AmFmTypes.AmFmPreset[n];
            bool ok = band == Band.FM ? tuner.GetFmPresetList(ref raw, 0, n) : tuner.GetAmPresetList(ref raw, 0, n);
            if (!ok) return list;
            for (int i = 0; i < raw.Length; i++)
            {
                Preset p = new Preset();
                p.Empty = raw[i].Empty != 0 || raw[i].Frequency == 0;
                p.Frequency = (int)raw[i].Frequency;
                p.Name = raw[i].PsName ?? "";
                list.Add(p);
            }
            return list;
        }
    }
}
