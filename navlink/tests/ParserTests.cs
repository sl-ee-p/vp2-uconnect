// Message parsing and validation: example corpus, limits, JSON edge cases, manoeuvre table.
using System;
using System.IO;
using System.Text;
using NavLink.Core;

namespace NavLink.Tests
{
    public static class ParserTests
    {
        static ParseResult P(string json) { return Protocol.Parse(Encoding.UTF8.GetBytes(json)); }

        const string Base = "{\"t\":\"state\",\"v\":1,\"sid\":\"9f2c41d0\",\"seq\":1,\"age\":0,";

        [Test]
        public static void ValidCorpusParses()
        {
            string[] files = Directory.GetFiles(Path.Combine(Runner.SpecDir, "examples/valid"), "*.json");
            Assert.True(files.Length >= 10, "valid corpus present (" + files.Length + ")");
            foreach (string f in files)
            {
                ParseResult r = Protocol.Parse(File.ReadAllBytes(f));
                Assert.True(r.Ok, Path.GetFileName(f) + " should be valid but got " + r.Error + " " + r.Detail);
            }
        }

        [Test]
        public static void InvalidCorpusRejectedWithExpectedCode()
        {
            string dir = Path.Combine(Runner.SpecDir, "examples/invalid");
            int n = 0;
            foreach (string line in File.ReadAllLines(Path.Combine(dir, "expected.tsv")))
            {
                if (line.Length == 0 || line[0] == '#') continue;
                string[] parts = line.Split('\t');
                ParseResult r = Protocol.Parse(File.ReadAllBytes(Path.Combine(dir, parts[0])));
                Assert.False(r.Ok, parts[0] + " must be rejected");
                Assert.Equal(parts[1], r.Error.ToString(), parts[0]);
                n++;
            }
            Assert.Equal(Directory.GetFiles(dir, "*.json").Length, n, "every invalid file listed in expected.tsv");
        }

        [Test]
        public static void GuidingStateFields()
        {
            ParseResult r = Protocol.Parse(File.ReadAllBytes(Path.Combine(Runner.SpecDir, "examples/valid/state_guiding.json")));
            StateMessage s = r.State;
            Assert.Equal(MessageType.State, r.Type, "type");
            Assert.Equal(1842, s.Seq, "seq");
            Assert.Equal(120, s.AgeMs, "age");
            Assert.Equal(Maneuvers.Right, s.Maneuver, "man");
            Assert.Equal(350, s.DistM, "dist");
            Assert.Equal("Via Roma", s.Road, "road");
            Assert.Equal("Corso Italia", s.CurRoad, "cur");
            Assert.Equal(9800, s.RemDistM, "rd");
            Assert.Equal(1260, s.RemTimeS, "rt");
            Assert.Equal(1062, s.EtaMin, "eta");
            Assert.Equal(47, s.SpeedKmh, "spd");
            Assert.Equal(50, s.LimitKmh, "lim");
            Assert.Equal(DayNight.Day, s.DayNight, "dn");
            Assert.True(s.HasGuidance, "has guidance");
        }

        [Test]
        public static void OptionalDefaults()
        {
            ParseResult r = P(Base + "\"st\":1,\"man\":2,\"dist\":5,\"rd\":5,\"rt\":5,\"eta\":5}");
            Assert.True(r.Ok, "minimal guiding");
            Assert.Equal("", r.State.Road, "road default");
            Assert.Equal(-1, r.State.SpeedKmh, "spd absent");
            Assert.Equal(-1, r.State.LimitKmh, "lim absent");
            Assert.Equal(DayNight.Auto, r.State.DayNight, "dn default");
            ParseResult h = P("{\"t\":\"hello\",\"v\":1,\"sid\":\"0000beef\"}");
            Assert.Equal(1000, h.Hello.PollMs, "poll default");
            Assert.Equal("", h.Hello.Server, "srv default");
        }

        [Test]
        public static void NonGuidingStatusNeedsNoGuidanceFields()
        {
            for (int st = 0; st <= 4; st++)
            {
                if (st == 1) continue;
                ParseResult r = P(Base + "\"st\":" + st + "}");
                Assert.True(r.Ok, "st=" + st);
                Assert.False(r.State.HasGuidance, "no guidance st=" + st);
            }
        }

