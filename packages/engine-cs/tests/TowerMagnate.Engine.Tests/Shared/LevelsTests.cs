using System;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    public class LevelsTests
    {
        [Fact(DisplayName = "goes from the subway tunnel S10 to the top of the cathedral")]
        public void GoesFromTunnelToCathedral()
        {
            Assert.Equal(-10, Levels.LowestLevel);
            Assert.Equal(-9, Levels.LowestBuildableLevel);
            Assert.Equal(100, Levels.TopFloorLevel);
            Assert.Equal(101, Levels.CathedralBottomLevel);
            Assert.Equal(104, Levels.HighestLevel);
            Assert.Equal(114, Levels.LevelCount);
        }

        [Fact(DisplayName = "has no level 0")]
        public void HasNoLevelZero()
        {
            Assert.False(Levels.IsLevel(0));
            Assert.True(Levels.IsLevel(-10));
            Assert.True(Levels.IsLevel(104));
            Assert.False(Levels.IsLevel(-11));
            Assert.False(Levels.IsLevel(105));
            Assert.False(Levels.IsLevel(1.5));
        }

        [Fact(DisplayName = "has columns 0 to 374")]
        public void HasColumns()
        {
            Assert.Equal(374, Levels.LastColumn);
            Assert.True(Levels.IsColumn(0));
            Assert.True(Levels.IsColumn(374));
            Assert.False(Levels.IsColumn(-1));
            Assert.False(Levels.IsColumn(375));
            Assert.False(Levels.IsColumn(2.5));
        }

        [Fact(DisplayName = "maps S10 to 0, S1 and floor 1 next to each other, and 104 to 113")]
        public void MapsLevelsToIndexes()
        {
            Assert.Equal(0, Levels.LevelToIndex(-10));
            Assert.Equal(9, Levels.LevelToIndex(-1));
            Assert.Equal(10, Levels.LevelToIndex(1));
            Assert.Equal(113, Levels.LevelToIndex(104));
        }

        [Fact(DisplayName = "round-trips every level")]
        public void RoundTripsEveryLevel()
        {
            for (var index = 0; index < Levels.LevelCount; index += 1)
            {
                Assert.Equal(index, Levels.LevelToIndex(Levels.IndexToLevel(index)));
            }
        }

        [Fact(DisplayName = "rejects levels and indexes off the grid")]
        public void RejectsOffGrid()
        {
            // RangeError in TS is ArgumentOutOfRangeException here.
            Assert.Throws<ArgumentOutOfRangeException>(() => Levels.LevelToIndex(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => Levels.IndexToLevel(114));
            Assert.Throws<ArgumentOutOfRangeException>(() => Levels.IndexToLevel(-1));
        }

        [Fact(DisplayName = "steps over the ground line without a level 0")]
        public void StepsOverGround()
        {
            Assert.Equal(1, Levels.LevelAbove(-1));
            Assert.Equal(-1, Levels.LevelBelow(1));
            Assert.Equal(101, Levels.LevelAbove(100));
        }

        [Fact(DisplayName = "returns null past the ends of the grid")]
        public void ReturnsNullPastEnds()
        {
            Assert.Null(Levels.LevelAbove(104));
            Assert.Null(Levels.LevelBelow(-10));
        }

        [Fact(DisplayName = "names basements S1 to S10")]
        public void NamesBasements()
        {
            Assert.Equal("S1", Levels.LevelLabel(-1));
            Assert.Equal("S10", Levels.LevelLabel(-10));
            Assert.Equal("42", Levels.LevelLabel(42));
        }
    }
}
