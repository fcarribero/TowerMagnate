using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class ShaftGeometryTests
    {
        static ShaftVisual Shaft(byte type, int x, int bottom, int top, params int[] stops) => new ShaftVisual
        {
            Id = "s1",
            Type = type,
            X = x,
            Bottom = bottom,
            Top = top,
            Stops = stops,
        };

        /// <summary>A layout with floor built over every column of the given levels and nothing else.</summary>
        static LayoutSnapshot Built(params int[] levels)
        {
            var rows = new StructureRow?[LayoutSnapshot.LevelCount];
            var full = new string('f', WorldMap.Columns);
            foreach (var level in levels) rows[WorldMap.LevelIndex(level)] = new StructureRow(full);
            return new LayoutSnapshot(1, rows, 0, new byte[LayoutSnapshot.LevelCount], Array.Empty<UnitVisual>(), Array.Empty<SiteVisual>(),
                Array.Empty<TransportVisual>(), Array.Empty<ShaftVisual>(), new HashSet<string>());
        }

        static ChunkAccumulator OpenAll()
        {
            var into = new ChunkAccumulator { Catalog = TestCatalog.Instance };
            for (var chunk = 0; chunk < ChunkSet.ChunkCount; chunk++) into.Clear(chunk);
            return into;
        }

        static List<ChunkData> Finish(ChunkAccumulator into) =>
            Enumerable.Range(0, ChunkSet.ChunkCount).Select(chunk => into.Finish(chunk, 1)).ToList();

        static uint SpriteIndex(string id) => TestCatalog.Instance.Find(id).Index;

        static bool IsSide(BoxInstance box) => box.Min.X == box.Max.X;

        [Test]
        public void ExpressShaftIsSixColumnsWide()
        {
            var into = OpenAll();
            ShaftGeometry.AddDetailed(Shaft(2, 200, 2, 3, 2, 3), Built(2, 3), into);
            var boxes = Finish(into).SelectMany(ChunkBuilderTests.Boxes).ToList();
            var sides = boxes.Where(IsSide).Select(box => box.Min.X).OrderBy(x => x).ToArray();
            CollectionAssert.AreEqual(new[] { 200f, 206f }, sides);
            foreach (var wall in boxes.Where(box => !IsSide(box)))
            {
                Assert.AreEqual(200f, wall.Min.X);
                Assert.AreEqual(206f, wall.Max.X, "48 art pixels");
            }
            foreach (var landing in Finish(OpenAllWith(Shaft(2, 200, 2, 3, 2, 3), Built(2, 3))).SelectMany(ChunkBuilderTests.Quads))
            {
                Assert.AreEqual(6f, landing.Size.X);
            }
        }

        static ChunkAccumulator OpenAllWith(ShaftVisual shaft, LayoutSnapshot layout)
        {
            var into = OpenAll();
            ShaftGeometry.AddDetailed(shaft, layout, into);
            return into;
        }

        [Test]
        public void ShaftSpanningTwoChunksIsCutAtTheChunkEdge()
        {
            // Levels 2 to 10 are dense indices 11 to 19: chunk 1 (to index 15, level 6) and chunk 2.
            var chunks = Finish(OpenAllWith(Shaft(0, 100, 2, 10, 2, 10), Built(2, 3, 4, 5, 6, 7, 8, 9, 10)));
            var sides = chunks.Select(chunk => ChunkBuilderTests.Boxes(chunk).Where(IsSide).ToList()).ToList();
            Assert.AreEqual(2, sides[1].Count, "both side walls in chunk 1");
            Assert.AreEqual(2, sides[2].Count, "both side walls in chunk 2");
            Assert.AreEqual(4, sides.Sum(list => list.Count), "only chunks 1 and 2");
            Assert.AreEqual(WorldMap.FloorY(1), sides[1][0].Min.Y, "the side walls reach down around the pit");
            Assert.AreEqual(ChunkSet.TopY(1), sides[1][0].Max.Y);
            Assert.AreEqual(ChunkSet.BottomY(2), sides[2][0].Min.Y);
            Assert.AreEqual(WorldMap.FloorY(11), sides[2][0].Max.Y);

            // Each level's back wall goes to its own chunk, the pit under level 2 (level 1) to chunk 1
            // and the machine room over level 10 (level 11) to chunk 2.
            var walls = chunks.Select(chunk => ChunkBuilderTests.Boxes(chunk).Where(box => !IsSide(box)).ToList()).ToList();
            Assert.AreEqual(5 + 1, walls[1].Count, "levels 2 to 6 and the pit");
            Assert.AreEqual(4 + 1, walls[2].Count, "levels 7 to 10 and the machine room");
            Assert.AreEqual(9 + 2, walls.Sum(list => list.Count), "nothing in any other chunk");
            Assert.AreEqual(2, chunks.Sum(chunk => ChunkBuilderTests.Quads(chunk).Count()), "a hall door frame at each of the two stops");
        }

        [Test]
        public void BackWallFollowsThePlan()
        {
            // Level 3 has nothing built behind it: brick. Level 2 is a backed stop: see-through body
            // with a hall door frame at the front. Level 4 is backed but no stop: plain body.
            var chunks = Finish(OpenAllWith(Shaft(0, 100, 2, 4, 2), Built(2, 4)));
            var walls = chunks.SelectMany(ChunkBuilderTests.Boxes).Where(box => !IsSide(box)).OrderBy(box => box.Min.Y).ToList();
            var prefix = "transport/standard-shaft/";
            CollectionAssert.AreEqual(
                new[] { "bottom", "body-open", "brick", "body", "top" }.Select(name => SpriteIndex(prefix + name)).ToArray(),
                walls.Select(box => box.BackSprite).ToArray());
            Assert.AreEqual(WorldMap.FloorY(2) - WorldMap.FloorHeight, walls[0].Min.Y, "the pit hangs under the bottom level");
            Assert.AreEqual(WorldMap.FloorY(2), walls[1].Min.Y);
            Assert.AreEqual(WorldMap.FloorY(4) + WorldMap.FloorHeight, walls[4].Min.Y, "the machine room stands over the top level");
            foreach (var wall in walls)
            {
                Assert.AreEqual(ShaftGeometry.BackWallZ, wall.Min.Z);
                Assert.AreEqual(ShaftGeometry.BackWallZ, wall.Max.Z);
                Assert.AreEqual(100f, wall.Min.X);
                Assert.AreEqual(104f, wall.Max.X);
                Assert.AreNotEqual(0u, wall.Flags & BoxInstance.SpriteOn(BoxInstance.FaceFront), "the sprite faces the camera");
            }

            var landing = chunks.SelectMany(ChunkBuilderTests.Quads).Single();
            Assert.AreEqual(SpriteIndex(prefix + "landing"), landing.Sprite);
            Assert.AreEqual(new Vec3(100f, WorldMap.FloorY(2), ShaftGeometry.LandingZ), landing.Origin);

            foreach (var side in chunks.SelectMany(ChunkBuilderTests.Boxes).Where(IsSide))
            {
                Assert.AreEqual(StructureGeometry.FrontZ, side.Min.Z);
                Assert.AreEqual(StructureGeometry.BackZ, side.Max.Z);
                Assert.AreEqual(ShaftGeometry.Gray, side.SideColor);
            }
        }
    }
}
