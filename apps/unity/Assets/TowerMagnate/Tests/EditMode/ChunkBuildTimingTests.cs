using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Engine;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>
    /// The time of a full chunk build of the 15k-unit save (2500 placed units, every one seeded), so
    /// the cost of the build can be measured again on the same tower from one commit to the next. One
    /// build warms the caches; then five rounds of ten builds are timed and the median round is
    /// reported in the test output (EditMode-results.xml). The bound is loose, so a slow machine does
    /// not fail while a build ten times slower does.
    /// </summary>
    public sealed class ChunkBuildTimingTests
    {
        const int Rounds = 5;
        const int BuildsPerRound = 10;
        const double CeilingMs = 100;

        [Test]
        public void FullBuildOfTheFifteenThousandUnitSave()
        {
            var catalog = TestCatalog.Instance;
            var state = EngineApi.FromGzip(File.ReadAllBytes(Path.GetFullPath("Assets/StreamingAssets/DevTowers/full-15k.tmsave")));
            var layout = LayoutBuilder.Build(state, 1, catalog);
            var all = Enumerable.Range(0, ChunkSet.ChunkCount).ToArray();
            var set = ChunkBuilder.Build(layout, null, all, catalog);

            var rounds = new double[Rounds];
            for (var round = 0; round < Rounds; round++)
            {
                var watch = Stopwatch.StartNew();
                for (var i = 0; i < BuildsPerRound; i++) set = ChunkBuilder.Build(layout, null, all, catalog);
                rounds[round] = watch.Elapsed.TotalMilliseconds / BuildsPerRound;
            }
            Array.Sort(rounds);
            var median = rounds[Rounds / 2];

            var quads = set.Chunks.Sum(chunk => chunk.Batches.Where(batch => batch.Kind == MeshKind.Quad).Sum(batch => batch.Count));
            TestContext.Out.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "full build: median {0:0.00} ms (rounds {1}), {2} units, {3} seeded, {4} quads",
                median, string.Join(" ", rounds.Select(ms => ms.ToString("0.00", CultureInfo.InvariantCulture))),
                layout.Units.Length, layout.Units.Count(unit => unit.HasInteriorSeed), quads));
            Assert.Less(median, CeilingMs);
        }
    }
}
