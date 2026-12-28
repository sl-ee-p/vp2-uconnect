// What the health page says (docs/65 D8, draft C): service, battery, doors, glow plugs, oil pressure; the coolant comes from the engine page. Only signals that were seen to work on the car
// (docs/66). A signal the car does not send reads 0, so 0 alone never means "all well". Pure logic, C# 2.0.
using System;
using Media.Core;

namespace Drive.Core
{
    /// <summary>A lamp that is on with the key and goes out when the engine runs.</summary>
    public enum LampState { Unknown, Out, Lit }

    public sealed class CarHealth
    {
        /// <summary>Signal numbers, by the names of docs/66. The other three doors and the boot follow the driver's door.</summary>
        public const int KeySts = 199, BatteryVoltageLevel = 100, BatteryLampSts = 128, DriverDoorSts = 191, GlowPlugFailSts = 260, OilPressureSts = 264, DistanceToService = 333, DaysToService = 334;
        public const int KeyOn = 4;
        /// <summary>Bits of Open.</summary>
        public const int FrontLeft = 1, FrontRight = 2, RearLeft = 4, RearRight = 8, Boot = 16, AllDoors = 15;
        public const double VoltsFactor = 0.16;
        /// <summary>From here on the service is near. INFERRED: as in handbooks of other Fiat cars; it fits what this car's panel says.</summary>
        public const int NearDays = 30, NearKm = 2000;
        /// <summary>More than any interval: not a number of days or km.</summary>
        public const int MostDays = 1000, MostKm = 60000;
        /// <summary>EveryMs: how often the car is asked. LampMs: the lamps count once the engine has run for so long.</summary>
        public const int EveryMs = 1000, LampMs = 5000;
        public const string File = "Health.txt";
        const string Seen = "H1;glow;end", Forgotten = "H1;-;end";

        public delegate double Reader(int signal, double factor, double max);

        private readonly ITextStore store;
        private readonly LogLine log;
        private long lookedAt = long.MinValue, readAt = long.MinValue, runsFrom = long.MinValue;

        /// <summary>The car has reported a fault of its glow plugs. It does so only for some seconds after the key is turned on, so it is remembered until Forget.</summary>
        public bool Glow;
        /// <summary>The key is on. Otherwise the car says nothing worth showing.</summary>
        public bool On;
        /// <summary>NaN: not known.</summary>
        public double Volts = double.NaN, Days = double.NaN, Km = double.NaN;
        public LampState Battery, Oil;
        /// <summary>What is open; -1: not known.</summary>
        public int Open = -1;

        public CarHealth(ITextStore store, LogLine log)
        {
            this.store = store; this.log = log;
            if (store == null) return;
            try
            {
                string[] l = store.Load(File);
                Glow = l != null && l.Length > 0 && l[l.Length - 1] == Seen;
            }
            catch (Exception ex) { log("health not read: " + ex.GetType().Name); }
        }

        /// <summary>With every reading, whatever is on the screen: what would be missed otherwise.</summary>
        public void Look(long now, double revs, Reader get)
        {
            if (!(revs > 0)) runsFrom = long.MinValue;                          // NaN too
            else if (runsFrom == long.MinValue) runsFrom = now;
            if (Glow || (lookedAt != long.MinValue && now - lookedAt < EveryMs)) return;
            lookedAt = now;
            if (get(GlowPlugFailSts, 1, 2) != 1) return;
            Glow = true;
            log("glow plugs: the car reports a fault");
            Save(Seen);
        }

        /// <summary>Everything else, while the page is seen. After Look.</summary>
        public void Read(long now, Reader get)
        {
            if (readAt != long.MinValue && now - readAt < EveryMs) return;
            readAt = now;
            On = get(KeySts, 1, 7) == KeyOn;
            bool runs = On && runsFrom != long.MinValue && now - runsFrom >= LampMs;
            Volts = On ? get(BatteryVoltageLevel, VoltsFactor, 20) : double.NaN;
            if (!(Volts > 0)) Volts = double.NaN;
            Battery = Lamp(runs, get(BatteryLampSts, 1, 2));
            Oil = Lamp(runs, get(OilPressureSts, 1, 2));
            Km = On ? get(DistanceToService, 1, MostKm) : double.NaN;
            Days = On ? get(DaysToService, 1, MostDays) : double.NaN;
            if (Days == 0 && Km == 0) Days = Km = double.NaN;                   // not sent
            Open = 0;
            for (int i = 0; i < 5; i++) if (get(DriverDoorSts + i, 1, 2) == 1) Open |= 1 << i;
            if (Open == 0 && !On) Open = -1;                                    // with the key out nobody says that they are closed
        }

        private static LampState Lamp(bool runs, double v) { return !runs || double.IsNaN(v) ? LampState.Unknown : v == 1 ? LampState.Lit : LampState.Out; }

        /// <summary>Near, by days or by km. The days count if both or neither are.</summary>
        public bool ServiceNear { get { return Days <= NearDays || Km <= NearKm; } }
        public bool ServiceInKm { get { return !double.IsNaN(Km) && (double.IsNaN(Days) || (Km <= NearKm && !(Days <= NearDays))); } }

        /// <summary>The driver has read it, or had it repaired. If the car reports it again, it is there again.</summary>
        public void Forget()
        {
            if (!Glow) return;
            Glow = false;
            Save(Forgotten);
        }

        private void Save(string line)
        {
            try { if (store != null) store.Save(File, line); }
            catch (Exception ex) { log("health not saved: " + ex.GetType().Name); }
        }
    }
}
