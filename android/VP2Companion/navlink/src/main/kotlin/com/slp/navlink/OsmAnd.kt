// OsmAnd as a navigation source (docs/47). Pure Kotlin: the Android binding (app module) feeds the two OsmAnd
// readings into OsmAndProvider, which turns them into NavSamples. Verified against OsmAnd 5.5.4 (r5.5 sources):
//  - IOsmAndAidlCallback.updateNavigationInfo(ADirectionInfo) carries only distanceTo, turnType, isLeftSide;
//    OsmAnd fills just distanceTo and turnType (or OFFR + deviation in metres when off route), else -1/-1.
//  - getAppInfo() carries leftTime, leftDistance, arrivalTime and the turnInfo bundle (street names and the
//    turn as a string, which is the only place the roundabout exit number appears).
package com.slp.navlink

/** One updateNavigationInfo callback. turnType/distanceTo are -1 when OsmAnd has no next turn. */
data class OsmAndDirection(val distanceTo: Int, val turnType: Int)

/**
 * The navigation part of one getAppInfo() reply. Coordinates are reduced to presence flags by the binding and
 * never stored. Names and the turn string come from the turnInfo bundle (ExternalApiHelper.getRouteDirectionsInfo).
 */
data class OsmAndRouteInfo(
    /** destinationLocation != null: OsmAnd sets it only when RoutingHelper.isRouteCalculated(). */
    val routeCalculated: Boolean,
    /** lastKnownLocation != null (simulated positions count). */
    val hasPosition: Boolean,
    val leftTimeS: Int,
    val leftDistanceM: Int,
    /** turnInfo "current_turn_name": street of the direction being followed now, i.e. the current road. */
    val currentName: String? = null,
    /** turnInfo "next_turn_type": TurnType.toXmlString(), e.g. "TR", "KL", "RNDB3". */
    val nextTurn: String? = null,
    /** turnInfo "next_turn_distance" in metres, -1 when the bundle has no next turn. */
    val nextDistanceM: Int = -1,
    /** turnInfo "next_turn_name": street after the next manoeuvre. */
    val nextName: String? = null,
    /** turnInfo "next_turn_lanes": Arrays.toString(int[]), e.g. "[3, 10]". */
    val nextLanes: String? = null,
)

/** OsmAnd TurnType → NavLink manoeuvre ids (net.osmand.router.TurnType in OsmAnd-java, branch r5.5). */
object OsmAndTurns {
    const val C = 1; const val TL = 2; const val TSLL = 3; const val TSHL = 4; const val TR = 5; const val TSLR = 6
    const val TSHR = 7; const val KL = 8; const val KR = 9; const val TU = 10; const val TRU = 11; const val OFFR = 12
    const val RNDB = 13; const val RNLB = 14

    private val names = mapOf(
        "C" to C, "TL" to TL, "TSLL" to TSLL, "TSHL" to TSHL, "TR" to TR, "TSLR" to TSLR, "TSHR" to TSHR,
        "KL" to KL, "KR" to KR, "TU" to TU, "TRU" to TRU, "OFFR" to OFFR,
    )

    /**
     * NavLink id for an OsmAnd turn. TU is the U-turn of right-hand traffic (OsmAnd turns it into TRU when
     * driving on the left), RNDB is counter-clockwise and RNLB clockwise. OFFR and anything unknown give 0
     * (generic icon): the caller reports off route as a status, and unknown types are never guessed.
     */
    fun maneuver(turnType: Int, exitNumber: Int): Int = when (turnType) {
        C -> Maneuvers.STRAIGHT
        TL -> Maneuvers.LEFT
        TSLL -> Maneuvers.SLIGHT_LEFT
        TSHL -> Maneuvers.SHARP_LEFT
        TR -> Maneuvers.RIGHT
        TSLR -> Maneuvers.SLIGHT_RIGHT
        TSHR -> Maneuvers.SHARP_RIGHT
        KL -> Maneuvers.KEEP_LEFT
        KR -> Maneuvers.KEEP_RIGHT
        TU -> Maneuvers.UTURN_LEFT
        TRU -> Maneuvers.UTURN_RIGHT
        RNDB -> Maneuvers.roundaboutExit(exitNumber, clockwise = false)
        RNLB -> Maneuvers.roundaboutExit(exitNumber, clockwise = true)
        else -> Maneuvers.UNKNOWN
    }

    /** Parses TurnType.toXmlString() ("TR", "RNDB3", "RNLB12") into (type, exit); null if not recognised. */
    fun parse(s: String?): Pair<Int, Int>? {
        if (s == null) return null
        names[s]?.let { return it to 0 }
        if (s.length > 4 && (s.startsWith("RNDB") || s.startsWith("RNLB"))) {
            val exit = s.substring(4).toIntOrNull() ?: return null
            if (exit < 0) return null
            return (if (s.startsWith("RNLB")) RNLB else RNDB) to exit
        }
        return null
    }

