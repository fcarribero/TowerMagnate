using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Newtonsoft.Json.Linq;
using Xunit;

namespace TowerMagnate.Engine.Tests.Js
{
    public class JsNumberTests
    {
        public static double BitsToDouble(string hex) =>
            BitConverter.Int64BitsToDouble(long.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture));

        private static JArray Load() =>
            JArray.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "js-numbers.json")));

        [Fact(DisplayName = "ToJsString matches String(n) for every fixture")]
        public void ToJsStringMatchesFixtures()
        {
            var failures = new List<string>();
            foreach (var entry in Load())
            {
                var x = BitsToDouble((string)entry["bits"]!);
                var actual = JsNumber.ToJsString(x);
                var expected = (string)entry["text"]!;
                if (actual != expected) failures.Add($"{entry["bits"]}: {actual} != {expected}");
            }
            Assert.Empty(failures);
        }

        [Fact(DisplayName = "the integer-only shortest-digits path gives the same text as ToJsString for every fixture")]
        public void ExactTextMatchesFixtures()
        {
            var failures = new List<string>();
            foreach (var entry in Load())
            {
                var x = BitsToDouble((string)entry["bits"]!);
                if (double.IsNaN(x) || double.IsInfinity(x) || x == 0) continue;
                var parsed = double.Parse(JsNumber.ToJsString(x), CultureInfo.InvariantCulture);
                Assert.Equal(x, parsed);
                var viaExact = JsNumber.ExactText(x);
                var rebuilt = double.Parse(viaExact, CultureInfo.InvariantCulture);
                var expected = (string)entry["text"]!;
                if (rebuilt != x) failures.Add($"{entry["bits"]}: exact {viaExact} does not read back");
                else if (JsNumber.Normalize(viaExact) != JsNumber.Normalize(expected)) failures.Add($"{entry["bits"]}: {viaExact} vs {expected}");
            }
            Assert.Empty(failures);
        }

        [Fact(DisplayName = "Round matches Math.round for every fixture")]
        public void RoundMatchesFixtures()
        {
            var failures = new List<string>();
            foreach (var entry in Load())
            {
                var x = BitsToDouble((string)entry["bits"]!);
                var actual = JsMath.Round(x);
                var expected = BitsToDouble((string)entry["round"]!);
                var same = double.IsNaN(expected)
                    ? double.IsNaN(actual)
                    : BitConverter.DoubleToInt64Bits(actual) == BitConverter.DoubleToInt64Bits(expected);
                if (!same) failures.Add($"{entry["bits"]}: {actual} != {expected}");
            }
            Assert.Empty(failures);
        }

        [Fact(DisplayName = "Round rounds halves toward positive infinity")]
        public void RoundHalves()
        {
            Assert.Equal(3.0, JsMath.Round(2.5));
            Assert.Equal(-2.0, JsMath.Round(-2.5));
            Assert.True(double.IsNegative(JsMath.Round(-0.4)));
        }

        [Fact(DisplayName = "Imul, ToInt32 and ToUint32 wrap like JS")]
        public void IntegerConversions()
        {
            Assert.Equal(-5, JsMath.Imul(-5, 1));
            Assert.Equal(-2, JsMath.Imul(0x7fffffff, 2));
            Assert.Equal(4294967295u, JsMath.ToUint32(-1));
            Assert.Equal(0u, JsMath.ToUint32(double.NaN));
            Assert.Equal(-2147483648, JsMath.ToInt32(2147483648.0));
        }

        [Fact(DisplayName = "Max, Min and Sign follow JS for NaN and signed zero")]
        public void MaxMinSign()
        {
            Assert.True(double.IsNaN(JsMath.Max(1, double.NaN)));
            Assert.False(double.IsNegative(JsMath.Max(-0.0, 0.0)));
            Assert.True(double.IsNegative(JsMath.Min(0.0, -0.0)));
            Assert.Equal(double.NegativeInfinity, JsMath.Max());
            Assert.Equal(-1.0, JsMath.Sign(-3));
            Assert.True(double.IsNegative(JsMath.Sign(-0.0)));
        }
    }
}
