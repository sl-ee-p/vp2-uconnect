// NavLink v1 manoeuvre table (frozen; mirrors navlink/spec/maneuvers.tsv, checked by the tests).
package com.slp.navlink

object Maneuvers {
    const val UNKNOWN = 0
    const val DEPART = 1
    const val STRAIGHT = 2
    const val SLIGHT_LEFT = 3
    const val LEFT = 4
    const val SHARP_LEFT = 5
    const val SLIGHT_RIGHT = 6
    const val RIGHT = 7
    const val SHARP_RIGHT = 8
    const val UTURN_LEFT = 9
    const val UTURN_RIGHT = 10
    const val KEEP_LEFT = 11
    const val KEEP_RIGHT = 12
    const val MERGE_LEFT = 13
    const val MERGE_RIGHT = 14
    const val RAMP_LEFT = 15
    const val RAMP_RIGHT = 16
    const val FERRY = 17
    const val ARRIVE = 18
    const val ARRIVE_LEFT = 19
    const val ARRIVE_RIGHT = 20
    const val WAYPOINT = 21
    const val RB_ENTER = 30
    const val RB_EXIT_1 = 31
    const val RB_EXIT_8 = 38
    const val RBCW_ENTER = 40
    const val RBCW_EXIT_1 = 41
    const val RBCW_EXIT_8 = 48

    private val icons: Array<String?> = arrayOfNulls<String>(256).also { a ->
        val simple = listOf(
            "generic", "depart", "straight", "slight_left", "left", "sharp_left", "slight_right", "right", "sharp_right",
            "uturn_left", "uturn_right", "keep_left", "keep_right", "merge_left", "merge_right", "ramp_left", "ramp_right",
            "ferry", "arrive", "arrive_left", "arrive_right", "waypoint",
        )
        simple.forEachIndexed { i, s -> a[i] = s }
        a[RB_ENTER] = "rb_enter"
        a[RBCW_ENTER] = "rbcw_enter"
        for (k in 1..8) {
            a[RB_ENTER + k] = "rb_exit_$k"
            a[RBCW_ENTER + k] = "rbcw_exit_$k"
        }
    }

    fun isDefined(id: Int) = id in 0..255 && icons[id] != null

    /** Icon key for a manoeuvre id; unknown or reserved ids fall back to "generic". */
    fun iconKey(id: Int): String = if (isDefined(id)) icons[id]!! else icons[UNKNOWN]!!

    /** Upper-case table name (maneuvers.tsv column 2), e.g. "RB_EXIT_2"; reserved ids give "UNKNOWN(id)". */
    fun name(id: Int): String = when {
        id == UNKNOWN -> "UNKNOWN"
        isDefined(id) -> iconKey(id).uppercase()
        else -> "UNKNOWN($id)"
    }

    fun isArrival(id: Int) = id == ARRIVE || id == ARRIVE_LEFT || id == ARRIVE_RIGHT

    /** Roundabout exit n (1..8+; values above 8 map to "8 or later") in the given traffic direction. */
    fun roundaboutExit(exit: Int, clockwise: Boolean): Int {
        val base = if (clockwise) RBCW_ENTER else RB_ENTER
        return if (exit <= 0) base else base + minOf(exit, 8)
    }
}
