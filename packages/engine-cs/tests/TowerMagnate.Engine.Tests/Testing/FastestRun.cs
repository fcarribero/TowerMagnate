using System;
using System.Collections.Generic;
using System.Diagnostics;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>
    /// Port of testing/fastest-run.ts. Stopwatch is allowed here: the timing tests and the bench
    /// program are the only places that measure time, and the library never does.
    /// </summary>
    internal static class FastestRun
    {
        /// <summary>
        /// Wall-clock milliseconds of the fastest of `runs` calls. A busy runner only makes a run slower,
        /// so the fastest one is the closest to what the code costs.
        /// </summary>
        public static double FastestRunMillis(Action work, int runs = 3)
        {
            var fastest = double.PositiveInfinity;
            for (var run = 0; run < runs; run++)
            {
                var started = Stopwatch.GetTimestamp();
                work();
                fastest = Math.Min(fastest, MillisSince(started));
            }
            return fastest;
        }

        public static double MedianRunMillis(Action work, int runs = 3)
        {
            var times = new List<double>();
            for (var run = 0; run < runs; run++)
            {
                var started = Stopwatch.GetTimestamp();
                work();
                times.Add(MillisSince(started));
            }
            return MedianOf(times);
        }

        public static double MedianOf(IReadOnlyList<double> values)
        {
            var sorted = new List<double>(values);
            sorted.Sort();
            return sorted[sorted.Count / 2];
        }

        public static double MillisSince(long started) => (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency;
    }

    /// <summary>The timing tests: they run alone, after every parallel test has finished.</summary>
    [CollectionDefinition(Name, DisableParallelization = true)]
    public sealed class TimingCollection
    {
        public const string Name = "Timing";
    }
}
