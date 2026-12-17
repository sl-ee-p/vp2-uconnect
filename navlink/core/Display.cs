// NavLink display model: turns a client snapshot into what the 400x240 screen
// shows (docs/22). Pure logic; no drawing, no Continental types.
using System;
using System.Text;

namespace NavLink.Core
{
    public enum Lang { En, It }

    public enum ScreenKind
    {
        Connecting, Guidance, Recalculating, NoRoute, Arrived, NoPosition,
        Disconnected, DataStale, Incompatible, NoService
    }

    public enum LinkIndicator { Ok, Stale, Lost, Off }

    /// <summary>All user-visible text, English and Italian.</summary>
    public static class Strings
    {
        public const string Connecting = "connecting", ConnectingSub = "connecting_sub",
            Recalculating = "recalculating", NoRoute = "no_route", NoRouteSub = "no_route_sub",
            Arrived = "arrived", NoPosition = "no_position", NoPositionSub = "no_position_sub",
            Disconnected = "disconnected", DisconnectedSub = "disconnected_sub",
            Stale = "stale", StaleSub = "stale_sub", Incompatible = "incompatible", IncompatibleSub = "incompatible_sub",
            NoService = "no_service", NoServiceSub = "no_service_sub", NoUpdate = "no_update",
            EtaLabel = "eta_label", UnitM = "unit_m", UnitKm = "unit_km", Min = "min", Hour = "hour";

        static readonly string[] Table = new string[] {
            // key, English, Italian
            Connecting, "Connecting to phone…", "Connessione al telefono…",
            ConnectingSub, "Open NavLink on the phone", "Apri NavLink sul telefono",
            Recalculating, "Recalculating…", "Ricalcolo…",
            NoRoute, "No active route", "Nessun percorso attivo",
            NoRouteSub, "Start navigation on the phone", "Avvia la navigazione sul telefono",
            Arrived, "You have arrived", "Sei arrivato",
            NoPosition, "Waiting for GPS", "In attesa del GPS",
            NoPositionSub, "The phone has no position fix", "Il telefono non ha la posizione",
            Disconnected, "Phone disconnected", "Telefono disconnesso",
            DisconnectedSub, "Reconnecting…", "Riconnessione…",
            Stale, "Navigation data stale", "Dati di navigazione vecchi",
            StaleSub, "Check the navigation app", "Controlla l'app di navigazione",
            Incompatible, "Phone app incompatible", "App NavLink non compatibile",
            IncompatibleSub, "Update NavLink on the phone", "Aggiorna NavLink sul telefono",
            NoService, "NavLink not running", "NavLink non attivo",
            NoServiceSub, "Start NavLink on the phone", "Avvia NavLink sul telefono",
            NoUpdate, "No update {0} s", "Dati di {0} s fa",
            EtaLabel, "Arrival", "Arrivo",
            UnitM, "m", "m",
            UnitKm, "km", "km",
            Min, "min", "min",
            Hour, "h", "h",
        };

        public static string Get(string key, Lang lang)
        {
            for (int i = 0; i < Table.Length; i += 3)
                if (Table[i] == key) return Table[i + 1 + (lang == Lang.It ? 1 : 0)];
            return key;
        }

        public static int Count { get { return Table.Length / 3; } }
        public static string KeyAt(int i) { return Table[i * 3]; }
    }

    public sealed class DisplayConfig
    {
        public int ApproachM = 200;      // "approaching" emphasis at or below this distance
        public Lang Language = Lang.En;
        public bool UnitNightHint;       // unit-side illumination hint for dn=auto
    }

    public sealed class DisplayModel
    {
        public ScreenKind Kind;
        public bool Night;
        public bool Dimmed;
        public bool Approaching;
        public int ProximityPermille = -1;   // 0..1000 while approaching
        public LinkIndicator Indicator;
        public string IconKey = "";           // manoeuvre or status icon
        public string DistValue = "", DistUnit = "";
        public string Road = "";
        public string CurRoad = "";
        public string EtaLabel = "", Eta = "", RemTime = "", RemDist = "";
        public string Title = "", Subtitle = "";
        public string StaleNote = "";
        public int LimitKmh = -1;
    }

