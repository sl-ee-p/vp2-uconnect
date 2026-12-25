// Radio screen display model (docs/60): one reading of the factory tuner -> what the 400x240 Radio screen shows.
// Same design system as the Media screen (MediaLayout colours, ambient variants, chip, bar). Pure logic, C# 2.0.
// The tuner reads are NOT proven on the unit yet (docs/57 R1 radio step not run): field meanings marked INFERRED below
// come from the SDK's struct names (docs/57 §2) and are settled by the first radio read.
using System;
using System.Collections.Generic;
using NavLink.Core;

namespace Media.Core
{
    public enum Band { Unknown, FM, AM }

    public enum RadioScreen { Station, Tuning, NotActive, NoService, Waiting }

    public sealed class Preset
    {
        public string Name = "";       // PS name stored with the preset (may be empty)
        public int Frequency = -1;     // same unit as RadioReading.Frequency
        public bool Empty = true;
    }

    /// <summary>One poll of IAmFmTuner (+ the audio source from IAudio).</summary>
    public sealed class RadioReading
    {
        public bool ServiceOk = true;
        public bool RadioActive = true;    // IAudio entertainment source is AM/FM
        public Band Band = Band.Unknown;
        public int Frequency = -1;         // AM: kHz (unit 2026-12-25: 576). FM: unit INFERRED, see RadioDisplay.Frequency
        public bool Tuning;
        public string Ps;                  // RDS programme service name (8 chars), null if none
        public string RadioText;           // RDS RT, null if none
        public int Pty = -1;               // RDS programme type code, -1 none
        public int Signal = -1;            // 0..100 after the reader's scaling (raw scale INFERRED); -1 unknown
        public List<Preset> Presets = new List<Preset>();

        /// <summary>The presets are shared: no one changes them after the reader filled the list.</summary>
        public RadioReading Copy() { return (RadioReading)MemberwiseClone(); }
    }

    public static class RadioStrings
    {
        public const string Tuning = "tuning", NoRds = "no_rds", NotActive = "not_active", NotActiveSub = "not_active_sub",
            NoService = "no_service_radio", NoServiceSub = "no_service_radio_sub", Waiting = "waiting_radio", EmptyPreset = "empty_preset",
            NoPresets = "no_presets";

        static readonly string[] Table = new string[] {
            // key, English, Italian
            Tuning, "Tuning…", "Sintonizzazione…",
            NoRds, "No station name", "Nessun nome stazione",
            NotActive, "The radio is not playing", "La radio non è attiva",
            NotActiveSub, "Press RADIO to listen", "Premi RADIO per ascoltarla",
            NoService, "Radio not available", "Radio non disponibile",
            NoServiceSub, "Press RADIO for the factory screen", "Premi RADIO per la schermata di serie",
            Waiting, "Reading the radio…", "Lettura della radio…",
            EmptyPreset, "—", "—",
            NoPresets, "No presets saved", "Nessuna preselezione memorizzata",
        };

        public static string Get(string key, Lang lang)
        {
            for (int i = 0; i < Table.Length; i += 3)
                if (Table[i] == key) return Table[i + 1 + (lang == Lang.It ? 1 : 0)];
            return key;
        }

        public static int Count { get { return Table.Length / 3; } }
        public static string KeyAt(int i) { return Table[i * 3]; }
        public static string English(int i) { return Table[i * 3 + 1]; }
        public static string Italian(int i) { return Table[i * 3 + 2]; }

        /// <summary>RDS PTY names (European RDS table, codes 1..31). Index = code.</summary>
        static readonly string[] PtyEn = { "", "News", "Current affairs", "Information", "Sport", "Education", "Drama", "Culture",
            "Science", "Varied", "Pop music", "Rock music", "Easy listening", "Light classical", "Serious classical", "Other music",
            "Weather", "Finance", "Children", "Social affairs", "Religion", "Phone-in", "Travel", "Leisure", "Jazz", "Country",
            "National music", "Oldies", "Folk music", "Documentary", "Alarm test", "Alarm" };
        static readonly string[] PtyIt = { "", "Notiziari", "Attualità", "Informazione", "Sport", "Educazione", "Teatro", "Cultura",
            "Scienza", "Varietà", "Musica pop", "Musica rock", "Musica leggera", "Classica leggera", "Musica classica", "Altra musica",
            "Meteo", "Economia", "Bambini", "Società", "Religione", "Telefonate", "Viaggi", "Tempo libero", "Jazz", "Country",
            "Musica nazionale", "Successi del passato", "Musica folk", "Documentari", "Test allarme", "Allarme" };

