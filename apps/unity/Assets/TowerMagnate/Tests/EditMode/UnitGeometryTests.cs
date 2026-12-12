using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class UnitGeometryTests
    {
        const float Tolerance = 1e-4f;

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

        /// <summary>The room box: the one that is not a solid wall.</summary>
        static bool IsRoom(BoxInstance box) => (box.Flags & BoxInstance.ClosedSolid) == 0;

        static BoxInstance OnlyBox(UnitVisual unit, AtlasCatalog catalog)
        {
            var into = OpenAll(catalog);
            UnitGeometry.Add(unit, UnitPlan.SpritesOf(unit, catalog), into);
            return BoxesByChunk(into).SelectMany(list => list).Where(IsRoom).Single();
        }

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
            Assert.AreEqual(3, boxes.Count, "a room and its two side walls");
            var box = boxes.Single(IsRoom);
            var floorY = WorldMap.FloorY(5);
            // The footprint and floors, pulled in by the walls at the sides and by UnitGeometry.Inset at the top.
            Assert.AreEqual(40f, box.Min.X, UnitGeometry.WallHalf + Tolerance);
            Assert.AreEqual(56f, box.Max.X, UnitGeometry.WallHalf + Tolerance);
            Assert.AreEqual(floorY, box.Min.Y);
            Assert.AreEqual(floorY + 4f, box.Max.Y, UnitGeometry.Inset + Tolerance);
            Assert.AreEqual(0f, box.Min.Z);
            Assert.AreEqual(3f, box.Max.Z);
            Assert.AreEqual(sprites.Day.Index, box.BackSprite);
            Assert.AreEqual(sprites.Night.Index, box.NightSprite);
            Assert.AreNotEqual(0u, box.Flags & BoxInstance.OpenFront, "open front");
            Assert.AreEqual(BoxInstance.SpriteOn(BoxInstance.FaceBack), box.Flags & 0xFF00u, "the sprite is on the back wall only");
        }

        [Test]
        public void WallsFillTheSidesSoNeighboursShareAWallTwoArtPixelsThick()
        {
            var catalog = TestCatalog.Instance;
            var into = OpenAll(catalog);
            var unit = Unit("security", 40, 5, 16, 1);
            UnitGeometry.Add(unit, UnitPlan.SpritesOf(unit, catalog), into);
            var walls = BoxesByChunk(into).SelectMany(list => list).Where(box => !IsRoom(box)).OrderBy(box => box.Min.X).ToList();
            Assert.AreEqual(2, walls.Count);
            Assert.AreEqual((40f, 40f + UnitGeometry.WallHalf), (walls[0].Min.X, walls[0].Max.X), "the left wall from the footprint's edge");
            Assert.AreEqual((56f - UnitGeometry.WallHalf, 56f), (walls[1].Min.X, walls[1].Max.X), "the right wall up to the footprint's edge");
            foreach (var wall in walls)
            {
                Assert.AreEqual(StructureGeometry.FrontZ, wall.Min.Z);
                Assert.AreEqual(StructureGeometry.BackZ, wall.Max.Z);
                Assert.AreEqual(StructureGeometry.WallSide, wall.SideColor);
                Assert.AreEqual(BoxInstance.NoSprite, wall.BackSprite);
            }
        }

        [Test]
        public void BoxIsInsetSoItSharesNoPlaneWithTheSlabAboveOrItsNeighbours()
        {
            var box = OnlyBox(Unit("security", 40, 5, 16, 1), TestCatalog.Instance);
            Assert.AreEqual(0.01f, UnitGeometry.Inset);
            Assert.AreEqual(40f + UnitGeometry.WallHalf, box.Min.X, Tolerance, "left wall inside the footprint");
            Assert.AreEqual(56f - UnitGeometry.WallHalf, box.Max.X, Tolerance, "right wall inside the footprint");
            Assert.AreEqual(WorldMap.FloorY(6) - UnitGeometry.Inset, box.Max.Y, Tolerance, "ceiling under the slab of level 6");
            Assert.AreEqual(WorldMap.FloorY(5), box.Min.Y, "the floor stays on the slab");
        }

        [Test]
        public void TwoFloorUnitIsEightUnitsTall()
        {
            var catalog = TestCatalog.Instance;
            var box = OnlyBox(Unit("cinema", 100, 2, 31, 2), catalog);
            Assert.AreEqual(WorldMap.FloorY(2), box.Min.Y);
            Assert.AreEqual(WorldMap.FloorY(2) + 8f, box.Max.Y, UnitGeometry.Inset + Tolerance);
            Assert.AreEqual(131f, box.Max.X, UnitGeometry.WallHalf + Tolerance);

            // Level -3 is the top of chunk 0 and level -2 the bottom of chunk 1: the room stays whole, in the chunk of its floor.
            var straddling = Unit("cinema", 100, -3, 31, 2);
            var into = OpenAll(catalog);
            UnitGeometry.Add(straddling, UnitPlan.SpritesOf(straddling, catalog), into);
            var chunks = BoxesByChunk(into);
            Assert.AreEqual(3, chunks[0].Count, "whole in chunk 0, with its walls");
            Assert.IsTrue(chunks.Skip(1).All(list => list.Count == 0), "nothing in the chunks above");
            Assert.AreEqual(WorldMap.FloorY(-3) + 8f, chunks[0].Single(IsRoom).Max.Y, UnitGeometry.Inset + Tolerance);
        }

        [Test]
        public void SideColorComesFromTheSpriteEdges()
        {
            // A 10 by 8 frame filling a 10 by 8 atlas. Column 0 is clear and columns 1 and 8 are a black
            // outline, so the sampled columns are 3 and 6 (two in from the first and last opaque column).
            // Rows 2 to 5 are sampled (25% to 75% of the height); rows 0, 1, 6 and 7 are a band of another
            // color. Column 3 holds one prop pixel, column 6 one dark pixel that is skipped: the median is the wall.
            const string json = "{\"frames\":{"
                + "\"structure/floor/day\":{\"frame\":{\"x\":0,\"y\":0,\"w\":1,\"h\":1}},"
                + "\"units/security/closed_day\":{\"frame\":{\"x\":0,\"y\":0,\"w\":10,\"h\":8}}}}";
            var catalog = AtlasCatalog.Parse(new[] { ("units", json, 10, 8) });
            var clear = BoxInstance.Rgba(0, 0, 0, 0);
            var outline = BoxInstance.Rgba(0, 0, 0);
            var wall = BoxInstance.Rgba(150, 120, 90);
            var band = BoxInstance.Rgba(250, 250, 250);
            var prop = BoxInstance.Rgba(20, 200, 20);
            var dark = BoxInstance.Rgba(10, 10, 10);
            var pixels = new uint[10 * 8];
            // Frame rows count from the top; Texture2D.GetPixels32 rows count from the bottom.
            void Set(int column, int frameRow, uint color) => pixels[(7 - frameRow) * 10 + column] = color;
            for (var row = 0; row < 8; row++)
            {
                Set(0, row, clear);
                Set(1, row, outline);
                Set(8, row, outline);
                Set(9, row, clear);
                for (var column = 2; column <= 7; column++) Set(column, row, row >= 2 && row <= 5 ? wall : band);
            }
            Set(3, 4, prop);
            Set(6, 3, dark);

            var colors = new[] { catalog.EdgeColorsOf(0, pixels) };
            var edged = catalog.WithEdgeColors(colors);
            var sprite = edged.Find("units/security/closed_day");
            Assert.AreEqual(wall.ToString("x8"), edged.EdgeColor(sprite).ToString("x8"));
            colors[0][sprite.Index] = 0;
            Assert.AreEqual(wall, edged.EdgeColor(sprite), "the catalog keeps its own copy");

            // An empty security office is drawn closed.
            var unit = Unit("security", 10, 3, 16, 1);
            var sprites = UnitPlan.SpritesOf(unit, edged);
            Assert.AreEqual(sprite.Index, sprites.Day.Index);
            var into = OpenAll(edged);
            UnitGeometry.Add(unit, sprites, into);
            var box = BoxesByChunk(into).SelectMany(list => list).Single(IsRoom);
            Assert.AreEqual(edged.EdgeColor(sprite), box.SideColor, "side walls, floor and ceiling take the edge color");
        }

        [Test]
        public void EdgeColorFallsBackToTheAverageOpaqueColorOfTheSprite()
        {
            // A 4 by 4 frame of dark pixels: every sampled pixel is under the luminance cut, so the edge
            // color is the average of the opaque pixels of the whole frame.
            const string json = "{\"frames\":{\"units/a/empty_day\":{\"frame\":{\"x\":0,\"y\":0,\"w\":4,\"h\":4}}}}";
            var catalog = AtlasCatalog.Parse(new[] { ("units", json, 4, 4) });
            var pixels = new uint[16];
            for (var i = 0; i < pixels.Length; i++) pixels[i] = i % 2 == 0 ? BoxInstance.Rgba(20, 30, 10) : BoxInstance.Rgba(30, 10, 20);
            pixels[0] = BoxInstance.Rgba(255, 255, 255, 0);
            var edged = catalog.WithEdgeColors(new[] { catalog.EdgeColorsOf(0, pixels) });
            // 7 pixels of (20, 30, 10) and 8 of (30, 10, 20): (25.3, 19.3, 15.3) rounded.
            Assert.AreEqual(BoxInstance.Rgba(25, 19, 15).ToString("x8"), edged.EdgeColor(edged.Find("units/a/empty_day")).ToString("x8"));
        }
    }
}
