using NUnit.Framework;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>Port of incomeEvents.test.ts: which money changes float over a unit.</summary>
    public sealed class IncomeEventsTests
    {
        static UnitMoneyEvent Income(double amount, string unitId) => new UnitMoneyEvent { Amount = amount, UnitId = unitId, Reason = "rent", Step = 1 };

        [Test]
        public void FloatsTheAmountOfAUnit()
        {
            Assert.IsTrue(IncomeEvents.TryFloat(Income(25000, "unit-1"), out var amount, out var unitId));
            Assert.AreEqual(25000, amount);
            Assert.AreEqual("unit-1", unitId);
        }

        [Test]
        public void FloatsMoneySpentOrLostAsANegativeAmount()
        {
            Assert.IsTrue(IncomeEvents.TryFloat(Income(-40000, "unit-1"), out var amount, out _));
            Assert.AreEqual(-40000, amount);
        }

        [Test]
        public void SkipsMoneyWithoutAUnitAndZeroAmounts()
        {
            Assert.IsFalse(IncomeEvents.TryFloat(Income(500, ""), out _, out _));
            Assert.IsFalse(IncomeEvents.TryFloat(Income(0, "unit-1"), out _, out _));
            Assert.IsFalse(IncomeEvents.TryFloat(Income(-300, ""), out _, out _));
        }

        [Test]
        public void SkipsEventsThatAreNotMoney()
        {
            Assert.IsFalse(IncomeEvents.TryFloat(new WeddingCompletedEvent(), out var amount, out var unitId));
            Assert.AreEqual(0, amount);
            Assert.AreEqual("", unitId);
            Assert.IsFalse(IncomeEvents.TryFloat(new NewsEvent { Key = "news.santa" }, out _, out _));
        }
    }
}
