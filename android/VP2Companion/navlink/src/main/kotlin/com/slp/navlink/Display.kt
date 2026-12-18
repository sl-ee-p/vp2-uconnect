// NavLink display model and 400x240 layout (ports of navlink/core/Display.cs and Layout.cs, docs/22).
// The companion uses them for the VP2 dashboard preview; the draw lists are compared op-for-op with the
// C# core's output in the cross-implementation tests, so the preview shows what the unit would draw.
package com.slp.navlink

import kotlin.math.ceil

enum class Lang { En, It }

enum class ScreenKind { Connecting, Guidance, Recalculating, NoRoute, Arrived, NoPosition, Disconnected, DataStale, Incompatible, NoService }

enum class LinkIndicator { Ok, Stale, Lost, Off }

/** All user-visible unit-side text, English and Italian (same table as the C# core). */
object UnitStrings {
    private val table = mapOf(
        "connecting" to ("Connecting to phone…" to "Connessione al telefono…"),
        "connecting_sub" to ("Open NavLink on the phone" to "Apri NavLink sul telefono"),
        "recalculating" to ("Recalculating…" to "Ricalcolo…"),
        "no_route" to ("No active route" to "Nessun percorso attivo"),
        "no_route_sub" to ("Start navigation on the phone" to "Avvia la navigazione sul telefono"),
        "arrived" to ("You have arrived" to "Sei arrivato"),
        "no_position" to ("Waiting for GPS" to "In attesa del GPS"),
        "no_position_sub" to ("The phone has no position fix" to "Il telefono non ha la posizione"),
        "disconnected" to ("Phone disconnected" to "Telefono disconnesso"),
        "disconnected_sub" to ("Reconnecting…" to "Riconnessione…"),
        "stale" to ("Navigation data stale" to "Dati di navigazione vecchi"),
        "stale_sub" to ("Check the navigation app" to "Controlla l'app di navigazione"),
        "incompatible" to ("Phone app incompatible" to "App NavLink non compatibile"),
        "incompatible_sub" to ("Update NavLink on the phone" to "Aggiorna NavLink sul telefono"),
        "no_service" to ("NavLink not running" to "NavLink non attivo"),
        "no_service_sub" to ("Start NavLink on the phone" to "Avvia NavLink sul telefono"),
        "no_update" to ("No update {0} s" to "Dati di {0} s fa"),
        "eta_label" to ("Arrival" to "Arrivo"),
        "unit_m" to ("m" to "m"),
        "unit_km" to ("km" to "km"),
        "min" to ("min" to "min"),
        "hour" to ("h" to "h"),
    )

    fun get(key: String, lang: Lang): String = table[key]?.let { if (lang == Lang.It) it.second else it.first } ?: key
}

data class DisplayConfig(val approachM: Int = 200, val language: Lang = Lang.En, val unitNightHint: Boolean = false)

class DisplayModel {
    var kind = ScreenKind.Connecting
    var night = false
    var dimmed = false
    var approaching = false
    var proximityPermille = -1
    var indicator = LinkIndicator.Off
    var iconKey = ""
    var distValue = ""
    var distUnit = ""
    var road = ""
    var curRoad = ""
    var etaLabel = ""
    var eta = ""
    var remTime = ""
    var remDist = ""
    var title = ""
    var subtitle = ""
    var staleNote = ""
    var limitKmh = -1
}