        [Test]
        public static void UnknownFieldsIgnored()
        {
            ParseResult r = P(Base + "\"st\":0,\"zz\":{\"a\":[1,2,{\"b\":null}]},\"f\":1.5e3,\"b\":true}");
            Assert.True(r.Ok, "unknown members of any type are ignored: " + r.Detail);
        }

        [Test]
        public static void UnknownManeuverFallsBackToGeneric()
        {
            ParseResult r = P(Base + "\"st\":1,\"man\":199,\"dist\":5,\"rd\":5,\"rt\":5,\"eta\":5}");
            Assert.True(r.Ok, "reserved id accepted");
            Assert.Equal("generic", Maneuvers.IconKey(r.State.Maneuver), "fallback icon");
            Assert.Equal("generic", Maneuvers.IconKey(25), "reserved 25");
            Assert.Equal("rb_exit_3", Maneuvers.IconKey(33), "rb 3");
        }

        [Test]
        public static void LimitsAtBoundaries()
        {
            Assert.True(P(Base.Replace("\"seq\":1", "\"seq\":2147483647") + "\"st\":0}").Ok, "max seq");
            Assert.Equal(ValidationError.OutOfRange, P(Base.Replace("\"seq\":1", "\"seq\":2147483648") + "\"st\":0}").Error, "seq > int32");
            Assert.True(P(Base.Replace("\"age\":0", "\"age\":3600000") + "\"st\":0}").Ok, "max age");
            Assert.True(P(Base + "\"st\":1,\"man\":255,\"dist\":1000000,\"rd\":5000000,\"rt\":360000,\"eta\":14399,\"spd\":300,\"lim\":0,\"dn\":2}").Ok, "all maxima");
            Assert.Equal(ValidationError.OutOfRange, P(Base + "\"st\":1,\"man\":2,\"dist\":1000001,\"rd\":5,\"rt\":5,\"eta\":5}").Error, "dist");
            Assert.Equal(ValidationError.OutOfRange, P(Base + "\"st\":0,\"spd\":301}").Error, "spd");
            Assert.Equal(ValidationError.OutOfRange, P(Base + "\"st\":0,\"dn\":3}").Error, "dn");
            Assert.Equal(ValidationError.WrongType, P(Base + "\"st\":0,\"dn\":true}").Error, "dn bool");
            Assert.Equal(ValidationError.WrongType, P(Base + "\"st\":0,\"road\":5}").Error, "road number");
            Assert.Equal(ValidationError.OutOfRange, P("{\"t\":\"hello\",\"v\":1,\"sid\":\"0000beef\",\"poll\":10001}").Error, "poll");
        }

        [Test]
        public static void RoadLengthCountsCodePoints()
        {
            string road64 = new string('a', 63) + "\\ud83d\\ude97"; // 63 + 1 emoji = 64 code points
            Assert.True(P(Base + "\"st\":0,\"road\":\"" + road64 + "\"}").Ok, "64 code points incl. a pair");
            string utf8 = new string('\u00e0', 64);
            byte[] b = Encoding.UTF8.GetBytes(Base + "\"st\":0,\"road\":\"" + utf8 + "\"}");
            Assert.True(Protocol.Parse(b).Ok, "64 two-byte characters");
            Assert.Equal(ValidationError.BadString, P(Base + "\"st\":0,\"road\":\"" + utf8 + "x\"}").Error, "65 chars");
            Assert.Equal(ValidationError.BadString, P(Base + "\"st\":0,\"road\":\"\\u0085\"}").Error, "C1 control");
            Assert.Equal(ValidationError.BadString, P(Base + "\"st\":0,\"road\":\"\\ude97\"}").Error, "lone low surrogate");
        }

        [Test]
        public static void SizeLimitIsOnBytes()
        {
            string pad = new string('x', 1024 - (Base + "\"st\":0,\"p\":\"\"}").Length);
            string ok = Base + "\"st\":0,\"p\":\"" + pad + "\"}";
            Assert.Equal(1024, Encoding.UTF8.GetByteCount(ok), "exactly 1024");
            Assert.True(P(ok).Ok, "1024 bytes accepted");
            Assert.Equal(ValidationError.TooLarge, P(Base + "\"st\":0,\"p\":\"" + pad + "x\"}").Error, "1025 rejected");
        }

