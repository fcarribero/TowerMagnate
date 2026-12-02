using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    public class NewsTests
    {
        private const double Gap = 360;

        private static TowerState TowerAt(double step)
        {
            var tower = State.CreateTower(7);
            tower.Step = step;
            return tower;
        }

        private static Dictionary<string, double> Sent(TowerState state) =>
            state.NewsSent.Entries.ToDictionary(entry => entry.Key, entry => entry.Value);

        [Fact(DisplayName = "reports the key, unit and params and remembers the step")]
        public void ReportsAndRemembers()
        {
            var tower = TowerAt(500);
            var events = News.EmitNews(tower, "news.treasure", new NewsTarget { Params = new NoticeParams { Level = -3, Amount = 50_000 } });
            var only = Assert.Single(events);
            Assert.Equal("news", only.Type);
            Assert.Equal(500, only.Step);
            Assert.Equal("news.treasure", only.Key);
            Assert.Null(only.UnitId);
            Assert.Equal(-3, only.Params.Level);
            Assert.Equal(50_000, only.Params.Amount);
            Assert.Null(only.Params.N);
            Assert.Equal("u4", News.EmitNews(tower, "news.officeLeft", new NewsTarget { UnitId = "u4" })[0].UnitId);
            var expected = new Dictionary<string, double>
            {
                ["news.treasure|level:-3"] = 500,
                ["news.officeLeft|unit:u4"] = 500,
            };
            Assert.Equal(expected.OrderBy(pair => pair.Key), Sent(tower).OrderBy(pair => pair.Key));
        }

        [Fact(DisplayName = "drops the same key and unit within 359 steps and sends it at 360")]
        public void DropsWithinGap()
        {
            var tower = TowerAt(1_000);
            News.EmitNews(tower, "news.officeLeft", new NewsTarget { UnitId = "u4" });
            tower.Step += Gap - 1;
            Assert.Empty(News.EmitNews(tower, "news.officeLeft", new NewsTarget { UnitId = "u4" }));
            Assert.Single(News.EmitNews(tower, "news.officeLeft", new NewsTarget { UnitId = "u5" }));
            tower.Step += 1;
            Assert.Single(News.EmitNews(tower, "news.officeLeft", new NewsTarget { UnitId = "u4" }));
        }

        [Fact(DisplayName = "scopes level keys by the level param")]
        public void LevelScope()
        {
            var tower = TowerAt(1_000);
            News.EmitNews(tower, "news.cockroaches", new NewsTarget { Params = new NoticeParams { Level = 12 } });
            tower.Step += 10;
            Assert.Empty(News.EmitNews(tower, "news.cockroaches", new NewsTarget { Params = new NoticeParams { Level = 12 } }));
            Assert.Single(News.EmitNews(tower, "news.cockroaches", new NewsTarget { Params = new NoticeParams { Level = 13 } }));
        }

        [Fact(DisplayName = "scopes event keys by event id")]
        public void EventScope()
        {
            var tower = TowerAt(1_000);
            News.EmitNews(tower, "news.bombThreat", new NewsTarget { EventId = "e1" });
            Assert.Empty(News.EmitNews(tower, "news.bombThreat", new NewsTarget { EventId = "e1" }));
            Assert.Single(News.EmitNews(tower, "news.bombThreat", new NewsTarget { EventId = "e2" }));
        }

        [Fact(DisplayName = "sends a daily key once per game day from 00:00")]
        public void DailyKey()
        {
            var tower = TowerAt(5_000);
            News.EmitNews(tower, "news.medicalFull");
            tower.Step = Clock.StepsPerDay - 1;
            Assert.Empty(News.EmitNews(tower, "news.medicalFull"));
            tower.Step = Clock.StepsPerDay;
            Assert.Single(News.EmitNews(tower, "news.medicalFull"));
        }

        [Fact(DisplayName = "leaves the state and ledger unchanged when it drops a notice")]
        public void LeavesStateUnchanged()
        {
            var tower = TowerAt(1_000);
            News.EmitNews(tower, "news.balanceNegative");
            tower.Step += 10;
            var before = tower.Clone();
            Assert.Empty(News.EmitNews(tower, "news.balanceNegative"));
            Assert.Equal(Hash.HashState(before), Hash.HashState(tower));
            Assert.Equal(Serialization.SerializeState(before), Serialization.SerializeState(tower));
        }

        [Fact(DisplayName = "forgets slots older than a day when it sends")]
        public void ForgetsOldSlots()
        {
            var tower = TowerAt(100);
            News.EmitNews(tower, "news.officeLeft", new NewsTarget { UnitId = "u4" });
            tower.Step += Clock.StepsPerDay;
            News.EmitNews(tower, "news.santa");
            var sent = Sent(tower);
            Assert.Single(sent);
            Assert.Equal(100 + Clock.StepsPerDay, sent["news.santa|tower"]);
        }

        private const double Charge = 30_000;

        /// <summary>Charges $30,000 every 10 steps and reports when the balance goes below $0, then refills it.</summary>
        private static readonly Engine DrainingEngine = Step.CreateEngine(new EngineRules(
            new Dictionary<string, CommandHandler>(),
            new SimulationSystem[]
            {
                context =>
                {
                    var state = context.State;
                    if (state.Step % 10 != 0) return;
                    var before = state.Money;
                    Money.ChargeMoney(state, "events", Charge);
                    if (before >= 0 && state.Money < 0) context.Events.AddRange(News.EmitNews(state, "news.balanceNegative"));
                    if (state.Money < 0) state.Money = 0;
                },
            }));

        private static TowerState DrainingTower()
        {
            var tower = State.CreateTower(11);
            tower.Money = Charge - 1;
            return tower;
        }

        private static int BalanceNews(TowerState state) => state.Notices.Count(notice => notice.Key == "news.balanceNegative");

        private static readonly QueuedCommand[] NoCommands = new QueuedCommand[0];

        [Fact(DisplayName = "sends one balance notice for two drains 10 steps apart and another 360 steps later")]
        public void OneBalanceNotice()
        {
            var first = DrainingEngine.Step(DrainingTower(), NoCommands, 20);
            Assert.Equal(1, BalanceNews(first.State));
            var later = DrainingEngine.Step(first.State, NoCommands, (int)Gap);
            Assert.Equal(2, BalanceNews(later.State));
        }

        [Fact(DisplayName = "rate-limits the same after a save and restore")]
        public void RateLimitsAfterRestore()
        {
            var first = DrainingEngine.Step(DrainingTower(), NoCommands, 15);
            var restored = Serialization.DeserializeState(Serialization.SerializeState(first.State));
            var live = DrainingEngine.Step(first.State, NoCommands, 5 + (int)Gap);
            var reloaded = DrainingEngine.Step(restored, NoCommands, 5 + (int)Gap);
            Assert.Equal(2, BalanceNews(reloaded.State));
            Assert.Equal(Hash.HashState(live.State), Hash.HashState(reloaded.State));
        }

        [Fact(DisplayName = "gives the same state hash after 1,000 steps from a restored snapshot")]
        public void SameHashAfterRestore()
        {
            var start = DrainingEngine.Step(DrainingTower(), NoCommands, 25);
            var restored = Serialization.DeserializeState(Serialization.SerializeState(start.State));
            // The step changes start.State in place, so the news memory is compared before it runs.
            Assert.Equal(Sent(start.State), Sent(restored));
            var live = DrainingEngine.Step(start.State, NoCommands, 1_000);
            var reloaded = DrainingEngine.Step(restored, NoCommands, 1_000);
            Assert.Equal(Hash.HashState(live.State), Hash.HashState(reloaded.State));
        }

        // Supplementary: balanceNegativeNews has no TS test of its own.
        [Fact(DisplayName = "reports a negative balance only when a change took it below zero")]
        public void BalanceNegativeNews()
        {
            var tower = TowerAt(10);
            tower.Money = -5;
            Assert.Empty(News.BalanceNegativeNews(tower, -1));
            Assert.Single(News.BalanceNegativeNews(tower, 5));
            tower.Step += 1;
            Assert.Empty(News.BalanceNegativeNews(tower, 5, 10));
            tower.Money = 3;
            Assert.Empty(News.BalanceNegativeNews(tower, 9));
        }
    }
}