object DisplayBuilder {
    fun build(s: ClientSnapshot, c: DisplayConfig): DisplayModel {
        val d = DisplayModel()
        val l = c.language
        val st = s.state
        d.night = if (st != null) st.dayNight == DayNight.NIGHT || (st.dayNight == DayNight.AUTO && c.unitNightHint) else c.unitNightHint
        d.indicator = when (s.link) {
            LinkState.Lost -> LinkIndicator.Lost
            LinkState.Connected -> if (s.freshness == Freshness.Aging) LinkIndicator.Stale else LinkIndicator.Ok
            else -> LinkIndicator.Off
        }
        if (s.link == LinkState.Incompatible) { status(d, ScreenKind.Incompatible, "st_incompatible", "incompatible", "incompatible_sub", l); return d }
        if (s.link == LinkState.NoService) { status(d, ScreenKind.NoService, "st_phone", "no_service", "no_service_sub", l); return d }
        if (st == null || s.freshness == Freshness.Expired) {
            when {
                s.link == LinkState.Lost -> status(d, ScreenKind.Disconnected, "st_disconnected", "disconnected", "disconnected_sub", l)
                st == null -> status(d, ScreenKind.Connecting, "st_phone", "connecting", "connecting_sub", l)
                else -> status(d, ScreenKind.DataStale, "st_stale", "stale", "stale_sub", l)
            }
            return d
        }
        d.dimmed = s.freshness == Freshness.Aging || s.link == LinkState.Lost
        if (d.dimmed) d.staleNote = UnitStrings.get("no_update", l).replace("{0}", (s.dataAgeMs / 1000).toString())
        d.limitKmh = if (st.limitKmh > 0) st.limitKmh else -1

        if (st.status == RouteStatus.GUIDING && st.hasGuidance) {
            d.kind = ScreenKind.Guidance
            d.iconKey = Maneuvers.iconKey(st.maneuver)
            val (v, u) = formatDistance(st.distM, l)
            d.distValue = v
            d.distUnit = u
            d.road = st.road
            d.curRoad = st.curRoad
            d.etaLabel = UnitStrings.get("eta_label", l)
            d.eta = formatEta(st.etaMin)
            d.remTime = formatDuration(st.remTimeS, l)
            d.remDist = formatDistanceText(st.remDistM, l)
            if (st.distM <= c.approachM) {
                d.approaching = true
                d.proximityPermille = 1000 - (st.distM.toLong() * 1000 / maxOf(1, c.approachM)).toInt()
            }
            return d
        }
        when (st.status) {
            RouteStatus.RECALCULATING -> status(d, ScreenKind.Recalculating, "st_recalc", "recalculating", "", l)
            RouteStatus.ARRIVED -> { status(d, ScreenKind.Arrived, "st_arrived", "arrived", "", l); d.subtitle = st.road }
            RouteStatus.NO_POSITION -> status(d, ScreenKind.NoPosition, "st_nogps", "no_position", "no_position_sub", l)
            else -> status(d, ScreenKind.NoRoute, "st_noroute", "no_route", "no_route_sub", l)
        }
        return d
    }

    private fun status(d: DisplayModel, k: ScreenKind, icon: String, titleKey: String, subKey: String, l: Lang) {
        d.kind = k
        d.iconKey = icon
        d.title = UnitStrings.get(titleKey, l)
        d.subtitle = if (subKey.isNotEmpty()) UnitStrings.get(subKey, l) else ""
    }

    /** Distance to the manoeuvre, rounded for glanceability. Returns (value, unit). */
    fun formatDistance(m: Int, l: Lang): Pair<String, String> {
        val r = when {
            m < 300 -> round(m, 10)
            m < 1000 -> round(m, 50)
            else -> m
        }
        if (r < 1000) return r.toString() to UnitStrings.get("unit_m", l)
        val unit = UnitStrings.get("unit_km", l)
        return if (r < 9950) {
            val tenths = (r + 50) / 100
            "${tenths / 10}${if (l == Lang.It) "," else "."}${tenths % 10}" to unit
        } else {
            ((r + 500) / 1000).toString() to unit
        }
    }

    fun formatDistanceText(m: Int, l: Lang) = formatDistance(m, l).let { "${it.first} ${it.second}" }

    private fun round(v: Int, step: Int) = (v + step / 2) / step * step

    fun formatDuration(seconds: Int, l: Lang): String {
        var min = (seconds + 30) / 60
        if (seconds > 0 && min == 0) min = 1
        if (min < 60) return "$min ${UnitStrings.get("min", l)}"
        return "${min / 60} ${UnitStrings.get("hour", l)} ${"%02d".format(min % 60)} ${UnitStrings.get("min", l)}"
    }

