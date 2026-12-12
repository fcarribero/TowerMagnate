using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Engine;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class ChunkBuilderTests
    {
        static int[] AllChunks => Enumerable.Range(0, ChunkSet.ChunkCount).ToArray();

        static LayoutSnapshot LayoutWithRows(int version, params (int level, string cells)[] rows)
        {
            var dense = new StructureRow?[LayoutSnapshot.LevelCount];
            foreach (var (level, cells) in rows) dense[WorldMap.LevelIndex(level)] = new StructureRow(cells);
            return new LayoutSnapshot(
                version,
                dense,
                0,
                new byte[LayoutSnapshot.LevelCount],
                Array.Empty<UnitVisual>(),
                Array.Empty<SiteVisual>(),
                Array.Empty<TransportVisual>(),
                Array.Empty<ShaftVisual>(),
                new HashSet<string>());
        }

        static string Row(int from, int to)
        {
            var cells = new char[WorldMap.Columns];
            for (var column = 0; column < cells.Length; column++) cells[column] = column >= from && column <= to ? 'f' : '.';
            return new string(cells);
        }

        [Test]
        public void InstanceStructSizesAre48And36()
        {
            Assert.AreEqual(48, Marshal.SizeOf<BoxInstance>());
            Assert.AreEqual(36, Marshal.SizeOf<QuadInstance>());
        }

        [Test]
        public void ChunkConstantsCoverEveryLevel()
        {
            Assert.AreEqual(8, ChunkSet.LevelsPerChunk);
            Assert.AreEqual(15, ChunkSet.ChunkCount);
            Assert.AreEqual(0, ChunkSet.ChunkOfLevelIndex(0));
            Assert.AreEqual(0, ChunkSet.ChunkOfLevelIndex(7));
            Assert.AreEqual(1, ChunkSet.ChunkOfLevelIndex(8));
            Assert.AreEqual(14, ChunkSet.ChunkOfLevelIndex(LayoutSnapshot.LevelCount - 1));
        }

        [Test]
        public void ABuildTouchesOnlyItsChunk()
        {
            var catalog = TestCatalog.Instance;
            var state = EngineApi.DeserializeState(File.ReadAllText(Path.Combine(FixturePaths.Root, "states", "state-hundred-floor.json")));
            var before = LayoutBuilder.Build(state, 1, catalog);
            var first = ChunkBuilder.Build(before, null, AllChunks, catalog);
            Assert.AreEqual(ChunkSet.ChunkCount, first.Chunks.Length);

            var engine = EngineApi.CreateEngine(new EngineRules(EngineApi.TowerCommandHandlers, EngineApi.TowerSystems));
            var command = new QueuedCommand { Id = "c1", Command = new BuildUnitCommand { UnitType = "office", X = 150, Level = 5 } };
            var result = engine.Step(state, new[] { command }, 0, null);
            Assert.IsTrue(result.Results[0].Ok, "the office is built: " + result.Results[0].Error);

            var after = LayoutBuilder.Build(state, 2, catalog);
            var dirty = new List<int>();
            ChunkBuilder.DirtyChunks(before, after, dirty);
            // Level 5 is dense index 14, inside chunk 1 and not on its edge.
            CollectionAssert.AreEqual(new[] { 1 }, dirty);

            var second = ChunkBuilder.Build(after, first, dirty.ToArray(), catalog);
            for (var chunk = 0; chunk < ChunkSet.ChunkCount; chunk++)
            {
                if (chunk == 1)
                {
                    Assert.AreNotSame(first.Chunks[chunk], second.Chunks[chunk], "chunk 1 is rebuilt");
                    Assert.AreEqual(first.Chunks[chunk].Version + 1, second.Chunks[chunk].Version, "chunk 1 version");
                }
                else
                {
                    Assert.AreSame(first.Chunks[chunk], second.Chunks[chunk], "chunk " + chunk + " is shared");
                }
            }
        }

        [Test]
        public void LevelsOnAChunkEdgeDirtyBothChunks()
        {
            // Level -3 is dense index 7, the top level of chunk 0. What it draws above its row (a roof
            // or a parapet) lands in chunk 1, so both chunks are rebuilt.
            Assert.AreEqual(7, WorldMap.LevelIndex(-3));
            var empty = LayoutWithRows(1);
            var dirty = new List<int>();
            ChunkBuilder.DirtyChunks(empty, LayoutWithRows(2, (-3, Row(10, 30))), dirty);
            CollectionAssert.AreEqual(new[] { 0, 1 }, dirty);

            // Level 7 (index 16, chunk 2) also redraws the roof of level 6 (index 15), the top level of chunk 1.
            CollectionAssert.AreEqual(new[] { 7, 6 }, StructurePlan.LevelsAffectedBy(7));
            dirty.Clear();
            ChunkBuilder.DirtyChunks(empty, LayoutWithRows(2, (7, Row(10, 30))), dirty);
            CollectionAssert.AreEqual(new[] { 1, 2 }, dirty);
        }

        [Test]
        public void RoofOfAChunkTopLevelLandsInTheNextChunk()
        {
            var catalog = TestCatalog.Instance;
            // Level 6 is dense index 15, the top of chunk 1; its roof sits above y = 24, in chunk 2.
            var layout = LayoutWithRows(1, (6, Row(10, 30)));
            var set = ChunkBuilder.Build(layout, null, AllChunks, catalog);
            var roofTop = WorldMap.FloorY(7);
            Assert.IsTrue(Boxes(set.Chunks[2]).Any(box => box.Min.Y >= roofTop && box.Max.Y <= roofTop + 1.5f), "roof and parapet in chunk 2");
            Assert.IsFalse(Boxes(set.Chunks[1]).Any(box => box.Max.Y > roofTop + 0.001f), "nothing of chunk 1 rises above its top");

            // Rebuilding chunk 2 alone keeps the roof that level 6 puts there.
            var again = ChunkBuilder.Build(layout, set, new[] { 2 }, catalog);
            Assert.AreEqual(Boxes(set.Chunks[2]).Count(), Boxes(again.Chunks[2]).Count());
        }

        static LayoutSnapshot EveryUnit(AtlasCatalog catalog)
        {
            var state = EngineApi.DeserializeState(File.ReadAllText(Path.Combine(FixturePaths.Root, "states", "state-every-unit.json")));
            return LayoutBuilder.Build(state, 1, catalog);
        }

        static void AssertOnlyRebuilt(ChunkSet before, ChunkSet after, params int[] rebuilt)
        {
            for (var chunk = 0; chunk < ChunkSet.ChunkCount; chunk++)
            {
                if (rebuilt.Contains(chunk))
                {
                    Assert.AreNotSame(before.Chunks[chunk], after.Chunks[chunk], "chunk " + chunk + " is rebuilt");
                    Assert.AreEqual(before.Chunks[chunk].Version + 1, after.Chunks[chunk].Version, "chunk " + chunk + " version");
                }
                else
                {
                    Assert.AreSame(before.Chunks[chunk], after.Chunks[chunk], "chunk " + chunk + " is kept");
                }
            }
        }

        [Test]
        public void AStateRefreshRebuildsOnlyTheChunkOfTheChangedUnit()
        {
            var catalog = TestCatalog.Instance;
            var layout = EveryUnit(catalog);

            // An office with someone inside is lit; when they leave it is closed, and its bare room takes the shade.
            var units = (UnitVisual[])layout.Units.Clone();
            var index = Array.FindIndex(units, unit => unit.Type == "office" && unit.Occupied && unit.HasInteriorSeed);
            Assert.GreaterOrEqual(index, 0, "a let office");
            units[index].Inside = true;
            units[index].Variant = UnitVariant.Occupied;
            var lit = layout.WithUnits((UnitVisual[])units.Clone(), layout.Sites);
            var set = ChunkBuilder.Build(lit, null, AllChunks, catalog);
            var chunk = ChunkSet.ChunkOfLevelIndex(WorldMap.LevelIndex(units[index].Level));
            Assert.AreNotEqual(ChunkSet.LevelsPerChunk - 1, WorldMap.LevelIndex(units[index].Level) % ChunkSet.LevelsPerChunk, "not on a chunk edge");
            var closedShade = Interior.ShadeOf(InteriorSpecs.Office, "closed");
            Assert.IsTrue(Boxes(set.Chunks[chunk]).Any(box => StartsAt(box, units[index].X) && box.Shade == 0), "drawn lit");

            units[index].Inside = false;
            units[index].Variant = UnitVariant.Empty;
            // The unit state tracker gives a new layout object with the same Version when only state changed.
            var refreshed = lit.WithUnits(units, layout.Sites);
            var next = ChunkBuilder.Update(set, lit, refreshed, new[] { units[index].Id }, catalog);

            AssertOnlyRebuilt(set, next, chunk);
            Assert.IsTrue(Boxes(next.Chunks[chunk]).Any(box => StartsAt(box, units[index].X) && box.Shade == closedShade), "drawn closed");
            Assert.AreEqual(Boxes(set.Chunks[chunk]).Count(), Boxes(next.Chunks[chunk]).Count(), "same boxes");
        }

        [Test]
        public void ARefreshWithNoChangedIdsKeepsEveryChunk()
        {
            var catalog = TestCatalog.Instance;
            var layout = EveryUnit(catalog);
            var set = ChunkBuilder.Update(null, null, layout, Array.Empty<string>(), catalog);
            var refreshed = layout.WithUnits((UnitVisual[])layout.Units.Clone(), (SiteVisual[])layout.Sites.Clone());
            Assert.AreSame(set, ChunkBuilder.Update(set, layout, refreshed, Array.Empty<string>(), catalog));
        }

        [Test]
        public void ASiteProgressChangeRebuildsNothing()
        {
            var catalog = TestCatalog.Instance;
            var layout = EveryUnit(catalog);
            var set = ChunkBuilder.Update(null, null, layout, Array.Empty<string>(), catalog);
            var sites = (SiteVisual[])layout.Sites.Clone();
            sites[0].Percent += 1;
            // Sites draw nothing yet, so their progress does not touch the chunks.
            Assert.AreSame(set, ChunkBuilder.Update(set, layout, layout.WithUnits(layout.Units, sites), new[] { sites[0].Id }, catalog));
        }

        [Test]
        public void ASiteThatCompletesRebuildsItsChunkWithoutTheFloorWall()
        {
            var catalog = TestCatalog.Instance;
            var layout = EveryUnit(catalog);
            var set = ChunkBuilder.Update(null, null, layout, Array.Empty<string>(), catalog);
            Assert.AreEqual(1, layout.Sites.Length, "every-unit has one site");
            var site = layout.Sites[0];
            var chunk = ChunkSet.ChunkOfLevelIndex(WorldMap.LevelIndex(site.Level));
            var floorWall = catalog.Find("structure/floor/day").Index;
            bool FloorWallBehindSite(ChunkData data) => Boxes(data).Any(box =>
                box.BackSprite == floorWall && box.Min.Z == 3f && box.Max.Z == 3f
                && box.Min.Y == WorldMap.FloorY(site.Level)
                && box.Min.X < site.X + site.Width && box.Max.X > site.X);
            Assert.IsTrue(FloorWallBehindSite(set.Chunks[chunk]), "the floor wall shows behind the site");

            // The site is finished: it leaves Sites and a unit with its id joins Units, under the same layout Version.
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
            var refreshed = layout.WithUnits(units, Array.Empty<SiteVisual>());
            var next = ChunkBuilder.Update(set, layout, refreshed, new[] { site.Id }, catalog);

            AssertOnlyRebuilt(set, next, chunk);
            Assert.IsFalse(FloorWallBehindSite(next.Chunks[chunk]), "no floor wall behind the new unit");
            var office = catalog.Find("units/office/empty_day").Index;
            Assert.IsTrue(Boxes(next.Chunks[chunk]).Any(box => StartsAt(box, site.X) && box.BackSprite == office), "the new office is drawn");
        }

        [Test]
        public void TallUnitsCutTheSlabsInsideThemAndShaftsDoNot()
        {
            var catalog = TestCatalog.Instance;
            var layout = EveryUnit(catalog);
            var set = ChunkBuilder.Update(null, null, layout, Array.Empty<string>(), catalog);
            var boxes = set.Chunks.SelectMany(Boxes).ToList();
            bool SlabAcross(int level, float fromX, float toX) => boxes.Any(box =>
                box.Min.Y == WorldMap.FloorY(level) && Math.Abs(box.Max.Y - box.Min.Y - Metrics.SlabHeight * WorldMap.ArtPixel) < 1e-4f
                && box.Min.Z == StructureGeometry.BuildingFrontZ && box.Max.Z == 3f && box.Min.X < toX && box.Max.X > fromX);

            var cathedral = layout.Units.First(unit => unit.Type == "cathedral");
            Assert.AreEqual(4, cathedral.Height);
            Assert.IsTrue(SlabAcross(cathedral.Level, cathedral.X, cathedral.X + cathedral.Width), "the cathedral stands on its slab");
            for (var level = cathedral.Level + 1; level < cathedral.Level + cathedral.Height; level++)
            {
                Assert.IsFalse(SlabAcross(level, cathedral.X, cathedral.X + cathedral.Width), "no slab through the cathedral at level " + level);
            }

            // The shaft stands in front of the building, so the slab runs on behind it.
            var shaft = layout.Shafts.First(item => item.X == 360);
            Assert.IsTrue(SlabAcross(2, shaft.X, shaft.X + ShaftGeometry.Width), "the slab behind the shaft");
            Assert.IsTrue(SlabAcross(2, shaft.X - 10, shaft.X), "the slab beside the shaft");
        }

        [Test]
        public void ABoxTallerThanAChunkIsCutAtTheChunkEdgesWithNoGapOrOverlap()
        {
            // From inside chunk 0 (y -40 to -8) to inside chunk 2 (y 24 to 56).
            var box = new BoxInstance { Min = new Vec3(10f, -20f, 0f), Max = new Vec3(11f, 40f, 3f), BackSprite = BoxInstance.NoSprite };
            var into = new ChunkAccumulator { Catalog = TestCatalog.Instance };
            for (var chunk = 0; chunk < ChunkSet.ChunkCount; chunk++) into.Clear(chunk);
            into.AddBox(5, 0, ChunkBatch.LayerBox, box);
            var pieces = Enumerable.Range(0, ChunkSet.ChunkCount).Select(chunk => Boxes(into.Finish(chunk, 1)).ToList()).ToList();
            CollectionAssert.AreEqual(new[] { 1, 1, 1 }, pieces.Take(3).Select(list => list.Count).ToArray());
            Assert.IsTrue(pieces.Skip(3).All(list => list.Count == 0), "nothing past chunk 2");
            Assert.AreEqual((-20f, -8f), (pieces[0][0].Min.Y, pieces[0][0].Max.Y));
            Assert.AreEqual((-8f, 24f), (pieces[1][0].Min.Y, pieces[1][0].Max.Y));
            Assert.AreEqual((24f, 40f), (pieces[2][0].Min.Y, pieces[2][0].Max.Y));

            // Only the middle chunk open: only its piece is kept.
            into.Clear(1);
            into.AddBox(5, 0, ChunkBatch.LayerBox, box);
            var middle = Boxes(into.Finish(1, 2)).ToList();
            Assert.AreEqual(1, middle.Count);
            Assert.AreEqual((-8f, 24f), (middle[0].Min.Y, middle[0].Max.Y));
        }

        /// <summary>Whether a unit box starts at a column, past the inset of its side wall.</summary>
        static bool StartsAt(BoxInstance box, int column) => Math.Abs(box.Min.X - column - UnitGeometry.WallHalf) < 1e-4f;

        static LayoutSnapshot WithTransports(int version, params TransportVisual[] transports) => new LayoutSnapshot(
            version,
            new StructureRow?[LayoutSnapshot.LevelCount],
            0,
            new byte[LayoutSnapshot.LevelCount],
            Array.Empty<UnitVisual>(),
            Array.Empty<SiteVisual>(),
            transports,
            Array.Empty<ShaftVisual>(),
            new HashSet<string>());

        static LayoutSnapshot WithSite(int version, int percent) => new LayoutSnapshot(
            version,
            new StructureRow?[LayoutSnapshot.LevelCount],
            0,
            new byte[LayoutSnapshot.LevelCount],
            Array.Empty<UnitVisual>(),
            new[] { new SiteVisual { Id = "u40", Type = "office", X = 30, Level = 6, Width = 9, Height = 1, Percent = percent } },
            Array.Empty<TransportVisual>(),
            Array.Empty<ShaftVisual>(),
            new HashSet<string>());

        static QuadInstance SiteWall(ChunkSet set) =>
            set.Chunks.SelectMany(Quads).Single(quad => quad.Origin.Z > StructureGeometry.BackZ - 0.1f);

        [Test]
        public void SiteRevealIsStampedOnTheWrappedClockAndTakenOffOnceItEnds()
        {
            var catalog = TestCatalog.Instance;
            ChunkBuilder.ForgetSites();
            try
            {
                // About 11.6 days of animation time, far past where a float of unwrapped ms is precise.
                const double now = 1_000_000_000.25;
                var set = ChunkBuilder.Build(WithSite(1, 40), null, AllChunks, catalog, now);
                Assert.AreEqual(0u, SiteWall(set).Flags & QuadInstance.Reveal, "a site seen for the first time does not rise");

                set = ChunkBuilder.Build(WithSite(2, 44), set, AllChunks, catalog, now);
                var wall = SiteWall(set);
                Assert.AreNotEqual(0u, wall.Flags & QuadInstance.Reveal, "a new stage rises");
                Assert.AreEqual(ConstructionReveal.WrapClock(now), wall.StartMs, "stamped on the wrapped reveal clock");
                Assert.Less(wall.StartMs, (float)ConstructionReveal.ClockPeriodMs);

                var due = new bool[ChunkSet.ChunkCount];
                Assert.IsFalse(ChunkBuilder.DueReveals(now + 100, due), "still rising");
                var end = now + ConstructionReveal.RunDurationMs(9);
                var chunk = ChunkSet.ChunkOfLevelIndex(WorldMap.LevelIndex(6));

                // Another chunk's rebuild after the end keeps the reveal for the site's own chunk.
                var other = chunk == 0 ? 1 : 0;
                set = ChunkBuilder.Build(WithSite(2, 44), set, new[] { other }, catalog, end);
                Assert.IsTrue(ChunkBuilder.DueReveals(end, due), "the rise has ended");
                CollectionAssert.AreEqual(Enumerable.Range(0, ChunkSet.ChunkCount).Select(c => c == chunk), due, "only the site's chunk");
                Assert.IsFalse(ChunkBuilder.DueReveals(end, new bool[ChunkSet.ChunkCount]), "an ended reveal is marked once");
                set = ChunkBuilder.Build(WithSite(2, 44), set, new[] { chunk }, catalog, end);
                Assert.AreEqual(0u, SiteWall(set).Flags & QuadInstance.Reveal, "the rebuilt wall has no reveal");
                Assert.IsFalse(ChunkBuilder.DueReveals(end + 1e9, new bool[ChunkSet.ChunkCount]), "nothing left to take off");
            }
            finally
            {
                ChunkBuilder.ForgetSites();
            }
        }

        [Test]
        public void StairsAndEscalatorsAreQuadsOutsideTheBuilding()
        {
            var catalog = TestCatalog.Instance;
            var stairs = new TransportVisual { Id = "t1", Type = 0, X = 4, Level = 2 };
            var escalator = new TransportVisual { Id = "t2", Type = 1, X = 20, Level = 3 };
            var set = ChunkBuilder.Build(WithTransports(1, stairs, escalator), null, AllChunks, catalog);
            var quads = set.Chunks.SelectMany(Quads).Where(quad => quad.Origin.Z == TransportGeometry.Z).ToList();
            Assert.AreEqual(2, quads.Count);
            // Outside the building, with a gap behind the quad for the people on the flight.
            Assert.Less(TransportGeometry.Z, StructureGeometry.BuildingFrontZ);

            // Stairs: the 72 by 60 sprite one column left of the footprint, from 5 pixels above the floor
            // of its level up past the slab of the level above (planTransport's margins and slab lift).
            // The day sprite in the low 16 bits, the night one in the high 16 bits, blended by the shader.
            var stairsSprite = catalog.Find("transport/stairs/day");
            var stairsNight = catalog.Find("transport/stairs/night");
            var stairsQuad = quads.Single(quad => (quad.Sprite & 0xFFFF) == stairsSprite.Index && quad.Size.X == 6f);
            Assert.AreEqual((uint)stairsNight.Index, stairsQuad.Sprite >> QuadInstance.NightSpriteShift, "stairs night sprite");
            Assert.AreNotEqual(0u, stairsQuad.Flags & QuadInstance.NightSprite, "stairs blend day and night");
            Assert.AreEqual(3f, stairsQuad.Origin.X, 1e-5f);
            Assert.AreEqual(WorldMap.FloorY(2) + 5f / 12f, stairsQuad.Origin.Y, 1e-5f);
            Assert.AreEqual(5f, stairsQuad.Size.Y, 1e-5f);

            // Escalator: frame 1 of its sprite over its footprint, 8 columns and two floors.
            var escalatorSprite = catalog.Find("transport/escalator/day_01");
            var escalatorQuad = quads.Single(quad => (quad.Sprite & 0xFFFF) == escalatorSprite.Index && quad.Size.X == 8f);
            Assert.AreEqual((uint)catalog.Find("transport/escalator/night_01").Index, escalatorQuad.Sprite >> QuadInstance.NightSpriteShift, "escalator night sprite");
            Assert.AreNotEqual(0u, escalatorQuad.Flags & QuadInstance.NightSprite, "escalators blend day and night");
            Assert.AreEqual(20f, escalatorQuad.Origin.X, 1e-5f);
            Assert.AreEqual(WorldMap.FloorY(3), escalatorQuad.Origin.Y, 1e-5f);
            Assert.AreEqual(8f, escalatorQuad.Size.Y, 1e-5f);
        }

        [Test]
        public void AnAddedTransportDirtiesItsChunk()
        {
            var before = WithTransports(1);
            var after = WithTransports(2, new TransportVisual { Id = "t1", Type = 0, X = 4, Level = 20 });
            var dirty = new List<int>();
            ChunkBuilder.DirtyChunks(before, after, dirty);
            CollectionAssert.Contains(dirty, ChunkSet.ChunkOfLevelIndex(WorldMap.LevelIndex(20)));
        }

        [Test]
        public void HundredFloorDrawsItsThreeStairs()
        {
            var catalog = TestCatalog.Instance;
            var state = EngineApi.DeserializeState(File.ReadAllText(Path.Combine(FixturePaths.Root, "states", "state-hundred-floor.json")));
            var layout = LayoutBuilder.Build(state, 1, catalog);
            var set = ChunkBuilder.Build(layout, null, AllChunks, catalog);
            var quads = set.Chunks.SelectMany(Quads).Where(quad => quad.Origin.Z == TransportGeometry.Z).ToList();
            Assert.AreEqual(layout.Transports.Length, quads.Count);
            Assert.GreaterOrEqual(quads.Count, 3);
        }

        internal static IEnumerable<BoxInstance> Boxes(ChunkData chunk) =>
            chunk.Batches.Where(batch => batch.Kind == MeshKind.Box).SelectMany(batch => batch.Boxes.Take(batch.Count));

        internal static IEnumerable<QuadInstance> Quads(ChunkData chunk) =>
            chunk.Batches.Where(batch => batch.Kind == MeshKind.Quad).SelectMany(batch => batch.Quads.Take(batch.Count));
    }
}
