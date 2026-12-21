// NavLink v1 message model and validation (docs/archive/20-navlink-v1-spec.md).
using System;
using System.Text;

namespace NavLink.Core
{
    /// <summary>Validation outcome codes; names match docs/20 section 9.</summary>
    public enum ValidationError
    {
        None = 0,
        Empty, TooLarge, BadUtf8, BadJson, NotObject, DuplicateKey, TooDeep, TooManyMembers,
        MissingField, WrongType, OutOfRange, BadString, BadSid, UnknownType
    }

    public enum MessageType { Hello, State, Error }

    public static class RouteStatus
    {
        public const int None = 0, Guiding = 1, Recalculating = 2, Arrived = 3, NoPosition = 4;
        public const int Max = 4;
    }

    public static class DayNight
    {
        public const int Auto = 0, Day = 1, Night = 2;
    }

    /// <summary>Error codes carried in "err" messages.</summary>
    public static class ErrorCodes
    {
        public const string Version = "VERSION", Session = "SESSION", BadRequest = "BADREQ",
            Busy = "BUSY", Internal = "INTERNAL";
        public static bool IsKnown(string c)
        {
            return c == Version || c == Session || c == BadRequest || c == Busy || c == Internal;
        }
    }

    /// <summary>Protocol constants and limits (docs/20 section 8).</summary>
    public static class Limits
    {
        public const int MaxBodyBytes = 1024;
        public const int MaxDepth = 4;
        public const int MaxMembers = 32;
        public const int MaxRoadChars = 64;   // Unicode code points
        public const int MaxSrvChars = 32;
        public const int MaxMsgChars = 128;
        public const int MinVersion = 1, MaxVersion = 255;
        public const long MaxSeq = 2147483647;
        public const long MaxAgeMs = 3600000;
        public const long MaxManeuver = 255;
        public const long MaxDistM = 1000000;
        public const long MaxRemDistM = 5000000;
        public const long MaxRemTimeS = 360000;
        public const long MaxEtaMin = 14399;
        public const long MaxSpeedKmh = 300;
        public const long MinPollMs = 250, MaxPollMs = 10000, DefaultPollMs = 1000;
        public const long MaxRetryMs = 60000;
    }

    public sealed class HelloMessage
    {
        public int Version;
        public string Sid;
        public int PollMs = (int)Limits.DefaultPollMs;
        public string Server = "";
    }

    public sealed class StateMessage
    {
        public int Version;
        public string Sid;
        public int Seq;
        public int AgeMs;
        public int Status;
        // Guidance fields; HasGuidance tells whether the st=1 set is present.
        public bool HasGuidance;
        public int Maneuver;
        public int DistM;
        public string Road = "";      // road after the next manoeuvre ("onto")
        public string CurRoad = "";   // road currently driven (optional)
        public int RemDistM;
        public int RemTimeS;
        public int EtaMin;
        // Optional
        public int SpeedKmh = -1;     // -1 = absent
        public int LimitKmh = -1;     // -1 = absent; 0 = no limit
        public int DayNight = Core.DayNight.Auto;

        /// <summary>True when two messages carry the same payload (seq/age excluded).</summary>
        public bool SamePayload(StateMessage o)
        {
            return o != null && Status == o.Status && HasGuidance == o.HasGuidance && Maneuver == o.Maneuver
                && DistM == o.DistM && Road == o.Road && CurRoad == o.CurRoad && RemDistM == o.RemDistM && RemTimeS == o.RemTimeS
                && EtaMin == o.EtaMin && SpeedKmh == o.SpeedKmh && LimitKmh == o.LimitKmh && DayNight == o.DayNight;
        }
    }

    public sealed class ErrorMessage
    {
        public string Code;
        public string Text = "";
        public int MinVersion = -1, MaxVersion = -1; // VERSION only
        public int RetryMs = -1;                     // BUSY only (optional)
    }

    public sealed class ParseResult
    {
        public ValidationError Error;
        public string Detail = "";
        public MessageType Type;
        public HelloMessage Hello;
        public StateMessage State;
        public ErrorMessage Err;
        public bool Ok { get { return Error == ValidationError.None; } }

        internal static ParseResult Fail(ValidationError e, string detail)
        {
            ParseResult r = new ParseResult(); r.Error = e; r.Detail = detail; return r;
        }
    }