    /** OsmAnd lane ints: bit 0 = recommended lane, bits 1-4 = primary turn type of that lane. */
    fun lanes(raw: IntArray?): List<Lane> = raw?.map { Lane((it shr 1) and 0xF, it and 1 == 1) } ?: emptyList()

    /** turnInfo lanes string "[3, 10]" → lanes; malformed input gives no lanes. */
    fun lanes(raw: String?): List<Lane> {
        if (raw == null || raw.length < 2 || raw.first() != '[' || raw.last() != ']') return emptyList()
        val body = raw.substring(1, raw.length - 1).trim()
        if (body.isEmpty()) return emptyList()
        val ints = body.split(',').map { it.trim().toIntOrNull() ?: return emptyList() }
        return lanes(ints.toIntArray())
    }
}

enum class OsmAndLink { NOT_INSTALLED, DISCONNECTED, BINDING, CONNECTED, NO_PERMISSION, ERROR }

data class OsmAndDiag(
    val link: OsmAndLink,
    val detail: String,
    val callbacks: Int,
    val lastCallbackAgoMs: Long,
    val appInfos: Int,
    val lastAppInfoAgoMs: Long,
    val lastDirection: OsmAndDirection?,
    val lastRoute: OsmAndRouteInfo?,
    val unmappedTurns: Int,
    val lastUnmapped: String,
)

/**
 * NavigationProvider fed by the OsmAnd binding. While OsmAnd is connected and its readings are fresh, each sample
 * is rebuilt from the latest callback and getAppInfo() reply. When OsmAnd disconnects or stops answering, sample()
 * returns null: the endpoint keeps the last sample with a growing age, so the unit sees stale data (docs/20 §7)
 * instead of an invented "no route". [minuteOfDay] is the phone's local clock for `eta`.
 */