    public static class DisplayBuilder
    {
        public static DisplayModel Build(ClientSnapshot s, DisplayConfig c)
        {
            DisplayModel d = new DisplayModel();
            Lang L = c.Language;
            StateMessage st = s.State;
            d.Night = st != null ? (st.DayNight == DayNight.Night || (st.DayNight == DayNight.Auto && c.UnitNightHint)) : c.UnitNightHint;

            d.Indicator = s.Link == LinkState.Lost ? LinkIndicator.Lost
                : (s.Link == LinkState.Connected ? (s.Freshness == Freshness.Aging ? LinkIndicator.Stale : LinkIndicator.Ok) : LinkIndicator.Off);

            if (s.Link == LinkState.Incompatible) { Status(d, ScreenKind.Incompatible, "st_incompatible", Strings.Incompatible, Strings.IncompatibleSub, L); return d; }
            if (s.Link == LinkState.NoService) { Status(d, ScreenKind.NoService, "st_phone", Strings.NoService, Strings.NoServiceSub, L); return d; }
            if (st == null || s.Freshness == Freshness.Expired)
            {
                if (s.Link == LinkState.Lost) Status(d, ScreenKind.Disconnected, "st_disconnected", Strings.Disconnected, Strings.DisconnectedSub, L);
                else if (st == null) Status(d, ScreenKind.Connecting, "st_phone", Strings.Connecting, Strings.ConnectingSub, L);
                else Status(d, ScreenKind.DataStale, "st_stale", Strings.Stale, Strings.StaleSub, L);
                return d;
            }

            d.Dimmed = s.Freshness == Freshness.Aging || s.Link == LinkState.Lost;
            if (d.Dimmed) d.StaleNote = string.Format(Strings.Get(Strings.NoUpdate, L), s.DataAgeMs / 1000);
            d.LimitKmh = st.LimitKmh > 0 ? st.LimitKmh : -1;

            if (st.Status == RouteStatus.Guiding && st.HasGuidance)
            {
                d.Kind = ScreenKind.Guidance;
                d.IconKey = Maneuvers.IconKey(st.Maneuver);
                FormatDistance(st.DistM, L, out d.DistValue, out d.DistUnit);
                d.Road = st.Road;
                d.CurRoad = st.CurRoad;
                d.EtaLabel = Strings.Get(Strings.EtaLabel, L);
                d.Eta = FormatEta(st.EtaMin);
                d.RemTime = FormatDuration(st.RemTimeS, L);
                d.RemDist = FormatDistanceText(st.RemDistM, L);
                if (st.DistM <= c.ApproachM)
                {
                    d.Approaching = true;
                    d.ProximityPermille = 1000 - (int)((long)st.DistM * 1000 / Math.Max(1, c.ApproachM));
                }
                return d;
            }
            string title = "", sub = "", icon = "";
            ScreenKind k;
            if (st.Status == RouteStatus.Recalculating) { k = ScreenKind.Recalculating; icon = "st_recalc"; title = Strings.Recalculating; }
            else if (st.Status == RouteStatus.Arrived) { k = ScreenKind.Arrived; icon = "st_arrived"; title = Strings.Arrived; }
            else if (st.Status == RouteStatus.NoPosition) { k = ScreenKind.NoPosition; icon = "st_nogps"; title = Strings.NoPosition; sub = Strings.NoPositionSub; }
            else { k = ScreenKind.NoRoute; icon = "st_noroute"; title = Strings.NoRoute; sub = Strings.NoRouteSub; }
            Status(d, k, icon, title, sub, L);
            if (k == ScreenKind.Arrived) d.Subtitle = st.Road;
            return d;
        }

        static void Status(DisplayModel d, ScreenKind k, string icon, string titleKey, string subKey, Lang L)
        {
            d.Kind = k;
            d.IconKey = icon;
            d.Title = Strings.Get(titleKey, L);
            d.Subtitle = subKey.Length > 0 ? Strings.Get(subKey, L) : "";
        }

        /// <summary>Distance to the manoeuvre, rounded for glanceability.</summary>
        public static void FormatDistance(int m, Lang L, out string value, out string unit)
        {
            int r;
            if (m < 300) r = Round(m, 10);
            else if (m < 1000) r = Round(m, 50);
            else r = m;
            if (r < 1000) { value = r.ToString(); unit = Strings.Get(Strings.UnitM, L); return; }
            unit = Strings.Get(Strings.UnitKm, L);
            if (r < 9950)
            {
                int tenths = (r + 50) / 100;  // 100 m steps
                value = (tenths / 10).ToString() + (L == Lang.It ? "," : ".") + (tenths % 10).ToString();
            }
            else value = ((r + 500) / 1000).ToString();
        }

        public static string FormatDistanceText(int m, Lang L)
        {
            string v, u;
            FormatDistance(m, L, out v, out u);
            return v + " " + u;
        }

        static int Round(int v, int step) { return (v + step / 2) / step * step; }

        /// <summary>Remaining time, e.g. "21 min" or "1 h 05 min".</summary>
        public static string FormatDuration(int seconds, Lang L)
        {
            int min = (seconds + 30) / 60;
            if (seconds > 0 && min == 0) min = 1;
            if (min < 60) return min + " " + Strings.Get(Strings.Min, L);
            return (min / 60) + " " + Strings.Get(Strings.Hour, L) + " " + (min % 60).ToString("00") + " " + Strings.Get(Strings.Min, L);
        }

        /// <summary>ETA from minutes after the phone's local midnight; "+N" for later days.</summary>
        public static string FormatEta(int etaMin)
        {
            int day = etaMin / 1440, mod = etaMin % 1440;
            string t = (mod / 60).ToString("00") + ":" + (mod % 60).ToString("00");
            return day > 0 ? t + " +" + day : t;
        }
    }
}
