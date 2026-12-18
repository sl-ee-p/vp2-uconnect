// Navigation provider abstraction and the mock route provider (phone side).
// Providers know nothing about NavLink sessions or transports: they only produce samples.
package com.slp.navlink

import kotlin.math.roundToInt
import kotlin.math.sin

/** Lane hint from a source that supports it. Not transmitted in NavLink v1 (docs/20 section 1). */
data class Lane(val directions: Int, val recommended: Boolean)

/**
 * One reading from a navigation source, already in NavLink units. Values outside the v1 ranges are
 * clamped and road names truncated by [NavSample.normalised]; the phone MUST NOT emit invalid bodies.
 */
data class NavSample(
    val status: Int,
    val maneuver: Int = Maneuvers.UNKNOWN,
    val distM: Int = 0,
    val road: String = "",
    val curRoad: String = "",
    val remDistM: Int = 0,
    val remTimeS: Int = 0,
    val etaMin: Int = 0,
    val speedKmh: Int = -1,
    val limitKmh: Int = -1,
    val roundaboutExit: Int = 0,
    val lanes: List<Lane> = emptyList(),
) {
    fun normalised(): NavSample = copy(
        status = status.coerceIn(0, RouteStatus.MAX),
        maneuver = maneuver.coerceIn(0, Limits.MAX_MANEUVER.toInt()),
        distM = distM.coerceIn(0, Limits.MAX_DIST_M.toInt()),
        road = Text.sanitise(road, Limits.MAX_ROAD_CHARS),
        curRoad = Text.sanitise(curRoad, Limits.MAX_ROAD_CHARS),
        remDistM = remDistM.coerceIn(0, Limits.MAX_REM_DIST_M.toInt()),
        remTimeS = remTimeS.coerceIn(0, Limits.MAX_REM_TIME_S.toInt()),
        etaMin = etaMin.coerceIn(0, Limits.MAX_ETA_MIN.toInt()),
        speedKmh = if (speedKmh < 0) -1 else speedKmh.coerceAtMost(Limits.MAX_SPEED_KMH.toInt()),
        limitKmh = if (limitKmh < 0) -1 else limitKmh.coerceAtMost(Limits.MAX_SPEED_KMH.toInt()),
    )

    companion object {
        val NO_ROUTE = NavSample(RouteStatus.NONE)
    }
}

object Text {
    /** Drop control characters and lone surrogates, then truncate to max code points (never splitting a pair). */
    fun sanitise(s: String, max: Int): String {
        val sb = StringBuilder()
        var n = 0
        var i = 0
        while (i < s.length && n < max) {
            val c = s[i]
            when {
                c < ' ' || c in '\u007F'..'\u009F' -> i++
                c.isHighSurrogate() -> {
                    if (i + 1 < s.length && s[i + 1].isLowSurrogate()) { sb.append(c).append(s[i + 1]); n++; i += 2 } else i++
                }
                c.isLowSurrogate() -> i++
                else -> { sb.append(c); n++; i++ }
            }
        }
        return sb.toString()
    }
}

enum class ProviderState { STOPPED, RUNNING, FROZEN, UNAVAILABLE }

/**
 * A source of navigation samples. [sample] is called by the endpoint at most once per sample period;
 * returning null means "no new data" (the endpoint keeps the previous sample and its age grows).
 */
interface NavigationProvider {
    val name: String
    val state: ProviderState
    fun sample(nowMs: Long): NavSample?
}

/** Scripted route step: driven on [road] for [lengthM] at [speedKmh], ending with [maneuver] onto the next road. */
data class RouteStep(val maneuver: Int, val lengthM: Int, val road: String, val speedKmh: Double, val limitKmh: Int = -1)

/**
 * Deterministic scripted drive (port of navlink/sim/navlink_sim/route.py so both simulators produce the
 * same samples). Time is drive time in ms; [startClockMin] is the phone-local clock at the start.
 */
class ScriptedRoute(val steps: List<RouteStep>, val startClockMin: Int = 17 * 60 + 20) {
    private val t = DoubleArray(steps.size + 1)
    private val s = DoubleArray(steps.size + 1)

    init {
        require(steps.isNotEmpty())
        for (i in steps.indices) {
            s[i + 1] = s[i] + steps[i].lengthM
            t[i + 1] = t[i] + steps[i].lengthM / (steps[i].speedKmh / 3.6) * 1000.0
        }
    }

    val totalM get() = s[steps.size]
    val durationMs get() = t[steps.size]

    fun stepStartMs(i: Int) = t[i.coerceIn(0, steps.size)]

    fun stepAt(tMs: Double): Int {
        for (i in steps.indices) if (tMs < t[i + 1]) return i
        return steps.size - 1
    }

    fun sample(tMs: Double): NavSample {
        if (tMs >= durationMs) {
            val last = steps.last()
            return NavSample(RouteStatus.ARRIVED, last.maneuver, 0, last.road, "", 0, 0, eta(tMs, 0))
        }
        val i = stepAt(tMs)
        val step = steps[i]
        val v = step.speedKmh / 3.6
        val pos = s[i] + (tMs - t[i]) / 1000.0 * v
        val dist = maxOf(0, pyRound(s[i + 1] - pos))
        val rd = maxOf(0, pyRound(totalM - pos))
        val rt = maxOf(0, pyRound((durationMs - tMs) / 1000.0))
        val next = if (i + 1 < steps.size) steps[i + 1].road else step.road
        val spd = maxOf(0, pyRound(step.speedKmh + 3 * sin(tMs / 7000.0)))
        return NavSample(
            RouteStatus.GUIDING, step.maneuver, dist, next, step.road, rd, rt, eta(tMs, rt), spd,
            if (step.limitKmh > 0) step.limitKmh else -1,
            roundaboutExit = roundaboutExitOf(step.maneuver),
        )
    }