        [Test]
        public static void Utf8BomAccepted()
        {
            byte[] j = Encoding.UTF8.GetBytes(Base + "\"st\":0}");
            byte[] b = new byte[j.Length + 3];
            b[0] = 0xEF; b[1] = 0xBB; b[2] = 0xBF;
            Array.Copy(j, 0, b, 3, j.Length);
            Assert.True(Protocol.Parse(b).Ok, "BOM tolerated");
        }

        [Test]
        public static void JsonEdgeCases()
        {
            Assert.Equal(ValidationError.BadJson, P(Base + "\"st\":0,}").Error, "trailing comma");
            Assert.Equal(ValidationError.BadJson, P(Base + "\"st\":-0.}").Error, "bad fraction");
            Assert.Equal(ValidationError.BadJson, P(Base + "\"st\":0,\"x\":\"a\tb\"}").Error, "raw tab in string");
            Assert.Equal(ValidationError.BadJson, P(Base + "\"st\":0,\"x\":\"\\x\"}").Error, "bad escape");
            Assert.Equal(ValidationError.BadJson, P(Base + "\"st\":0,\"x\":tru}").Error, "bad literal");
            Assert.Equal(ValidationError.BadJson, P(Base + "\"st\":0} {}").Error, "two documents");
            Assert.Equal(ValidationError.WrongType, P(Base + "\"st\":-0.0}").Error, "-0.0 is not an integer");
            Assert.Equal(ValidationError.OutOfRange, P(Base + "\"st\":-1}").Error, "negative");
            Assert.True(P(Base + "\"st\":-0}").Ok, "-0 is the integer zero");
            Assert.True(P(Base + "\"st\":0,\"x\":\"\\\"\\\\\\/\\b\\f\\n\\r\\t\"}").Ok, "all escapes (unknown field)");
            Assert.Equal(ValidationError.BadString, P(Base + "\"st\":0,\"road\":\"a\\nb\"}").Error, "newline in road");
            Assert.Equal(ValidationError.NotObject, P("\"state\"").Error, "string top level");
            Assert.Equal(ValidationError.MissingField, P("{}").Error, "empty object");
            StringBuilder many = new StringBuilder(Base + "\"st\":0");
            for (int i = 0; i < 30; i++) many.Append(",\"k" + i + "\":0");
            Assert.Equal(ValidationError.TooManyMembers, P(many + "}").Error, "too many members");
        }

        [Test]
        public static void ErrorMessages()
        {
            ParseResult v = Protocol.Parse(File.ReadAllBytes(Path.Combine(Runner.SpecDir, "examples/valid/err_version.json")));
            Assert.Equal(MessageType.Error, v.Type, "type");
            Assert.Equal("VERSION", v.Err.Code, "code");
            Assert.Equal(2, v.Err.MinVersion, "min");
            Assert.Equal(3, v.Err.MaxVersion, "max");
            ParseResult b = P("{\"t\":\"err\",\"code\":\"BUSY\",\"retry\":2000}");
            Assert.Equal(2000, b.Err.RetryMs, "retry");
        }

        [Test]
        public static void ManeuverTableMatchesSpecFile()
        {
            int rows = 0;
            foreach (string line in File.ReadAllLines(Path.Combine(Runner.SpecDir, "maneuvers.tsv")))
            {
                if (line.Length == 0 || line[0] == '#') continue;
                string[] c = line.Split('\t');
                int id = int.Parse(c[0]);
                Assert.True(Maneuvers.IsDefined(id), "id " + id + " defined in core");
                Assert.Equal(c[2], Maneuvers.IconKey(id), "icon for " + id);
                rows++;
            }
            int defined = 0;
            for (int i = 0; i < 256; i++) if (Maneuvers.IsDefined(i)) defined++;
            Assert.Equal(rows, defined, "core defines exactly the spec ids");
        }
    }
}
