// NavLink v1 message model and validation (docs/20; port of navlink/core/Messages.cs).
// The phone runs this validator on every body it produces (self-check), and the reference
// unit client uses it on every reply, exactly like the C# core.
package com.slp.navlink

/** Validation outcome codes; names match docs/20 section 9 and examples/invalid/expected.tsv. */
enum class ValidationError {
    None, Empty, TooLarge, BadUtf8, BadJson, NotObject, DuplicateKey, TooDeep, TooManyMembers,
    MissingField, WrongType, OutOfRange, BadString, BadSid, UnknownType
}

enum class MessageType { Hello, State, Error }

object RouteStatus {
    const val NONE = 0
    const val GUIDING = 1
    const val RECALCULATING = 2
    const val ARRIVED = 3
    const val NO_POSITION = 4
    const val MAX = 4
}

object DayNight {
    const val AUTO = 0
    const val DAY = 1
    const val NIGHT = 2
}

object ErrorCodes {
    const val VERSION = "VERSION"
    const val SESSION = "SESSION"
    const val BAD_REQUEST = "BADREQ"
    const val BUSY = "BUSY"
    const val INTERNAL = "INTERNAL"
    fun isKnown(c: String) = c == VERSION || c == SESSION || c == BAD_REQUEST || c == BUSY || c == INTERNAL
}

/** Protocol constants and limits (docs/20 section 8, 12). */
object Limits {
    const val MAX_BODY_BYTES = 1024
    const val MAX_DEPTH = 4
    const val MAX_MEMBERS = 32
    const val MAX_ROAD_CHARS = 64
    const val MAX_SRV_CHARS = 32
    const val MAX_MSG_CHARS = 128
    const val MIN_VERSION = 1L
    const val MAX_VERSION = 255L
    const val MAX_SEQ = 2147483647L
    const val MAX_AGE_MS = 3600000L
    const val MAX_MANEUVER = 255L
    const val MAX_DIST_M = 1000000L
    const val MAX_REM_DIST_M = 5000000L
    const val MAX_REM_TIME_S = 360000L
    const val MAX_ETA_MIN = 14399L
    const val MAX_SPEED_KMH = 300L
    const val MIN_POLL_MS = 250L
    const val MAX_POLL_MS = 10000L
    const val DEFAULT_POLL_MS = 1000L
    const val MAX_RETRY_MS = 60000L
}

data class HelloMessage(val version: Int, val sid: String, val pollMs: Int = Limits.DEFAULT_POLL_MS.toInt(), val server: String = "")

data class StateMessage(
    val version: Int,
    val sid: String,
    val seq: Int,
    val ageMs: Int,
    val status: Int,
    val hasGuidance: Boolean = false,
    val maneuver: Int = 0,
    val distM: Int = 0,
    val road: String = "",
    val curRoad: String = "",
    val remDistM: Int = 0,
    val remTimeS: Int = 0,
    val etaMin: Int = 0,
    val speedKmh: Int = -1,   // -1 = absent
    val limitKmh: Int = -1,   // -1 = absent; 0 = no limit
    val dayNight: Int = DayNight.AUTO,
) {
    /** True when two messages carry the same payload (seq/age excluded). */
    fun samePayload(o: StateMessage?) = o != null && status == o.status && hasGuidance == o.hasGuidance &&
        maneuver == o.maneuver && distM == o.distM && road == o.road && curRoad == o.curRoad &&
        remDistM == o.remDistM && remTimeS == o.remTimeS && etaMin == o.etaMin && speedKmh == o.speedKmh &&
        limitKmh == o.limitKmh && dayNight == o.dayNight
}

data class ErrorMessage(val code: String, val text: String = "", val minVersion: Int = -1, val maxVersion: Int = -1, val retryMs: Int = -1)

class ParseResult private constructor(
    val error: ValidationError,
    val detail: String,
    val type: MessageType? = null,
    val hello: HelloMessage? = null,
    val state: StateMessage? = null,
    val err: ErrorMessage? = null,
) {
    val ok get() = error == ValidationError.None

    companion object {
        fun fail(e: ValidationError, detail: String) = ParseResult(e, detail)
        fun of(h: HelloMessage) = ParseResult(ValidationError.None, "", MessageType.Hello, hello = h)
        fun of(s: StateMessage) = ParseResult(ValidationError.None, "", MessageType.State, state = s)
        fun of(e: ErrorMessage) = ParseResult(ValidationError.None, "", MessageType.Error, err = e)
    }
}

