// Compact JSON serialisation of phone-side NavLink messages. Output matches the Python simulator's
// json.dumps(separators=(",", ":"), ensure_ascii=False): raw UTF-8, only '"', '\\' and controls escaped.
package com.slp.navlink

class JsonObjectWriter {
    private val sb = StringBuilder("{")
    private var first = true

    private fun key(k: String) {
        if (!first) sb.append(',')
        first = false
        quote(sb, k)
        sb.append(':')
    }

    fun str(k: String, v: String) = apply { key(k); quote(sb, v) }
    fun int(k: String, v: Long) = apply { key(k); sb.append(v) }
    fun int(k: String, v: Int) = int(k, v.toLong())

    fun build(): String = sb.toString() + "}"
    fun bytes(): ByteArray = build().toByteArray(Charsets.UTF_8)

    companion object {
        fun quote(sb: StringBuilder, s: String) {
            sb.append('"')
            for (c in s) {
                when {
                    c == '"' -> sb.append("\\\"")
                    c == '\\' -> sb.append("\\\\")
                    c == '\n' -> sb.append("\\n")
                    c == '\r' -> sb.append("\\r")
                    c == '\t' -> sb.append("\\t")
                    c == '\b' -> sb.append("\\b")
                    c == '\u000C' -> sb.append("\\f")
                    c < ' ' -> sb.append("\\u%04x".format(c.code))
                    else -> sb.append(c)
                }
            }
            sb.append('"')
        }
    }
}

object Messages {
    fun hello(v: Int, sid: String, pollMs: Int, server: String): ByteArray =
        JsonObjectWriter().str("t", "hello").int("v", v).str("sid", sid).int("poll", pollMs).str("srv", server).bytes()

    fun err(code: String, msg: String? = null, min: Int? = null, max: Int? = null, retry: Int? = null): ByteArray {
        val w = JsonObjectWriter().str("t", "err").str("code", code)
        if (min != null) w.int("min", min)
        if (max != null) w.int("max", max)
        if (msg != null) w.str("msg", msg)
        if (retry != null) w.int("retry", retry)
        return w.bytes()
    }

    /** A state reply for one navigation sample. Field order follows the Python simulator. */
    fun state(v: Int, sid: String, seq: Int, ageMs: Int, s: NavSample, dayNight: Int): ByteArray {
        val w = JsonObjectWriter().str("t", "state").int("v", v).str("sid", sid).int("seq", seq).int("age", ageMs)
        w.int("st", s.status)
        if (s.status == RouteStatus.GUIDING || s.status == RouteStatus.ARRIVED) {
            w.int("man", s.maneuver).int("dist", s.distM)
            if (s.road.isNotEmpty()) w.str("road", s.road)
            if (s.curRoad.isNotEmpty()) w.str("cur", s.curRoad)
            w.int("rd", s.remDistM).int("rt", s.remTimeS).int("eta", s.etaMin)
        } else if (s.road.isNotEmpty()) {
            w.str("road", s.road)
        }
        if (s.speedKmh >= 0) w.int("spd", s.speedKmh)
        if (s.limitKmh >= 0) w.int("lim", s.limitKmh)
        if (dayNight != DayNight.AUTO) w.int("dn", dayNight)
        return w.bytes()
    }
}