    fun formatEta(etaMin: Int): String {
        val day = etaMin / 1440
        val mod = etaMin % 1440
        val t = "%02d:%02d".format(mod / 60, mod % 60)
        return if (day > 0) "$t +$day" else t
    }
}

enum class DrawKind { Rect, Image, Text, Line }
enum class Align { Left, Center, Right }

/** One draw operation; Line uses (x,y)-(w,h) as end points; colours are 0xAARRGGBB. */
data class DrawOp(
    val kind: DrawKind,
    val x: Int, val y: Int, val w: Int, val h: Int,
    val color: Long = 0,
    val font: String = "",
    val fontPx: Int = 0,
    val text: String = "",
    val align: Align = Align.Left,
    val image: String = "",
)

fun interface TextMeasurer {
    fun width(text: String, fontPx: Int): Int
}

/** Conservative width estimate (condensed sans), identical to the C# ApproxMeasurer. */
object ApproxMeasurer : TextMeasurer {
    override fun width(text: String, fontPx: Int): Int {
        var em = 0.0
        for (c in text) {
            em += when {
                c in '\uDC00'..'\uDFFF' -> 0.0
                c in '0'..'9' -> 0.58
                c == ' ' -> 0.29
                "iljtfrI.,:;'|!()’".indexOf(c) >= 0 -> 0.33
                "mwMW".indexOf(c) >= 0 -> 0.84
                c in 'A'..'Z' -> 0.66
                c in '\uD800'..'\uDBFF' -> 1.0
                else -> 0.54
            }
        }
        return ceil(em * fontPx * 1.04).toInt()
    }
}

class Theme(val bg: Long, val fg: Long, val fg2: Long, val dim: Long, val bar: Long, val accent: Long, val track: Long, val suffix: String) {
    companion object {
        val DAY = Theme(0xFFF2F2EE, 0xFF101010, 0xFF505050, 0xFF9C9C9C, 0xFFDCDCD6, 0xFFC86400, 0xFFC4C4BE, "d")
        val NIGHT = Theme(0xFF000000, 0xFFFFFFFF, 0xFFB0B0B0, 0xFF5E5E5E, 0xFF1A1A1A, 0xFFFFA820, 0xFF3A3A3A, "n")
    }
}

object Layout {
    const val WIDTH = 400
    const val HEIGHT = 240
    const val BAR_H = 44
    const val BAR_Y = HEIGHT - BAR_H
    const val ICON_PX = 120
    const val STATUS_ICON_PX = 96
    const val LINK_ICON_PX = 28
    const val LIMIT_PX = 44
    const val AMBER = 0xFFE0A000

    fun render(m: DisplayModel, meas: TextMeasurer): List<DrawOp> {
        val ops = ArrayList<DrawOp>()
        val t = if (m.night) Theme.NIGHT else Theme.DAY
        ops.add(rect(0, 0, WIDTH, HEIGHT, t.bg))
        if (m.kind == ScreenKind.Guidance) guidance(ops, m, t, meas) else statusScreen(ops, m, t, meas)
        return ops
    }

