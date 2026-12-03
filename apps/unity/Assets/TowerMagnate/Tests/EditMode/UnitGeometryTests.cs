using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class UnitGeometryTests
    {
        static List<List<BoxInstance>> BoxesByChunk(ChunkAccumulator into) =>
            Enumerable.Range(0, ChunkSet.ChunkCount).Select(chunk => ChunkBuilderTests.Boxes(into.Finish(chunk, 1)).ToList()).ToList();

        static ChunkAccumulator OpenAll(AtlasCatalog catalog)
        {
            var into = new ChunkAccumulator { Catalog = catalog };
            for (var chunk = 0; chunk < ChunkSet.ChunkCount; chunk++) into.Clear(chunk);
            return into;
        }

        static UnitVisual Unit(string type, int x, int level, int width, int height) => new UnitVisual
        {
            Id = "u1",
            Type = type,
            X = x,
            Level = level,
            Width = width,
            Height = height,
            Variant = UnitVariant.Empty,
        };

        [Test]
        public void BoxSpansFootprintAndFloors()
        {
            var catalog = TestCatalog.Instance;
            var unit = Unit("security", 40, 5, 16, 1);
            var sprites = UnitPlan.SpritesOf(unit, catalog);
            Assert.IsFalse(sprites.Day.IsNone);
            var into = OpenAll(catalog);
            UnitGeometry.Add(unit, sprites, into);

            var boxes = BoxesByChunk(into).SelectMany(list => list).ToList();
            Assert.AreEqual(1, boxes.Count, "one box per unit");
            var box = boxes[0];
            var floorY = WorldMap.FloorY(5);
            Assert.AreEqual(new Vec3(40f, floorY, 0f), box.Min);
            Assert.AreEqual(new Vec3(56f, floorY + 4f, 3f), box.Max);
            Assert.AreEqual(sprites.Day.Index, box.BackSprite);
            Assert.AreEqual(sprites.Night.Index, box.NightSprite);
            Assert.AreNotEqual(0u, box.Flags & BoxInstance.OpenFront, "open front");
            Assert.AreEqual(BoxInstance.SpriteOn(BoxInstance.FaceBack), box.Flags & 0xFF00u, "the sprite is on the back wall only");
        }

        [Test]
        public void TwoFloorUnitIsEightUnitsTall()
        {
            var catalog = TestCatalog.Instance;
            var unit = Unit("cinema", 100, 2, 31, 2);
            var into = OpenAll(catalog);
            UnitGeometry.Add(unit, UnitPlan.SpritesOf(unit, catalog), into);
            var box = BoxesByChunk(into).SelectMany(list => list).Single();
            Assert.AreEqual(WorldMap.FloorY(2), box.Min.Y);
            Assert.AreEqual(WorldMap.FloorY(2) + 8f, box.Max.Y);
            Assert.AreEqual(131f, box.Max.X);

            // Level -3 is the top of chunk 0 and level -2 the bottom of chunk 1: the room stays whole, in the chunk of its floor.
            var straddling = Unit("cinema", 100, -3, 31, 2);
            into = OpenAll(catalog);
            UnitGeometry.Add(straddling, UnitPlan.SpritesOf(straddling, catalog), into);
            var chunks = BoxesByChunk(into);
            Assert.AreEqual(1, chunks[0].Count, "whole in chunk 0");
            Assert.IsTrue(chunks.Skip(1).All(list => list.Count == 0), "nothing in the chunks above");
            Assert.AreEqual(WorldMap.FloorY(-3) + 8f, chunks[0][0].Max.Y);
        }

        [Test]
        public void SideColorComesFromTheSpriteEdges()
        {
            // A 6 by 2 frame at (1, 1) of an 8 by 4 atlas. Frame column 0 is clear, so the leftmost opaque
            // column is frame column 1; the rightmost is frame column 5. The columns between are another color.
            const string json = "{\"frames\":{"
                + "\"structure/floor/day\":{\"frame\":{\"x\":0,\"y\":0,\"w\":1,\"h\":1}},"
                + "\"units/security/occupied_day\":{\"frame\":{\"x\":1,\"y\":1,\"w\":6,\"h\":2}}}}";
            var catalog = AtlasCatalog.Parse(new[] { ("units", json, 8, 4) });
            var clear = BoxInstance.Rgba(0, 0, 0, 0);
            var middle = BoxInstance.Rgba(255, 255, 255);
            var left = BoxInstance.Rgba(100, 20, 0);
            var leftTop = BoxInstance.Rgba(120, 40, 0);
            var right = BoxInstance.Rgba(0, 60, 200);
            var pixels = new uint[8 * 4];
            for (var i = 0; i < pixels.Length; i++) pixels[i] = clear;
            // Rows bottom-up as Texture2D.GetPixels32 gives them: frame rows y 1 and 2 from the top are rows 2 and 1.
            for (var row = 1; row <= 2; row++)
            {
                for (var column = 3; column <= 5; column++) pixels[row * 8 + column] = middle;
                pixels[row * 8 + 6] = right;
            }
            pixels[1 * 8 + 2] = left;
            pixels[2 * 8 + 2] = leftTop;

            var edged = catalog.WithEdgeColors(new[] { catalog.EdgeColorsOf(0, pixels) });
            var sprite = edged.Find("units/security/occupied_day");
            // (100 + 120 + 0 + 0) / 4, (20 + 40 + 60 + 60) / 4, (0 + 0 + 200 + 200) / 4.
            Assert.AreEqual(BoxInstance.Rgba(55, 45, 100).ToString("x8"), edged.EdgeColor(sprite).ToString("x8"));

            var unit = Unit("security", 10, 3, 16, 1);
            unit.Occupied = true;
            unit.Variant = UnitVariant.Occupied;
            var sprites = UnitPlan.SpritesOf(unit, edged);
            Assert.AreEqual(sprite.Index, sprites.Day.Index);
            var into = OpenAll(edged);
            UnitGeometry.Add(unit, sprites, into);
            var box = BoxesByChunk(into).SelectMany(list => list).Single();
            Assert.AreEqual(edged.EdgeColor(sprite), box.SideColor, "side walls, floor and ceiling take the edge color");
        }
    }
}
