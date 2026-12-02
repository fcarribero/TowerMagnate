using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using Xunit;

namespace TowerMagnate.Engine.Tests.Js
{
    public class DetMathTests
    {
        private static JObject Load() =>
            JObject.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "det-math.json")));

        private static void Check(string name, Func<double, double> fn)
        {
            var failures = new List<string>();
            var entries = (JArray)Load()[name]!;
            foreach (var entry in entries)
            {
                var x = JsNumberTests.BitsToDouble((string)entry["x"]!);
                var expected = (string)entry["y"]!;
                var actual = BitConverter.DoubleToInt64Bits(fn(x)).ToString("x16");
                // NaN payloads are not compared beyond being NaN.
                var expectedValue = JsNumberTests.BitsToDouble(expected);
                if (double.IsNaN(expectedValue) ? !double.IsNaN(fn(x)) : actual != expected)
                    failures.Add($"{(string)entry["x"]!}: {actual} != {expected}");
            }
            Assert.True(entries.Count >= 2000);
            Assert.Empty(failures);
        }

        [Fact(DisplayName = "Cos matches the TypeScript detCos bit for bit")]
        public void CosMatches() => Check("cos", DetMath.Cos);

        [Fact(DisplayName = "Log matches the TypeScript detLog bit for bit")]
        public void LogMatches() => Check("log", DetMath.Log);

        [Fact(DisplayName = "Exp matches the TypeScript detExp bit for bit")]
        public void ExpMatches() => Check("exp", DetMath.Exp);

        [Fact(DisplayName = "exact values at the identities")]
        public void Identities()
        {
            Assert.Equal(1.0, DetMath.Cos(0));
            Assert.Equal(0.0, DetMath.Log(1));
            Assert.Equal(1.0, DetMath.Exp(0));
            Assert.Equal(Math.PI, DetMath.PI);
        }
    }
}
