using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class ConstructionStagesTests
    {
        static JObject? fixture;

        static JObject Fixture => fixture ??= JObject.Parse(File.ReadAllText(Path.Combine(FixturePaths.Client, "construction.json")));

        [Test]
        public void MatchesTypeScript()
        {
            foreach (var entry in (JArray)Fixture["stages"]!)
            {
                var percent = (int)entry["percent"]!;
                var want = entry["stage"]!;
                var got = ConstructionStages.BuildStageFor(percent);
                if (want.Type == JTokenType.Null)
                {
                    Assert.IsNull(got, "no stage at " + percent);
                    continue;
                }
                Assert.IsNotNull(got, "a stage at " + percent);
                Assert.AreEqual((int)want["index"]!, got!.Value.Index, "index at " + percent);
                Assert.AreEqual((double)want["built"]!, got.Value.Built, 1e-12, "built at " + percent);
            }

            var rects = new List<SiteRect>();
            var sites = (JArray)Fixture["sites"]!;
            Assert.Greater(sites.Count, 10, "the fixture has a row of sites");
            foreach (var site in sites)
            {
                var box = site["box"]!;
                foreach (var stage in (JArray)site["rects"]!)
                {
                    var percent = (int)stage["percent"]!;
                    var context = (string)site["type"]! + " at " + percent + "%";
                    rects.Clear();
                    ConstructionStages.SiteRects(ConstructionStages.BuildStageFor(percent)!.Value,
                        (int)box["x"]!, (int)box["y"]!, (int)box["width"]!, (int)box["height"]!, rects);
                    var want = (JArray)stage["rects"]!;
                    Assert.AreEqual(want.Count, rects.Count, context + " rect count");
                    for (var i = 0; i < want.Count; i++)
                    {
                        var rect = want[i];
                        Assert.AreEqual((int)rect["x"]!, rects[i].X, context + " rect " + i + " x");
                        Assert.AreEqual((int)rect["y"]!, rects[i].Y, context + " rect " + i + " y");
                        Assert.AreEqual((int)rect["w"]!, rects[i].W, context + " rect " + i + " w");
                        Assert.AreEqual((int)rect["h"]!, rects[i].H, context + " rect " + i + " h");
                        Assert.AreEqual((uint)rect["color"]!, rects[i].Color, context + " rect " + i + " color");
                    }
                }
            }
        }

        static List<FrontMarksTests.Mark> SiteQuads(SiteVisual site)
        {
            var catalog = TestCatalog.Instance;
            var into = new ChunkAccumulator { Catalog = catalog };
            for (var chunk = 0; chunk < ChunkSet.ChunkCount; chunk++) into.Clear(chunk);
            SiteGeometry.Add(site, UnitPlan.SpritesOfSite(site, catalog), into, SiteReveal.None);
            return FrontMarksTests.MarksIn(into, catalog);
        }

        static SiteVisual Site(int percent) => new SiteVisual
        {
            Id = "u9",
            Type = "office",
            X = 30,
            Level = 6,
            Width = 9,
            Height = 1,
            Percent = percent,
        };

        [Test]
        public void SiteShowsTheBuiltShareOfItsUnitBehindTheScaffold()
        {
            const float tolerance = 1e-4f;
            var site = Site(50);
            var quads = SiteQuads(site);
            var floorY = WorldMap.FloorY(site.Level);
            var wall = quads.Where(q => q.Quad.Origin.Z > StructureGeometry.BackZ - 0.1f).ToList();
            Assert.AreEqual(1, wall.Count, "one back wall quad");
            Assert.AreEqual("units/office/empty_day", wall[0].Sprite, "the empty unit, as planUnit draws a site");
            Assert.AreEqual(site.X, wall[0].Quad.Origin.X, tolerance);
            Assert.AreEqual(floorY, wall[0].Quad.Origin.Y, tolerance);
            Assert.AreEqual(site.Width, wall[0].Quad.Size.X, tolerance);
            // Stage 12 is 48% built: round(48 * 0.48) = 23 pixels.
            Assert.AreEqual(23 * WorldMap.ArtPixel, wall[0].Quad.Size.Y, tolerance);
            Assert.AreNotEqual(0u, wall[0].Quad.Flags & QuadInstance.Cropped, "the sprite is cut, not squeezed");

            var rects = new List<SiteRect>();
            ConstructionStages.SiteRects(ConstructionStages.BuildStageFor(50)!.Value, site.X * Metrics.TileWidth, 0, site.Width * Metrics.TileWidth, Metrics.FloorHeight, rects);
            var scaffold = quads.Where(q => q.Quad.Origin.Z == SiteGeometry.RectZ).ToList();
            Assert.AreEqual(rects.Count, scaffold.Count, "a quad per site rect");
            // The web draws people over the units: the crew inside (z = 1, PeopleCommon.hlsl Z_INSIDE) stays in front of the scaffold.
            Assert.Greater(SiteGeometry.RectZ, 1f, "the scaffold is behind the people inside");
            Assert.Less(SiteGeometry.RectZ, SiteGeometry.WallZ, "and in front of the site wall");
            for (var i = 0; i < rects.Count; i++)
            {
                var quad = scaffold[i].Quad;
                Assert.AreNotEqual(0u, quad.Flags & QuadInstance.Flat);
                Assert.AreEqual(rects[i].X * WorldMap.ArtPixel, quad.Origin.X, tolerance, "rect " + i + " x");
                Assert.AreEqual(floorY + (Metrics.FloorHeight - rects[i].Y - rects[i].H) * WorldMap.ArtPixel, quad.Origin.Y, tolerance, "rect " + i + " y");
                Assert.AreEqual(rects[i].W * WorldMap.ArtPixel, quad.Size.X, tolerance);
                Assert.AreEqual(rects[i].H * WorldMap.ArtPixel, quad.Size.Y, tolerance);
                var c = rects[i].Color;
                Assert.AreEqual(BoxInstance.Rgba((byte)(c >> 16), (byte)(c >> 8), (byte)c), quad.Tint, "rect " + i + " color");
            }

            var bare = SiteQuads(Site(3));
            Assert.IsFalse(bare.Any(q => q.Quad.Origin.Z > SiteGeometry.RectZ), "a bare site shows no unit yet");
            Assert.IsTrue(bare.Any(q => q.Quad.Tint == BoxInstance.Rgba(0xff, 0xd4, 0x00)), "a bare site has its hazard tape");
            CollectionAssert.IsEmpty(SiteQuads(Site(100)), "a finished site draws nothing");
        }

        [Test]
        public void SiteWallCarriesTheNightSpriteOfItsUnit()
        {
            var catalog = TestCatalog.Instance;
            var wall = SiteQuads(Site(50)).Single(q => q.Quad.Origin.Z > StructureGeometry.BackZ - 0.1f);
            Assert.AreNotEqual(0u, wall.Quad.Flags & QuadInstance.NightSprite, "the wall blends day and night as a unit box does");
            Assert.AreEqual("units/office/empty_day", wall.Sprite);
            var night = new SpriteRef(catalog.Find("units/office/empty_day").Atlas, (ushort)(wall.Quad.Sprite >> QuadInstance.NightSpriteShift));
            Assert.AreEqual("units/office/empty_night", catalog.IdOf(night), "the _night sprite unitLayer.ts shows after dark");

            var dayOnly = new UnitSprites(catalog.Find("units/office/empty_day"), SpriteRef.None, false, false, 0u);
            Assert.AreEqual((uint)catalog.Find("units/office/empty_day").Index, SiteGeometry.WallSprite(dayOnly, out var packed));
            Assert.IsFalse(packed, "no night sprite, no packing");
        }

        [Test]
        public void ClosePercentsShareAStage()
        {
            Assert.AreEqual(ConstructionStages.BuildStageFor(40)!.Value.Index, ConstructionStages.BuildStageFor(41)!.Value.Index);
            Assert.AreEqual(ConstructionStages.StageIndexOf(43), ConstructionStages.StageIndexOf(40));
            Assert.AreNotEqual(ConstructionStages.StageIndexOf(44), ConstructionStages.StageIndexOf(43));
            Assert.AreEqual(-1, ConstructionStages.StageIndexOf(100), "a finished site has no stage");
        }
    }
}
