using System.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class ShaftGeometryTests
    {
        static ShaftVisual Shaft(byte type, int x, int bottom, int top) => new ShaftVisual
        {
            Id = "s1",
            Type = type,
            X = x,
            Bottom = bottom,
            Top = top,
            Stops = new int[0],
        };

        static ChunkAccumulator OpenAll()
        {
            var into = new ChunkAccumulator { Catalog = TestCatalog.Instance };
            for (var chunk = 0; chunk < ChunkSet.ChunkCount; chunk++) into.Clear(chunk);
            return into;
        }

        [Test]
        public void StandardShaftIsAGrayClosedBoxFourColumnsWide()
        {
            var into = OpenAll();
            ShaftGeometry.AddPlain(Shaft(0, 100, 2, 4), into);
            var box = Enumerable.Range(0, ChunkSet.ChunkCount).SelectMany(chunk => ChunkBuilderTests.Boxes(into.Finish(chunk, 1))).Single();
            Assert.AreEqual(new Vec3(100f, WorldMap.FloorY(2), 0f), box.Min);
            Assert.AreEqual(new Vec3(104f, WorldMap.FloorY(5), 3f), box.Max);
            Assert.AreEqual(BoxInstance.Rgba(0x6f, 0x74, 0x80), box.SideColor);
            Assert.AreEqual(BoxInstance.NoSprite, box.BackSprite);
            Assert.AreEqual(0u, box.Flags & BoxInstance.OpenFront, "closed");
        }

        [Test]
        public void ExpressShaftIsSixColumnsWide()
        {
            var into = OpenAll();
            ShaftGeometry.AddPlain(Shaft(2, 200, 2, 3), into);
            var box = Enumerable.Range(0, ChunkSet.ChunkCount).SelectMany(chunk => ChunkBuilderTests.Boxes(into.Finish(chunk, 1))).Single();
            Assert.AreEqual(206f, box.Max.X);
        }

        [Test]
        public void AShaftAcrossAChunkEdgeIsCutIntoOnePiecePerChunkWithNoGap()
        {
            // Levels 2 to 10 are dense indices 11 to 19: chunk 1 (to index 15, level 6) and chunk 2.
            var into = OpenAll();
            ShaftGeometry.AddPlain(Shaft(0, 100, 2, 10), into);
            var pieces = Enumerable.Range(0, ChunkSet.ChunkCount).Select(chunk => ChunkBuilderTests.Boxes(into.Finish(chunk, 1)).ToList()).ToList();
            Assert.AreEqual(1, pieces[1].Count);
            Assert.AreEqual(1, pieces[2].Count);
            Assert.AreEqual(2, pieces.Sum(list => list.Count), "only chunks 1 and 2");
            Assert.AreEqual(WorldMap.FloorY(2), pieces[1][0].Min.Y);
            Assert.AreEqual(ChunkSet.TopY(1), pieces[1][0].Max.Y);
            Assert.AreEqual(ChunkSet.BottomY(2), pieces[2][0].Min.Y);
            Assert.AreEqual(WorldMap.FloorY(11), pieces[2][0].Max.Y);
        }
    }
}