        public static string Pty(int code, Lang lang)
        {
            if (code <= 0 || code >= PtyEn.Length) return "";
            return lang == Lang.It ? PtyIt[code] : PtyEn[code];
        }
    }

    public sealed class RadioModel
    {
        public RadioScreen Kind;
        public bool Night = true;
        public string BandLabel = "", BandIcon = "";       // "FM" / src_fm
        public string Name = "";                           // PS, or "no station information" / "tuning…"
        public bool NameIsFallback;
        public string FreqValue = "", FreqUnit = "";       // "101.7" "MHz"
        public string Text = "";                           // RadioText
        public int TextOffset;                             // first RadioText line shown: a long text rolls up (RadioMotion)
        public int TextFade = 1000, TextFadeFrom;          // 0..1000 for the visible lines from TextFadeFrom on
        public string PtyLabel = "";
        public int SignalBars = -1;                        // 0..4; -1 unknown
        public string[] PresetLabels = new string[0];
        public string[] PresetFreqs = new string[0];      // frequency per slot ("102.5"): shown when the name does not fit
        public int PresetSelected = -1;
        public string PresetsNote = "";
        public string Message = "", MessageSub = "", MessageIcon = "";
        public string Clock = "";
        public int BusyPhase = -1;                         // 0..2 while tuning or waiting (animated dots); -1: none
        public int Variant = -1;                           // 0..7 tint by station name; -1 neutral
        /// <summary>The same screen without its station colour (ImageBudget).</summary>
        public RadioModel Neutral()
        {
            RadioModel m = (RadioModel)MemberwiseClone();
            m.Variant = -1;
            return m;
        }

        public int NameFade = 1000;                        // 0..1000: text colour from the background (Motion)
        public int Allowed;                                // CommandKind bits; 0 until R2 (docs/59 §10)
        public bool ControlsEnabled { get { return Allowed != CommandKind.None; } }
        public bool HasControls { get { return Kind == RadioScreen.Station || Kind == RadioScreen.Tuning; } }
        public bool HasPreset(int slot) { return slot >= 0 && slot < PresetFreqs.Length && PresetFreqs[slot].Length > 0; }
    }

    public static class RadioDisplay
    {
        public const int PresetSlots = 4;

        public static RadioModel Build(RadioReading r, MediaContext ctx)
        {
            RadioModel m = new RadioModel();
            Lang L = ctx.Language;
            m.Night = ctx.Night;
            m.Clock = ctx.Clock ?? "";
            m.Allowed = ctx.Allowed;
            if (r == null) { Msg(m, RadioScreen.Waiting, RadioStrings.Waiting, "", "st_radio", L); Busy(m, ctx); return m; }
            if (!r.ServiceOk) { Msg(m, RadioScreen.NoService, RadioStrings.NoService, RadioStrings.NoServiceSub, "st_error", L); return m; }
            if (!r.RadioActive) { Msg(m, RadioScreen.NotActive, RadioStrings.NotActive, RadioStrings.NotActiveSub, "st_radio", L); return m; }

            m.BandLabel = r.Band == Band.FM ? "FM" : r.Band == Band.AM ? "AM" : "";
            m.BandIcon = r.Band == Band.Unknown ? "" : "src_radio";
            Frequency(r.Band, r.Frequency, out m.FreqValue, out m.FreqUnit);
            m.Kind = r.Tuning ? RadioScreen.Tuning : RadioScreen.Station;
            if (r.Tuning) Busy(m, ctx);

            string ps = Clean(r.Ps);
            if (ps != null && !r.Tuning) m.Name = ps;
            else { m.Name = RadioStrings.Get(r.Tuning ? RadioStrings.Tuning : RadioStrings.NoRds, L); m.NameIsFallback = true; }
            string rt = Clean(OneLine(r.RadioText));
            if (rt != null && !r.Tuning) m.Text = rt;
            if (!r.Tuning) m.PtyLabel = RadioStrings.Pty(r.Pty, L);
            if (r.Signal >= 0) m.SignalBars = Math.Min(4, (r.Signal + 12) / 25);

            // Presets: the first PresetSlots of the current band; the selected one is the preset on the current frequency.
            int filled = 0;
            m.PresetLabels = new string[PresetSlots];
            m.PresetFreqs = new string[PresetSlots];
            for (int i = 0; i < PresetSlots; i++)
            {
                Preset p = i < r.Presets.Count ? r.Presets[i] : null;
                m.PresetFreqs[i] = "";
                if (p == null || p.Empty) { m.PresetLabels[i] = RadioStrings.Get(RadioStrings.EmptyPreset, L); continue; }
                filled++;
                string name = Clean(p.Name);
                string v, u;
                Frequency(r.Band, p.Frequency, out v, out u);
                m.PresetLabels[i] = name ?? v;
                m.PresetFreqs[i] = v;
                if (p.Frequency == r.Frequency && r.Frequency > 0 && m.PresetSelected < 0) m.PresetSelected = i;
            }
            if (filled == 0) m.PresetsNote = RadioStrings.Get(RadioStrings.NoPresets, L);

            string tint = ps ?? (r.Frequency > 0 ? m.FreqValue : null);
            if (tint != null && !r.Tuning) m.Variant = (int)(MediaDisplay.Fnv(tint.ToLower(System.Globalization.CultureInfo.InvariantCulture)) % MediaDisplay.CoverVariants);
            return m;
        }

