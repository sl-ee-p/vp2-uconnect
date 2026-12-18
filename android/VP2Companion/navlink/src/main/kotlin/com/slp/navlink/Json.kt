// Strict JSON reader for NavLink v1 (port of navlink/core/Json.cs; same rules, same error codes):
// duplicate keys, leading zeros, NaN, trailing data and excessive nesting are rejected.
package com.slp.navlink

enum class JsonKind { OBJECT, ARRAY, STRING, INTEGER, NON_INTEGER, TRUE, FALSE, NULL }

class JsonValue(val kind: JsonKind) {
    var str: String? = null
    var int: Long = 0
    var intOverflow = false
    var members: LinkedHashMap<String, JsonValue>? = null
    var items: MutableList<JsonValue>? = null

    operator fun get(key: String): JsonValue? = members?.get(key)
}

class JsonException(val error: ValidationError, message: String) : Exception(message)

class JsonReader private constructor(private val s: String, private val maxDepth: Int, private val maxMembers: Int) {
    private var pos = 0

    companion object {
        fun parse(text: String, maxDepth: Int, maxMembers: Int): JsonValue {
            val r = JsonReader(text, maxDepth, maxMembers)
            r.skipWs()
            val v = r.readValue(1)
            r.skipWs()
            if (r.pos != r.s.length) throw r.fail("trailing data")
            return v
        }
    }

    private fun fail(what: String) = JsonException(ValidationError.BadJson, "$what at offset $pos")

    private fun skipWs() {
        while (pos < s.length) {
            val c = s[pos]
            if (c == ' ' || c == '\t' || c == '\r' || c == '\n') pos++ else break
        }
    }

    private fun readValue(depth: Int): JsonValue {
        if (pos >= s.length) throw fail("unexpected end")
        val c = s[pos]
        // Depth counts containers only; the top-level object is depth 1.
        if ((c == '{' || c == '[') && depth > maxDepth) throw JsonException(ValidationError.TooDeep, "nesting deeper than $maxDepth")
        return when {
            c == '{' -> readObject(depth)
            c == '[' -> readArray(depth)
            c == '"' -> JsonValue(JsonKind.STRING).also { it.str = readString() }
            c == '-' || c in '0'..'9' -> readNumber()
            literal("true") -> JsonValue(JsonKind.TRUE)
            literal("false") -> JsonValue(JsonKind.FALSE)
            literal("null") -> JsonValue(JsonKind.NULL)
            else -> throw fail("unexpected character")
        }
    }

    private fun literal(word: String): Boolean {
        if (s.startsWith(word, pos)) { pos += word.length; return true }
        return false
    }

    private fun readObject(depth: Int): JsonValue {
        val v = JsonValue(JsonKind.OBJECT)
        val m = LinkedHashMap<String, JsonValue>()
        v.members = m
        pos++ // {
        skipWs()
        if (pos < s.length && s[pos] == '}') { pos++; return v }
        while (true) {
            skipWs()
            if (pos >= s.length || s[pos] != '"') throw fail("expected key")
            val key = readString()
            skipWs()
            if (pos >= s.length || s[pos] != ':') throw fail("expected ':'")
            pos++
            skipWs()
            val item = readValue(depth + 1)
            if (m.containsKey(key)) throw JsonException(ValidationError.DuplicateKey, "duplicate key '$key'")
            if (m.size >= maxMembers) throw JsonException(ValidationError.TooManyMembers, "more than $maxMembers members")
            m[key] = item
            skipWs()
            if (pos >= s.length) throw fail("unexpected end")
            when (s[pos]) {
                ',' -> pos++
                '}' -> { pos++; return v }
                else -> throw fail("expected ',' or '}'")
            }
        }
    }

    private fun readArray(depth: Int): JsonValue {
        val v = JsonValue(JsonKind.ARRAY)
        val items = ArrayList<JsonValue>()
        v.items = items
        pos++ // [
        skipWs()
        if (pos < s.length && s[pos] == ']') { pos++; return v }
        while (true) {
            skipWs()
            if (items.size >= maxMembers) throw JsonException(ValidationError.TooManyMembers, "more than $maxMembers items")
            items.add(readValue(depth + 1))
            skipWs()
            if (pos >= s.length) throw fail("unexpected end")
            when (s[pos]) {
                ',' -> pos++
                ']' -> { pos++; return v }
                else -> throw fail("expected ',' or ']'")
            }
        }
    }

    private fun readString(): String {
        pos++ // opening quote
        val sb = StringBuilder()
        while (true) {
            if (pos >= s.length) throw fail("unterminated string")
            val c = s[pos++]
            if (c == '"') break
            if (c < ' ') throw fail("raw control character in string")
            if (c != '\\') { sb.append(c); continue }
            if (pos >= s.length) throw fail("unterminated escape")
            when (s[pos++]) {
                '"' -> sb.append('"')
                '\\' -> sb.append('\\')
                '/' -> sb.append('/')
                'b' -> sb.append('\b')
                'f' -> sb.append('\u000C')
                'n' -> sb.append('\n')
                'r' -> sb.append('\r')
                't' -> sb.append('\t')
                'u' -> sb.append(readHex4())
                else -> throw fail("bad escape")
            }
        }
        // Lone surrogates from \u escapes are well-formed JSON; they are rejected later as BadString.
        return sb.toString()
    }

    private fun readHex4(): Char {
        if (pos + 4 > s.length) throw fail("short \\u escape")
        var v = 0
        repeat(4) {
            val h = s[pos++]
            val d = when (h) {
                in '0'..'9' -> h - '0'
                in 'a'..'f' -> h - 'a' + 10
                in 'A'..'F' -> h - 'A' + 10
                else -> throw fail("bad hex digit")
            }
            v = v * 16 + d
        }
        return v.toChar()
    }

    private fun readNumber(): JsonValue {
        val start = pos
        var neg = false
        if (s[pos] == '-') { neg = true; pos++ }
        if (pos >= s.length) throw fail("bad number")
        if (s[pos] == '0') {
            pos++
            if (pos < s.length && s[pos] in '0'..'9') throw fail("leading zero")
        } else if (s[pos] in '1'..'9') {
            while (pos < s.length && s[pos] in '0'..'9') pos++
        } else throw fail("bad number")
        val intEnd = pos
        var fractional = false
        if (pos < s.length && s[pos] == '.') {
            pos++; fractional = true
            val d0 = pos
            while (pos < s.length && s[pos] in '0'..'9') pos++
            if (pos == d0) throw fail("bad fraction")
        }
        if (pos < s.length && (s[pos] == 'e' || s[pos] == 'E')) {
            pos++; fractional = true
            if (pos < s.length && (s[pos] == '+' || s[pos] == '-')) pos++
            val d0 = pos
            while (pos < s.length && s[pos] in '0'..'9') pos++
            if (pos == d0) throw fail("bad exponent")
        }
        if (fractional) return JsonValue(JsonKind.NON_INTEGER).also { it.str = s.substring(start, pos) }
        val v = JsonValue(JsonKind.INTEGER)
        var acc = 0L
        for (i in (if (neg) start + 1 else start) until intEnd) {
            val d = s[i] - '0'
            if (acc > (Long.MAX_VALUE - d) / 10) { v.intOverflow = true; break }
            acc = acc * 10 + d
        }
        v.int = if (neg) -acc else acc
        return v
    }
}