private class FieldException(val error: ValidationError, message: String) : Exception(message)

/** Parses and validates one NavLink message body (docs/20 section 9, checks in the documented order). */
object Protocol {
    fun parse(body: ByteArray?): ParseResult {
        if (body == null || body.isEmpty()) return ParseResult.fail(ValidationError.Empty, "empty body")
        if (body.size > Limits.MAX_BODY_BYTES) return ParseResult.fail(ValidationError.TooLarge, "${body.size} bytes > ${Limits.MAX_BODY_BYTES}")
        val skip = if (body.size >= 3 && body[0] == 0xEF.toByte() && body[1] == 0xBB.toByte() && body[2] == 0xBF.toByte()) 3 else 0
        val text = Utf8.decodeStrict(body, skip) ?: return ParseResult.fail(ValidationError.BadUtf8, "invalid UTF-8")
        return parseText(text)
    }

    fun parseText(text: String): ParseResult {
        val root = try {
            JsonReader.parse(text, Limits.MAX_DEPTH, Limits.MAX_MEMBERS)
        } catch (e: JsonException) {
            return ParseResult.fail(e.error, e.message ?: "")
        }
        if (root.kind != JsonKind.OBJECT) return ParseResult.fail(ValidationError.NotObject, "top level is not an object")
        return try {
            when (val t = reqString(root, "t", 16)) {
                "hello" -> ParseResult.of(readHello(root))
                "state" -> ParseResult.of(readState(root))
                "err" -> ParseResult.of(readErr(root))
                else -> ParseResult.fail(ValidationError.UnknownType, "unknown type '$t'")
            }
        } catch (e: FieldException) {
            ParseResult.fail(e.error, e.message ?: "")
        }
    }

    private fun readHello(o: JsonValue) = HelloMessage(
        version = reqInt(o, "v", Limits.MIN_VERSION, Limits.MAX_VERSION).toInt(),
        sid = reqSid(o),
        pollMs = optInt(o, "poll", Limits.MIN_POLL_MS, Limits.MAX_POLL_MS, Limits.DEFAULT_POLL_MS).toInt(),
        server = optString(o, "srv", Limits.MAX_SRV_CHARS, ""),
    )

    private fun readState(o: JsonValue): StateMessage {
        val version = reqInt(o, "v", Limits.MIN_VERSION, Limits.MAX_VERSION).toInt()
        val sid = reqSid(o)
        val seq = reqInt(o, "seq", 1, Limits.MAX_SEQ).toInt()
        val age = reqInt(o, "age", 0, Limits.MAX_AGE_MS).toInt()
        val status = reqInt(o, "st", 0, RouteStatus.MAX.toLong()).toInt()
        val guiding = status == RouteStatus.GUIDING
        // Guidance set: required when guiding, optional (all-or-nothing not enforced) otherwise.
        var man = 0
        if (guiding || o["man"] != null) {
            man = (if (guiding) reqInt(o, "man", 0, Limits.MAX_MANEUVER) else optInt(o, "man", 0, Limits.MAX_MANEUVER, 0)).toInt()
        }
        val dist = guideInt(o, "dist", Limits.MAX_DIST_M, guiding).toInt()
        val rd = guideInt(o, "rd", Limits.MAX_REM_DIST_M, guiding).toInt()
        val rt = guideInt(o, "rt", Limits.MAX_REM_TIME_S, guiding).toInt()
        val eta = guideInt(o, "eta", Limits.MAX_ETA_MIN, guiding).toInt()
        val hasGuidance = guiding || (o["man"] != null && o["dist"] != null && o["rd"] != null && o["rt"] != null && o["eta"] != null)
        return StateMessage(
            version, sid, seq, age, status, hasGuidance, man, dist,
            road = optString(o, "road", Limits.MAX_ROAD_CHARS, ""),
            curRoad = optString(o, "cur", Limits.MAX_ROAD_CHARS, ""),
            remDistM = rd, remTimeS = rt, etaMin = eta,
            speedKmh = optInt(o, "spd", 0, Limits.MAX_SPEED_KMH, -1).toInt(),
            limitKmh = optInt(o, "lim", 0, Limits.MAX_SPEED_KMH, -1).toInt(),
            dayNight = optInt(o, "dn", 0, 2, DayNight.AUTO.toLong()).toInt(),
        )
    }

