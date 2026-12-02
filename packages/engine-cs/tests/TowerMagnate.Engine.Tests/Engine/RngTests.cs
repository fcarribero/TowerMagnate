using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    public class RngTests
    {
        private static List<uint> Draws(double seed, int count)
        {
            var rng = Rng.CreateRng(seed);
            var result = new List<uint>();
            for (var i = 0; i < count; i++) result.Add(Rng.NextUint32(rng));
            return result;
        }

        [Fact(DisplayName = "repeats the same sequence for the same seed")]
        public void RepeatsSequence()
        {
            Assert.Equal(Draws(42, 100), Draws(42, 100));
        }

        [Fact(DisplayName = "gives different sequences for different seeds")]
        public void DifferentSeeds()
        {
            Assert.NotEqual(Draws(1, 10), Draws(2, 10));
        }

        [Fact(DisplayName = "keeps all its state in plain JSON-safe data")]
        public void JsonSafeState()
        {
            var rng = Rng.CreateRng(7);
            Rng.NextUint32(rng);
            var restored = JsonConvert.DeserializeObject<RngState>(JsonConvert.SerializeObject(rng))!;
            Assert.Equal(Rng.NextUint32(restored), Rng.NextUint32(rng));
        }

        [Fact(DisplayName = "returns unsigned 32-bit integers")]
        public void UnsignedIntegers()
        {
            // uint cannot leave the range; the check is that 1,000 draws are not all the same.
            var values = new HashSet<uint>(Draws(3, 1000));
            Assert.True(values.Count > 990);
        }

        [Fact(DisplayName = "returns floats in [0, 1) with a roughly even spread")]
        public void FloatSpread()
        {
            var rng = Rng.CreateRng(11);
            var buckets = new int[10];
            for (var draw = 0; draw < 10_000; draw++)
            {
                var value = Rng.NextFloat(rng);
                Assert.True(value >= 0);
                Assert.True(value < 1);
                buckets[(int)Math.Floor(value * 10)]++;
            }
            foreach (var count in buckets)
            {
                Assert.True(count > 900);
                Assert.True(count < 1100);
            }
        }

        [Fact(DisplayName = "returns integers inside an inclusive range and reaches both ends")]
        public void IntegerRange()
        {
            var rng = Rng.CreateRng(5);
            var seen = new SortedSet<double>();
            for (var draw = 0; draw < 1000; draw++) seen.Add(Rng.NextInt(rng, -2, 2));
            Assert.Equal(new double[] { -2, -1, 0, 1, 2 }, new List<double>(seen));
        }

        [Fact(DisplayName = "rejects an empty or fractional integer range")]
        public void RejectsBadRange()
        {
            var rng = Rng.CreateRng(5);
            Assert.Throws<ArgumentOutOfRangeException>(() => Rng.NextInt(rng, 3, 2));
            Assert.Throws<ArgumentOutOfRangeException>(() => Rng.NextInt(rng, 0, 1.5));
        }

        [Fact(DisplayName = "never succeeds with probability 0 and always succeeds with probability 1")]
        public void ChanceEnds()
        {
            var rng = Rng.CreateRng(9);
            for (var draw = 0; draw < 100; draw++)
            {
                Assert.False(Rng.Chance(rng, 0));
                Assert.True(Rng.Chance(rng, 1));
            }
        }

        [Fact(DisplayName = "gives the TypeScript draws for seed 12345")]
        public void MatchesTypeScriptDraws()
        {
            var fixture = JObject.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "rng-draws.json")));
            var expected = fixture["draws"]!.ToObject<List<uint>>()!;
            Assert.Equal(12345, (int)fixture["seed"]!);
            Assert.Equal(1000, expected.Count);
            Assert.Equal(expected, Draws(12345, 1000));
        }
    }
}
