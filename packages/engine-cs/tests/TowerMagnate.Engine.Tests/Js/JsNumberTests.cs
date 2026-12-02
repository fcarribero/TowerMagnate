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

        /// <summary>
        /// The text of every finite fixture, read the way a save is loaded (ExactJson, then the engine's
        /// serializer), gives back its bits. JSON.stringify writes -0 as 0. The Unity check runs the same
        /// check on Mono.
        /// </summary>
        [Fact(DisplayName = "reads every fixture text back to its bits the way a save is loaded")]
        public void SaveReaderParsesFixtures()
        {
            var serializer = Newtonsoft.Json.JsonSerializer.Create(Serialization.Settings);
            var failures = new List<string>();
            foreach (var entry in Load())
            {
                var x = BitsToDouble((string)entry["bits"]!);
                if (double.IsNaN(x) || double.IsInfinity(x)) continue;
                var text = (string)entry["text"]!;
                var parsed = ExactJson.Parse("[" + text + "]").ToObject<double[]>(serializer)![0];
                var expected = x == 0 ? 0.0 : x;
                if (BitConverter.DoubleToInt64Bits(parsed) != BitConverter.DoubleToInt64Bits(expected)) failures.Add($"{text}: {parsed:R}");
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

        private static void CheckAgainstNative(List<string> failures, double x)
        {
            if (double.IsNaN(x) || double.IsInfinity(x) || x == 0) return;
            var native = x.ToString("R", CultureInfo.InvariantCulture);
            var exact = JsNumber.ExactText(x);
            if (JsNumber.Normalize(JsNumber.ToJsString(x)) != JsNumber.Normalize(exact))
                failures.Add($"{BitConverter.DoubleToInt64Bits(x):x16}: ToJsString {JsNumber.ToJsString(x)} vs exact {exact}");
            // .NET "R" is wrong only where it does not read back (the lower gap at a power of two is half the upper one).
            if (double.Parse(native, CultureInfo.InvariantCulture) == x && JsNumber.Normalize(native) != JsNumber.Normalize(exact))
                failures.Add($"{BitConverter.DoubleToInt64Bits(x):x16}: exact {exact} vs R {native}");
        }

        [Fact(DisplayName = "ExactText matches the shortest round-trip text of .NET for boundaries, powers of ten, subnormals and random values")]
        public void ExactTextMatchesNativeShortest()
        {
            var failures = new List<string>();
            // Every 2^k boundary and its neighbours, normal and subnormal (bit patterns 2^0 .. 2^62 and the exponent steps).
            for (var exponent = 0; exponent <= 0x7FE; exponent++)
            {
                var boundary = (long)exponent << 52;
                foreach (var delta in new long[] { -1, 0, 1 })
                {
                    var bits = boundary + delta;
                    if (bits <= 0) continue;
                    CheckAgainstNative(failures, BitConverter.Int64BitsToDouble(bits));
                    CheckAgainstNative(failures, -BitConverter.Int64BitsToDouble(bits));
                }
            }
            for (var bit = 0; bit < 52; bit++)
            {
                foreach (var delta in new long[] { -1, 0, 1 })
                {
                    var bits = (1L << bit) + delta;
                    if (bits > 0) CheckAgainstNative(failures, BitConverter.Int64BitsToDouble(bits));
                }
            }
            // The cases a review found: ties and the narrow lower gap.
            foreach (var x in new[] { 571315968208445.25, 21410395026136.312, 78325835738282.12, BitConverter.Int64BitsToDouble(0x0060000000000000L) })
                CheckAgainstNative(failures, x);
            Assert.Equal("2.9802322387695312e-8", JsNumber.ToJsString(Math.Pow(2, -25)));
            Assert.Equal("7.120236347223045e-307", JsNumber.ToJsString(BitConverter.Int64BitsToDouble(0x0060000000000000L)));
            for (var power = -323; power <= 308; power++)
                CheckAgainstNative(failures, double.Parse("1e" + power, CultureInfo.InvariantCulture));
            var random = new Random(20261202);
            var buffer = new byte[8];
            for (var i = 0; i < 4000; i++)
            {
                random.NextBytes(buffer);
                CheckAgainstNative(failures, BitConverter.ToDouble(buffer, 0));
            }
            for (var i = 0; i < 4000; i++)
            {
                // Fractions with few binary digits are the ones that produce ties.
                var whole = random.Next(0, 1 << 30) * 1024.0 + random.Next(0, 1024);
                CheckAgainstNative(failures, whole / (1 << random.Next(1, 12)));
                CheckAgainstNative(failures, random.NextDouble() * Math.Pow(10, random.Next(-20, 20)));
            }
            Assert.True(failures.Count == 0, string.Join(" | ", failures.GetRange(0, Math.Min(10, failures.Count))));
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
