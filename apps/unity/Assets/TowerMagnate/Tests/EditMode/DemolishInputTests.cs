using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>Ports of bindDemolishInput.test.ts. Answer plays the host: it hands each sent command its result in order.</summary>
    public sealed class DemolishInputTests
    {
        sealed class Harness
        {
            public readonly DemolishInput Input;
            public readonly List<Command> Sent = new List<Command>();
            public readonly List<string> Batches = new List<string>();
            public readonly List<Confirmation> Asked = new List<Confirmation>();
            public readonly List<Command> AskedFirst = new List<Command>();
            public readonly List<Action<bool>> Answers = new List<Action<bool>>();
            public readonly List<CommandResult> Finished = new List<CommandResult>();
            readonly Queue<Command> waiting = new Queue<Command>();

            public Harness(UiTestTower tower, IUnitDeals? deals = null)
                : this(tower, new ImmediateDeals(deals))
            {
            }

            public Harness(UiTestTower tower, IUnitDealsSource source)
            {
                var frame = tower.Frame();
                Input = new DemolishInput(() => frame, () => frame.PeopleStep, source);
                Input.Send += (command, batch) =>
                {
                    Sent.Add(command);
                    Batches.Add(batch);
                    waiting.Enqueue(command);
                };
                Input.Confirm += (confirmation, first, answer) =>
                {
                    Asked.Add(confirmation);
                    AskedFirst.Add(first);
                    Answers.Add(answer);
                };
                Input.Finished += (result, first) => Finished.Add(result);
            }

            public void Answer()
            {
                while (waiting.Count > 0)
                {
                    waiting.Dequeue();
                    Input.OnResult(CommandResult.Accepted("c", 0, 0, 500));
                }
            }

            public void Press(float x, int level) => Input.Press(new CellPoint(x, level));
            public void Move(float x, int level) => Input.Move(new CellPoint(x, level));
            public void Release(float x, int level) => Input.Release(new CellPoint(x, level));

            public IEnumerable<DemolishTarget> Targets => Sent.OfType<DemolishCommand>().Select(command => command.Target);
        }

        static UiTestTower World(string ruinsRow = "..rrr.rr..") =>
            new UiTestTower().Row(2, 0, new string('f', 40)).Row(3, 0, ruinsRow);

        static string Describe(DemolishTarget target) => target switch
        {
            DemolishRuins ruins => "ruins " + ruins.Level + " " + ruins.X,
            DemolishFloor floor => "floor " + floor.Level + " " + floor.X0 + "-" + floor.X1,
            DemolishUnit unit => "unit " + unit.Id,
            _ => target.Kind,
        };

        [Test]
        public void FramesWhatIsUnderThePointer()
        {
            var t = new Harness(World());
            t.Move(5, 2);
            Assert.AreEqual(new CellRect(5, 2, 1, 1), t.Input.Preview.Cells.Single());
            t.Move(5, 8);
            Assert.AreEqual(0, t.Input.Preview.Cells.Count);
        }

        [Test]
        public void RemovesAFloorRunFromPressToRelease()
        {
            var t = new Harness(World());
            t.Press(8, 2);
            t.Move(3, 2);
            Assert.AreEqual(new CellRect(3, 2, 6, 1), t.Input.Preview.Cells.Single());
            Assert.AreEqual(RunKind.Floor, t.Input.Preview.Run);
            t.Release(3, 2);
            CollectionAssert.AreEqual(new[] { "floor 2 3-8" }, t.Targets.Select(Describe));
        }

        [Test]
        public void ClearsOneRuinedCellOnAClick()
        {
            var t = new Harness(World());
            t.Move(3, 3);
            Assert.AreEqual(new CellRect(3, 3, 1, 1), t.Input.Preview.Cells.Single());
            t.Press(3, 3);
            t.Release(3, 3);
            CollectionAssert.AreEqual(new[] { "ruins 3 3" }, t.Targets.Select(Describe));
        }

        [Test]
        public void RunsOneCommandPerRuinedCellInOneBatchSkippingTheGaps()
        {
            var t = new Harness(World());
            t.Press(7, 3);
            t.Move(2, 3);
            t.Release(2, 3);
            Assert.AreEqual(1, t.Sent.Count, "one command at a time, the next after its result");
            t.Answer();
            CollectionAssert.AreEqual(new[] { "ruins 3 2", "ruins 3 3", "ruins 3 4", "ruins 3 6", "ruins 3 7" }, t.Targets.Select(Describe));
            Assert.AreEqual(1, t.Batches.Distinct().Count());
            StringAssert.StartsWith("demolish-run-", t.Batches[0]);
        }

        [Test]
        public void ReportsARuinsRunOnceWithTheSummedRefund()
        {
            var t = new Harness(World());
            t.Press(7, 3);
            t.Release(2, 3);
            t.Answer();
            var result = t.Finished.Single();
            Assert.AreEqual((true, 0.0, 2500.0), (result.Ok, result.Cost!.Value, result.Refund!.Value));
        }

        [Test]
        public void SendsA40CellRunAndReportsItOnce()
        {
            var t = new Harness(World(new string('r', 40)));
            t.Press(0, 3);
            t.Move(39, 3);
            t.Release(39, 3);
            t.Answer();
            Assert.AreEqual(40, t.Sent.Count);
            Assert.AreEqual(20_000, t.Finished.Single().Refund);
        }

        [Test]
        public void SendsNothingWhenACancelDropsTheDrag()
        {
            var t = new Harness(World());
            t.Press(8, 2);
            Assert.IsTrue(t.Input.Active);
            t.Input.Cancel();
            Assert.IsFalse(t.Input.Active);
            t.Release(8, 2);
            CollectionAssert.IsEmpty(t.Sent);
        }

        [Test]
        public void DemolishesASingleUnitOnTheReleaseWithoutAsking()
        {
            var t = new Harness(World().Unit("u9", "office", 4, 2));
            t.Press(4, 2);
            CollectionAssert.IsEmpty(t.Sent);
            t.Release(4, 2);
            CollectionAssert.IsEmpty(t.Asked);
            CollectionAssert.AreEqual(new[] { "unit u9" }, t.Targets.Select(Describe));
        }

        [Test]
        public void AsksBeforeDemolishingACinemaOnAClick()
        {
            // Spec: a target whose build price is 500.000 or more asks first, even alone.
            var t = new Harness(World().Unit("u9", "cinema", 4, 2));
            t.Press(4, 2);
            t.Release(4, 2);
            var question = t.Asked.Single();
            Assert.AreEqual((ConfirmKind.Expensive, "cinema", 0), (question.Kind, question.UnitType, question.Units));
            Assert.AreEqual("demolishExpensive", ConfirmDialogs.DialogId(question));
            CollectionAssert.IsEmpty(t.Sent);
            t.Answers[0](false);
            CollectionAssert.AreEqual(new[] { "unit u9" }, t.Targets.Select(Describe));
        }

        static UiTestTower SweepWorld() =>
            World().Row(5, 0, new string('f', 40)).Unit("a", "office", 0, 2).Unit("b", "office", 20, 2).Unit("c", "office", 20, 5);

        [Test]
        public void FramesEveryUnitThePointerCrossesSkippingNoneOnAFastDrag()
        {
            var t = new Harness(SweepWorld());
            t.Press(1, 2);
            t.Move(30, 2);
            Assert.AreEqual(2, t.Input.Preview.Cells.Count);
            CollectionAssert.IsEmpty(t.Sent);
        }

        [Test]
        public void AsksOnceForSeveralUnitsAndDemolishesThemAllAfterAYes()
        {
            var t = new Harness(SweepWorld());
            t.Press(1, 2);
            t.Move(21, 2);
            t.Move(21, 5);
            t.Release(21, 5);
            Assert.AreEqual((ConfirmKind.Expensive, 3), (t.Asked[0].Kind, t.Asked[0].Units));
            CollectionAssert.IsEmpty(t.Sent);
            t.Answers[0](false);
            t.Answer();
            CollectionAssert.AreEqual(new[] { "unit a", "unit b", "unit c" }, t.Targets.Select(Describe));
            Assert.AreEqual(1, t.Batches.Distinct().Count());
        }

        [Test]
        public void SumsTheIndemnityOfTheRentedUnitsInTheSweep()
        {
            var tower = World().Unit("a", "office", 0, 2).Unit("b", "office", 20, 2, occupied: true);
            var deals = new DemolishPlanTests.Deals();
            deals.Rents["b"] = 9000;
            var t = new Harness(tower, deals);
            t.Press(1, 2);
            t.Move(21, 2);
            t.Release(21, 2);
            Assert.AreEqual((ConfirmKind.Rented, 9000.0, 2), (t.Asked[0].Kind, t.Asked[0].Indemnity, t.Asked[0].Units));
            t.Answers[0](true);
            var unlist = (SetListedCommand)t.Sent.Single();
            Assert.AreEqual(("b", false), (unlist.UnitId, unlist.Listed));
        }

        [Test]
        public void OffersToBuyEveryOwnedCondoInTheSweepForTheSummedAppraisals()
        {
            var tower = World().Row(5, 0, new string('f', 40))
                .Unit("a", "condo", 0, 2, occupied: true).Unit("b", "condo", 20, 2, occupied: true).Unit("c", "office", 20, 5);
            var deals = new DemolishPlanTests.Deals();
            deals.Appraisals["a"] = 70_000;
            deals.Appraisals["b"] = 50_000;
            var t = new Harness(tower, deals);
            t.Press(1, 2);
            t.Move(21, 2);
            t.Release(21, 2);
            Assert.AreEqual((ConfirmKind.BuyCondo, 120_000.0, 2), (t.Asked[0].Kind, t.Asked[0].Price, t.Asked[0].Units));
            Assert.AreEqual("buyBackCondos", ConfirmDialogs.DialogId(t.Asked[0]));
            t.Answers[0](false);
            t.Answer();
            CollectionAssert.AreEqual(new[] { ("a", 70_000.0), ("b", 50_000.0) },
                t.Sent.Cast<BuyBackCondoCommand>().Select(command => (command.UnitId, command.Price)));
        }

        [Test]
        public void BuysOnlyTheOwnedCondosWhenTheSweepMixesThemWithOtherUnits()
        {
            var tower = World().Unit("a", "office", 0, 2).Unit("b", "condo", 20, 2, occupied: true);
            var deals = new DemolishPlanTests.Deals();
            deals.Appraisals["b"] = 50_000;
            var t = new Harness(tower, deals);
            t.Press(1, 2);
            t.Move(21, 2);
            t.Release(21, 2);
            Assert.AreEqual((ConfirmKind.BuyCondo, 50_000.0, 0), (t.Asked[0].Kind, t.Asked[0].Price, t.Asked[0].Units));
            t.Answers[0](false);
            var buy = (BuyBackCondoCommand)t.Sent.Single();
            Assert.AreEqual(("b", 50_000.0), (buy.UnitId, buy.Price));
        }

        [Test]
        public void OffersToBuyACondoWithOwnersOnAClickAndBuysItAfterAYes()
        {
            var tower = World().Unit("b", "condo", 20, 2, occupied: true);
            var deals = new DemolishPlanTests.Deals();
            deals.Appraisals["b"] = 70_000;
            var t = new Harness(tower, deals);
            t.Press(21, 2);
            t.Release(21, 2);
            Assert.AreEqual((ConfirmKind.BuyCondo, 70_000.0), (t.Asked[0].Kind, t.Asked[0].Price));
            Assert.IsInstanceOf<BuyBackCondoCommand>(t.AskedFirst[0]);
            t.Answers[0](false);
            Assert.AreEqual("b", ((BuyBackCondoCommand)t.Sent.Single()).UnitId);
        }

        [Test]
        public void SendsNothingWhenACancelDropsTheSweep()
        {
            var t = new Harness(SweepWorld());
            t.Press(1, 2);
            t.Move(21, 2);
            t.Input.Cancel();
            t.Release(21, 2);
            CollectionAssert.IsEmpty(t.Sent);
            CollectionAssert.IsEmpty(t.Asked);
        }

        [Test]
        public void AsksAboutARentedOfficeAndUnlistsItOnKeepContractWithoutDemolishing()
        {
            var tower = World().Unit("u5", "office", 4, 2, occupied: true);
            var deals = new DemolishPlanTests.Deals();
            deals.Rents["u5"] = 9000;
            var t = new Harness(tower, deals);
            t.Press(5, 2);
            t.Release(5, 2);
            Assert.AreEqual((ConfirmKind.Rented, 9000.0), (t.Asked[0].Kind, t.Asked[0].Indemnity));
            CollectionAssert.IsEmpty(t.Sent);
            t.Answers[0](true);
            var unlist = (SetListedCommand)t.Sent.Single();
            Assert.AreEqual(("u5", false), (unlist.UnitId, unlist.Listed));
        }

        [Test]
        public void ConfirmsAShaftEndWithTheShaftDialog()
        {
            var tower = World().Row(1, 0, new string('l', 40)).Shaft("s1", "standard", 30, 1, 5);
            var t = new Harness(tower);
            t.Press(31, 5);
            t.Release(31, 5);
            Assert.AreEqual("demolishShaft", ConfirmDialogs.DialogId(t.Asked.Single()));
            CollectionAssert.IsEmpty(t.Sent);
            t.Answers[0](false);
            CollectionAssert.AreEqual(new[] { "shaft" }, t.Targets.Select(Describe));
        }

        /// <summary>A deals source that answers only when the test says so, like SimHost.Ask a few frames later.</summary>
        sealed class LateDeals : IUnitDealsSource
        {
            public readonly List<IReadOnlyList<string>> Asked = new List<IReadOnlyList<string>>();
            readonly List<Action<IUnitDeals?>> pending = new List<Action<IUnitDeals?>>();

            public void Load(IReadOnlyList<string> unitIds, Action<IUnitDeals?> ready)
            {
                Asked.Add(unitIds);
                pending.Add(ready);
            }

            public void AnswerAll(IUnitDeals deals)
            {
                foreach (var ready in pending) ready(deals);
                pending.Clear();
            }
        }

        [Test]
        public void ARentedOfficeAsksOnlyOnceItsDealsArrive()
        {
            var tower = World().Unit("u5", "office", 4, 2, occupied: true);
            var deals = new DemolishPlanTests.Deals();
            deals.Rents["u5"] = 9000;
            var late = new LateDeals();
            var t = new Harness(tower, late);
            t.Press(5, 2);
            t.Release(5, 2);
            CollectionAssert.AreEqual(new[] { "u5" }, late.Asked.Single());
            CollectionAssert.IsEmpty(t.Asked, "the question waits for the deals");
            CollectionAssert.IsEmpty(t.Sent);
            late.AnswerAll(deals);
            Assert.AreEqual((ConfirmKind.Rented, 9000.0), (t.Asked.Single().Kind, t.Asked[0].Indemnity));
            CollectionAssert.IsEmpty(t.Sent);
        }

        [Test]
        public void ACondoBuybackOffersThePriceThatArrives()
        {
            var tower = World().Unit("b", "condo", 20, 2, occupied: true);
            var deals = new DemolishPlanTests.Deals();
            deals.Appraisals["b"] = 70_000;
            var late = new LateDeals();
            var t = new Harness(tower, late);
            t.Press(21, 2);
            t.Release(21, 2);
            CollectionAssert.IsEmpty(t.Asked);
            late.AnswerAll(deals);
            Assert.AreEqual((ConfirmKind.BuyCondo, 70_000.0), (t.Asked.Single().Kind, t.Asked[0].Price));
            t.Answers[0](false);
            var buy = (BuyBackCondoCommand)t.Sent.Single();
            Assert.AreEqual(("b", 70_000.0), (buy.UnitId, buy.Price));
        }

        [Test]
        public void ADroppedInputIgnoresDealsThatArriveLate()
        {
            var tower = World().Unit("u5", "office", 4, 2, occupied: true);
            var deals = new DemolishPlanTests.Deals();
            deals.Rents["u5"] = 9000;
            var late = new LateDeals();
            var t = new Harness(tower, late);
            t.Press(5, 2);
            t.Release(5, 2);
            t.Input.Drop();
            late.AnswerAll(deals);
            CollectionAssert.IsEmpty(t.Asked);
            CollectionAssert.IsEmpty(t.Sent);
        }

        [Test]
        public void AShaftEndAsksWithoutLoadingDeals()
        {
            var tower = World().Row(1, 0, new string('l', 40)).Shaft("s1", "standard", 30, 1, 5);
            var late = new LateDeals();
            var t = new Harness(tower, late);
            t.Press(31, 5);
            t.Release(31, 5);
            CollectionAssert.IsEmpty(late.Asked);
            Assert.AreEqual("demolishShaft", ConfirmDialogs.DialogId(t.Asked.Single()));
        }

        static (UiTestTower, DemolishPlanTests.Deals) RentedSpan()
        {
            var tower = World().Unit("u5", "office", 5, 2, occupied: true).Unit("u6", "office", 20, 2, occupied: true);
            var deals = new DemolishPlanTests.Deals();
            deals.Rents["u5"] = 9000;
            deals.Rents["u6"] = 4000;
            return (tower, deals);
        }

        [Test]
        public void SendsTheFloorDemolitionWithoutAskingWhenTheUnitsAreNotRented()
        {
            var t = new Harness(World().Unit("u5", "office", 5, 2));
            t.Press(1, 2);
            t.Release(9, 2);
            CollectionAssert.IsEmpty(t.Asked);
            CollectionAssert.AreEqual(new[] { "floor 2 1-9" }, t.Targets.Select(Describe));
        }

        [Test]
        public void AsksWithTheSummedIndemnityAndDemolishesOnlyAfterAYes()
        {
            var (tower, deals) = RentedSpan();
            var t = new Harness(tower, deals);
            t.Press(1, 2);
            t.Release(25, 2);
            Assert.AreEqual((ConfirmKind.Rented, 13_000.0), (t.Asked[0].Kind, t.Asked[0].Indemnity));
            CollectionAssert.IsEmpty(t.Sent);
            t.Answers[0](false);
            CollectionAssert.AreEqual(new[] { "floor 2 1-25" }, t.Targets.Select(Describe));
        }

        [Test]
        public void UnlistsEveryRentedUnitOnKeepContractAndSendsNoDemolition()
        {
            var (tower, deals) = RentedSpan();
            var t = new Harness(tower, deals);
            t.Press(1, 2);
            t.Release(25, 2);
            t.Answers[0](true);
            t.Answer();
            CollectionAssert.AreEqual(new[] { "u5", "u6" }, t.Sent.Cast<SetListedCommand>().Select(command => command.UnitId));
        }

        [Test]
        public void DoesNotAskForASpanWithOnlyWalls()
        {
            var (tower, deals) = RentedSpan();
            var t = new Harness(tower, deals);
            t.Press(30, 2);
            t.Release(35, 2);
            CollectionAssert.IsEmpty(t.Asked);
            Assert.AreEqual(1, t.Sent.Count);
        }

        [Test]
        public void HoveringAllocatesNothingOnceWarm()
        {
            var t = new Harness(SweepWorld().Shaft("s1", "standard", 32, 1, 5).Car(1, 0, 32, 3, 3));
            for (var x = 0; x < 40; x++) t.Move(x + 0.5f, 2);
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var frame = 0; frame < 400; frame++) t.Move(frame % 40 + 0.25f, 2 + frame % 3);
            t.Input.Refresh();
            Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);
        }
    }
}
