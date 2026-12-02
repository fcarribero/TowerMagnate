using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    public class NoticesTests
    {
        private static EngineEvent News(double step, string key, string? unitId = null, NoticeParams? parameters = null) =>
            new NewsEvent { Step = step, Key = key, UnitId = unitId, Params = parameters ?? new NoticeParams() };

        private static void AssertNotice(Notice notice, string id, double step, string key, string? unitId,
            double? level = null, double? amount = null, double? n = null, string? option = null)
        {
            Assert.Equal(id, notice.Id);
            Assert.Equal(step, notice.Step);
            Assert.Equal(key, notice.Key);
            Assert.Equal(unitId, notice.UnitId);
            Assert.Equal(level, notice.Params.Level);
            Assert.Equal(amount, notice.Params.Amount);
            Assert.Equal(n, notice.Params.N);
            Assert.Null(notice.Params.M);
            Assert.Equal(option, notice.Params.Option);
        }

        [Fact(DisplayName = "keeps the news of a step with its unit and game time")]
        public void KeepsNewsOfAStep()
        {
            var tower = new TowerState();
            Notices.RecordNotices(tower, new[] { News(40, "news.officeLeft", "u3"), News(40, "news.starsUp") });
            Assert.Equal(2, tower.Notices.Count);
            AssertNotice(tower.Notices[0], "n40.0", 40, "news.officeLeft", "u3");
            AssertNotice(tower.Notices[1], "n40.1", 40, "news.starsUp", null);
        }

        [Fact(DisplayName = "keeps the level, amount and star count a news text fills in")]
        public void KeepsParams()
        {
            var tower = new TowerState();
            Notices.RecordNotices(tower, new EngineEvent[]
            {
                News(7, "news.bombExploded", null, new NoticeParams { Level = 7 }),
                new NewsEvent
                {
                    Step = 7,
                    CommandId = "c1",
                    Key = "news.treasure",
                    UnitId = null,
                    Params = new NoticeParams { Level = -3, Amount = 50_000 },
                },
                News(7, "news.starsUp", null, new NoticeParams { N = 3 }),
            });
            AssertNotice(tower.Notices[0], "n7.0", 7, "news.bombExploded", null, level: 7);
            AssertNotice(tower.Notices[1], "n7.1", 7, "news.treasure", null, level: -3, amount: 50_000);
            AssertNotice(tower.Notices[2], "n7.2", 7, "news.starsUp", null, n: 3);
        }

        [Fact(DisplayName = "gives the default-decision news no unit and ignores other events")]
        public void IgnoresOtherEvents()
        {
            var tower = new TowerState();
            Notices.RecordNotices(tower, new EngineEvent[]
            {
                News(9, "news.decisionDefault", null, new NoticeParams { Option = "burn" }),
                new LeaseSignedEvent { Step = 9, UnitId = "u1" },
            });
            Assert.Single(tower.Notices);
            AssertNotice(tower.Notices[0], "n9.0", 9, "news.decisionDefault", null, option: "burn");
        }

        [Fact(DisplayName = "keeps only the last notices")]
        public void KeepsOnlyLast()
        {
            var tower = new TowerState();
            var kept = (int)Balance.NoticesKept;
            var events = Enumerable.Range(0, kept + 5).Select(index => News(index, "news.x")).ToList();
            Notices.RecordNotices(tower, events);
            Assert.Equal(kept, tower.Notices.Count);
            Assert.Equal(5, tower.Notices[0].Step);
            Assert.Equal(kept + 4, tower.Notices.Last().Step);
        }

        [Fact(DisplayName = "records the news of a decision that timed out")]
        public void RecordsTimedOutDecision()
        {
            var tower = State.CreateTower(1);
            Decisions.OpenFire(new StepContext(tower), 4);
            var state = Step.Run(tower, new List<QueuedCommand>(), 400).State;
            var notice = Assert.Single(state.Notices);
            Assert.Equal("n360.0", notice.Id);
            Assert.Equal(360, notice.Step);
            Assert.Equal("news.decisionDefault", notice.Key);
            Assert.Null(notice.UnitId);
            Assert.Equal("{\"option\":\"burn\"}", TestJson.Canonical(notice.Params));
        }

        [Fact(DisplayName = "copies the params of an event instead of sharing them")]
        public void CopiesParams()
        {
            var tower = new TowerState();
            var parameters = new NoticeParams { Level = 2 };
            Notices.RecordNotices(tower, new[] { News(1, "news.fire", null, parameters) });
            parameters.Level = 9;
            Assert.Equal(2, tower.Notices[0].Params.Level);
        }
    }
}
