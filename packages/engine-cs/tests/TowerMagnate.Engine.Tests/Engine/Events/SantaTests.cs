using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests.Events
{
    /// <summary>Port of events/santa.test.ts.</summary>
    public class SantaTests
    {
        private const double StepsPerHour = 360;

        private static double SantaStep(double year) =>
            Calendar.StepOfDate(new CalendarDateTime { Year = year, Month = 12, Day = 24, Hour = 22 });

        /// <summary>A tower whose next step is `target`, so a one-step run lands on it.</summary>
        private static TowerState TowerJustBefore(double target)
        {
            var tower = State.CreateTower(9);
            tower.Step = target - 1;
            return tower;
        }

        private static string SantaNews(double step) =>
            TestJson.Canonical(new { type = "news", step, key = "news.santa", unitId = (string?)null, @params = new { } });

        [Fact(DisplayName = "is due only at 22:00 on 24 December")]
        public void DueOnlyOnChristmasEve()
        {
            Assert.True(Santa.IsSantaStep(SantaStep(1)));
            Assert.True(Santa.IsSantaStep(SantaStep(4)));
            Assert.False(Santa.IsSantaStep(SantaStep(1) - 1));
            Assert.False(Santa.IsSantaStep(SantaStep(1) + 1));
            Assert.False(Santa.IsSantaStep(SantaStep(1) - Clock.StepsPerDay));
            Assert.False(Santa.IsSantaStep(SantaStep(1) + Clock.StepsPerDay));
            Assert.False(Santa.IsSantaStep(Calendar.StepOfDate(new CalendarDateTime { Year = 1, Month = 11, Day = 24, Hour = 22 })));
        }

        [Fact(DisplayName = "emits news.santa once over 24 and 25 December of year 1")]
        public void OnceOverChristmas()
        {
            var tower = State.CreateTower(9);
            tower.Step = Calendar.StepOfDate(new CalendarDateTime { Year = 1, Month = 12, Day = 24 });
            var events = Step.Run(tower, new QueuedCommand[0], (int)(2 * Clock.StepsPerDay)).Events;
            var santa = events.OfType<NewsEvent>().Where(news => news.Key == "news.santa").ToList();
            Assert.Equal("[" + SantaNews(SantaStep(1)) + "]", TestJson.Canonical(santa));
        }

        [Fact(DisplayName = "comes back the next year")]
        public void NextYear()
        {
            var events = Step.Run(TowerJustBefore(SantaStep(2)), new QueuedCommand[0], 1).Events;
            Assert.Contains(SantaNews(SantaStep(2)), events.Select(engineEvent => TestJson.Canonical(engineEvent)));
        }

        [Fact(DisplayName = "changes nothing in the tower besides the notice")]
        public void ChangesNothingElse()
        {
            var before = TowerJustBefore(SantaStep(1));
            var quiet = TowerJustBefore(SantaStep(1) - StepsPerHour);
            var withSanta = Step.Run(before, new QueuedCommand[0], 1).State;
            var withoutSanta = Step.Run(quiet, new QueuedCommand[0], 1).State;
            Assert.Equal(new[] { "news.santa" }, withSanta.Notices.Select(notice => notice.Key).ToArray());
            foreach (var state in new[] { withSanta, withoutSanta })
            {
                state.Step = 0;
                state.Notices.Clear();
                state.NewsSent = new JsRecord<double>();
            }
            Assert.Equal(Serialization.SerializeState(withoutSanta), Serialization.SerializeState(withSanta));
        }
    }
}
