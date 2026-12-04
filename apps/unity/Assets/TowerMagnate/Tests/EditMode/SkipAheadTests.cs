using NUnit.Framework;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>Port of the web's skipAhead.test.ts, plus the run of a skip that useSkipAhead.ts keeps.</summary>
    public sealed class SkipAheadTests
    {
        const double Hour = 360;
        const double Day = 24 * Hour;

        static DecisionOpenedEvent Decision(string kind) => new DecisionOpenedEvent { Step = 1, EventId = "e1", Kind = kind, DeadlineStep = 2 };

        static NewsEvent News(string key) => new NewsEvent { Step = 1, Key = key };

        [Test]
        public void MorningEndsAtSevenTodayBeforeSevenAndAtSevenTomorrowAfterIt()
        {
            Assert.AreEqual(7 * Hour, SkipAhead.EndStep(SkipTarget.Tomorrow7, 2 * Hour));
            Assert.AreEqual(Day + 7 * Hour, SkipAhead.EndStep(SkipTarget.Tomorrow7, 7 * Hour));
            Assert.AreEqual(2 * Day + 7 * Hour, SkipAhead.EndStep(SkipTarget.Tomorrow7, Day + 20 * Hour));
        }

        [Test]
        public void MondayEndsAtTheNextMondayAWeekLaterOnAMonday()
        {
            Assert.AreEqual(7 * Day, SkipAhead.EndStep(SkipTarget.NextMonday, 0));
            Assert.AreEqual(7 * Day, SkipAhead.EndStep(SkipTarget.NextMonday, 3 * Day + 5));
            Assert.AreEqual(14 * Day, SkipAhead.EndStep(SkipTarget.NextMonday, 7 * Day));
        }

        [Test]
        public void TheNextEventHasNoEndStep()
        {
            Assert.IsNull(SkipAhead.EndStep(SkipTarget.NextEvent, 100));
        }

        [Test]
        public void EndsOnADecisionANewRatingTheVipAndAlertsNotOnMoney()
        {
            Assert.IsTrue(SkipAhead.EndsSkip(Decision("fire")));
            Assert.IsTrue(SkipAhead.EndsSkip(new StarsChangedEvent { Step = 1, Stars = 2 }));
            Assert.IsTrue(SkipAhead.EndsSkip(new DisasterEvent { Step = 1, Kind = "bomb" }));
            Assert.IsTrue(SkipAhead.EndsSkip(new WeddingCompletedEvent { Step = 1 }));
            Assert.IsTrue(SkipAhead.EndsSkip(News("news.vipArrives")));
            Assert.IsTrue(SkipAhead.EndsSkip(News("news.fire")), "an alert notice");
            Assert.IsFalse(SkipAhead.EndsSkip(News("news.officeLeft")), "a notice that is not an alert");
            Assert.IsFalse(SkipAhead.EndsSkip(new UnitMoneyEvent { Step = 1, Amount = 5, Reason = "rent" }));
        }

        [Test]
        public void ASkipToAStepRunsUntilItAndGivesThePreviousSpeedBack()
        {
            var skip = new SkipAhead();
            Assert.IsFalse(skip.Running);
            skip.Start(SkipTarget.Tomorrow7, 2 * Hour, 2);
            Assert.IsTrue(skip.Running);
            Assert.AreEqual(SkipTarget.Tomorrow7, skip.Target);
            Assert.AreEqual(2, skip.Previous);
            Assert.IsNull(skip.Tick(7 * Hour - 1));
            Assert.AreEqual(2, skip.Tick(7 * Hour + 3));
            Assert.IsFalse(skip.Running);
            Assert.IsNull(skip.Tick(8 * Hour), "a skip ends once");
        }

        [Test]
        public void AnEventEndsEveryKindOfSkip()
        {
            var skip = new SkipAhead();
            skip.Start(SkipTarget.NextMonday, 0, 3);
            Assert.IsNull(skip.OnEvent(News("news.officeLeft")));
            Assert.AreEqual(3, skip.OnEvent(Decision("bomb")));
            Assert.IsFalse(skip.Running);

            skip.Start(SkipTarget.NextEvent, 0, 1);
            Assert.IsNull(skip.Tick(100 * Day), "the next event has no end step");
            Assert.AreEqual(1, skip.OnEvent(new StarsChangedEvent { Step = 1, Stars = 3 }));
            Assert.IsNull(skip.OnEvent(new StarsChangedEvent { Step = 2, Stars = 4 }), "nothing runs");
        }

        [Test]
        public void ASecondStartKeepsTheFirstPreviousSpeed()
        {
            var skip = new SkipAhead();
            skip.Start(SkipTarget.NextEvent, 0, 2);
            skip.Start(SkipTarget.Tomorrow7, 0, SkipAhead.SkipSpeed);
            Assert.AreEqual(2, skip.Previous);
            Assert.AreEqual(2, skip.Tick(7 * Hour));
        }

        [Test]
        public void CancelStopsWithoutASpeed()
        {
            var skip = new SkipAhead();
            skip.Start(SkipTarget.NextEvent, 0, 4);
            skip.Cancel();
            Assert.IsFalse(skip.Running);
            Assert.IsNull(skip.OnEvent(Decision("fire")));
        }

        [Test]
        public void SkipsRunAtX20()
        {
            Assert.AreEqual(20, GameSpeeds.Multipliers[SkipAhead.SkipSpeed]);
        }
    }
}
