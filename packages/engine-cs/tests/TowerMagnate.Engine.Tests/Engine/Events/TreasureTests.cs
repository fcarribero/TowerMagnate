using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests.Events
{
    /// <summary>
    /// Port of events/treasure.test.ts. The C# step changes its input in place, so the search for a
    /// lucky seed digs a clone, and the random state TS reads from the input after a step is kept
    /// before the step here.
    /// </summary>
    public class TreasureTests
    {
        /// <summary>Basements are floored over columns 0 to 40; the dug levels are left open at 10-13 and 20-23.</summary>
        private static TowerState TowerWithBasementRoom(double seed, IEnumerable<double>? dugLevels = null)
        {
            var tower = State.CreateTower(seed);
            Grid.SetStructure(tower.Grid, 1, 0, 40, "lobby");
            tower.Grid.MainLobbyHeight = 1;
            for (var level = -1; level >= -9; level--) Grid.SetStructure(tower.Grid, level, 0, 40, "floor");
            foreach (var level in dugLevels ?? Enumerable.Empty<double>())
            {
                Grid.ClearStructure(tower.Grid, level, 10, 13);
                Grid.ClearStructure(tower.Grid, level, 20, 23);
            }
            tower.Money = 5_000_000;
            return tower;
        }

        private static StepResult DigOnce(TowerState tower, IEnumerable<double> levels)
        {
            var commands = levels
                .Select((level, index) => new QueuedCommand { Id = "c" + index, Command = new BuildFloorCommand { Level = level, X0 = 10, X1 = 13 } })
                .ToList();
            return Step.Run(tower, commands, 0);
        }

        /// <summary>First tower, in seed order, whose next dig of these levels finds treasure.</summary>
        private static TowerState LuckyTower(double[] levels, Action<TowerState>? prepare = null)
        {
            for (var seed = 1; seed < 500; seed++)
            {
                var tower = TowerWithBasementRoom(seed, levels);
                prepare?.Invoke(tower);
                var found = tower.TreasureLevels.Count;
                if (DigOnce(tower.Clone(), levels).State.TreasureLevels.Count > found) return tower;
            }
            throw new InvalidOperationException("No seed found treasure");
        }

        private static string RngJson(RngState rng) => JsonConvert.SerializeObject(rng);

        [Fact(DisplayName = "pays the band amount into the events ledger and reports it")]
        public void PaysTheBand()
        {
            var tower = LuckyTower(new double[] { -4 });
            var result = DigOnce(tower, new double[] { -4 });
            Assert.Equal(100_000, result.State.Ledger.CurrentWeek["events"].Income);
            Assert.Equal(new List<double> { -4 }, result.State.TreasureLevels);
            var events = result.Events.Select(engineEvent => TestJson.Canonical(engineEvent)).ToList();
            Assert.Contains(TestJson.Canonical(new { type = "treasureFound", step = 0, commandId = "c0", level = -4, amount = 100_000 }), events);
            Assert.Contains(
                TestJson.Canonical(new
                {
                    type = "news",
                    step = 0,
                    commandId = "c0",
                    key = "news.treasure",
                    unitId = (string?)null,
                    @params = new { level = -4, amount = 100_000 },
                }),
                events);
        }

        [Theory(DisplayName = "pays level the band amount")]
        [InlineData(-2, 50_000)]
        [InlineData(-6, 100_000)]
        [InlineData(-9, 200_000)]
        public void PaysBandByLevel(double level, double amount)
        {
            var result = DigOnce(LuckyTower(new[] { level }), new[] { level });
            Assert.Equal(amount, result.State.Ledger.CurrentWeek["events"].Income);
        }

        [Fact(DisplayName = "never rolls again for a level that gave treasure")]
        public void NeverRollsAgain()
        {
            var tower = LuckyTower(new double[] { -4 });
            var found = DigOnce(tower, new double[] { -4 }).State;
            var rng = RngJson(found.Rng);
            var again = Step.Run(found, new[]
            {
                new QueuedCommand { Id = "c9", Command = new BuildFloorCommand { Level = -4, X0 = 20, X1 = 23 } },
            }, 0);
            Assert.Equal(rng, RngJson(again.State.Rng));
            Assert.Equal(new List<double> { -4 }, again.State.TreasureLevels);
        }

        [Fact(DisplayName = "rolls for the deepest dug level, then for the next one once it has given treasure")]
        public void DeepestFirst()
        {
            var tower = LuckyTower(new double[] { -3, -5 });
            Assert.Contains(-5, DigOnce(tower, new double[] { -3, -5 }).State.TreasureLevels);

            var deepAlreadyGave = LuckyTower(new double[] { -3, -5 }, candidate => candidate.TreasureLevels = new List<double> { -5 });
            var result = DigOnce(deepAlreadyGave, new double[] { -3, -5 });
            Assert.Contains(-3, result.State.TreasureLevels);
        }

        [Fact(DisplayName = "does not draw when the command adds no new basement cell")]
        public void NoDrawWithoutNewBasement()
        {
            var tower = TowerWithBasementRoom(1);
            var rng = RngJson(tower.Rng);
            var result = Step.Run(tower, new[]
            {
                new QueuedCommand { Id = "c1", Command = new BuildFloorCommand { Level = 3, X0 = 0, X1 = 1 } },
            }, 0);
            Assert.Equal(rng, RngJson(result.State.Rng));
        }

        [Fact(DisplayName = "does not draw when every dug level has given treasure")]
        public void NoDrawWhenAllGave()
        {
            var tower = TowerWithBasementRoom(1, new double[] { -4 });
            tower.TreasureLevels = new List<double> { -4 };
            var rng = RngJson(tower.Rng);
            var result = DigOnce(tower, new double[] { -4 });
            Assert.Equal(rng, RngJson(result.State.Rng));
        }

        [Fact(DisplayName = "respects the money cap")]
        public void MoneyCap()
        {
            var tower = LuckyTower(new double[] { -4 }, candidate => candidate.Money = Balance.MoneyCap - 10_000);
            var result = DigOnce(tower, new double[] { -4 });
            Assert.Equal(Balance.MoneyCap, result.State.Money);
            Assert.Equal(new List<double> { -4 }, result.State.TreasureLevels);
        }
    }
}
