using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class StructureGeometryTests
    {
        const float Pixel = WorldMap.ArtPixel;

        static string Row(char mark, int from, int to)
        {
            var cells = new char[WorldMap.Columns];
            for (var column = 0; column < cells.Length; column++) cells[column] = column >= from && column <= to ? mark : '.';
            return new string(cells);
        }

        static (List<BoxInstance> boxes, List<QuadInstance> quads) Geometry(int level, StructureSource source, IReadOnlyList<(int from, int to)>? shafts = null)
        {
            var into = new ChunkAccumulator { Catalog = TestCatalog.Instance };
            for (var chunk = 0; chunk < ChunkSet.ChunkCount; chunk++) into.Clear(chunk);
            StructureGeometry.AddRow(level, StructurePlan.PlanRow(level, source), into, null, shafts);
            var boxes = new List<BoxInstance>();
            var quads = new List<QuadInstance>();
            for (var chunk = 0; chunk < ChunkSet.ChunkCount; chunk++)
            {
                var data = into.Finish(chunk, 1);
                boxes.AddRange(ChunkBuilderTests.Boxes(data));
                // Structure quads only: lobby and rooftop props are quads of their own atlases (PropGeometryTests).
                quads.AddRange(data.Batches.Where(batch => batch.Atlas == StructureAtlas).SelectMany(batch => batch.Quads));
            }
            return (boxes, quads);
        }

        static StructureSource SourceWith(int level, string row, string? covered = null, int? mainLobbyHeight = null) =>
            new StructureSource
            {
                Row = index => index == WorldMap.LevelIndex(level) ? row : null,
                Covered = index => index == WorldMap.LevelIndex(level) ? covered : null,
                MainLobbyHeight = mainLobbyHeight,
            };

        static int StructureAtlas => TestCatalog.Instance.Find("structure/floor/day").Atlas;

        static uint Sprite(string id)
        {
            var sprite = TestCatalog.Instance.Find(id);
            Assert.IsFalse(sprite.IsNone, id);
            return sprite.Index;
        }

        static bool Near(float a, float b) => Math.Abs(a - b) < 1e-4f;

        [Test]
        public void SlabIsFiveArtPixelsThick()
        {
            var (boxes, _) = Geometry(5, SourceWith(5, Row('f', 10, 20)));
            var floorY = WorldMap.FloorY(5);
            var slabs = boxes.Where(box => Near(box.Min.Y, floorY) && Near(box.Min.Z, StructureGeometry.BuildingFrontZ) && Near(box.Max.Z, 3f) && Near(box.Min.X, 10f)).ToList();
            Assert.AreEqual(1, slabs.Count, "one slab under the run");
            var slab = slabs[0];
            Assert.AreEqual(21f, slab.Max.X, 1e-4f, "the slab spans the whole run");
            Assert.AreEqual(5 * Pixel, slab.Max.Y - slab.Min.Y, 1e-4f, "5 art pixels");
            Assert.AreEqual(5f / 12f, slab.Max.Y - slab.Min.Y, 1e-4f);
            Assert.AreNotEqual(0u, slab.Flags & BoxInstance.ClosedSolid, "a slab is a closed box");
        }

        [Test]
        public void FloorWallSpriteIsSkippedUnderUnits()
        {
            var covered = Row('u', 15, 20);
            var (boxes, _) = Geometry(5, SourceWith(5, Row('f', 10, 30), covered));
            var floor = Sprite("structure/floor/day");
            var walls = boxes.Where(box => box.BackSprite == floor && Near(box.Min.Z, 3f) && Near(box.Max.Z, 3f)).OrderBy(box => box.Min.X).ToList();
            Assert.AreEqual(2, walls.Count, "the wall is split around the unit");
            Assert.AreEqual((10f, 15f), (walls[0].Min.X, walls[0].Max.X));
            Assert.AreEqual((21f, 31f), (walls[1].Min.X, walls[1].Max.X));
            Assert.AreEqual(WorldMap.FloorY(5), walls[0].Min.Y, 1e-4f);
            Assert.AreEqual(WorldMap.FloorY(5) + WorldMap.FloorHeight, walls[0].Max.Y, 1e-4f);
            Assert.AreEqual(Sprite("structure/floor/night"), walls[0].NightSprite);

            // The slab still runs under the unit.
            Assert.IsTrue(boxes.Any(box => Near(box.Min.X, 10f) && Near(box.Max.X, 31f) && Near(box.Max.Y - box.Min.Y, 5f / 12f)));
        }

        [Test]
        public void BasementRowsGetBasementWalls()
        {
            var (boxes, _) = Geometry(-2, SourceWith(-2, Row('f', 10, 20)));
            var floorY = WorldMap.FloorY(-2);
            var basement = Sprite("structure/basement/day");
            var walls = boxes.Where(box => box.BackSprite == basement && Near(box.Min.Z, 3f)).ToList();
            Assert.AreEqual(1, walls.Count, "a back wall with the basement art");
            Assert.AreEqual((10f, 21f), (walls[0].Min.X, walls[0].Max.X));

            var left = Sprite("structure/basement-edge-left/day");
            var right = Sprite("structure/basement-edge-right/day");
            var edges = boxes.Where(box => box.BackSprite == left || box.BackSprite == right).OrderBy(box => box.Min.X).ToList();
            Assert.AreEqual(2, edges.Count, "an edge wall at each end");
            Assert.AreEqual(10f - 5 * Pixel, edges[0].Min.X, 1e-4f);
            Assert.AreEqual(21f + 5 * Pixel, edges[1].Max.X, 1e-4f);
            Assert.IsTrue(edges.All(edge => Near(edge.Min.Z, StructureGeometry.BuildingFrontZ) && Near(edge.Max.Z, 3f) && Near(edge.Min.Y, floorY)));

            // The soil is the cut face at the building front and leaves the basement and its walls open.
            var soil = Sprite("structure/soil-2/day");
            var soilFaces = boxes.Where(box => box.BackSprite == soil).ToList();
            Assert.IsNotEmpty(soilFaces, "soil around the basement");
            Assert.IsTrue(soilFaces.All(face => Near(face.Min.Z, StructureGeometry.BuildingFrontZ) && Near(face.Max.Z, StructureGeometry.BuildingFrontZ)));
            Assert.IsFalse(soilFaces.Any(face => face.Max.X > edges[0].Min.X + 1e-4f && face.Min.X < edges[1].Max.X - 1e-4f), "no soil over the basement");
        }

        [Test]
        public void SoilLeavesAShaftPitOpen()
        {
            // An elevator from the lobby has its pit at level -1, where there is no basement, only soil.
            var (boxes, _) = Geometry(-1, SourceWith(-1, Row('.', 0, -1)), new[] { (100, 104) });
            var soil = Sprite("structure/soil-1/day");
            var soilFaces = boxes.Where(box => box.BackSprite == soil).ToList();
            Assert.IsNotEmpty(soilFaces, "soil across the row");
            Assert.IsFalse(soilFaces.Any(face => face.Max.X > 100f + 1e-4f && face.Min.X < 104f - 1e-4f), "no soil over the pit");
            Assert.IsTrue(soilFaces.Any(face => Near(face.Max.X, 100f)) && soilFaces.Any(face => Near(face.Min.X, 104f)), "soil up to both sides of the pit");
        }

        [Test]
        public void LobbyGetsDoorwaysThroughBothEdgeWalls()
        {
            var (boxes, quads) = Geometry(1, SourceWith(1, Row('l', 0, 40), null, 1));
            var floorY = WorldMap.FloorY(1);
            Assert.IsEmpty(quads, "no door sprites");
            // Each edge wall is cut over the corridor depth: a lintel over the opening and a sill under it.
            var front = boxes.Where(box => Near(box.Min.Z, StructureGeometry.BuildingFrontZ) && Near(box.Max.Z, StructureGeometry.FrontZ)).OrderBy(box => box.Min.X).ThenBy(box => box.Min.Y).ToList();
            Assert.AreEqual(4, front.Count, "lintel and sill at each end");
            Assert.Less(front[0].Max.X, 0.01f, "left of the lobby");
            Assert.Greater(front[2].Min.X, 40.99f, "right of the lobby");
            foreach (var sill in new[] { front[0], front[2] }) Assert.AreEqual(floorY + 5 * Pixel, sill.Max.Y, 1e-4f, "the opening starts at the slab's top");
            foreach (var lintel in new[] { front[1], front[3] }) Assert.AreEqual(floorY + (5 + 36 - 3) * Pixel, lintel.Min.Y, 1e-4f, "up to the door's frame");
            var behind = boxes.Count(box => Near(box.Min.Z, StructureGeometry.FrontZ) && Near(box.Max.Z, StructureGeometry.BackZ) && (box.Max.X < 0.01f || box.Min.X > 40.99f));
            Assert.AreEqual(2, behind, "the walls stay whole behind the corridor");

            var wall = Sprite("structure/lobby-1-wall/day");
            Assert.IsTrue(boxes.Any(box => box.BackSprite == wall && Near(box.Min.Z, 3f) && Near(box.Min.X, 0f) && Near(box.Max.X, 41f)), "the lobby back wall");
        }

        [Test]
        public void LobbyDoorwaysStayBesideAShaft()
        {
            // The shaft stands in front of the building, so a doorway beside it is still cut.
            var (boxes, _) = Geometry(1, SourceWith(1, Row('l', 0, 40), null, 1), new[] { (1, 5) });
            Assert.AreEqual(4, boxes.Count(box => Near(box.Min.Z, StructureGeometry.BuildingFrontZ) && Near(box.Max.Z, StructureGeometry.FrontZ)));
        }

        [Test]
        public void PropsAreQuadsOfTheirOwnAtlas()
        {
            var pieces = StructurePlan.PlanRow(1, SourceWith(1, Row('l', 0, 120), null, 1));
            var props = pieces.Count(piece => piece.Subject.StartsWith(StructurePlan.LobbySubjectPrefix, StringComparison.Ordinal));
            Assert.Greater(props, 0, "the plan has lobby props");
            var (_, quads) = Geometry(1, SourceWith(1, Row('l', 0, 120), null, 1));
            Assert.IsEmpty(quads, "the structure has no quads of its own: the doors are doorways");

            var into = new ChunkAccumulator { Catalog = TestCatalog.Instance };
            for (var chunk = 0; chunk < ChunkSet.ChunkCount; chunk++) into.Clear(chunk);
            StructureGeometry.AddRow(1, pieces, into);
            var lobby = TestCatalog.Instance.Find("lobby/sofa/day").Atlas;
            var drawn = Enumerable.Range(0, ChunkSet.ChunkCount).Sum(chunk => into.Finish(chunk, 1).Batches.Where(batch => batch.Atlas == lobby).Sum(batch => batch.Count));
            Assert.AreEqual(props, drawn, "one lobby quad per prop and picture");
        }

        [Test]
        public void BedrockLiesUnderTheLowestLevel()
        {
            var (boxes, _) = Geometry(WorldMap.LowestLevel, SourceWith(WorldMap.LowestLevel, Row('f', 0, 374)));
            var bedrock = Sprite("structure/bedrock/day");
            var rock = boxes.Where(box => box.BackSprite == bedrock).ToList();
            Assert.IsNotEmpty(rock);
            Assert.IsTrue(rock.All(part => Near(part.Min.Y, WorldMap.BedrockY) && Near(part.Max.Y, WorldMap.FloorY(WorldMap.LowestLevel))));
            Assert.LessOrEqual(rock.Min(part => part.Min.X), -CameraMath.SideMarginColumns);
            Assert.GreaterOrEqual(rock.Max(part => part.Max.X), WorldMap.Columns + CameraMath.SideMarginColumns);
            Assert.AreEqual(WorldMap.Columns + 2 * StructureGeometry.SideReach, rock.Sum(part => part.Max.X - part.Min.X), 1e-3f, "no gap and no overlap");
        }
    }
}