    private fun guidance(ops: MutableList<DrawOp>, m: DisplayModel, t: Theme, meas: TextMeasurer) {
        val fg = if (m.dimmed) t.dim else t.fg
        val v = if (m.dimmed) "x" else ""
        ops.add(img(m.iconKey + "_" + t.suffix + v, 20, 22, ICON_PX, ICON_PX))
        if (m.limitKmh > 0) {
            ops.add(img("limit", 8, BAR_Y - LIMIT_PX - 6, LIMIT_PX, LIMIT_PX))
            val lim = m.limitKmh.toString()
            val px = if (lim.length >= 3) 16 else 20
            ops.add(txt(8, BAR_Y - LIMIT_PX - 6 + (LIMIT_PX - px) / 2, LIMIT_PX, px, fontFor(px), 0xFF000000, lim, Align.Center))
        }
        val rx = 168
        val rw = WIDTH - rx - 8
        val distColor = if (m.approaching && !m.dimmed) t.accent else fg
        val vw = meas.width(m.distValue, 76)
        ops.add(txt(rx, 10, vw, 76, "FONT_76R", distColor, m.distValue, Align.Left))
        ops.add(txt(rx + vw + 6, 10 + 76 - 32 - 4, rw - vw - 6, 32, "FONT_32R", distColor, m.distUnit, Align.Left))
        if (m.approaching && m.proximityPermille >= 0) {
            ops.add(rect(rx, 98, rw, 8, t.track))
            val fill = rw * minOf(1000, maxOf(0, m.proximityPermille)) / 1000
            if (fill > 0) ops.add(rect(rx, 98, fill, 8, if (m.dimmed) t.dim else t.accent))
        }
        val lines = wrap(m.road, 28, rw, 2, meas)
        for (i in lines.indices) ops.add(txt(rx, 110 + i * 34, rw, 28, "FONT_28R", fg, lines[i], Align.Left))
        if (m.curRoad.isNotEmpty()) ops.add(txt(rx, 176, rw, 18, "FONT_18R", t.fg2, fit(m.curRoad, 18, rw, meas), Align.Left))

        ops.add(rect(0, BAR_Y, WIDTH, BAR_H, t.bar))
        ops.add(line(0, BAR_Y, WIDTH - 1, BAR_Y, t.track))
        var x = 10
        val label = m.etaLabel
        val lw = meas.width(label, 16)
        ops.add(txt(x, BAR_Y + 14, lw, 16, "FONT_16R", t.fg2, label, Align.Left))
        x += lw + 6
        val ew = meas.width(m.eta, 30)
        ops.add(txt(x, BAR_Y + 7, ew, 30, "FONT_30R", fg, m.eta, Align.Left))
        x += ew + 18
        val right = WIDTH - LINK_ICON_PX - 14
        if (m.staleNote.isNotEmpty()) {
            ops.add(txt(x, BAR_Y + 11, right - x, 22, "FONT_22R", AMBER, fit(m.staleNote, 22, right - x, meas), Align.Left))
        } else {
            val tw = meas.width(m.remTime, 26)
            ops.add(txt(x, BAR_Y + 9, tw, 26, "FONT_26R", fg, m.remTime, Align.Left))
            x += tw + 16
            val dw = meas.width(m.remDist, 26)
            if (x + dw <= right) ops.add(txt(right - dw, BAR_Y + 9, dw, 26, "FONT_26R", t.fg2, m.remDist, Align.Right))
        }
        linkIcon(ops, m, WIDTH - LINK_ICON_PX - 8, BAR_Y + (BAR_H - LINK_ICON_PX) / 2)
    }

    private fun statusScreen(ops: MutableList<DrawOp>, m: DisplayModel, t: Theme, meas: TextMeasurer) {
        val fg = if (m.dimmed) t.dim else t.fg
        val v = if (m.dimmed) "x" else ""
        ops.add(img(m.iconKey + "_" + t.suffix + v, (WIDTH - STATUS_ICON_PX) / 2, 22, STATUS_ICON_PX, STATUS_ICON_PX))
        var px = 32
        while (px > 24 && meas.width(m.title, px) > WIDTH - 24) px -= 2
        ops.add(txt(12, 130, WIDTH - 24, px, fontFor(px), fg, fit(m.title, px, WIDTH - 24, meas), Align.Center))
        if (m.subtitle.isNotEmpty()) ops.add(txt(12, 172, WIDTH - 24, 22, "FONT_22R", t.fg2, fit(m.subtitle, 22, WIDTH - 24, meas), Align.Center))
        if (m.staleNote.isNotEmpty()) ops.add(txt(12, 206, WIDTH - 24, 20, "FONT_20R", AMBER, m.staleNote, Align.Center))
        linkIcon(ops, m, WIDTH - LINK_ICON_PX - 8, 8)
    }

    private fun linkIcon(ops: MutableList<DrawOp>, m: DisplayModel, x: Int, y: Int) {
        val k = when (m.indicator) {
            LinkIndicator.Ok -> "link_ok"
            LinkIndicator.Stale -> "link_stale"
            LinkIndicator.Lost -> "link_lost"
            LinkIndicator.Off -> "link_off"
        }
        ops.add(img(k, x, y, LINK_ICON_PX, LINK_ICON_PX))
    }