    sealed class FieldException : Exception
    {
        public readonly ValidationError Error;
        public FieldException(ValidationError e, string m) : base(m) { Error = e; }
    }

    /// <summary>Parses and validates one NavLink message body.</summary>
    public static class Protocol
    {
        static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);

        public static ParseResult Parse(byte[] body)
        {
            if (body == null || body.Length == 0) return ParseResult.Fail(ValidationError.Empty, "empty body");
            if (body.Length > Limits.MaxBodyBytes)
                return ParseResult.Fail(ValidationError.TooLarge, body.Length + " bytes > " + Limits.MaxBodyBytes);
            string text;
            try
            {
                int skip = (body.Length >= 3 && body[0] == 0xEF && body[1] == 0xBB && body[2] == 0xBF) ? 3 : 0;
                text = StrictUtf8.GetString(body, skip, body.Length - skip);
            }
            catch (ArgumentException) { return ParseResult.Fail(ValidationError.BadUtf8, "invalid UTF-8"); }
            return ParseText(text);
        }

        public static ParseResult ParseText(string text)
        {
            JsonValue root;
            try { root = JsonReader.Parse(text, Limits.MaxDepth, Limits.MaxMembers); }
            catch (JsonException e) { return ParseResult.Fail(e.Error, e.Message); }
            if (root.Kind != JsonKind.Object) return ParseResult.Fail(ValidationError.NotObject, "top level is not an object");
            try
            {
                string t = ReqString(root, "t", 16);
                ParseResult r = new ParseResult();
                if (t == "hello") { r.Type = MessageType.Hello; r.Hello = ReadHello(root); }
                else if (t == "state") { r.Type = MessageType.State; r.State = ReadState(root); }
                else if (t == "err") { r.Type = MessageType.Error; r.Err = ReadErr(root); }
                else return ParseResult.Fail(ValidationError.UnknownType, "unknown type '" + t + "'");
                return r;
            }
            catch (FieldException e) { return ParseResult.Fail(e.Error, e.Message); }
        }

        static HelloMessage ReadHello(JsonValue o)
        {
            HelloMessage h = new HelloMessage();
            h.Version = (int)ReqInt(o, "v", Limits.MinVersion, Limits.MaxVersion);
            h.Sid = ReqSid(o);
            h.PollMs = (int)OptInt(o, "poll", Limits.MinPollMs, Limits.MaxPollMs, Limits.DefaultPollMs);
            h.Server = OptString(o, "srv", Limits.MaxSrvChars, "");
            return h;
        }

        static StateMessage ReadState(JsonValue o)
        {
            StateMessage m = new StateMessage();
            m.Version = (int)ReqInt(o, "v", Limits.MinVersion, Limits.MaxVersion);
            m.Sid = ReqSid(o);
            m.Seq = (int)ReqInt(o, "seq", 1, Limits.MaxSeq);
            m.AgeMs = (int)ReqInt(o, "age", 0, Limits.MaxAgeMs);
            m.Status = (int)ReqInt(o, "st", 0, RouteStatus.Max);
            bool guiding = m.Status == RouteStatus.Guiding;
            // Guidance set: required when guiding, optional (all-or-nothing not enforced) otherwise.
            if (guiding || o.Get("man") != null)
            {
                m.Maneuver = (int)(guiding ? ReqInt(o, "man", 0, Limits.MaxManeuver) : OptInt(o, "man", 0, Limits.MaxManeuver, 0));
            }
            m.DistM = (int)GuideInt(o, "dist", Limits.MaxDistM, guiding);
            m.RemDistM = (int)GuideInt(o, "rd", Limits.MaxRemDistM, guiding);
            m.RemTimeS = (int)GuideInt(o, "rt", Limits.MaxRemTimeS, guiding);
            m.EtaMin = (int)GuideInt(o, "eta", Limits.MaxEtaMin, guiding);
            m.HasGuidance = guiding || (o.Get("man") != null && o.Get("dist") != null && o.Get("rd") != null
                                        && o.Get("rt") != null && o.Get("eta") != null);
            m.Road = OptString(o, "road", Limits.MaxRoadChars, "");
            m.CurRoad = OptString(o, "cur", Limits.MaxRoadChars, "");
            m.SpeedKmh = (int)OptInt(o, "spd", 0, Limits.MaxSpeedKmh, -1);
            m.LimitKmh = (int)OptInt(o, "lim", 0, Limits.MaxSpeedKmh, -1);
            m.DayNight = (int)OptInt(o, "dn", 0, 2, DayNight.Auto);
            return m;
        }

