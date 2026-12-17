// NavLink portable core: minimal strict JSON reader (RFC 8259 subset checks).
// Written for a conservative C# 2.0 / .NET CF 3.5 subset: no LINQ, no var,
// no lambdas, no auto-properties. No Continental dependency.
using System;
using System.Collections.Generic;
using System.Text;

namespace NavLink.Core
{
    public enum JsonKind { Object, Array, String, Integer, NonInteger, True, False, Null }

    public sealed class JsonValue
    {
        public JsonKind Kind;
        public string Str;            // String
        public long Int;              // Integer (valid only when !IntOverflow)
        public bool IntOverflow;      // Integer literal outside the long range
        public List<string> Keys;     // Object, in document order
        public Dictionary<string, JsonValue> Members; // Object
        public List<JsonValue> Items; // Array

        public JsonValue Get(string key)
        {
            JsonValue v;
            if (Members != null && Members.TryGetValue(key, out v)) return v;
            return null;
        }
    }

    public sealed class JsonException : Exception
    {
        public readonly ValidationError Error;
        public JsonException(ValidationError error, string message) : base(message) { Error = error; }
    }

    /// <summary>Strict JSON parser. Rejects duplicate keys, leading zeros, NaN,
    /// trailing data, lone surrogates in escapes and excessive nesting.</summary>
    public sealed class JsonReader
    {
        readonly string s;
        int pos;
        readonly int maxDepth;
        readonly int maxMembers;

        JsonReader(string text, int maxDepth, int maxMembers)
        {
            s = text; this.maxDepth = maxDepth; this.maxMembers = maxMembers;
        }

        public static JsonValue Parse(string text, int maxDepth, int maxMembers)
        {
            JsonReader r = new JsonReader(text, maxDepth, maxMembers);
            r.SkipWs();
            JsonValue v = r.ReadValue(1);
            r.SkipWs();
            if (r.pos != r.s.Length) throw r.Fail("trailing data");
            return v;
        }

        JsonException Fail(string what)
        {
            return new JsonException(ValidationError.BadJson, what + " at offset " + pos);
        }

        void SkipWs()
        {
            while (pos < s.Length)
            {
                char c = s[pos];
                if (c == ' ' || c == '\t' || c == '\r' || c == '\n') pos++; else break;
            }
        }

        JsonValue ReadValue(int depth)
        {
            if (pos >= s.Length) throw Fail("unexpected end");
            char c = s[pos];
            // Depth counts containers only; the top-level object is depth 1.
            if ((c == '{' || c == '[') && depth > maxDepth)
                throw new JsonException(ValidationError.TooDeep, "nesting deeper than " + maxDepth);
            if (c == '{') return ReadObject(depth);
            if (c == '[') return ReadArray(depth);
            if (c == '"') { JsonValue v = new JsonValue(); v.Kind = JsonKind.String; v.Str = ReadString(); return v; }
            if (c == '-' || (c >= '0' && c <= '9')) return ReadNumber();
            if (Literal("true")) return Simple(JsonKind.True);
            if (Literal("false")) return Simple(JsonKind.False);
            if (Literal("null")) return Simple(JsonKind.Null);
            throw Fail("unexpected character");
        }

        static JsonValue Simple(JsonKind k) { JsonValue v = new JsonValue(); v.Kind = k; return v; }

        bool Literal(string word)
        {
            if (pos + word.Length <= s.Length && string.CompareOrdinal(s, pos, word, 0, word.Length) == 0)
            {
                pos += word.Length; return true;
            }
            return false;
        }

        JsonValue ReadObject(int depth)
        {
            JsonValue v = new JsonValue();
            v.Kind = JsonKind.Object;
            v.Keys = new List<string>();
            v.Members = new Dictionary<string, JsonValue>(StringComparer.Ordinal);
            pos++; // {
            SkipWs();
            if (pos < s.Length && s[pos] == '}') { pos++; return v; }
            while (true)
            {
                SkipWs();
                if (pos >= s.Length || s[pos] != '"') throw Fail("expected key");
                string key = ReadString();
                SkipWs();
                if (pos >= s.Length || s[pos] != ':') throw Fail("expected ':'");
                pos++;
                SkipWs();
                JsonValue item = ReadValue(depth + 1);
                if (v.Members.ContainsKey(key)) throw new JsonException(ValidationError.DuplicateKey, "duplicate key '" + key + "'");
                if (v.Keys.Count >= maxMembers) throw new JsonException(ValidationError.TooManyMembers, "more than " + maxMembers + " members");
                v.Keys.Add(key);
                v.Members[key] = item;
                SkipWs();
                if (pos >= s.Length) throw Fail("unexpected end");
                if (s[pos] == ',') { pos++; continue; }
                if (s[pos] == '}') { pos++; return v; }
                throw Fail("expected ',' or '}'");
            }
        }