    private fun eta(tMs: Double, rtS: Int) = minOf(14399, (startClockMin + (tMs / 1000.0 + rtS) / 60.0 + 0.5).toInt())

    companion object {
        /** Python's round(): half to even. */
        fun pyRound(x: Double): Int = Math.rint(x).toInt()

        fun roundaboutExitOf(man: Int) = when (man) {
            in Maneuvers.RB_EXIT_1..Maneuvers.RB_EXIT_8 -> man - Maneuvers.RB_ENTER
            in Maneuvers.RBCW_EXIT_1..Maneuvers.RBCW_EXIT_8 -> man - Maneuvers.RBCW_ENTER
            else -> 0
        }

        /** Same route as route.demo_route() in the Python simulator. */
        fun demo() = ScriptedRoute(
            listOf(
                RouteStep(7, 600, "Via Garibaldi", 35.0, 50),
                RouteStep(32, 650, "Via Roma", 45.0, 50),
                RouteStep(3, 900, "Viale dell’Unità d’Italia", 55.0, 70),
                RouteStep(16, 2600, "SP 41 Vallassina", 80.0, 90),
                RouteStep(12, 5200, "SS 36 del Lago di Como e dello Spluga", 105.0, 110),
                RouteStep(4, 700, "Via Nazionale", 50.0, 50),
                RouteStep(19, 450, "Via Manzoni", 30.0, 30),
            ),
        )
    }
}

/**
 * Mock provider driving a [ScriptedRoute] in (optionally accelerated) time, with manual controls for the
 * diagnostic UI: start/stop, jump to the next step, recalculating, no GPS, and freezing the source
 * (simulates a navigation app that stopped delivering data).
 */
class MockRouteProvider(val route: ScriptedRoute = ScriptedRoute.demo(), var speedup: Double = 1.0) : NavigationProvider {
    override val name = "mock-route"

    private var running = false
    private var frozen = false
    private var driveMs = 0.0
    private var lastNow = -1L
    private var override: Int? = null   // forced status (recalculating / no position / no route)

    @get:Synchronized
    override val state: ProviderState
        get() = when {
            !running -> ProviderState.STOPPED
            frozen -> ProviderState.FROZEN
            else -> ProviderState.RUNNING
        }

    @Synchronized fun start(nowMs: Long) { running = true; lastNow = nowMs }
    @Synchronized fun stop() { running = false; override = null }
    @Synchronized fun reset() { driveMs = 0.0; override = null }
    @Synchronized fun setFrozen(f: Boolean) { frozen = f }
    @Synchronized fun force(status: Int?) { override = status }

    /** Jump to just after the start of the next route step (the next manoeuvre becomes current). */
    @Synchronized fun nextStep() {
        val i = route.stepAt(driveMs)
        driveMs = if (i + 1 < route.steps.size) route.stepStartMs(i + 1) + 1.0 else route.durationMs
    }

    /** Jump to 150 m before the current manoeuvre (shows the "approaching" layout). */
    @Synchronized fun approach() {
        val i = route.stepAt(driveMs)
        val step = route.steps[i]
        val stepMs = route.stepStartMs(i + 1) - route.stepStartMs(i)
        driveMs = route.stepStartMs(i) + stepMs * maxOf(0.0, 1.0 - 150.0 / step.lengthM)
    }

    @get:Synchronized val driveTimeMs get() = driveMs

    @Synchronized
    override fun sample(nowMs: Long): NavSample? {
        if (!running) return NavSample.NO_ROUTE
        if (lastNow >= 0 && nowMs > lastNow) driveMs += (nowMs - lastNow) * speedup
        lastNow = nowMs
        if (frozen) return null
        override?.let { return NavSample(it) }
        return route.sample(driveMs)
    }
}

/**
 * OsmAnd `ADirectionInfo` → NavLink mapping (docs/23 source A; docs/44 §5). TurnType values as published in
 * OsmAnd's net.osmand.router.TurnType (C=1 … RNLB=14; roundabout exit carried separately as exitNumber).
 * Not yet exercised against a running OsmAnd: the AIDL binding itself is a later milestone.
 */
object OsmAndTurns {
    const val C = 1; const val TL = 2; const val TSLL = 3; const val TSHL = 4; const val TR = 5; const val TSLR = 6
    const val TSHR = 7; const val KL = 8; const val KR = 9; const val TU = 10; const val TRU = 11; const val OFFR = 12
    const val RNDB = 13; const val RNLB = 14

    /** NavLink manoeuvre id for an OsmAnd turn; unknown types and off-route map to 0 (generic icon). */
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

    /** OsmAnd lane ints: bit 0 = recommended lane, bits 1-4 = primary turn type of that lane. */
    fun lanes(raw: IntArray?): List<Lane> = raw?.map { Lane((it shr 1) and 0xF, it and 1 == 1) } ?: emptyList()

    /**
     * One ADirectionInfo reading as a NavSample. Remaining time/distance come from the same object; ETA is
     * computed on the phone from its local clock (docs/20 `eta`), passed in as minutes after midnight.
     */
    fun sample(distanceTo: Int, turnType: Int, exitNumber: Int, streetName: String?, leftTimeS: Int, leftDistanceM: Int,
               nowMinOfDay: Int, lanes: IntArray? = null): NavSample {
        if (turnType == OFFR) return NavSample(RouteStatus.RECALCULATING)
        return NavSample(
            RouteStatus.GUIDING, maneuver(turnType, exitNumber), distanceTo, streetName.orEmpty(), "",
            leftDistanceM, leftTimeS, nowMinOfDay + (leftTimeS + 30) / 60, roundaboutExit = exitNumber, lanes = lanes(lanes),
        ).normalised()
    }
}
