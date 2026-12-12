using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class PropGeometryTests
    {
        const float Tolerance = 1e-4f;

        static ChunkAccumulator OpenAll(AtlasCatalog catalog)
        {
            var into = new ChunkAccumulator { Catalog = catalog };
            for (var chunk = 0; chunk < ChunkSet.ChunkCount; chunk++) into.Clear(chunk);
            return into;
        }

        static List<QuadInstance> Quads(ChunkAccumulator into) =>
            Enumerable.Range(0, ChunkSet.ChunkCount).SelectMany(chunk => ChunkBuilderTests.Quads(into.Finish(chunk, 1))).ToList();

        static List<BoxInstance> Boxes(ChunkAccumulator into) =>
            Enumerable.Range(0, ChunkSet.ChunkCount).SelectMany(chunk => ChunkBuilderTests.Boxes(into.Finish(chunk, 1))).ToList();

        /// <summary>A built unit of the spec's type, its room wide, with a seed: the retail lines take a seed that picks them.</summary>
        static UnitVisual UnitOf(InteriorSpec spec, int seed, int level, UnitVariant variant = UnitVariant.Occupied, bool occupied = true, bool inside = true)
        {
            var type = spec.UnitType.StartsWith("retail-shop", StringComparison.Ordinal) ? "retail-shop" : spec.UnitType;
            var line = Array.IndexOf(InteriorSpecs.RetailLines, spec);
            var interiorSeed = line < 0 ? seed : unchecked((int)(((uint)line << 30) | (uint)seed));
            return new UnitVisual
            {
                Id = "u1",
                Type = type,
                X = 20,
                Level = level,
                Width = spec.Room.Width / Metrics.TileWidth,
                Height = 1,
                Variant = variant,
                Occupied = occupied,
                Inside = inside,
                InteriorSeed = interiorSeed,
                HasInteriorSeed = true,
            };
        }

        static List<QuadInstance> InteriorQuads(UnitVisual unit, AtlasCatalog catalog)
        {
            var into = OpenAll(catalog);
            PropGeometry.Add(unit, UnitPlan.SpritesOf(unit, catalog), into);
            return Quads(into);
        }

        [Test]
        public void PropsSitInsideTheirRoom()
        {
            var catalog = TestCatalog.Instance;
            var drawn = 0;
            foreach (var spec in InteriorSpecs.ByType.Values)
            {
                foreach (var level in new[] { 5, -2 })
                {
                    for (var seed = 1; seed <= 20; seed++)
                    {
                        var unit = UnitOf(spec, seed, level);
                        Assert.AreSame(spec, Interior.SpecOf(unit.Type, unit.InteriorSeed), spec.UnitType + " seed picks the spec");
                        var floorY = WorldMap.FloorY(level);
                        foreach (var quad in InteriorQuads(unit, catalog))
                        {
                            var context = spec.UnitType + " level " + level + " seed " + seed + " sprite " + quad.Sprite;
                            Assert.GreaterOrEqual(quad.Origin.X, unit.X - Tolerance, context + " left");
                            Assert.LessOrEqual(quad.Origin.X + quad.Size.X, unit.X + unit.Width + Tolerance, context + " right");
                            Assert.GreaterOrEqual(quad.Origin.Y, floorY - Tolerance, context + " bottom");
                            Assert.LessOrEqual(quad.Origin.Y + quad.Size.Y, floorY + WorldMap.FloorHeight + Tolerance, context + " top");
                            Assert.Greater(quad.Origin.Z, StructureGeometry.FrontZ, context + " behind the front");
                            Assert.Less(quad.Origin.Z, StructureGeometry.BackZ, context + " in front of the back wall");
                            drawn++;
                        }
                    }
                }
            }
            Assert.Greater(drawn, 1000);
        }

        [TestCase("office", "bookshelf")]
        [TestCase("condo", "wardrobe")]
        [TestCase("gym", "lockers")]
        [TestCase("office", "vending-machine")]
        [TestCase("office", "plant-tall")]
        public void TallPiecesStandInFrontOfTheBackWall(string type, string kind)
        {
            var entry = InteriorSpecs.ByType[type].KindOf(kind);
            Assert.AreEqual(0, entry.Layer, kind + " is a back-row piece");
            Assert.AreEqual(PropDepth.TallFurniture, Interior.DepthClassOf(entry), type + " " + kind);
            Assert.Less(PropGeometry.DepthOf(PropDepth.TallFurniture), PropGeometry.DepthOf(PropDepth.FloorFurniture));
            Assert.Greater(PropGeometry.DepthOf(PropDepth.TallFurniture), PropGeometry.DepthOf(PropDepth.FrontFurniture));
        }

        [Test]
        public void EveryClassFollowsLayerAndHeight()
        {
            var tall = 0;
            foreach (var spec in InteriorSpecs.ByType.Values)
            {
                foreach (var entry in spec.Catalog)
                {
                    var expected = entry.Mount == InteriorMount.Wall ? PropDepth.WallProp
                        : entry.Layer == 1 ? PropDepth.FrontFurniture
                        : entry.Height >= Interior.TallFurnitureHeight ? PropDepth.TallFurniture
                        : PropDepth.FloorFurniture;
                    Assert.AreEqual(expected, Interior.DepthClassOf(entry), spec.UnitType + " " + entry.Kind);
                    if (expected == PropDepth.TallFurniture) tall++;
                }
            }
            // The tall class is a real share of the catalog, not one odd piece.
            Assert.Greater(tall, 40);
        }

        [Test]
        public void DepthComesFromThePropClass()
        {
            Assert.AreEqual(2.2f, PropGeometry.DepthOf(PropDepth.FloorFurniture));
            Assert.AreEqual(1.8f, PropGeometry.DepthOf(PropDepth.TallFurniture));
            Assert.AreEqual(1.5f, PropGeometry.DepthOf(PropDepth.FrontFurniture));
            Assert.AreEqual(2.9f, PropGeometry.DepthOf(PropDepth.WallProp));
            Assert.AreEqual(2.9f, PropGeometry.DepthOf(PropDepth.Curtain));

            Assert.AreEqual(PropDepth.WallProp, Interior.DepthClassOf(InteriorSpecs.Office.KindOf("clock")));
            Assert.AreEqual(PropDepth.FloorFurniture, Interior.DepthClassOf(InteriorSpecs.Office.KindOf("plant-small")));
            Assert.AreEqual(PropDepth.FrontFurniture, Interior.DepthClassOf(InteriorSpecs.Office.KindOf("workstation")));
            Assert.AreEqual(PropDepth.FrontFurniture, Interior.DepthClassOf(InteriorSpecs.SingleRoom.KindOf("bed-single")));
            Assert.AreEqual(PropDepth.FrontFurniture, Interior.DepthClassOf(InteriorSpecs.MedicalCenter.KindOf("iv-stand")));

            // Each quad of a room stands at the depth of its placement's class, in placement order.
            var catalog = TestCatalog.Instance;
            foreach (var spec in new[] { InteriorSpecs.Office, InteriorSpecs.Suite, InteriorSpecs.MedicalCenter, InteriorSpecs.FastFood })
            {
                for (var seed = 1; seed <= 5; seed++)
                {
                    var unit = UnitOf(spec, seed, 5, UnitVariant.Empty, occupied: true, inside: false);
                    var placements = Interior.Place(spec, Interior.LayoutFor(spec, seed), unit, catalog);
                    var quads = InteriorQuads(unit, catalog);
                    Assert.AreEqual(placements.Count, quads.Count, spec.UnitType);
                    for (var i = 0; i < quads.Count; i++)
                    {
                        Assert.AreEqual(PropGeometry.DepthOf(placements[i].DepthClass), quads[i].Origin.Z, spec.UnitType + " " + catalog.IdOf(placements[i].Sprite));
                        Assert.AreEqual(placements[i].Sprite.Index, quads[i].Sprite);
                        Assert.AreEqual(placements[i].FlipX, (quads[i].Flags & QuadInstance.FlipX) != 0);
                    }
                }
            }
        }

        [Test]
        public void ShadeTintsTheBareRoomAndItsProps()
        {
            var catalog = TestCatalog.Instance;
            // An office let but with nobody inside is closed: shade 0.3 by day, 0.6 by night.
            var unit = UnitOf(InteriorSpecs.Office, 3, 5, UnitVariant.Empty, occupied: true, inside: false);
            Assert.AreEqual("closed", UnitPlan.InteriorState(unit));
            var into = OpenAll(catalog);
            var sprites = UnitPlan.SpritesOf(unit, catalog);
            Assert.IsTrue(sprites.BareRoom);
            UnitGeometry.Add(unit, sprites, into);
            PropGeometry.Add(unit, sprites, into);
            var shade = 77u | (153u << 8);
            Assert.AreEqual(shade, Interior.ShadeOf(InteriorSpecs.Office, "closed"));
            var data = Enumerable.Range(0, ChunkSet.ChunkCount).Select(chunk => into.Finish(chunk, 1)).ToList();
            var box = data.SelectMany(ChunkBuilderTests.Boxes).Single(b => (b.Flags & BoxInstance.ClosedSolid) == 0);
            Assert.AreEqual(shade, box.Shade, "the bare room's back wall is shaded");
            Assert.AreEqual("units/office/empty_day", catalog.IdOf(new SpriteRef(sprites.Day.Atlas, (ushort)box.BackSprite)));
            var quads = data.SelectMany(ChunkBuilderTests.Quads).ToList();
            Assert.IsNotEmpty(quads);
            foreach (var quad in quads)
            {
                Assert.AreNotEqual(0u, quad.Flags & QuadInstance.Shaded, "props take the room's shade");
                Assert.AreEqual(shade, quad.Tint);
            }

            // Someone inside: no shade, props in their busy look.
            var lit = UnitOf(InteriorSpecs.Office, 3, 5);
            var litInto = OpenAll(catalog);
            UnitGeometry.Add(lit, UnitPlan.SpritesOf(lit, catalog), litInto);
            Assert.AreEqual(0u, Boxes(litInto).Single(b => (b.Flags & BoxInstance.ClosedSolid) == 0).Shade);
            Assert.AreEqual(0u, Interior.ShadeOf(InteriorSpecs.Office, "occupied"));

            // A unit drawn from fixed sprites has no shade and no props.
            var cinema = new UnitVisual { Id = "u2", Type = "cinema", X = 20, Level = 5, Width = 31, Height = 2 };
            var fixedInto = OpenAll(catalog);
            UnitGeometry.Add(cinema, UnitPlan.SpritesOf(cinema, catalog), fixedInto);
            PropGeometry.Add(cinema, UnitPlan.SpritesOf(cinema, catalog), fixedInto);
            var fixedData = Enumerable.Range(0, ChunkSet.ChunkCount).Select(chunk => fixedInto.Finish(chunk, 1)).ToList();
            Assert.AreEqual(0u, fixedData.SelectMany(ChunkBuilderTests.Boxes).Single(b => (b.Flags & BoxInstance.ClosedSolid) == 0).Shade);
            Assert.IsEmpty(fixedData.SelectMany(ChunkBuilderTests.Quads));
        }

        static readonly StructureSource MainLobby = new StructureSource
        {
            Row = index => index == WorldMap.LevelIndex(1) ? new string('l', 60) : null,
        };

        [Test]
        public void LobbyPropsAreQuadsAtTheirClassDepthAndLeaveShaftsClear()
        {
            var catalog = TestCatalog.Instance;
            var pieces = StructurePlan.PlanRow(1, MainLobby);
            var props = pieces.Where(p => p.Subject.StartsWith(StructurePlan.LobbySubjectPrefix, StringComparison.Ordinal)).ToList();
            Assert.IsNotEmpty(props);

            var open = OpenAll(catalog);
            StructureGeometry.AddRow(1, pieces, open);
            var lobbyAtlas = catalog.Find("lobby/sofa/day").Atlas;
            var quads = Enumerable.Range(0, ChunkSet.ChunkCount)
                .SelectMany(chunk => open.Finish(chunk, 1).Batches)
                .Where(batch => batch.Atlas == lobbyAtlas)
                .SelectMany(batch => batch.Quads)
                .ToList();
            Assert.AreEqual(props.Count, quads.Count, "one quad per lobby prop and picture");
            foreach (var piece in props)
            {
                var kind = piece.Subject.Substring(StructurePlan.LobbySubjectPrefix.Length);
                var quad = quads.Single(q => Math.Abs(q.Origin.X - piece.X * WorldMap.ArtPixel) < Tolerance && catalog.IdOf(new SpriteRef(lobbyAtlas, (ushort)q.Sprite)) == piece.Subject + "/day");
                Assert.AreEqual(PropGeometry.LobbyDepth(kind), quad.Origin.Z, kind);
            }
            Assert.AreEqual(2.9f, PropGeometry.LobbyDepth("picture-sea"), "pictures hang on the wall");

            // A shaft over the columns of the first prop: that prop is left out, as the lobby doors are.
            var first = props[0];
            var column = first.X / Metrics.TileWidth;
            var withShaft = OpenAll(catalog);
            StructureGeometry.AddRow(1, pieces, withShaft, null, new List<(int from, int to)> { (column, column + 1) });
            var left = Enumerable.Range(0, ChunkSet.ChunkCount)
                .SelectMany(chunk => withShaft.Finish(chunk, 1).Batches)
                .Where(batch => batch.Atlas == lobbyAtlas)
                .SelectMany(batch => batch.Quads)
                .ToList();
            Assert.Less(left.Count, quads.Count);
            Assert.IsFalse(left.Any(q => q.Origin.X < column + 1 && q.Origin.X + q.Size.X > column), "nothing over the shaft");
        }

        [Test]
        public void RooftopPropsStandOnTheRoofBetweenDepthsOneAndAHalfAndTwoAndAHalf()
        {
            var catalog = TestCatalog.Instance;
            var source = new StructureSource { Row = index => index == WorldMap.LevelIndex(5) ? new string('f', 80) : null };
            var pieces = StructurePlan.PlanRow(5, source);
            var props = pieces.Where(p => p.Subject.StartsWith(StructurePlan.RooftopSubjectPrefix, StringComparison.Ordinal)).ToList();
            Assert.IsNotEmpty(props);
            var into = OpenAll(catalog);
            StructureGeometry.AddRow(5, pieces, into);
            var rooftopAtlas = catalog.Find("rooftop/vent/day").Atlas;
            var quads = Enumerable.Range(0, ChunkSet.ChunkCount)
                .SelectMany(chunk => into.Finish(chunk, 1).Batches)
                .Where(batch => batch.Atlas == rooftopAtlas)
                .SelectMany(batch => batch.Quads)
                .ToList();
            Assert.AreEqual(props.Count, quads.Count);
            // The roof is a slab RoofHeight art pixels thick on top of the row.
            var roofTop = WorldMap.FloorY(5) + WorldMap.FloorHeight + StructurePlan.RoofHeight * WorldMap.ArtPixel;
            foreach (var quad in quads)
            {
                Assert.That(quad.Origin.Z, Is.InRange(1.5f, 2.5f));
                Assert.AreEqual(roofTop, quad.Origin.Y, Tolerance, "stands on the roof");
            }
            foreach (var kind in RooftopPlan.Kinds) Assert.That(PropGeometry.RooftopDepth(kind.Kind), Is.InRange(1.5f, 2.5f), kind.Kind);
        }
    }
}
