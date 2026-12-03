using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Engine;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class ChunkRefresherTests
    {
        static LayoutSnapshot EveryUnit()
        {
            var state = EngineApi.DeserializeState(File.ReadAllText(Path.Combine(FixturePaths.Root, "states", "state-every-unit.json")));
            return LayoutBuilder.Build(state, 1, TestCatalog.Instance);
        }

        static int ChunkOf(UnitVisual unit) => ChunkSet.ChunkOfLevelIndex(WorldMap.LevelIndex(unit.Level));

        /// <summary>The layout with one unit's occupancy flipped, under the same version, as the unit state tracker gives it.</summary>
        static LayoutSnapshot Flipped(LayoutSnapshot layout, int index)
        {
            var units = (UnitVisual[])layout.Units.Clone();
            units[index].Occupied = !units[index].Occupied;
            units[index].Inside = units[index].Occupied;
            units[index].Variant = units[index].Occupied ? UnitVariant.Occupied : UnitVariant.Empty;
            return layout.WithUnits(units, layout.Sites);
        }

        static int[] Rebuilt(ChunkSet before, ChunkSet after) =>
            Enumerable.Range(0, ChunkSet.ChunkCount).Where(chunk => !ReferenceEquals(before.Chunks[chunk], after.Chunks[chunk])).ToArray();

        static int UnitIn(LayoutSnapshot layout, int chunk, int skip = 0) =>
            Enumerable.Range(0, layout.Units.Length).Where(i => ChunkOf(layout.Units[i]) == chunk).Skip(skip).First();

        static LayoutSnapshot SiteLayout(int version, int? percent) => new LayoutSnapshot(
            version,
            new StructureRow?[LayoutSnapshot.LevelCount],
            0,
            new byte[LayoutSnapshot.LevelCount],
            Array.Empty<UnitVisual>(),
            percent == null
                ? Array.Empty<SiteVisual>()
                : new[] { new SiteVisual { Id = "u40", Type = "office", X = 30, Level = 6, Width = 9, Height = 1, Percent = percent.Value } },
            Array.Empty<TransportVisual>(),
            Array.Empty<ShaftVisual>(),
            new HashSet<string>());

        [Test]
        public void ASiteThatLeavesWhileRisingRebuildsItsChunkAtMostOnce()
        {
            var catalog = TestCatalog.Instance;
            var ticks = new FakeTicks();
            var refresher = new ChunkRefresher(ticks) { Animation = new AnimationClock(ticks) };
            refresher.Forget();
            try
            {
                Assert.IsTrue(refresher.Refresh(SiteLayout(1, 40), Array.Empty<string>(), catalog));
                ticks.Advance(1.0);
                Assert.IsTrue(refresher.Refresh(SiteLayout(2, 44), Array.Empty<string>(), catalog), "a new stage starts its rise");
                // The site is demolished (or finished) while it rises.
                var gone = SiteLayout(3, null);
                Assert.IsTrue(refresher.Refresh(gone, Array.Empty<string>(), catalog), "the site's chunk is drawn without it");

                // Past the end of the rise: at most one more rebuild, then none on later refreshes.
                ticks.Advance(5.0);
                var rebuilds = 0;
                for (var i = 0; i < 3; i++)
                {
                    if (refresher.Refresh(gone, Array.Empty<string>(), catalog)) rebuilds++;
                    ticks.Advance(1.0);
                }
                Assert.LessOrEqual(rebuilds, 1, "the ended reveal of a site that left is spent once");
            }
            finally
            {
                ChunkBuilder.ForgetSites();
            }
        }

        [Test]
        public void StateChangesWaitForTheFlushInterval()
        {
            var catalog = TestCatalog.Instance;
            var ticks = new FakeTicks();
            var refresher = new ChunkRefresher(ticks);
            var layout = EveryUnit();
            Assert.IsTrue(refresher.Refresh(layout, Array.Empty<string>(), catalog), "the first refresh builds every chunk");
            var first = refresher.Chunks!;

            // Long after the last build a state change is drawn at once.
            ticks.Advance(1.0);
            var a = UnitIn(layout, 1);
            var changed = Flipped(layout, a);
            Assert.IsTrue(refresher.Refresh(changed, new[] { layout.Units[a].Id }, catalog));
            var second = refresher.Chunks!;
            CollectionAssert.AreEqual(new[] { 1 }, Rebuilt(first, second));

            // The next one, 0.1 s later, waits until 0.25 s have passed since that rebuild.
            ticks.Advance(0.1);
            var b = UnitIn(layout, 2);
            var again = Flipped(changed, b);
            Assert.IsFalse(refresher.Refresh(again, new[] { layout.Units[b].Id }, catalog), "too soon");
            Assert.AreSame(second, refresher.Chunks);
            ticks.Advance(0.1);
            Assert.IsFalse(refresher.Refresh(again, Array.Empty<string>(), catalog), "still too soon");
            ticks.Advance(0.06);
            Assert.IsTrue(refresher.Refresh(again, Array.Empty<string>(), catalog), "flushed after 0.26 s");
            CollectionAssert.AreEqual(new[] { 2 }, Rebuilt(second, refresher.Chunks!));

            // Nothing is pending any more.
            ticks.Advance(1.0);
            Assert.IsFalse(refresher.Refresh(again, Array.Empty<string>(), catalog));
        }

        [Test]
        public void LayoutChangesRebuildAtOnceAndClearThePendingChunksTheyCover()
        {
            var catalog = TestCatalog.Instance;
            var ticks = new FakeTicks();
            var refresher = new ChunkRefresher(ticks);
            var layout = EveryUnit();
            refresher.Refresh(layout, Array.Empty<string>(), catalog);
            var first = refresher.Chunks!;

            // Two state changes in chunks 1 and 2 wait, since the full build was just now.
            var a = UnitIn(layout, 1);
            var b = UnitIn(layout, 2);
            var changed = Flipped(Flipped(layout, a), b);
            Assert.IsFalse(refresher.Refresh(changed, new[] { layout.Units[a].Id, layout.Units[b].Id }, catalog));

            // A new layout version that changes the row of level 3 (chunk 1 only) rebuilds chunk 1 at once.
            var rows = (StructureRow?[])changed.Rows.Clone();
            var index = WorldMap.LevelIndex(3);
            var cells = rows[index]!.Cells.ToCharArray();
            cells[cells.Length - 1] = cells[cells.Length - 1] == '.' ? 'f' : '.';
            rows[index] = new StructureRow(new string(cells));
            var next = new LayoutSnapshot(2, rows, changed.MainLobbyHeight, changed.SkyLobbyHeights, changed.Units, changed.Sites,
                changed.Transports, changed.Shafts, new HashSet<string>());
            ticks.Advance(0.05);
            Assert.IsTrue(refresher.Refresh(next, Array.Empty<string>(), catalog));
            var second = refresher.Chunks!;
            CollectionAssert.AreEqual(new[] { 1 }, Rebuilt(first, second));

            // Chunk 2 is still pending and goes out at the interval; chunk 1 is not rebuilt again.
            ticks.Advance(0.25);
            Assert.IsTrue(refresher.Refresh(next, Array.Empty<string>(), catalog));
            CollectionAssert.AreEqual(new[] { 2 }, Rebuilt(second, refresher.Chunks!));
        }

        [Test]
        public void AFinishedSiteRebuildsAtOnce()
        {
            var catalog = TestCatalog.Instance;
            var ticks = new FakeTicks();
            var refresher = new ChunkRefresher(ticks);
            var layout = EveryUnit();
            refresher.Refresh(layout, Array.Empty<string>(), catalog);
            var first = refresher.Chunks!;

            var site = layout.Sites[0];
            var units = layout.Units.Append(new UnitVisual
            {
                Id = site.Id,
                Type = site.Type,
                X = site.X,
                Level = site.Level,
                Width = site.Width,
                Height = site.Height,
                Variant = UnitVariant.Empty,
                Category = 2,
            }).ToArray();
            ticks.Advance(0.01);
            Assert.IsTrue(refresher.Refresh(layout.WithUnits(units, Array.Empty<SiteVisual>()), new[] { site.Id }, catalog));
            CollectionAssert.AreEqual(new[] { ChunkSet.ChunkOfLevelIndex(WorldMap.LevelIndex(site.Level)) }, Rebuilt(first, refresher.Chunks!));
        }
    }
}