class OsmAndProvider(
    private val minuteOfDay: () -> Int,
    val staleAfterMs: Long = 5000,
    val offRouteHoldMs: Long = 3000,
    val lastLegAfterMs: Long = 3000,
    val arrivalRadiusM: Int = 150,
    val arrivedHoldMs: Long = 30_000,
) : NavigationProvider {
    override val name = "osmand"

    private var link = OsmAndLink.DISCONNECTED
    private var detail = ""
    private var direction: OsmAndDirection? = null
    private var directionAt = -1L
    private var offRouteAt = -1L
    private var route: OsmAndRouteInfo? = null
    private var routeAt = -1L
    private var noTurnSince = -1L
    private var lastLeftM = -1          // leftDistance of the last guiding reading
    private var lastGuidingAt = -1L
    private var arrivedAt = -1L
    private var callbacks = 0
    private var appInfos = 0
    private var unmapped = 0
    private var lastUnmapped = ""

    @get:Synchronized
    override val state: ProviderState
        get() = when {
            link != OsmAndLink.CONNECTED && link != OsmAndLink.NO_PERMISSION -> ProviderState.UNAVAILABLE
            directionAt < 0 && routeAt < 0 -> ProviderState.STOPPED
            else -> ProviderState.RUNNING
        }

    @Synchronized fun setLink(l: OsmAndLink, why: String = "") {
        link = l
        detail = why
        if (l != OsmAndLink.CONNECTED && l != OsmAndLink.NO_PERMISSION) {
            // Readings from a lost connection must not look fresh after a reconnect.
            directionAt = -1; routeAt = -1; offRouteAt = -1; noTurnSince = -1; lastGuidingAt = -1; arrivedAt = -1
        }
    }

    @Synchronized fun onDirection(nowMs: Long, d: OsmAndDirection) {
        direction = d
        directionAt = nowMs
        callbacks++
        if (d.turnType == OsmAndTurns.OFFR) offRouteAt = nowMs
    }

    @Synchronized fun onRouteInfo(nowMs: Long, r: OsmAndRouteInfo) {
        route = r
        routeAt = nowMs
        appInfos++
    }

    @Synchronized
    fun diag(nowMs: Long) = OsmAndDiag(
        link, detail, callbacks, if (directionAt < 0) -1 else nowMs - directionAt, appInfos,
        if (routeAt < 0) -1 else nowMs - routeAt, direction, route, unmapped, lastUnmapped,
    )

    @Synchronized
    override fun sample(nowMs: Long): NavSample? {
        if (link != OsmAndLink.CONNECTED && link != OsmAndLink.NO_PERMISSION) return null
        val r = route.takeIf { routeAt >= 0 && nowMs - routeAt <= staleAfterMs }
        val d = direction.takeIf { directionAt >= 0 && nowMs - directionAt <= staleAfterMs }
        if (r == null && d == null) return if (routeAt < 0 && directionAt < 0) NavSample.NO_ROUTE else null
        if (offRouteAt >= 0 && nowMs - offRouteAt <= offRouteHoldMs) return NavSample(RouteStatus.RECALCULATING)
        if (r == null) return fromDirectionOnly(d!!)
        if (!r.routeCalculated) {
            // Measured on OsmAnd 5.4.7: at ~57 m from the destination OsmAnd clears the route (leftDistance never reaches 0).
            // A route that vanishes right after guiding close to the destination is an arrival; held, then "no route".
            if (arrivedAt < 0 && lastGuidingAt >= 0 && routeAt - lastGuidingAt <= 2000 && lastLeftM in 0..arrivalRadiusM) arrivedAt = routeAt
            lastGuidingAt = -1
            if (arrivedAt >= 0 && nowMs - arrivedAt <= arrivedHoldMs) return NavSample(RouteStatus.ARRIVED, Maneuvers.ARRIVE, 0)
            return NavSample.NO_ROUTE
        }
        arrivedAt = -1
        lastLeftM = r.leftDistanceM
        lastGuidingAt = routeAt
        if (!r.hasPosition) return NavSample(RouteStatus.NO_POSITION)
        val eta = minuteOfDay() + (r.leftTimeS + 30) / 60
        val turn = OsmAndTurns.parse(r.nextTurn)
        if (r.nextTurn != null && turn == null) noteUnmapped(r.nextTurn)
        if (turn == null || r.nextDistanceM <= 0) {
            if (r.leftDistanceM <= 0) return NavSample(RouteStatus.ARRIVED, Maneuvers.ARRIVE, 0, "", r.currentName.orEmpty(), 0, 0, eta)
            // Measured on OsmAnd 5.4.7: for about one poll after each passed turn turnInfo has no next turn. Only a gap that
            // lasts is the last leg (the next "manoeuvre" is the destination); a short one keeps the previous sample.
            if (noTurnSince < 0) noTurnSince = routeAt
            if (routeAt - noTurnSince < lastLegAfterMs) return null
            return NavSample(
                RouteStatus.GUIDING, Maneuvers.ARRIVE, r.leftDistanceM, "", r.currentName.orEmpty(),
                r.leftDistanceM, r.leftTimeS, eta,
            )
        }
        noTurnSince = -1
        // OsmAnd's final instruction is "C" (continue) with the remaining distance: that is the destination leg.
        if (turn.first == OsmAndTurns.C && kotlin.math.abs(r.nextDistanceM - r.leftDistanceM) <= 10) {
            return NavSample(
                RouteStatus.GUIDING, Maneuvers.ARRIVE, r.nextDistanceM, r.nextName.orEmpty(), r.currentName.orEmpty(),
                r.leftDistanceM, r.leftTimeS, eta,
            )
        }
        // The callback and turnInfo describe the same next turn; the callback is usually the newer distance.
        val dist = if (d != null && d.turnType == turn.first && d.distanceTo > 0 && directionAt >= routeAt) d.distanceTo else r.nextDistanceM
        return NavSample(
            RouteStatus.GUIDING, OsmAndTurns.maneuver(turn.first, turn.second), dist, r.nextName.orEmpty(), r.currentName.orEmpty(),
            r.leftDistanceM, r.leftTimeS, eta,
            roundaboutExit = if (turn.first == OsmAndTurns.RNDB || turn.first == OsmAndTurns.RNLB) turn.second else 0,
            lanes = OsmAndTurns.lanes(r.nextLanes),
        )
    }

    /** Without getAppInfo() (location group not granted) only the turn and its distance are known. */
    private fun fromDirectionOnly(d: OsmAndDirection): NavSample {
        if (d.turnType <= 0 || d.distanceTo <= 0) return NavSample.NO_ROUTE
        val m = OsmAndTurns.maneuver(d.turnType, 0)
        if (m == Maneuvers.UNKNOWN) noteUnmapped("type ${d.turnType}")
        return NavSample(RouteStatus.GUIDING, m, d.distanceTo)
    }

    private fun noteUnmapped(what: String) {
        unmapped++
        lastUnmapped = what
    }
}

/**
 * Selects the provider the endpoint samples (mock route or OsmAnd) without restarting the NavLink session.
 * [frozen] is the diagnostic "freeze nav source" fault for whichever source is selected: no new data, so the age grows.
 */
class SwitchableProvider(initial: NavigationProvider) : NavigationProvider {
    @Volatile var current: NavigationProvider = initial
    @Volatile var frozen = false
    override val name get() = current.name
    override val state get() = if (frozen) ProviderState.FROZEN else current.state
    override fun sample(nowMs: Long): NavSample? {
        val s = current.sample(nowMs)   // keeps the source's own clock running while frozen
        return if (frozen) null else s
    }
}
