using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>
    /// TowerMapPixels, a port of the web's towerMap.test.ts (the store's snapshots and deltas become
    /// layouts made by hand), plus two checks on fixture towers.
    /// </summary>
    public sealed class TowerMapPixelsTests
    {
        static readonly Color32Like[] Pixels = new Color32Like[TowerMapPixels.Width * TowerMapPixels.Height];

        static uint ColorAt(int x, int y) => Pixels[y * TowerMapPixels.Width + x].Rgb;

        static int RowOf(int level) => TowerMapPixels.RowTop(WorldMap.LevelIndex(level));

        static LayoutSnapshot Layout(
            Dictionary<int, string>? structure = null,
            UnitVisual[]? units = null,
            ShaftVisual[]? shafts = null,
            TransportVisual[]? transports = null,
            SiteVisual[]? sites = null)
        {
            var rows = new StructureRow?[LayoutSnapshot.LevelCount];
            if (structure != null)
            {
                foreach (var entry in structure) rows[WorldMap.LevelIndex(entry.Key)] = new StructureRow(entry.Value.PadRight(WorldMap.Columns, '.'));
            }
            return new LayoutSnapshot(1, rows, 0, new byte[LayoutSnapshot.LevelCount], units ?? new UnitVisual[0], sites ?? new SiteVisual[0],
                transports ?? new TransportVisual[0], shafts ?? new ShaftVisual[0], new HashSet<string>());
        }

        static UnitVisual Unit(string id, string type, int x, int level)
        {
            var definition = Balance.UnitCatalog[type];
            var floors = definition.Height is FixedHeight fixedHeight ? (int)fixedHeight.Floors : 1;
            return new UnitVisual { Id = id, Type = type, X = x, Level = level, Width = (int)definition.Width, Height = floors };
        }

        static void Paint(LayoutSnapshot layout) => TowerMapPixels.Paint(layout, Pixels);

        static LayoutSnapshot Fixture(string name) => LayoutBuilder.Build(
            EngineApi.DeserializeState(File.ReadAllText(Path.Combine(FixturePaths.Root, "states", "state-" + name + ".json"))), 1, null);

        // ---- map size ----

        [Test]
        public void IsOnePixelPerColumnAndTwoPerLevel()
        {
            Assert.AreEqual(375, TowerMapPixels.Width);
            Assert.AreEqual(228, TowerMapPixels.Height);
            Assert.AreEqual(LayoutSnapshot.LevelCount * TowerMapPixels.RowHeight, TowerMapPixels.Height);
        }

        // ---- paintTowerMap ----

        [Test]
        public void DrawsSkyAboveGroundAndSoilBelowOnAnEmptySite()
        {
            Paint(Layout());
            Assert.AreEqual(TowerMapPixels.Sky, ColorAt(0, 0));
            Assert.AreEqual(TowerMapPixels.Sky, ColorAt(100, RowOf(1) + 1));
            Assert.AreEqual(TowerMapPixels.Soil, ColorAt(100, RowOf(-1)));
            Assert.AreEqual(TowerMapPixels.Soil, ColorAt(374, TowerMapPixels.Height - 1));
            Assert.AreEqual(255, Pixels[0].A);
        }

        [Test]
        public void DrawsBareFloorsAndLobbyCellsFromTheStructureRows()
        {
            Paint(Layout(new Dictionary<int, string> { [1] = ".ll", [2] = "..ff" }));
            Assert.AreEqual(TowerMapPixels.Sky, ColorAt(0, RowOf(1)));
            Assert.AreEqual(TowerMapPixels.Lobby, ColorAt(1, RowOf(1)));
            Assert.AreEqual(TowerMapPixels.Floor, ColorAt(3, RowOf(2) + 1));
            Assert.AreEqual(TowerMapPixels.Sky, ColorAt(4, RowOf(2)));
        }

        [Test]
        public void ColorsAUnitAcrossItsCatalogWidthAndHeight()
        {
            Paint(Layout(units: new[] { Unit("u1", "cinema", 100, 5) }));
            Assert.AreEqual(TowerMapPixels.Commerce, ColorAt(100, RowOf(5)));
            Assert.AreEqual(TowerMapPixels.Commerce, ColorAt(130, RowOf(6)));
            Assert.AreEqual(TowerMapPixels.Sky, ColorAt(131, RowOf(5)));
            Assert.AreEqual(TowerMapPixels.Sky, ColorAt(100, RowOf(7)));
        }

        [Test]
        public void RunsAShaftOverTheFloorsItServesAndSkipsTheMissingLevel0()
        {
            Paint(Layout(shafts: new[] { new ShaftVisual { Id = "s1", Type = 0, X = 50, Bottom = -2, Top = 3, Stops = new int[0] } }));
            foreach (var level in new[] { -2, -1, 1, 2, 3 })
            {
                Assert.AreEqual(TowerMapPixels.Transport, ColorAt(50, RowOf(level)), "level " + level);
            }
            Assert.AreEqual(TowerMapPixels.Transport, ColorAt(53, RowOf(1)));
            Assert.AreEqual(TowerMapPixels.Sky, ColorAt(54, RowOf(1)));
            Assert.AreEqual(TowerMapPixels.Sky, ColorAt(50, RowOf(4)));
        }

        [Test]
        public void ShowsAUnitBuiltOnFloor80AfterTheLayoutChanges()
        {
            Paint(Layout());
            Assert.AreEqual(TowerMapPixels.Sky, ColorAt(200, RowOf(80)));
            Paint(Layout(new Dictionary<int, string> { [80] = new string('.', 200) + new string('f', 9) }, new[] { Unit("u7", "office", 200, 80) }));
            Assert.AreEqual(TowerMapPixels.OfficesAndHousing, ColorAt(200, RowOf(80)));
            // A second paint over the same array starts from the sky again.
            Paint(Layout());
            Assert.AreEqual(TowerMapPixels.Sky, ColorAt(200, RowOf(80)));
        }

        [Test]
        public void DrawsStairsSitesAndRuinsAsTheWebDoes()
        {
            var site = new SiteVisual { Id = "u9", Type = "suite", X = 10, Level = 3, Width = 4, Height = 1 };
            Paint(Layout(
                new Dictionary<int, string> { [2] = "..f" },
                transports: new[] { new TransportVisual { Id = "t1", Type = 0, X = 20, Level = 2 } },
                sites: new[] { site }));
            Assert.AreEqual(TowerMapPixels.Transport, ColorAt(20, RowOf(2)));
            Assert.AreEqual(TowerMapPixels.Hotel, ColorAt(10, RowOf(3)));

            var rows = new StructureRow?[LayoutSnapshot.LevelCount];
            rows[WorldMap.LevelIndex(4)] = new StructureRow("r".PadRight(WorldMap.Columns, '.'), "f".PadRight(WorldMap.Columns, '.'));
            Paint(new LayoutSnapshot(1, rows, 0, new byte[LayoutSnapshot.LevelCount], new UnitVisual[0], new SiteVisual[0], new TransportVisual[0], new ShaftVisual[0], new HashSet<string>()));
            Assert.AreEqual(TowerMapPixels.Floor, ColorAt(0, RowOf(4)), "a ruin shows the floor it stands on");
        }

        // ---- unitMapColor ----

        [Test]
        public void FollowsTheUiSpecGroups()
        {
            Assert.AreEqual(TowerMapPixels.OfficesAndHousing, TowerMapPixels.ColorOf("condo"));
            Assert.AreEqual(TowerMapPixels.Hotel, TowerMapPixels.ColorOf("suite"));
            Assert.AreEqual(TowerMapPixels.Commerce, TowerMapPixels.ColorOf("restaurant"));
            Assert.AreEqual(TowerMapPixels.Transport, TowerMapPixels.ColorOf("escalator"));
            Assert.AreEqual(TowerMapPixels.Transport, TowerMapPixels.ColorOf("express-elevator"));
            Assert.AreEqual(TowerMapPixels.Services, TowerMapPixels.ColorOf("medical-center"));
            Assert.AreEqual(TowerMapPixels.Cathedral, TowerMapPixels.ColorOf("cathedral"));
            Assert.AreEqual(TowerMapPixels.Subway, TowerMapPixels.ColorOf("subway-station"));
            Assert.AreEqual(TowerMapPixels.Lobby, TowerMapPixels.ColorOf("lobby"));
        }

        // ---- mapFrame ----

        [Test]
        public void MarksTheVisiblePartOfTheViewInMapPixels()
        {
            // The web's camera at left 80, top 320, 800 x 640 at zoom 1 shows columns 10 to 110 and
            // map rows 20 to 60: here a view 100 columns wide and 80 world units tall around (60, 336).
            var frame = TowerMapPixels.FrameOf(new Vec2(60f, TowerMapPixels.WorldTop - 40f - 40f), new Vec2(100f, 80f));
            Assert.AreEqual(10, frame.X);
            Assert.AreEqual(20, frame.Y);
            Assert.AreEqual(100, frame.Width);
            Assert.AreEqual(40, frame.Height);
        }

        [Test]
        public void ScalesWithTheViewAndStaysInsideTheMap()
        {
            var frame = TowerMapPixels.FrameOf(new Vec2(187.5f, 20f), new Vec2(875f, 100f));
            Assert.AreEqual(0, frame.X);
            Assert.AreEqual(TowerMapPixels.Width, frame.Width);
            Assert.LessOrEqual(frame.Y + frame.Height, TowerMapPixels.Height);
            Assert.AreEqual(50, frame.Height);

            var low = TowerMapPixels.FrameOf(new Vec2(187.5f, -60f), new Vec2(100f, 100f));
            Assert.AreEqual(TowerMapPixels.Height, low.Y + low.Height, "a view under the map is cut at its bottom");
        }

        // ---- clicking the map ----

        [Test]
        public void ThePointOfFloor80sRowIsOnFloor80()
        {
            var point = TowerMapPixels.PointToWorld(200, RowOf(80));
            Assert.AreEqual(200, (int)System.Math.Floor(point.X));
            Assert.AreEqual(80, WorldMap.LevelOfIndex((int)System.Math.Floor(point.Y / WorldMap.FloorHeight) + 10));
            var lower = TowerMapPixels.PointToWorld(200, RowOf(80) + 1);
            Assert.AreEqual(80, WorldMap.LevelOfIndex((int)System.Math.Floor(lower.Y / WorldMap.FloorHeight) + 10));
        }

        [Test]
        public void KeepsOutOfMapPointsOnTheEdge()
        {
            var outside = TowerMapPixels.PointToWorld(-5, 9999);
            var edge = TowerMapPixels.PointToWorld(0, TowerMapPixels.Height - 1);
            Assert.AreEqual(edge.X, outside.X);
            Assert.AreEqual(edge.Y, outside.Y);
        }

        // ---- fixture towers ----

        [Test]
        public void FloorsAndUnitsPaintTheirColumns()
        {
            var layout = Fixture("vertical-slice");
            Assert.Greater(layout.Units.Length, 0);
            Paint(layout);
            foreach (var unit in layout.Units)
            {
                var color = TowerMapPixels.ColorOf(unit.Type);
                for (var floor = 0; floor < unit.Height; floor++)
                {
                    var top = TowerMapPixels.RowTop(WorldMap.LevelIndex(unit.Level) + floor);
                    Assert.AreEqual(color, ColorAt(unit.X, top), unit.Id + " " + unit.Type + " left edge");
                    Assert.AreEqual(color, ColorAt(unit.X + unit.Width - 1, top + 1), unit.Id + " " + unit.Type + " right edge");
                }
            }
            // Every built cell of a row paints something other than sky or soil.
            var covered = 0;
            for (var index = 0; index < layout.Rows.Length; index++)
            {
                var row = layout.Rows[index];
                if (row == null) continue;
                for (var column = 0; column < WorldMap.Columns; column++)
                {
                    var cell = row.StructureAt(column);
                    if (cell != 'f' && cell != 'l') continue;
                    var color = ColorAt(column, TowerMapPixels.RowTop(index));
                    Assert.AreNotEqual(TowerMapPixels.Sky, color, "level " + WorldMap.LevelOfIndex(index) + " column " + column);
                    Assert.AreNotEqual(TowerMapPixels.Soil, color, "level " + WorldMap.LevelOfIndex(index) + " column " + column);
                    covered++;
                }
            }
            Assert.Greater(covered, 0);
        }

        [Test]
        public void BasementRowsSitUnderGround()
        {
            var layout = Fixture("every-unit");
            Paint(layout);
            var groundRow = RowOf(1) + TowerMapPixels.RowHeight;
            Assert.AreEqual(groundRow, RowOf(-1), "level -1 is right under level 1");
            Assert.AreEqual(TowerMapPixels.Height - TowerMapPixels.RowHeight, RowOf(-10));
            var basement = 0;
            foreach (var unit in layout.Units)
            {
                if (unit.Level >= 0) continue;
                basement++;
                Assert.GreaterOrEqual(TowerMapPixels.RowTop(WorldMap.LevelIndex(unit.Level)), groundRow, unit.Id);
                Assert.AreEqual(TowerMapPixels.ColorOf(unit.Type), ColorAt(unit.X, RowOf(unit.Level)), unit.Id + " " + unit.Type);
            }
            Assert.Greater(basement, 0, "every-unit has basement units");
            // Above ground, an empty column of the sky row next to level 1 stays sky; below it, soil.
            Assert.AreEqual(TowerMapPixels.Soil, ColorAt(TowerMapPixels.Width - 1, RowOf(-10)));
        }
    }
}