        /// <summary>AM: kHz. FM: the SDK's unit is INFERRED, so it is recognised by range: kHz (87500..108000),
        /// 10 kHz steps (8750..10800), 100 kHz steps (875..1080) or MHz (87..108).</summary>
        public static void Frequency(Band b, int f, out string value, out string unit)
        {
            value = ""; unit = "";
            if (f <= 0) return;
            if (b == Band.AM) { value = f.ToString(); unit = "kHz"; return; }
            if (b != Band.FM) { value = f.ToString(); return; }
            int tenthsMhz = f >= 50000 ? (f + 50) / 100 : f >= 5000 ? (f + 5) / 10 : f >= 500 ? f : f * 10;
            value = (tenthsMhz / 10).ToString() + "." + (tenthsMhz % 10).ToString();
            unit = "MHz";
        }

        public static string Key(RadioModel m)
        {
            return m.Kind + "|" + m.Night + "|" + m.BandLabel + "|" + m.BandIcon + "|" + m.Name + "|" + m.FreqValue + "|" + m.FreqUnit + "|" + m.Text + "|" + m.PtyLabel + "|" + m.SignalBars
                + "|" + m.NameIsFallback + "|" + string.Join(",", m.PresetLabels) + "|" + string.Join(",", m.PresetFreqs) + "|" + m.PresetSelected + "|" + m.PresetsNote + "|" + m.Message + "|" + m.MessageSub + "|" + m.MessageIcon
                + "|" + m.Clock + "|" + m.Variant + "|" + m.Allowed + "|" + m.BusyPhase + "|" + m.NameFade
                + "|" + m.TextOffset + "|" + m.TextFade + "|" + m.TextFadeFrom;
        }

        static void Busy(RadioModel m, MediaContext ctx)
        {
            if (ctx.NowMs >= 0) m.BusyPhase = (int)(ctx.NowMs / MediaDisplay.EqStepMs % 3);
        }

        static void Msg(RadioModel m, RadioScreen k, string title, string sub, string icon, Lang L)
        {
            m.Kind = k;
            m.Message = RadioStrings.Get(title, L);
            m.MessageSub = sub.Length > 0 ? RadioStrings.Get(sub, L) : "";
            m.MessageIcon = icon;
        }

        /// <summary>RDS allows line breaks and an end mark inside RadioText; the layout does its own wrapping.</summary>
        static string OneLine(string s)
        {
            if (s == null) return null;
            char[] c = s.ToCharArray();
            for (int i = 0; i < c.Length; i++) if (char.IsControl(c[i])) c[i] = ' ';
            return new string(c);
        }

        static string Clean(string s)
        {
            if (s == null) return null;
            s = s.Trim();
            return s.Length == 0 ? null : s;
        }
    }
}