    private fun readErr(o: JsonValue): ErrorMessage {
        val code = reqString(o, "code", 16)
        if (!ErrorCodes.isKnown(code)) throw FieldException(ValidationError.OutOfRange, "unknown error code '$code'")
        return ErrorMessage(
            code,
            optString(o, "msg", Limits.MAX_MSG_CHARS, ""),
            optInt(o, "min", Limits.MIN_VERSION, Limits.MAX_VERSION, -1).toInt(),
            optInt(o, "max", Limits.MIN_VERSION, Limits.MAX_VERSION, -1).toInt(),
            optInt(o, "retry", 0, Limits.MAX_RETRY_MS, -1).toInt(),
        )
    }

    private fun guideInt(o: JsonValue, k: String, max: Long, required: Boolean) =
        if (required) reqInt(o, k, 0, max) else optInt(o, k, 0, max, 0)

    private fun reqInt(o: JsonValue, k: String, min: Long, max: Long): Long {
        val v = o[k] ?: throw FieldException(ValidationError.MissingField, "missing '$k'")
        return checkInt(v, k, min, max)
    }

    private fun optInt(o: JsonValue, k: String, min: Long, max: Long, dflt: Long): Long {
        val v = o[k] ?: return dflt
        return checkInt(v, k, min, max)
    }

    private fun checkInt(v: JsonValue, k: String, min: Long, max: Long): Long {
        if (v.kind != JsonKind.INTEGER) throw FieldException(ValidationError.WrongType, "'$k' must be an integer")
        if (v.intOverflow || v.int < min || v.int > max) throw FieldException(ValidationError.OutOfRange, "'$k' outside $min..$max")
        return v.int
    }

    private fun reqString(o: JsonValue, k: String, maxChars: Int): String {
        val v = o[k] ?: throw FieldException(ValidationError.MissingField, "missing '$k'")
        return checkString(v, k, maxChars)
    }

    private fun optString(o: JsonValue, k: String, maxChars: Int, dflt: String): String {
        val v = o[k] ?: return dflt
        return checkString(v, k, maxChars)
    }

    private fun checkString(v: JsonValue, k: String, maxChars: Int): String {
        if (v.kind != JsonKind.STRING) throw FieldException(ValidationError.WrongType, "'$k' must be a string")
        val s = v.str!!
        val cps = countCodePoints(s)
        if (cps < 0) throw FieldException(ValidationError.BadString, "'$k' contains a control character or lone surrogate")
        if (cps > maxChars) throw FieldException(ValidationError.BadString, "'$k' longer than $maxChars characters")
        return s
    }

    private fun reqSid(o: JsonValue): String {
        val sid = reqString(o, "sid", 16)
        if (!isValidSid(sid)) throw FieldException(ValidationError.BadSid, "sid must be 8 lowercase hex digits")
        return sid
    }

    fun isValidSid(sid: String?) = sid != null && sid.length == 8 && sid.all { it in '0'..'9' || it in 'a'..'f' }

    /** Code points in s, or -1 for C0/C1 controls, DEL or unpaired surrogates. */
    fun countCodePoints(s: String): Int {
        var n = 0
        var i = 0
        while (i < s.length) {
            val c = s[i]
            if (c < ' ' || c in '\u007F'..'\u009F') return -1
            if (c.isHighSurrogate()) {
                if (i + 1 >= s.length || !s[i + 1].isLowSurrogate()) return -1
                i++
            } else if (c.isLowSurrogate()) return -1
            n++
            i++
        }
        return n
    }
}

internal object Utf8 {
    /** Strict UTF-8 decode (malformed input, overlongs and encoded surrogates rejected), or null. */
    fun decodeStrict(b: ByteArray, offset: Int): String? {
        val dec = Charsets.UTF_8.newDecoder()
            .onMalformedInput(java.nio.charset.CodingErrorAction.REPORT)
            .onUnmappableCharacter(java.nio.charset.CodingErrorAction.REPORT)
        return try {
            dec.decode(java.nio.ByteBuffer.wrap(b, offset, b.size - offset)).toString()
        } catch (e: java.nio.charset.CharacterCodingException) {
            null
        }
    }
}
