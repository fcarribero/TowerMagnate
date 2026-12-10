using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;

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

        static List<Mark> MarksOf(UnitVisual unit, OverlayKind overlay = OverlayKind.Normal)
        {
            var catalog = TestCatalog.Instance;
            var into = new ChunkAccumulator { Catalog = catalog };
            for (var chunk = 0; chunk < ChunkSet.ChunkCount; chunk++) into.Clear(chunk);
            FrontMarks.Add(UnitPlan.WithMarks(unit), into, overlay);
            return MarksIn(into, catalog);
        }

        static List<Mark> TransportMarksOf(TransportVisual transport, OverlayKind overlay)
        {
            var catalog = TestCatalog.Instance;
            var into = new ChunkAccumulator { Catalog = catalog };
            for (var chunk = 0; chunk < ChunkSet.ChunkCount; chunk++) into.Clear(chunk);
            FrontMarks.AddTransport(transport, into, overlay);
            return MarksIn(into, catalog);
        }

        static readonly uint SkyDeep = BoxInstance.Rgba(0x3d, 0x6f, 0xb6);
        static readonly uint Lamp = BoxInstance.Rgba(0xf2, 0xd3, 0x6b);
        static readonly uint ClothRed = BoxInstance.Rgba(0xb0, 0x35, 0x3a);
        static readonly uint Gray = BoxInstance.Rgba(0x7b, 0x7a, 0x86);
        static readonly uint Leaf = BoxInstance.Rgba(0x4f, 0x8a, 0x3e);
        static readonly uint Dusk = BoxInstance.Rgba(0xe0, 0x87, 0x5a);
        static readonly uint Charcoal = BoxInstance.Rgba(0x2e, 0x2c, 0x36);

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
            var left = unit.X * Metrics.TileWidth + (int)System.Math.Floor((unit.Width * Metrics.TileWidth - width) / 2.0 + 0.5);
            var top = (int)System.Math.Floor((unit.Height * Metrics.FloorHeight - Metrics.SlabHeight - height) / 2.0 + 0.5);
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
            AssertSticker(marks[0], office, 180, 96);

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
            AssertSticker(marks[0], condo, 180, 96);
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
            var left = venue.X * Metrics.TileWidth + (int)System.Math.Floor(venue.Width * Metrics.TileWidth * 0.75 - 39 / 2.0 + 0.5);
            Assert.AreEqual(left * WorldMap.ArtPixel, marks[0].Quad.Origin.X, Tolerance, "pile x");
            Assert.AreEqual(WorldMap.FloorY(venue.Level) + Metrics.SlabHeight * WorldMap.ArtPixel, marks[0].Quad.Origin.Y, Tolerance, "pile y");
            Assert.AreEqual(39 * WorldMap.ArtPixel, marks[0].Quad.Size.X, Tolerance);
            Assert.AreEqual(30 * WorldMap.ArtPixel, marks[0].Quad.Size.Y, Tolerance);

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
            AssertSticker(marks[0], office, 36, 36);
        }

        [Test]
        public void CheckerCoversTheFootprintInFrontOfTheTower()
        {
            var room = Unit("single-room", 4, UnitVariant.Dirty, occupied: false);
            room.RoomState = RoomState.Dirty;
            var checker = MarksOf(room, OverlayKind.Hotel).Single();
            Assert.AreEqual(FrontMarks.CheckerZ, checker.Quad.Origin.Z);
            Assert.AreEqual(room.X, checker.Quad.Origin.X, Tolerance);
            Assert.AreEqual(WorldMap.FloorY(room.Level), checker.Quad.Origin.Y, Tolerance);
            Assert.AreEqual(room.Width, checker.Quad.Size.X, Tolerance);
            Assert.AreEqual(WorldMap.FloorHeight, checker.Quad.Size.Y, Tolerance);
            Assert.AreNotEqual(0u, checker.Quad.Flags & QuadInstance.Checker);
            Assert.AreEqual(BoxInstance.Rgba(0xe0, 0x87, 0x5a), checker.Quad.Tint, "a dirty room is dusk under the hotel overlay");
        }

        [Test]
        public void NoCheckerInNormalNoiseOrDirt()
        {
            var room = Unit("single-room", 4);
            foreach (var overlay in new[] { OverlayKind.Normal, OverlayKind.Noise, OverlayKind.Dirt })
            {
                Assert.IsFalse(MarksOf(room, overlay).Any(mark => (mark.Quad.Flags & QuadInstance.Checker) != 0), overlay.ToString());
                CollectionAssert.IsEmpty(TransportMarksOf(new TransportVisual { Id = "t1", Type = 0, X = 20, Level = 3 }, overlay), overlay.ToString());
            }
        }

        [Test]
        public void EvaluationColorsByGrade()
        {
            var office = Unit("office", 9, UnitVariant.Occupied, occupied: true);
            office.Grade = UnitGrade.Good;
            Assert.AreEqual(SkyDeep, FrontMarks.CheckerColor(OverlayKind.Evaluation, office));
            office.Grade = UnitGrade.Fair;
            Assert.AreEqual(Lamp, FrontMarks.CheckerColor(OverlayKind.Evaluation, office));
            office.Grade = UnitGrade.Poor;
            Assert.AreEqual(ClothRed, FrontMarks.CheckerColor(OverlayKind.Evaluation, office));
            office.Grade = UnitGrade.None;
            Assert.AreEqual(Gray, FrontMarks.CheckerColor(OverlayKind.Evaluation, office), "Sin evaluar");
            var suite = Unit("suite", 12);
            suite.Grade = UnitGrade.Good;
            Assert.AreEqual(SkyDeep, FrontMarks.CheckerColor(OverlayKind.Evaluation, suite), "hotel rooms are evaluated");
            var site = new SiteVisual { Id = "s1", Type = "condo", X = 0, Level = 2, Width = 16, Height = 1 };
            Assert.AreEqual(Gray, FrontMarks.CheckerColor(OverlayKind.Evaluation, site), "a site has no grade yet");
        }

        [Test]
        public void PriceColorsByLevel()
        {
            var condo = Unit("condo", 16);
            condo.PriceLevel = PriceLevel.High;
            Assert.AreEqual(ClothRed, FrontMarks.CheckerColor(OverlayKind.Price, condo));
            condo.PriceLevel = PriceLevel.Normal;
            Assert.AreEqual(Leaf, FrontMarks.CheckerColor(OverlayKind.Price, condo));
            condo.PriceLevel = PriceLevel.Low;
            Assert.AreEqual(SkyDeep, FrontMarks.CheckerColor(OverlayKind.Price, condo));
            condo.PriceLevel = PriceLevel.Minimum;
            Assert.AreEqual(Lamp, FrontMarks.CheckerColor(OverlayKind.Price, condo));
            condo.PriceLevel = PriceLevel.None;
            Assert.AreEqual(Leaf, FrontMarks.CheckerColor(OverlayKind.Price, condo), "no band reads as normal");
            var site = new SiteVisual { Id = "s1", Type = "office", X = 0, Level = 2, Width = 9, Height = 1, PriceLevel = PriceLevel.High };
            Assert.AreEqual(ClothRed, FrontMarks.CheckerColor(OverlayKind.Price, site), "a site by its price band");
        }

        [Test]
        public void HotelColorsByRoomState()
        {
            var room = Unit("double-room", 6);
            room.RoomState = RoomState.Clean;
            Assert.AreEqual(Leaf, FrontMarks.CheckerColor(OverlayKind.Hotel, room));
            room.RoomState = RoomState.Occupied;
            Assert.AreEqual(SkyDeep, FrontMarks.CheckerColor(OverlayKind.Hotel, room));
            room.RoomState = RoomState.Dirty;
            Assert.AreEqual(Dusk, FrontMarks.CheckerColor(OverlayKind.Hotel, room));
            room.RoomState = RoomState.Infested;
            Assert.AreEqual(ClothRed, FrontMarks.CheckerColor(OverlayKind.Hotel, room));
            room.RoomState = RoomState.None;
            room.Occupied = true;
            Assert.AreEqual(SkyDeep, FrontMarks.CheckerColor(OverlayKind.Hotel, room), "no state: occupied by the flag");
            room.Occupied = false;
            Assert.AreEqual(Leaf, FrontMarks.CheckerColor(OverlayKind.Hotel, room), "no state: clean by the flag");
        }

        [Test]
        public void UncoveredUnitsGetCharcoal()
        {
            var cinema = Unit("fast-food", 16);
            var office = Unit("office", 9);
            office.Grade = UnitGrade.Good;
            office.PriceLevel = PriceLevel.Low;
            foreach (var overlay in new[] { OverlayKind.Evaluation, OverlayKind.Price, OverlayKind.Hotel })
            {
                Assert.AreEqual(Charcoal, FrontMarks.CheckerColor(overlay, cinema), "a fast food under " + overlay);
                var checker = MarksOf(cinema, overlay).Single(mark => (mark.Quad.Flags & QuadInstance.Checker) != 0);
                Assert.AreEqual(Charcoal, checker.Quad.Tint);
            }
            Assert.AreEqual(Charcoal, FrontMarks.CheckerColor(OverlayKind.Hotel, office), "Hotel covers hotel rooms only");
            Assert.AreEqual(Charcoal, FrontMarks.CheckerColor(OverlayKind.Hotel, new SiteVisual { Id = "s1", Type = "office", Width = 9, Height = 1 }));

            // Stairs and escalators get the charcoal checker over their footprint; stairs are lifted by the slab.
            var stairs = TransportMarksOf(new TransportVisual { Id = "t1", Type = 0, X = 20, Level = 3 }, OverlayKind.Price).Single();
            Assert.AreEqual(Charcoal, stairs.Quad.Tint);
            Assert.AreNotEqual(0u, stairs.Quad.Flags & QuadInstance.Checker);
            Assert.AreEqual(FrontMarks.CheckerZ, stairs.Quad.Origin.Z);
            Assert.AreEqual(20f, stairs.Quad.Origin.X, Tolerance);
            Assert.AreEqual(WorldMap.FloorY(3) + Metrics.SlabHeight * WorldMap.ArtPixel, stairs.Quad.Origin.Y, Tolerance);
            Assert.AreEqual(WorldMap.FloorHeight, stairs.Quad.Size.Y, Tolerance);
            var escalator = TransportMarksOf(new TransportVisual { Id = "t2", Type = 1, X = 30, Level = 3 }, OverlayKind.Evaluation).Single();
            Assert.AreEqual(Charcoal, escalator.Quad.Tint);
            Assert.AreEqual(WorldMap.FloorY(3), escalator.Quad.Origin.Y, Tolerance);
            Assert.AreEqual(8f, escalator.Quad.Size.X, Tolerance);
            Assert.AreEqual(2 * WorldMap.FloorHeight, escalator.Quad.Size.Y, Tolerance);
        }
    }
}
