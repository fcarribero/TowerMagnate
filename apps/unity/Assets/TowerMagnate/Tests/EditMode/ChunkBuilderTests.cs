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

        internal static IEnumerable<BoxInstance> Boxes(ChunkData chunk) =>
            chunk.Batches.Where(batch => batch.Kind == MeshKind.Box).SelectMany(batch => batch.Boxes.Take(batch.Count));

        internal static IEnumerable<QuadInstance> Quads(ChunkData chunk) =>
            chunk.Batches.Where(batch => batch.Kind == MeshKind.Quad).SelectMany(batch => batch.Quads.Take(batch.Count));
    }
}
