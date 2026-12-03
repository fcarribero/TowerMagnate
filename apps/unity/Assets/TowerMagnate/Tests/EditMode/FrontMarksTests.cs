using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class FrontMarksTests
    {
        const float Tolerance = 1e-4f;

        /// <summary>A quad with the id of its sprite (atlas of its batch).</summary>
        internal readonly struct Mark
        {
            public readonly string Sprite;
            public readonly QuadInstance Quad;

            public Mark(string sprite, QuadInstance quad)
            {
                Sprite = sprite;
                Quad = quad;
            }
        }

        static List<Mark> MarksOf(UnitVisual unit, bool checker = false)
        {
            var catalog = TestCatalog.Instance;
            var into = new ChunkAccumulator { Catalog = catalog };
            for (var chunk = 0; chunk < ChunkSet.ChunkCount; chunk++) into.Clear(chunk);
            FrontMarks.Add(UnitPlan.WithMarks(unit), into, checker);
            return MarksIn(into, catalog);
        }

        internal static List<Mark> MarksIn(ChunkAccumulator into, AtlasCatalog catalog)
        {
            var marks = new List<Mark>();
            for (var chunk = 0; chunk < ChunkSet.ChunkCount; chunk++)
            {
                foreach (var batch in into.Finish(chunk, 1).Batches.Where(b => b.Kind == MeshKind.Quad))
                {
                    for (var i = 0; i < batch.Count; i++)
                    {
                        var quad = batch.Quads[i];
                        marks.Add(new Mark(catalog.IdOf(new SpriteRef((ushort)batch.Atlas, (ushort)quad.Sprite)), quad));
                    }
                }
            }
            return marks;
        }

        static UnitVisual Unit(string type, int width, UnitVariant variant = UnitVariant.Empty, bool occupied = false, bool listed = true) => new UnitVisual
        {
            Id = "u7",
            Type = type,
            X = 40,
            Level = 6,
            Width = width,
            Height = 1,
            Variant = variant,
            Occupied = occupied,
            Listed = listed,
        };

        static void AssertSticker(Mark mark, UnitVisual unit, int pixelWidth, int pixelHeight)
        {
            // Half size, centred over the footprint above the slab: unitLayer.ts showSticker.
            var width = pixelWidth / 2;
            var height = pixelHeight / 2;
            var left = unit.X * 8 + (int)System.Math.Floor((unit.Width * 8 - width) / 2.0 + 0.5);
            var top = (int)System.Math.Floor((unit.Height * 32 - 3 - height) / 2.0 + 0.5);
            var floorTop = WorldMap.FloorY(unit.Level) + unit.Height * WorldMap.FloorHeight;
            Assert.AreEqual(left * WorldMap.ArtPixel, mark.Quad.Origin.X, Tolerance, "sticker x");
            Assert.AreEqual(floorTop - (top + height) * WorldMap.ArtPixel, mark.Quad.Origin.Y, Tolerance, "sticker y");
            Assert.AreEqual(width * WorldMap.ArtPixel, mark.Quad.Size.X, Tolerance, "sticker width");
            Assert.AreEqual(height * WorldMap.ArtPixel, mark.Quad.Size.Y, Tolerance, "sticker height");
            Assert.LessOrEqual(mark.Quad.Origin.Z, StructureGeometry.FrontZ, "on the tower front");
            Assert.Greater(mark.Quad.Origin.Z, -0.1f, "on the tower front");
        }

        [Test]
        public void ForRentTapeOnListedEmptyOffice()
        {
            var office = Unit("office", 9);
            var marks = MarksOf(office);
            Assert.AreEqual(1, marks.Count);
            Assert.AreEqual("effects/for-rent/sticker", marks[0].Sprite);
            AssertSticker(marks[0], office, 120, 64);

            CollectionAssert.IsEmpty(MarksOf(Unit("office", 9, listed: false)), "an office taken off the market has no tape");
            CollectionAssert.IsEmpty(MarksOf(Unit("office", 9, UnitVariant.Occupied, occupied: true)), "a rented office has no tape");
            CollectionAssert.IsEmpty(MarksOf(Unit("single-room", 4)), "hotel rooms get no tape");
        }

        [Test]
        public void ForSaleTapeOnListedCondo()
        {
            var condo = Unit("condo", 16);
            var marks = MarksOf(condo);
            Assert.AreEqual(1, marks.Count);
            Assert.AreEqual("effects/for-sale/sticker", marks[0].Sprite);
            AssertSticker(marks[0], condo, 120, 64);
            CollectionAssert.IsEmpty(MarksOf(Unit("condo", 16, UnitVariant.Occupied, occupied: true)), "a sold condo has no tape");
        }

        [Test]
        public void GarbageBagsWhenDirty()
        {
            var venue = Unit("fast-food", 16, UnitVariant.Occupied, occupied: true);
            venue.Garbage = 4;
            var marks = MarksOf(venue);
            Assert.AreEqual(1, marks.Count);
            Assert.AreEqual("effects/garbage/pile_4", marks[0].Sprite);
            // unitLayer.ts showGarbage: centred at GARBAGE_PILE_POSITION of the width, its bottom on the floor above the slab.
            var left = venue.X * 8 + (int)System.Math.Floor(venue.Width * 8 * 0.75 - 26 / 2.0 + 0.5);
            Assert.AreEqual(left * WorldMap.ArtPixel, marks[0].Quad.Origin.X, Tolerance, "pile x");
            Assert.AreEqual(WorldMap.FloorY(venue.Level) + 3 * WorldMap.ArtPixel, marks[0].Quad.Origin.Y, Tolerance, "pile y");
            Assert.AreEqual(26 * WorldMap.ArtPixel, marks[0].Quad.Size.X, Tolerance);
            Assert.AreEqual(20 * WorldMap.ArtPixel, marks[0].Quad.Size.Y, Tolerance);

            venue.Garbage = 40;
            Assert.AreEqual("effects/garbage/pile_10", MarksOf(venue).Single().Sprite, "a big count shows the biggest pile");
            venue.Garbage = 0;
            CollectionAssert.IsEmpty(MarksOf(venue));
        }

        [Test]
        public void NoAccessSignWhenDisconnected()
        {
            var office = Unit("office", 9, UnitVariant.Disconnected);
            var marks = MarksOf(office);
            Assert.AreEqual(1, marks.Count, "no access wins over the for rent tape");
            Assert.AreEqual("effects/no-access/sticker", marks[0].Sprite);
            AssertSticker(marks[0], office, 24, 24);
        }

        [Test]
        public void CheckerCoversTheFootprintInFrontOfTheTower()
        {
            var room = Unit("single-room", 4, UnitVariant.Dirty, occupied: false);
            var checker = MarksOf(room, checker: true).Single();
            Assert.AreEqual(FrontMarks.CheckerZ, checker.Quad.Origin.Z);
            Assert.AreEqual(room.X, checker.Quad.Origin.X, Tolerance);
            Assert.AreEqual(WorldMap.FloorY(room.Level), checker.Quad.Origin.Y, Tolerance);
            Assert.AreEqual(room.Width, checker.Quad.Size.X, Tolerance);
            Assert.AreEqual(WorldMap.FloorHeight, checker.Quad.Size.Y, Tolerance);
            Assert.AreNotEqual(0u, checker.Quad.Flags & QuadInstance.Checker);
            Assert.AreEqual(BoxInstance.Rgba(0xe0, 0x87, 0x5a), checker.Quad.Tint, "a dirty room is dusk under the hotel overlay");
            Assert.AreEqual(BoxInstance.Rgba(0x2e, 0x2c, 0x36), FrontMarks.CheckerColor("office", UnitVariant.Empty, false), "other units are charcoal");
            Assert.AreEqual(BoxInstance.Rgba(0x3d, 0x6f, 0xb6), FrontMarks.CheckerColor("suite", UnitVariant.Occupied, true));
            Assert.AreEqual(BoxInstance.Rgba(0x4f, 0x8a, 0x3e), FrontMarks.CheckerColor("suite", UnitVariant.Empty, false));
        }
    }
}
