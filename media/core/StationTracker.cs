// StationTracker (docs/60 §3): never the previous station's RDS name or text for a new station, the radio counterpart
// of TrackTracker. Identity = band | frequency. On a change (seek, preset, band) the PS name, RadioText and PTY are
// dropped on that same poll; a PS or RadioText equal to the PREVIOUS station's is held back for up to StaleHoldMs (RDS
// decoders often keep the old data until the new station's groups arrive), then accepted (two stations of one network
// can share a name). While tuning nothing from RDS is shown. Pure logic, C# 2.0, caller-supplied milliseconds.
using System;
using System.Collections.Generic;

namespace Media.Core
{
    public sealed class StationTracker
    {
        public const int StaleHoldMs = 4000;

        private string id;
        private long changedAt;
        private string prevPs, prevRt, curPs, curRt;
        private int generation;

        public int Generation { get { return generation; } }

        public RadioReading Apply(RadioReading r, long nowMs)
        {
            if (r == null) return null;
            RadioReading o = Copy(r);
            string newId = r.Band.ToString() + "|" + r.Frequency.ToString();
            if (newId != id)
            {
                if (id != null) { prevPs = curPs; prevRt = curRt; }
                id = newId;
                changedAt = nowMs;
                curPs = curRt = null;
                generation++;
            }
            if (r.Tuning) { o.Ps = null; o.RadioText = null; o.Pty = -1; return o; }
            bool hold = nowMs - changedAt < StaleHoldMs;
            string ps = Clean(r.Ps), rt = Clean(r.RadioText);
            if (ps != null && hold && ps == prevPs && ps != curPs) ps = null;
            if (rt != null && hold && rt == prevRt && rt != curRt) rt = null;
            if (ps != null) curPs = ps;
            if (rt != null) curRt = rt;
            o.Ps = ps;
            o.RadioText = rt;
            if (ps == null && Clean(r.Ps) != null) o.Pty = -1;   // PTY belongs with the PS it came with
            return o;
        }

        static string Clean(string s)
        {
            if (s == null) return null;
            s = s.Trim();
            return s.Length == 0 ? null : s;
        }

        static RadioReading Copy(RadioReading r)
        {
            RadioReading o = new RadioReading();
            o.ServiceOk = r.ServiceOk; o.RadioActive = r.RadioActive; o.Band = r.Band; o.Frequency = r.Frequency; o.Tuning = r.Tuning;
            o.Ps = r.Ps; o.RadioText = r.RadioText; o.Pty = r.Pty; o.Signal = r.Signal;
            o.Presets = new List<Preset>(r.Presets);
            return o;
        }
    }
}
