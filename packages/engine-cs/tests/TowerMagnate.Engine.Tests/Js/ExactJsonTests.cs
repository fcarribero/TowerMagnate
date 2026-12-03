using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using Newtonsoft.Json.Linq;
using Xunit;

namespace TowerMagnate.Engine.Tests.Js
{
    /// <summary>C#-only: ExactJson, the reader saves are loaded with.</summary>
    public class ExactJsonTests
    {
        private static JArray Fixtures() =>
            JArray.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "js-numbers.json")));

        private static string Hex(double x) => BitConverter.DoubleToInt64Bits(x).ToString("x16", CultureInfo.InvariantCulture);

        [Fact(DisplayName = "reads the text of every finite fixture back to its bits")]
        public void ReadsFixtures()
        {
            var failures = new List<string>();
            foreach (var entry in Fixtures())
            {
                var x = JsNumberTests.BitsToDouble((string)entry["bits"]!);
                if (double.IsNaN(x) || double.IsInfinity(x)) continue;
                var text = (string)entry["text"]!;
                // JSON.stringify writes -0 as 0.
                var expected = x == 0 ? 0.0 : x;
                var parsed = ExactJson.ParseDouble(text);
                if (Hex(parsed) != Hex(expected)) failures.Add(text + ": " + Hex(parsed));
            }
            Assert.Empty(failures);
        }

        [Fact(DisplayName = "rounds an integer too big for a long to the nearest double")]
        public void IntegerPastLong()
        {
            Assert.Equal("441ac53a7e04bcda", Hex(ExactJson.ParseDouble("123456789012345680000")));
            Assert.Equal(JTokenType.Float, ExactJson.Parse("123456789012345680000").Type);
            Assert.Equal(JTokenType.Integer, ExactJson.Parse("9223372036854775807").Type);
            Assert.Equal(9.223372036854775807e18, ExactJson.ParseDouble("9223372036854775808"));
        }

        [Fact(DisplayName = "gives what CoreCLR double.Parse gives for random doubles, written several ways")]
        public void MatchesCoreClrParse()
        {
            var random = new Random(7);
            var bytes = new byte[8];
            var failures = new List<string>();
            for (var index = 0; index < 100_000 && failures.Count < 10; index++)
            {
                random.NextBytes(bytes);
                var x = Math.Abs(BitConverter.ToDouble(bytes, 0));
                if (double.IsNaN(x) || double.IsInfinity(x)) continue;
                foreach (var format in new[] { "R", "E16", "E20", "G15", "F2" })
                {
                    var text = x.ToString(format, CultureInfo.InvariantCulture).Replace("E+", "e").Replace("E-", "e-");
                    if (text.Length > 400) continue;
                    var want = double.Parse(text, CultureInfo.InvariantCulture);
                    var got = ExactJson.ParseDouble(text);
                    if (Hex(got) != Hex(want)) failures.Add(text + ": " + Hex(got) + " vs " + Hex(want));
                }
            }
            Assert.Empty(failures);
        }

        /// <summary>The exact decimal text of m × 2^e.</summary>
        private static string ExactDecimal(BigInteger m, int e)
        {
            if (e >= 0) return (m << e).ToString(CultureInfo.InvariantCulture);
            // m / 2^-e = m × 5^-e / 10^-e
            var digits = (m * BigInteger.Pow(5, -e)).ToString(CultureInfo.InvariantCulture);
            return digits + "e-" + (-e).ToString(CultureInfo.InvariantCulture);
        }

        [Fact(DisplayName = "rounds a number halfway between two doubles to the even one")]
        public void TiesToEven()
        {
            var random = new Random(11);
            var bytes = new byte[8];
            var failures = new List<string>();
            for (var index = 0; index < 2_000; index++)
            {
                random.NextBytes(bytes);
                var x = Math.Abs(BitConverter.ToDouble(bytes, 0));
                if (double.IsNaN(x) || double.IsInfinity(x) || x == 0 || x == double.MaxValue) continue;
                var bits = BitConverter.DoubleToInt64Bits(x);
                var exponentField = (int)((bits >> 52) & 0x7ff);
                var mantissa = bits & ((1L << 52) - 1);
                BigInteger m = exponentField == 0 ? mantissa : mantissa | (1L << 52);
                var e = (exponentField == 0 ? 1 : exponentField) - 1075;
                // The midpoint between x and the next double up: (2m + 1) × 2^(e - 1).
                var text = ExactDecimal(2 * m + 1, e - 1);
                var even = (bits & 1) == 0 ? x : BitConverter.Int64BitsToDouble(bits + 1);
                var got = ExactJson.ParseDouble(text);
                if (Hex(got) != Hex(even)) failures.Add(Hex(x) + ": " + Hex(got) + " vs " + Hex(even));
            }
            Assert.Empty(failures);
        }

        [Fact(DisplayName = "reads subnormals, zero, and numbers past the range of a double")]
        public void Extremes()
        {
            Assert.Equal(double.Epsilon, ExactJson.ParseDouble("5e-324"));
            Assert.Equal(0.0, ExactJson.ParseDouble("2e-324"));
            Assert.Equal(double.Epsilon, ExactJson.ParseDouble("3e-324"));
            Assert.Equal(2.2250738585072014e-308, ExactJson.ParseDouble("2.2250738585072014e-308"));
            Assert.Equal(1.7976931348623157e308, ExactJson.ParseDouble("1.7976931348623157e308"));
            Assert.Equal(double.PositiveInfinity, ExactJson.ParseDouble("1e400"));
            Assert.Equal(0.0, ExactJson.ParseDouble("1e-400"));
            Assert.Equal("8000000000000000", Hex(ExactJson.ParseDouble("-0.0")));
            Assert.Equal(1e21, ExactJson.ParseDouble("1e+21"));
            Assert.Equal(0.30000000000000004, ExactJson.ParseDouble("0.30000000000000004"));
        }

        [Fact(DisplayName = "reads objects, arrays, strings and literals as JSON.parse does")]
        public void ReadsJson()
        {
            var token = ExactJson.Parse(" {\"b\":[1,2.5,-3e2,true,false,null],\"a\":\"x\\\"\\u00e9\\n\",\"b\":{}} ");
            Assert.Equal("{\"b\":{},\"a\":\"x\\\"é\\n\"}", token.ToString(Newtonsoft.Json.Formatting.None));
            var array = (JArray)ExactJson.Parse("[1,2.5,-3e2,true,false,null]");
            Assert.Equal(JTokenType.Integer, array[0].Type);
            Assert.Equal(JTokenType.Float, array[1].Type);
            Assert.Equal(-300.0, (double)array[2]);
            Assert.Throws<ExactJson.TrailingTextException>(() => ExactJson.Parse("{} x"));
            foreach (var bad in new[] { "{not json", "[1,]", "01", "1.", "-", "\"open", "{\"a\" 1}", "tru" })
            {
                Assert.ThrowsAny<FormatException>(() => ExactJson.Parse(bad));
            }
        }
    

        [Fact(DisplayName = "reads 64 nested arrays")]
        public void ReadsSixtyFourNestedArrays()
        {
            var token = ExactJson.Parse(new string('[', 64) + new string(']', 64));
            Assert.Equal(JTokenType.Array, token.Type);
        }

        [Fact(DisplayName = "rejects 65 nested arrays with a save format error")]
        public void RejectsSixtyFiveNestedArrays()
        {
            var e = Assert.Throws<SaveFormatException>(() => ExactJson.Parse(new string('[', 65) + new string(']', 65)));
            Assert.Equal("JSON nesting deeper than 64", e.Message);
        }

        [Fact(DisplayName = "rejects 100000 nested objects without a stack overflow")]
        public void RejectsHugeNesting()
        {
            var text = string.Concat(System.Linq.Enumerable.Repeat("{\"a\":", 100000)) + "1" + new string('}', 100000);
            Assert.Throws<SaveFormatException>(() => ExactJson.Parse(text));
        }
}
}
