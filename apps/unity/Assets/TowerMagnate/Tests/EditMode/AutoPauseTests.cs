using NUnit.Framework;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>Port of the web's autoPause.test.ts; the settings' storage is ClientSettingsTests.</summary>
    public sealed class AutoPauseTests
    {
        static readonly DecisionOpenedEvent Bomb = new DecisionOpenedEvent { Step = 10, EventId = "e1", Kind = "bomb", DeadlineStep = 400 };
        static readonly DecisionOpenedEvent Fire = new DecisionOpenedEvent { Step = 10, EventId = "e2", Kind = "fire", DeadlineStep = 400 };
        static readonly NewsEvent Vip = new NewsEvent { Step = 10, Key = "news.vipArrives" };
        static readonly UnitMoneyEvent Money = new UnitMoneyEvent { Step = 10, Amount = 100, Reason = "rent" };

        [Test]
        public void NamesTheTriggerOfABombAFireAndTheVipArrival()
        {
            Assert.AreEqual(AutoPauseTrigger.Bomb, AutoPause.TriggerOf(Bomb));
            Assert.AreEqual(AutoPauseTrigger.Fire, AutoPause.TriggerOf(Fire));
            Assert.AreEqual(AutoPauseTrigger.Vip, AutoPause.TriggerOf(Vip));
            Assert.IsNull(AutoPause.TriggerOf(Money));
            Assert.IsNull(AutoPause.TriggerOf(new DecisionOpenedEvent { Kind = "wedding" }));
        }

        [Test]
        public void PausesOnlyAboveX1AndWhenTheTriggerIsOn()
        {
            var all = new AutoPause();
            Assert.IsTrue(all.Bomb && all.Fire && all.Vip, "every trigger starts on");
            Assert.IsTrue(all.ShouldPause(Bomb, 3), "x5");
            Assert.IsFalse(all.ShouldPause(Bomb, 1), "x1");
            Assert.IsFalse(all.ShouldPause(Bomb, 0), "paused");
            Assert.IsTrue(all.ShouldPause(Vip, 5));
            Assert.IsTrue(all.ShouldPause(Fire, 2));
            Assert.IsFalse(new AutoPause { Bomb = false }.ShouldPause(Bomb, 5));
            Assert.IsFalse(new AutoPause { Vip = false }.ShouldPause(Vip, 5));
            Assert.IsFalse(all.ShouldPause(Money, 5));
        }
    }
}