        static ErrorMessage ReadErr(JsonValue o)
        {
            ErrorMessage e = new ErrorMessage();
            e.Code = ReqString(o, "code", 16);
            if (!ErrorCodes.IsKnown(e.Code)) throw new FieldException(ValidationError.OutOfRange, "unknown error code '" + e.Code + "'");
            e.Text = OptString(o, "msg", Limits.MaxMsgChars, "");
            e.MinVersion = (int)OptInt(o, "min", Limits.MinVersion, Limits.MaxVersion, -1);
            e.MaxVersion = (int)OptInt(o, "max", Limits.MinVersion, Limits.MaxVersion, -1);
            e.RetryMs = (int)OptInt(o, "retry", 0, Limits.MaxRetryMs, -1);
            return e;
        }

        // ---- field helpers ----

        static long GuideInt(JsonValue o, string k, long max, bool required)
        {
            return required ? ReqInt(o, k, 0, max) : OptInt(o, k, 0, max, 0);
        }

        static long ReqInt(JsonValue o, string k, long min, long max)
        {
            JsonValue v = o.Get(k);
            if (v == null) throw new FieldException(ValidationError.MissingField, "missing '" + k + "'");
            return CheckInt(v, k, min, max);
        }

        static long OptInt(JsonValue o, string k, long min, long max, long dflt)
        {
            JsonValue v = o.Get(k);
            if (v == null) return dflt;
            return CheckInt(v, k, min, max);
        }

        static long CheckInt(JsonValue v, string k, long min, long max)
        {
            if (v.Kind != JsonKind.Integer) throw new FieldException(ValidationError.WrongType, "'" + k + "' must be an integer");
            if (v.IntOverflow || v.Int < min || v.Int > max)
                throw new FieldException(ValidationError.OutOfRange, "'" + k + "' outside " + min + ".." + max);
            return v.Int;
        }

        static string ReqString(JsonValue o, string k, int maxChars)
        {
            JsonValue v = o.Get(k);
            if (v == null) throw new FieldException(ValidationError.MissingField, "missing '" + k + "'");
            return CheckString(v, k, maxChars);
        }

        static string OptString(JsonValue o, string k, int maxChars, string dflt)
        {
            JsonValue v = o.Get(k);
            if (v == null) return dflt;
            return CheckString(v, k, maxChars);
        }

        static string CheckString(JsonValue v, string k, int maxChars)
        {
            if (v.Kind != JsonKind.String) throw new FieldException(ValidationError.WrongType, "'" + k + "' must be a string");
            int cps = CountCodePoints(v.Str);
            if (cps < 0) throw new FieldException(ValidationError.BadString, "'" + k + "' contains a control character or lone surrogate");
            if (cps > maxChars) throw new FieldException(ValidationError.BadString, "'" + k + "' longer than " + maxChars + " characters");
            return v.Str;
        }

        static string ReqSid(JsonValue o)
        {
            string sid = ReqString(o, "sid", 16);
            if (!IsValidSid(sid)) throw new FieldException(ValidationError.BadSid, "sid must be 8 lowercase hex digits");
            return sid;
        }

        public static bool IsValidSid(string sid)
        {
            if (sid == null || sid.Length != 8) return false;
            for (int i = 0; i < 8; i++)
            {
                char c = sid[i];
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))) return false;
            }
            return true;
        }

        /// <summary>Code points in s, or -1 for C0/C1 controls, DEL or unpaired surrogates.</summary>
        public static int CountCodePoints(string s)
        {
            int n = 0;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c < 0x20 || (c >= 0x7F && c <= 0x9F)) return -1;
                if (c >= 0xD800 && c <= 0xDBFF)
                {
                    if (i + 1 >= s.Length || s[i + 1] < 0xDC00 || s[i + 1] > 0xDFFF) return -1;
                    i++;
                }
                else if (c >= 0xDC00 && c <= 0xDFFF) return -1;
                n++;
            }
            return n;
        }
    }
}
