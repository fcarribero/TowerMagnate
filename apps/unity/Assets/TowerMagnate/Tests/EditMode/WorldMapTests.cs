using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class WorldMapTests
    {
        static readonly Vec3 Forward = new Vec3(0f, 0f, 1f);

        [Test]
        public void LevelIndexMatchesTheEngineForEveryLevel()
        {
            for (var level = WorldMap.LowestLevel; level <= WorldMap.HighestLevel; level++)
            {
                if (level == 0) continue;
                var index = WorldMap.LevelIndex(level);
                Assert.AreEqual(Levels.LevelToIndex(level), index, "index of level " + level);
                Assert.AreEqual(level, WorldMap.LevelOfIndex(index), "level of index " + index);
            }
        }

        [Test]
        public void LevelMinusOneSitsDirectlyUnderLevelOne()
        {
            Assert.AreEqual(-4f, WorldMap.FloorY(-1));
            Assert.AreEqual(0f, WorldMap.FloorY(1));
        }

        [Test]
        public void TopAndBottomFloors()
        {
            Assert.AreEqual(412f, WorldMap.FloorY(104));
            Assert.AreEqual(-40f, WorldMap.FloorY(-10));
        }

        [Test]
        public void PickAtCellEdgesRoundTrips()
        {
            var origin = new Vec3(100f, 50f, -700f);
            for (var level = WorldMap.LowestLevel; level <= WorldMap.HighestLevel; level++)
            {
                if (level == 0) continue;
                var y = WorldMap.FloorY(level);
                for (var c = 0; c < WorldMap.Columns; c += 7)
                {
                    AssertPicks(origin, c + 0.001f, y + 0.001f, c, level);
                    AssertPicks(origin, c + 0.999f, y + 3.999f, c, level);
                }
            }
        }

        static void AssertPicks(Vec3 origin, float x, float y, int column, int level)
        {
            var direction = new Vec3(x - origin.X, y - origin.Y, -origin.Z);
            Assert.IsTrue(WorldMap.TryCellAt(origin, direction, out var pickedColumn, out var pickedLevel), "hit at " + x + ", " + y);
            Assert.AreEqual(column, pickedColumn, "column at " + x + ", " + y);
            Assert.AreEqual(level, pickedLevel, "level at " + x + ", " + y);
        }

        [Test]
        public void PickOutsideTheTowerMisses()
        {
            Assert.IsFalse(WorldMap.TryCellAt(new Vec3(-0.5f, 2f, -10f), Forward, out _, out _), "left of column 0");
            Assert.IsFalse(WorldMap.TryCellAt(new Vec3(375.2f, 2f, -10f), Forward, out _, out _), "right of the last column");
            Assert.IsFalse(WorldMap.TryCellAt(new Vec3(10f, -40.5f, -10f), Forward, out _, out _), "under the lowest floor");
            Assert.IsFalse(WorldMap.TryCellAt(new Vec3(10f, 416.5f, -10f), Forward, out _, out _), "over the top floor");
            Assert.IsTrue(WorldMap.TryCellAt(new Vec3(374.5f, 415.5f, -10f), Forward, out var column, out var level));
            Assert.AreEqual(374, column);
            Assert.AreEqual(WorldMap.HighestLevel, level);
        }

        [Test]
        public void PickWithARayAwayFromTheFrontMisses()
        {
            Assert.IsFalse(WorldMap.TryCellAt(new Vec3(10f, 2f, -10f), new Vec3(0f, 0f, -1f), out _, out _), "pointing away");
            Assert.IsFalse(WorldMap.TryCellAt(new Vec3(10f, 2f, -10f), new Vec3(1f, 0f, 0f), out _, out _), "parallel to the front");
            Assert.IsFalse(WorldMap.TryCellAt(new Vec3(10f, 2f, 10f), Forward, out _, out _), "origin behind the front, looking further in");
        }
    }
}