        JsonValue ReadArray(int depth)
        {
            JsonValue v = new JsonValue();
            v.Kind = JsonKind.Array;
            v.Items = new List<JsonValue>();
            pos++; // [
            SkipWs();
            if (pos < s.Length && s[pos] == ']') { pos++; return v; }
            while (true)
            {
                SkipWs();
                if (v.Items.Count >= maxMembers) throw new JsonException(ValidationError.TooManyMembers, "more than " + maxMembers + " items");
                v.Items.Add(ReadValue(depth + 1));
                SkipWs();
                if (pos >= s.Length) throw Fail("unexpected end");
                if (s[pos] == ',') { pos++; continue; }
                if (s[pos] == ']') { pos++; return v; }
                throw Fail("expected ',' or ']'");
            }
        }

        string ReadString()
        {
            pos++; // opening quote
            StringBuilder sb = new StringBuilder();
            while (true)
            {
                if (pos >= s.Length) throw Fail("unterminated string");
                char c = s[pos++];
                if (c == '"') break;
                if (c < 0x20) throw Fail("raw control character in string");
                if (c != '\\') { sb.Append(c); continue; }
                if (pos >= s.Length) throw Fail("unterminated escape");
                char e = s[pos++];
                switch (e)
                {
                    case '"': sb.Append('"'); break;
                    case '\\': sb.Append('\\'); break;
                    case '/': sb.Append('/'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u': sb.Append(ReadHex4()); break;
                    default: throw Fail("bad escape");
                }
            }
            // Surrogate pairs from \u escapes are validated later (BadString),
            // because a lone surrogate is well-formed JSON but not valid text.
            return sb.ToString();
        }

        char ReadHex4()
        {
            if (pos + 4 > s.Length) throw Fail("short \\u escape");
            int v = 0;
            for (int i = 0; i < 4; i++)
            {
                char h = s[pos++];
                int d;
                if (h >= '0' && h <= '9') d = h - '0';
                else if (h >= 'a' && h <= 'f') d = h - 'a' + 10;
                else if (h >= 'A' && h <= 'F') d = h - 'A' + 10;
                else throw Fail("bad hex digit");
                v = v * 16 + d;
            }
            return (char)v;
        }

        JsonValue ReadNumber()
        {
            int start = pos;
            bool neg = false;
            if (s[pos] == '-') { neg = true; pos++; }
            if (pos >= s.Length) throw Fail("bad number");
            if (s[pos] == '0')
            {
                pos++;
                if (pos < s.Length && s[pos] >= '0' && s[pos] <= '9') throw Fail("leading zero");
            }
            else if (s[pos] >= '1' && s[pos] <= '9')
            {
                while (pos < s.Length && s[pos] >= '0' && s[pos] <= '9') pos++;
            }
            else throw Fail("bad number");
            int intEnd = pos;
            bool fractional = false;
            if (pos < s.Length && s[pos] == '.')
            {
                pos++; fractional = true;
                int d0 = pos;
                while (pos < s.Length && s[pos] >= '0' && s[pos] <= '9') pos++;
                if (pos == d0) throw Fail("bad fraction");
            }
            if (pos < s.Length && (s[pos] == 'e' || s[pos] == 'E'))
            {
                pos++; fractional = true;
                if (pos < s.Length && (s[pos] == '+' || s[pos] == '-')) pos++;
                int d0 = pos;
                while (pos < s.Length && s[pos] >= '0' && s[pos] <= '9') pos++;
                if (pos == d0) throw Fail("bad exponent");
            }
            JsonValue v = new JsonValue();
            if (fractional) { v.Kind = JsonKind.NonInteger; v.Str = s.Substring(start, pos - start); return v; }
            v.Kind = JsonKind.Integer;
            // Manual accumulation (no reliance on TryParse availability on CF).
            long acc = 0;
            int digitsStart = neg ? start + 1 : start;
            for (int i = digitsStart; i < intEnd; i++)
            {
                int d = s[i] - '0';
                if (acc > (long.MaxValue - d) / 10) { v.IntOverflow = true; break; }
                acc = acc * 10 + d;
            }
            v.Int = neg ? -acc : acc;
            return v;
        }
    }
}
