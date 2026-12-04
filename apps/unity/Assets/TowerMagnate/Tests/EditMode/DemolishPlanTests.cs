using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>Ports of demolishPlan.test.ts and the dialog ids of DemolishConfirm.tsx.</summary>
    public sealed class DemolishPlanTests
    {
        /// <summary>Leases and appraisals by unit id, as the presenter will hand them in.</summary>
        internal sealed class Deals : IUnitDeals
        {
            public readonly Dictionary<string, double> Rents = new Dictionary<string, double>();
            public readonly Dictionary<string, double> Appraisals = new Dictionary<string, double>();

            public bool TryLeaseRent(string unitId, out double weeklyRent) => Rents.TryGetValue(unitId, out weeklyRent);

            public double BuyBackPrice(string unitId) => Appraisals.TryGetValue(unitId, out var price) ? price : 0;
        }

        static UiTestTower World() => new UiTestTower().Row(2, 0, new string('f', 60)).Row(1, 0, new string('l', 60));

        static DemolishPick Pick(UiTestTower tower, float x, int level) => DemolishPlan.Pick(new CellPoint(x, level), tower.Frame(), 103);

        static Command? CommandAt(UiTestTower tower, float x, int level, IUnitDeals? deals = null)
        {
            var frame = tower.Frame();
            var pick = DemolishPlan.Pick(new CellPoint(x, level), frame, 103);
            return pick.Kind == PickKind.None ? null : DemolishPlan.CommandOf(pick, frame.Layout!, deals);
        }

        static Confirmation? ConfirmationAt(UiTestTower tower, float x, int level, IUnitDeals? deals = null)
        {
            var frame = tower.Frame();
            return DemolishPlan.ConfirmationOf(DemolishPlan.Pick(new CellPoint(x, level), frame, 103), frame.Layout!, deals);
        }

        static void AssertTarget<T>(Command? command, System.Func<T, bool> matches) where T : DemolishTarget
        {
            Assert.IsInstanceOf<DemolishCommand>(command);
            var target = ((DemolishCommand)command!).Target;
            Assert.IsInstanceOf<T>(target);
            Assert.IsTrue(matches((T)target), "unexpected target");
        }

        [Test]
        public void ReturnsNothingOverEmptySky() => Assert.AreEqual(PickKind.None, Pick(World(), 3, 9).Kind);

        [Test]
        public void PicksAFloorTileAndALobbyTileAsOneColumnRuns()
        {
            var floor = Pick(World(), 3, 2);
            Assert.AreEqual(RunKind.Floor, floor.Run);
            AssertTarget<DemolishFloor>(DemolishPlan.CommandOf(floor, World().Layout(), null), t => t.Level == 2 && t.X0 == 3 && t.X1 == 3);
            Assert.AreEqual(RunKind.Lobby, Pick(World(), 3, 1).Run);
        }

        [Test]
        public void PrefersAUnitOverTheFloorUnderItWithoutAskingForAnOffice()
        {
            var tower = World().Unit("u1", "office", 10, 2);
            AssertTarget<DemolishUnit>(CommandAt(tower, 12, 2), t => t.Id == "u1");
            Assert.IsNull(ConfirmationAt(tower, 12, 2));
        }

        [Test]
        public void AsksBeforeDemolishingACinema()
        {
            var confirmation = ConfirmationAt(World().Unit("u1", "cinema", 10, 2), 10, 2)!;
            Assert.AreEqual((ConfirmKind.Expensive, "cinema"), (confirmation.Kind, confirmation.UnitType));
        }

        [Test]
        public void OffersToBuyBackACondoWithOwnersAtItsAppraisalInsteadOfDemolishingIt()
        {
            var tower = World().Unit("u1", "condo", 10, 2, occupied: true);
            var deals = new Deals();
            deals.Appraisals["u1"] = 90_000;
            var command = (BuyBackCondoCommand)CommandAt(tower, 10, 2, deals)!;
            Assert.AreEqual(("u1", 90_000.0), (command.UnitId, command.Price));
            var confirmation = ConfirmationAt(tower, 10, 2, deals)!;
            Assert.AreEqual((ConfirmKind.BuyCondo, 90_000.0), (confirmation.Kind, confirmation.Price));
        }

        static UiTestTower ShaftWorld() => World().Shaft("s1", "standard", 40, 1, 5);

        [Test]
        public void PicksTheCarBeforeItsShaftAndTheShaftWhereNoCarIs()
        {
            var tower = ShaftWorld().Car(1, 0, 40, 3, 3).Car(1, 1, 40, 4, 4);
            var remove = (RemoveCarCommand)CommandAt(tower, 40, 3)!;
            Assert.AreEqual(("s1", 0.0), (remove.ShaftId, remove.CarIndex));
            AssertTarget<DemolishShaft>(CommandAt(tower, 40, 5), t => t.Id == "s1");
            Assert.IsNotNull(ConfirmationAt(tower, 40, 5));
        }

        [Test]
        public void TurnsAClickOnTheLastCarIntoTheWholeShaftWithTheLastCarConfirmation()
        {
            foreach (var level in new[] { 1, 3 })
            {
                var tower = ShaftWorld().Car(1, 0, 40, level, level);
                AssertTarget<DemolishShaft>(CommandAt(tower, 41, level), t => t.Id == "s1");
                var confirmation = ConfirmationAt(tower, 41, level)!;
                Assert.AreEqual((ConfirmKind.LastCar, "standard-elevator"), (confirmation.Kind, confirmation.UnitType));
                Assert.AreEqual(new CellRect(40, 1, 4, 5), Pick(tower, 41, level).Footprint);
            }
            // Away from the car, the middle of the shaft still offers nothing.
            Assert.AreEqual(PickKind.None, Pick(ShaftWorld().Car(1, 0, 40, 3, 3), 41, 2).Kind);
        }

        [Test]
        public void PicksACarAtItsInterpolatedLevel()
        {
            // The car moves from level 2 to level 4 over the frame; halfway it is on level 3.
            var tower = ShaftWorld().Car(1, 0, 40, 2, 4).Car(1, 1, 40, 5, 5);
            tower.PeopleFromStep = 100;
            tower.PeopleStep = 104;
            var frame = tower.Frame();
            Assert.AreEqual(PickKind.Car, DemolishPlan.Pick(new CellPoint(41, 3), frame, 102).Kind);
            Assert.AreEqual(PickKind.None, DemolishPlan.Pick(new CellPoint(41, 3), frame, 100.4).Kind);
            Assert.AreEqual(PickKind.Car, DemolishPlan.Pick(new CellPoint(41, 4), frame, 104).Kind);
        }

        [Test]
        public void DemolishesAShaftOnlyFromItsBaseOrItsTopWithAConfirmation()
        {
            var tower = ShaftWorld();
            AssertTarget<DemolishShaft>(CommandAt(tower, 41, 1), t => t.Id == "s1");
            var confirmation = ConfirmationAt(tower, 41, 1)!;
            Assert.AreEqual((ConfirmKind.Expensive, true), (confirmation.Kind, confirmation.Shaft));
            Assert.IsNotNull(ConfirmationAt(tower, 41, 5));
            Assert.AreEqual(PickKind.None, Pick(tower, 41, 3).Kind);
            Assert.AreEqual(PickKind.None, Pick(tower, 41, 2).Kind);
        }

        [Test]
        public void PicksATransport()
        {
            var tower = World().Transport("t1", "stairs", 20, 2);
            AssertTarget<DemolishTransport>(CommandAt(tower, 20, 2), t => t.Id == "t1");
            Assert.IsNull(ConfirmationAt(tower, 20, 2));
        }

        [Test]
        public void PicksRuinsBehindAShaftInsteadOfTheShaft()
        {
            var tower = new UiTestTower().Row(2, 0, new string('f', 41) + "r" + new string('f', 18)).Shaft("s1", "standard", 40, 1, 5);
            AssertTarget<DemolishRuins>(CommandAt(tower, 41, 2), t => t.Level == 2 && t.X == 41);
            Assert.AreEqual(PickKind.None, Pick(tower, 40, 2).Kind);
        }

        [Test]
        public void PicksAUnitBeforeRuinsAndRuinsBeforeLobbyAndFloor()
        {
            var ruined = new UiTestTower().Row(2, 0, "ffrrff").Row(1, 0, "llllll").Unit("u1", "office", 3, 2);
            AssertTarget<DemolishUnit>(CommandAt(ruined, 3, 2), t => t.Id == "u1");
            var bare = new UiTestTower().Row(2, 0, "ffrrff").Row(1, 0, "llllll");
            var ruins = Pick(bare, 3, 2);
            AssertTarget<DemolishRuins>(DemolishPlan.CommandOf(ruins, bare.Layout(), null), t => t.Level == 2 && t.X == 3);
            Assert.AreEqual(RunKind.Ruins, ruins.Run);
            Assert.AreEqual(new CellRect(3, 2, 1, 1), ruins.Footprint);
            Assert.AreEqual(RunKind.Floor, Pick(ruined, 1, 2).Run);
            Assert.AreEqual(RunKind.Lobby, Pick(ruined, 3, 1).Run);
        }

        [Test]
        public void SumsChargesAndRefundsWhenEveryCommandIsAccepted()
        {
            var combined = DemolishPlan.Combine(new[] { CommandResult.Accepted("a", 0, 0, 500), CommandResult.Accepted("b", 0, 10, 700) });
            Assert.AreEqual((true, 10.0, 1200.0), (combined.Ok, combined.Cost!.Value, combined.Refund!.Value));
        }

        [Test]
        public void ReturnsASingleRefusalWhenSomeCommandsAreRejected()
        {
            var combined = DemolishPlan.Combine(new[]
            {
                CommandResult.Accepted("a", 0, 0, 500),
                CommandResult.Rejected("b", 0, ErrorCodes.CellOccupied),
                CommandResult.Rejected("c", 0, ErrorCodes.CellOccupied),
            });
            Assert.AreEqual((false, ErrorCodes.CellOccupied), (combined.Ok, combined.Error));
        }

        [Test]
        public void AsksBeforeDemolishingARentedOfficeAndNamesAWeekOfRent()
        {
            var tower = World().Unit("u1", "office", 10, 2, occupied: true);
            var deals = new Deals();
            deals.Rents["u1"] = 12_000;
            var confirmation = ConfirmationAt(tower, 12, 2, deals)!;
            Assert.AreEqual((ConfirmKind.Rented, "office", 12_000.0), (confirmation.Kind, confirmation.UnitType, confirmation.Indemnity));
            var unlist = (SetListedCommand)DemolishPlan.UnlistCommands(confirmation).Single();
            Assert.AreEqual(("u1", false), (unlist.UnitId, unlist.Listed));
        }

        [Test]
        public void OffersNoUnlistingForAUnitThatIsAlreadyUnlisted()
        {
            var tower = World().Unit("u1", "office", 10, 2, occupied: true, listed: false);
            var deals = new Deals();
            deals.Rents["u1"] = 12_000;
            var confirmation = ConfirmationAt(tower, 12, 2, deals)!;
            Assert.AreEqual(ConfirmKind.Rented, confirmation.Kind);
            CollectionAssert.IsEmpty(DemolishPlan.UnlistCommands(confirmation));
        }

        [Test]
        public void DoesNotAskForAnUnrentedOffice() => Assert.IsNull(ConfirmationAt(World().Unit("u1", "office", 10, 2), 12, 2, new Deals()));

        static (UiTestTower Tower, Deals Deals) SpanWorld()
        {
            var tower = World()
                .Unit("a", "office", 10, 2, occupied: true)
                .Unit("b", "office", 30, 2, occupied: true, listed: false)
                .Unit("c", "office", 40, 2)
                .Unit("d", "office", 10, 3);
            var deals = new Deals();
            deals.Rents["a"] = 12_000;
            deals.Rents["b"] = 5000;
            return (tower, deals);
        }

        [Test]
        public void FindsTheUnitsWhoseFootprintTouchesTheSpanOnThatLevelOnly()
        {
            var layout = SpanWorld().Tower.Layout();
            var into = new List<UnitRef>();
            DemolishPlan.UnitsInSpan(layout, 2, 5, 11, into);
            CollectionAssert.AreEqual(new[] { "a" }, into.Select(unit => unit.Id));
            DemolishPlan.UnitsInSpan(layout, 2, 30, 0, into);
            CollectionAssert.AreEqual(new[] { "a", "b" }, into.Select(unit => unit.Id));
            DemolishPlan.UnitsInSpan(layout, 2, 0, 3, into);
            CollectionAssert.IsEmpty(into);
        }

        [Test]
        public void AsksNothingWhenTheSpanHasOnlyWalls()
        {
            var (tower, deals) = SpanWorld();
            Assert.IsNull(DemolishPlan.FloorRunConfirmation(tower.Layout(), deals, 2, 0, 3));
        }

        [Test]
        public void AsksNothingForUnrentedUnits()
        {
            var tower = World().Unit("c", "office", 40, 2);
            Assert.IsNull(DemolishPlan.FloorRunConfirmation(tower.Layout(), SpanWorld().Deals, 2, 38, 45));
        }

        [Test]
        public void SumsTheRentOfTheRentedUnitsAndUnlistsOnlyThoseStillListed()
        {
            var (tower, deals) = SpanWorld();
            var confirmation = DemolishPlan.FloorRunConfirmation(tower.Layout(), deals, 2, 0, 50)!;
            Assert.AreEqual((ConfirmKind.Rented, 17_000.0, 3), (confirmation.Kind, confirmation.Indemnity, confirmation.Units));
            var unlist = (SetListedCommand)DemolishPlan.UnlistCommands(confirmation).Single();
            Assert.AreEqual("a", unlist.UnitId);
        }

        [Test]
        public void LeavesACondoWithOwnersToTheEngineWhichRefusesTheRun()
        {
            var tower = World().Unit("k", "condo", 20, 2, occupied: true);
            Assert.IsNull(DemolishPlan.FloorRunConfirmation(tower.Layout(), new Deals(), 2, 20, 21));
        }

        [Test]
        public void MapsEachConfirmationToTheWebDialog()
        {
            Assert.AreEqual("buyBackCondo", ConfirmDialogs.DialogId(new Confirmation(ConfirmKind.BuyCondo, "condo", 1)));
            Assert.AreEqual("buyBackCondos", ConfirmDialogs.DialogId(new Confirmation(ConfirmKind.BuyCondo, "condo", 1, units: 2)));
            Assert.AreEqual("demolishExpensive", ConfirmDialogs.DialogId(new Confirmation(ConfirmKind.Expensive, "cinema", 1)));
            Assert.AreEqual("demolishShaft", ConfirmDialogs.DialogId(new Confirmation(ConfirmKind.Expensive, "standard-elevator", 1, shaft: true)));
            Assert.AreEqual("demolishUnits", ConfirmDialogs.DialogId(new Confirmation(ConfirmKind.Expensive, "office", 1, units: 3)));
            Assert.AreEqual("demolishRented", ConfirmDialogs.DialogId(new Confirmation(ConfirmKind.Rented, "office", 1)));
            Assert.AreEqual("demolishRentedUnits", ConfirmDialogs.DialogId(new Confirmation(ConfirmKind.Rented, "office", 1, units: 1)));
            Assert.AreEqual("demolishLastCar", ConfirmDialogs.DialogId(new Confirmation(ConfirmKind.LastCar, "standard-elevator", 1, shaft: true)));
        }

        [Test]
        public void ConfirmDialogIdsExistInTheStringTable()
        {
            var missing = ConfirmDialogs.AllIds.Where(id => !StringTableTests.Table.Has("dialog." + id + ".title")).ToList();
            CollectionAssert.IsEmpty(missing);
            Assert.AreEqual(8, ConfirmDialogs.AllIds.Count);
        }
    }
}
