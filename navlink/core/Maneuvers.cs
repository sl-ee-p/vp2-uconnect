// NavLink v1 manoeuvre table (frozen; mirrors navlink/spec/maneuvers.tsv,
// checked by the test suite). Icons are stored on the unit, never transmitted.
namespace NavLink.Core
{
    public static class Maneuvers
    {
        public const int Unknown = 0, Depart = 1, Straight = 2,
            SlightLeft = 3, Left = 4, SharpLeft = 5, SlightRight = 6, Right = 7, SharpRight = 8,
            UturnLeft = 9, UturnRight = 10, KeepLeft = 11, KeepRight = 12,
            MergeLeft = 13, MergeRight = 14, RampLeft = 15, RampRight = 16, Ferry = 17,
            Arrive = 18, ArriveLeft = 19, ArriveRight = 20, Waypoint = 21,
            RbEnter = 30, RbExit1 = 31, RbExit8 = 38, RbCwEnter = 40, RbCwExit1 = 41, RbCwExit8 = 48;

        static readonly string[] Icons = BuildIcons();

        static string[] BuildIcons()
        {
            string[] a = new string[256];
            string[] simple = { "generic", "depart", "straight", "slight_left", "left", "sharp_left",
                "slight_right", "right", "sharp_right", "uturn_left", "uturn_right", "keep_left", "keep_right",
                "merge_left", "merge_right", "ramp_left", "ramp_right", "ferry", "arrive", "arrive_left",
                "arrive_right", "waypoint" };
            for (int i = 0; i < simple.Length; i++) a[i] = simple[i];
            a[RbEnter] = "rb_enter";
            a[RbCwEnter] = "rbcw_enter";
            for (int k = 1; k <= 8; k++)
            {
                a[RbEnter + k] = "rb_exit_" + k;
                a[RbCwEnter + k] = "rbcw_exit_" + k;
            }
            return a;
        }

        /// <summary>True when the id is defined in the v1 table.</summary>
        public static bool IsDefined(int id)
        {
            return id >= 0 && id < 256 && Icons[id] != null;
        }

        /// <summary>Icon key for a manoeuvre id; unknown or reserved ids fall back to "generic".</summary>
        public static string IconKey(int id)
        {
            return IsDefined(id) ? Icons[id] : Icons[Unknown];
        }

        public static bool IsArrival(int id)
        {
            return id == Arrive || id == ArriveLeft || id == ArriveRight;
        }
    }
}
