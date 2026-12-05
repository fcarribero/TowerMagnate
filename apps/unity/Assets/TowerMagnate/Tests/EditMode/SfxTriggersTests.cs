using System.Collections.Generic;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class SfxTriggersTests
    {
        static List<string> Events(params EngineEvent[] events)
        {
            var into = new List<string>();
            foreach (var e in events) SfxTriggers.ForEvent(e, into);
            return into;
        }

        static CommandResult Result(bool ok) => ok ? CommandResult.Accepted("c1", 0, 0, 0) : CommandResult.Rejected("c1", 0, "NO");

        [Test]
        public void AcceptedBuildCommandsGiveBuildPlace()
        {
            Assert.AreEqual("build.place", SfxTriggers.ForCommand(new BuildUnitCommand(), Result(true)));
            Assert.AreEqual("build.place", SfxTriggers.ForCommand(new BuildFloorCommand(), Result(true)));
            Assert.AreEqual("build.place", SfxTriggers.ForCommand(new BuildLobbyCommand(), Result(true)));
            Assert.AreEqual("build.place", SfxTriggers.ForCommand(new BuildTransportCommand(), Result(true)));
            Assert.AreEqual("build.place", SfxTriggers.ForCommand(new BuildShaftCommand(), Result(true)));
            Assert.AreEqual("build.place", SfxTriggers.ForCommand(new AddCarCommand(), Result(true)));
            Assert.AreEqual("build.place", SfxTriggers.ForCommand(new ResizeShaftCommand(), Result(true)));
        }

        [Test]
        public void RejectedCommandsGiveNothing()
        {
            Assert.IsNull(SfxTriggers.ForCommand(new BuildUnitCommand(), Result(false)));
            Assert.IsNull(SfxTriggers.ForCommand(new RemoveCarCommand(), Result(false)));
        }

        [Test]
        public void DemolishAndRemoveCarGiveBuildDemolish()
        {
            Assert.AreEqual("build.demolish", SfxTriggers.ForCommand(new RemoveCarCommand(), Result(true)));
            Assert.AreEqual("build.demolish", SfxTriggers.ForCommand(new DemolishCommand(), Result(true)));
        }

        [Test]
        public void OtherCommandsHaveNoSound()
        {
            Assert.IsNull(SfxTriggers.ForCommand(new SetPriceCommand(), Result(true)));
        }

        [Test]
        public void IncomeSoundsAndSpendingDoesNot()
        {
            CollectionAssert.AreEqual(new[] { "money.income" }, Events(new UnitMoneyEvent { UnitId = "u1", Amount = 5 }));
            CollectionAssert.IsEmpty(Events(new UnitMoneyEvent { UnitId = "u1", Amount = -5 }));
        }

        [Test]
        public void BombThreatGivesTheAlarmAndNotTheNotice()
        {
            CollectionAssert.AreEqual(new[] { "event.bomb" }, Events(new NewsEvent { Key = "news.bombThreat" }));
            CollectionAssert.AreEqual(new[] { "event.fire" }, Events(new NewsEvent { Key = "news.fire" }));
        }

        [Test]
        public void EndNoticesStopTheAlarmAndStillShowTheNotice()
        {
            CollectionAssert.AreEqual(new[] { "event.bomb.end", "notice.show" }, Events(new NewsEvent { Key = "news.bombFound" }));
            CollectionAssert.AreEqual(new[] { "event.bomb.end", "notice.show" }, Events(new NewsEvent { Key = "news.bombPaid" }));
            CollectionAssert.AreEqual(new[] { "event.bomb.end", "notice.show" }, Events(new NewsEvent { Key = "news.bombExploded" }));
            CollectionAssert.AreEqual(new[] { "event.fire.end", "notice.show" }, Events(new NewsEvent { Key = "news.fireHelicopter" }));
            CollectionAssert.AreEqual(new[] { "event.fire.end", "notice.show" }, Events(new NewsEvent { Key = "news.fireOut" }));
        }

        [Test]
        public void OtherNewsGivesTheNotice()
        {
            CollectionAssert.AreEqual(new[] { "notice.show" }, Events(new NewsEvent { Key = "news.rentPaid" }));
        }

        [Test]
        public void DecisionOpenedStartsItsAlarm()
        {
            CollectionAssert.AreEqual(new[] { "event.bomb" }, Events(new DecisionOpenedEvent { EventId = "e1", Kind = "bomb" }));
            CollectionAssert.AreEqual(new[] { "event.fire" }, Events(new DecisionOpenedEvent { EventId = "e2", Kind = "fire" }));
        }

        [Test]
        public void DecisionClosedStopsTheAlarmOfItsKind()
        {
            var open = new Dictionary<string, string>();
            var into = new List<string>();
            SfxTriggers.ForEvent(new DecisionOpenedEvent { EventId = "e1", Kind = "bomb" }, into, open);
            into.Clear();
            SfxTriggers.ForEvent(new DecisionClosedEvent { EventId = "e1" }, into, open);
            CollectionAssert.AreEqual(new[] { "event.bomb.end" }, into);
            CollectionAssert.IsEmpty(open);
        }

        [Test]
        public void DecisionClosedWithoutAKnownKindStopsBothAlarms()
        {
            CollectionAssert.AreEqual(new[] { "event.bomb.end", "event.fire.end" }, Events(new DecisionClosedEvent { EventId = "e9" }));
        }

        [Test]
        public void DecisionClosedOfAnIdTheTowerNeverOpenedStopsNothing()
        {
            var open = new Dictionary<string, string> { ["e1"] = "bomb" };
            var into = new List<string>();
            SfxTriggers.ForEvent(new DecisionClosedEvent { EventId = "e9" }, into, open);
            CollectionAssert.IsEmpty(into);
            CollectionAssert.AreEqual(new[] { "e1" }, open.Keys);
        }

        [Test]
        public void WeddingGivesTheBells()
        {
            CollectionAssert.AreEqual(new[] { "event.wedding" }, Events(new WeddingCompletedEvent()));
        }
    }
}
