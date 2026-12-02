using System;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of rng.ts: the seeded generator (sfc32 warmed up from a splitmix32 seed).</summary>
    public static class Rng
    {
        private const double Uint32Range = 4294967296.0;
        private const int WarmUpDraws = 12;

        private sealed class SplitMix32
        {
            private uint _value;

            public SplitMix32(double seed)
            {
                _value = JsMath.ToUint32(seed);
            }

            public uint Next()
            {
                unchecked
                {
                    _value += 0x9e3779b9u;
                    var mixed = _value;
                    mixed = (mixed ^ (mixed >> 16)) * 0x21f0aaadu;
                    mixed = (mixed ^ (mixed >> 15)) * 0x735a2d97u;
                    return mixed ^ (mixed >> 15);
                }
            }
        }

        public static RngState CreateRng(double seed)
        {
            var nextSeedWord = new SplitMix32(seed);
            var rng = new RngState { A = nextSeedWord.Next(), B = nextSeedWord.Next(), C = nextSeedWord.Next(), D = 1 };
            for (var draw = 0; draw < WarmUpDraws; draw++)
            {
                NextUint32(rng);
            }
            return rng;
        }

        /// <summary>Advances the state in place (sfc32). Only call it on a working copy of the state.</summary>
        public static uint NextUint32(RngState rng)
        {
            unchecked
            {
                var sum = rng.A + rng.B + rng.D;
                rng.D = rng.D + 1;
                rng.A = rng.B ^ (rng.B >> 9);
                rng.B = rng.C + (rng.C << 3);
                rng.C = (rng.C << 21) | (rng.C >> 11);
                rng.C = rng.C + sum;
                return sum;
            }
        }

        /// <summary>A float in [0, 1).</summary>
        public static double NextFloat(RngState rng) => NextUint32(rng) / Uint32Range;

        /// <summary>An integer in [min, max].</summary>
        public static double NextInt(RngState rng, double min, double max)
        {
            if (!JsMath.IsInteger(min) || !JsMath.IsInteger(max) || max < min)
            {
                throw new ArgumentOutOfRangeException(nameof(max), "Invalid integer range [" + JsNumber.ToJsString(min) + ", " + JsNumber.ToJsString(max) + "]");
            }
            return min + Math.Floor(NextFloat(rng) * (max - min + 1));
        }

        public static bool Chance(RngState rng, double probability) => NextFloat(rng) < probability;
    }
}
