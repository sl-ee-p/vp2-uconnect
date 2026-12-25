// StationTracker (docs/60 §3): never the previous station's RDS name or text for a new station, the radio counterpart
// of TrackTracker. Identity = band | frequency. On a change (seek, preset, band) the PS name, RadioText and PTY are
// dropped on that same poll; a PS or RadioText equal to the PREVIOUS station's is held back for up to StaleHoldMs (RDS
// decoders often keep the old data until the new station's groups arrive), then accepted (two stations of one network
// can share a name). A station left within StaleHoldMs, before its name came, may still deliver it to the next one: then
// nothing from RDS is trusted for StaleHoldMs, and the name before it is not forgotten (as TrackTracker, docs/59 §8).
// Frequencies passed while tuning do not count: no station was heard there. While tuning nothing from RDS is shown. Pure logic, C# 2.0, caller-supplied milliseconds.
using System;
using System.Collections.Generic;

namespace Media.Core
{
    public sealed class StationTracker
    {
        public const int StaleHoldMs = 4000;

        private string id;
        private long changedAt;
        private string prevPs, prevRt, curPs, curRt, rawPs, rawRt;
        private int generation;
        private bool away;
        private bool heard, unsure;   // tuned to this station at some point; left the one before it too early

        public int Generation { get { return generation; } }

        /// <summary>Another source plays. Back on a different station later, the decoder may hold a name we never saw.</summary>
        public void Away() { away = true; }

        public RadioReading Apply(RadioReading r, long nowMs)
        {
            if (r == null) return null;
            RadioReading o = Copy(r);
            string newId = r.Band.ToString() + "|" + r.Frequency.ToString();
            if (newId != id)
            {
                if (id != null && heard)
                {
                    unsure = nowMs - changedAt < StaleHoldMs && curPs == null;
                    if (rawPs != null) prevPs = rawPs;     // what the decoder said last, shown or held back
                    if (rawRt != null) prevRt = rawRt;
                }
                if (away && id != null) unsure = true;
                heard = false;
                id = newId;
                changedAt = nowMs;
                curPs = curRt = rawPs = rawRt = null;
                generation++;
            }
            away = false;
            if (r.Tuning) { o.Ps = null; o.RadioText = null; o.Pty = -1; return o; }
            heard = true;
            bool hold = nowMs - changedAt < StaleHoldMs;
            string ps = Clean(r.Ps), rt = Clean(r.RadioText);
            if (ps != null) rawPs = ps;
            if (rt != null) rawRt = rt;
            if (ps != null && hold && ps != curPs && (unsure || ps == prevPs)) ps = null;
            if (rt != null && hold && rt != curRt && (unsure || rt == prevRt)) rt = null;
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
