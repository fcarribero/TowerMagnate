using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    public class NewsLimitTests
    {
        private const double Gap = 360;

        private static JsRecord<double> EmittedAt(double step, string key, NewsTarget target) =>
            NewsLimit.RememberNews(new JsRecord<double>(), key, target, step);

        [Fact(DisplayName = "drops the same key and unit within 359 steps and allows it at 360")]
        public void DropsWithinGap()
        {
            var memory = EmittedAt(1_000, "news.officeLeft", new NewsTarget { UnitId = "u4" });
            Assert.False(NewsLimit.IsNewsAllowed(memory, "news.officeLeft", new NewsTarget { UnitId = "u4" }, 1_000 + Gap - 1));
            Assert.True(NewsLimit.IsNewsAllowed(memory, "news.officeLeft", new NewsTarget { UnitId = "u4" }, 1_000 + Gap));
        }

        [Fact(DisplayName = "allows the same key for another unit at once")]
        public void AnotherUnit()
        {
            var memory = EmittedAt(1_000, "news.officeLeft", new NewsTarget { UnitId = "u4" });
            Assert.True(NewsLimit.IsNewsAllowed(memory, "news.officeLeft", new NewsTarget { UnitId = "u5" }, 1_001));
        }

        [Fact(DisplayName = "scopes level keys by level")]
        public void LevelScope()
        {
            var memory = EmittedAt(1_000, "news.cockroaches", new NewsTarget { Params = new NoticeParams { Level = 12 } });
            Assert.False(NewsLimit.IsNewsAllowed(memory, "news.cockroaches", new NewsTarget { Params = new NoticeParams { Level = 12 } }, 1_010));
            Assert.True(NewsLimit.IsNewsAllowed(memory, "news.cockroaches", new NewsTarget { Params = new NoticeParams { Level = 13 } }, 1_010));
        }

        [Fact(DisplayName = "allows a daily key once per game day from 00:00")]
        public void DailyKey()
        {
            var lateMonday = Clock.StepsPerDay - 100;
            var memory = EmittedAt(5_000, "news.medicalFull", new NewsTarget());
            Assert.False(NewsLimit.IsNewsAllowed(memory, "news.medicalFull", new NewsTarget(), lateMonday));
            Assert.True(NewsLimit.IsNewsAllowed(memory, "news.medicalFull", new NewsTarget(), Clock.StepsPerDay));
        }

        [Fact(DisplayName = "still applies the gap to a daily key across midnight")]
        public void GapAcrossMidnight()
        {
            var memory = EmittedAt(Clock.StepsPerDay - 10, "news.medicalFull", new NewsTarget());
            Assert.False(NewsLimit.IsNewsAllowed(memory, "news.medicalFull", new NewsTarget(), Clock.StepsPerDay + 10));
        }
    }
}