    private val fontSizes = intArrayOf(14, 16, 18, 20, 22, 24, 26, 28, 30, 32, 34, 36, 38, 40, 44, 46, 48, 50, 52, 60, 62, 76, 118)

    /** Nearest available FONT_xxR at or below px (12.x enum list). */
    fun fontFor(px: Int): String {
        var best = fontSizes[0]
        for (s in fontSizes) if (s <= px) best = s
        return "FONT_${best}R"
    }

    /** Truncate with an ellipsis so the text fits maxW. */
    fun fit(s: String, px: Int, maxW: Int, meas: TextMeasurer): String {
        if (meas.width(s, px) <= maxW) return s
        var n = s.length
        while (n > 0) {
            n--
            if (n > 0 && s[n - 1].isHighSurrogate()) n--   // never split a pair
            val c = s.substring(0, n).trimEnd() + "…"
            if (meas.width(c, px) <= maxW) return c
        }
        return "…"
    }

    /** Word-wrap into at most maxLines; the last line is ellipsised. */
    fun wrap(s: String, px: Int, maxW: Int, maxLines: Int, meas: TextMeasurer): List<String> {
        val lines = ArrayList<String>()
        if (s.isEmpty()) return lines
        var cur = ""
        for (w in s.split(' ')) {
            if (w.isEmpty()) continue
            val cand = if (cur.isEmpty()) w else "$cur $w"
            if (lines.size == maxLines - 1 || cur.isEmpty() || meas.width(cand, px) <= maxW) { cur = cand; continue }
            lines.add(fit(cur, px, maxW, meas))
            cur = w
        }
        if (cur.isNotEmpty()) lines.add(fit(cur, px, maxW, meas))
        return lines
    }

    private fun rect(x: Int, y: Int, w: Int, h: Int, c: Long) = DrawOp(DrawKind.Rect, x, y, w, h, c)
    private fun line(x1: Int, y1: Int, x2: Int, y2: Int, c: Long) = DrawOp(DrawKind.Line, x1, y1, x2, y2, c)
    private fun img(key: String, x: Int, y: Int, w: Int, h: Int) = DrawOp(DrawKind.Image, x, y, w, h, image = key)
    private fun txt(x: Int, y: Int, w: Int, px: Int, font: String, c: Long, text: String, a: Align) =
        DrawOp(DrawKind.Text, x, y, w, px, c, font, px, text, a)

    /** Draw list in the exact JSON format of harness/Mockups.cs (for op-for-op comparison with the C# core). */
    fun toJson(name: String, kind: ScreenKind, ops: List<DrawOp>): String {
        val b = StringBuilder()
        b.append("{\"name\":").append(q(name)).append(",\"w\":400,\"h\":240,\"screen\":").append(q(kind.name))
        b.append(",\"ops\":[")
        ops.forEachIndexed { i, o ->
            if (i > 0) b.append(",\n")
            b.append("{\"k\":").append(q(o.kind.name.lowercase()))
            b.append(",\"x\":").append(o.x).append(",\"y\":").append(o.y).append(",\"w\":").append(o.w).append(",\"h\":").append(o.h)
            if (o.kind != DrawKind.Image) b.append(",\"c\":\"#").append("%06x".format(o.color and 0xFFFFFF)).append('"')
            if (o.kind == DrawKind.Image) b.append(",\"src\":").append(q(o.image))
            if (o.kind == DrawKind.Text) {
                b.append(",\"font\":").append(q(o.font)).append(",\"px\":").append(o.fontPx)
                    .append(",\"t\":").append(q(o.text)).append(",\"a\":").append(q(o.align.name.lowercase()))
            }
            b.append('}')
        }
        b.append("]}")
        return b.toString()
    }

    private fun q(s: String): String {
        val b = StringBuilder("\"")
        for (c in s) {
            when {
                c == '"' || c == '\\' -> b.append('\\').append(c)
                c < ' ' -> b.append("\\u%04x".format(c.code))
                else -> b.append(c)
            }
        }
        return b.append('"').toString()
    }
}
