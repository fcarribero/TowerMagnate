using System.Collections.Generic;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>Ports of buildPlan.test.ts, the hand grab and the express stops.</summary>
    public sealed class BuildPlanTests
    {
        [Test]
        public void DragsFloorsAndLobbiesClicksUnitsAndTransportIgnoresTheRest()
        {
            Assert.AreEqual(BuildMode.Drag, BuildPlan.ModeOf("floor"));
            Assert.AreEqual(BuildMode.Drag, BuildPlan.ModeOf("lobby"));
            Assert.AreEqual(BuildMode.Click, BuildPlan.ModeOf("office"));
            Assert.AreEqual(BuildMode.Click, BuildPlan.ModeOf("stairs"));
            Assert.AreEqual(BuildMode.None, BuildPlan.ModeOf("inspect"));
            Assert.AreEqual(BuildMode.Demolish, BuildPlan.ModeOf("bulldozer"));
            Assert.AreEqual(BuildMode.Shaft, BuildPlan.ModeOf("standard-elevator"));
            Assert.AreEqual(BuildMode.Hand, BuildPlan.ModeOf("hand"));
        }

        [Test]
        public void BuildsAUnitAtTheClickedCell()
        {
            var command = (BuildUnitCommand)BuildPlan.CommandForClick("office", 4, 3)!;
            Assert.AreEqual(("office", 4.0, 3.0), (command.UnitType, command.X, command.Level));
        }

        [Test]
        public void BuildsStairsAndEscalatorsAsTransport()
        {
            var command = (BuildTransportCommand)BuildPlan.CommandForClick("escalator", 10, 2)!;
            Assert.AreEqual(("escalator", 10.0, 2.0), (command.TransportType, command.X, command.Level));
        }

        [Test]
        public void SendsNothingOnClickForADragTool() => Assert.IsNull(BuildPlan.CommandForClick("floor", 1, 2));

        [Test]
        public void OrdersTheEndColumnsWhicheverWayTheDragWent()
        {
            var command = (BuildFloorCommand)BuildPlan.CommandForDrag("floor", 1, 12, 5, 4)!;
            Assert.AreEqual((5.0, 4.0, 12.0), (command.Level, command.X0, command.X1));
        }

        [Test]
        public void CarriesTheLobbyHeight()
        {
            var command = (BuildLobbyCommand)BuildPlan.CommandForDrag("lobby", 2, 3, 1, 9)!;
            Assert.AreEqual((1.0, 3.0, 9.0, 2.0), (command.Level, command.X0, command.X1, command.Height));
        }

        [Test]
        public void SpansLevelsBottomFirstWithoutLevelZero()
        {
            Assert.AreEqual(new ShaftSpan(1, 5, 5), BuildPlan.SpanOf(5, 1));
            Assert.AreEqual(new ShaftSpan(-1, 1, 2), BuildPlan.SpanOf(-1, 1));
        }

        [Test]
        public void KnowsTheHeightLimitAndPriceOfEachShaftType()
        {
            Assert.AreEqual(30, BuildPlan.ShaftMaxFloors(0));
            Assert.AreEqual(0, BuildPlan.ShaftMaxFloors(2));
            Assert.AreEqual(280_000, BuildPlan.ShaftCost(0));
        }

        [Test]
        public void FindsTheShaftUnderACell()
        {
            var layout = new UiTestTower().Shaft("s1", "standard", 10, 1, 9).Layout();
            Assert.AreEqual("s1", BuildPlan.ShaftIdAt(layout, 10, 9));
            Assert.IsNull(BuildPlan.ShaftIdAt(layout, 9, 5));
            Assert.IsNull(BuildPlan.ShaftIdAt(layout, 10, 10));
        }

        [Test]
        public void GrabsAShaftByTheCloserEnd()
        {
            // Spec: "press near a shaft end (the closer end)". Levels 1 to 9 are dense indexes 10 to 18.
            var layout = new UiTestTower().Shaft("s1", "standard", 10, 1, 9).Layout();
            var grab = new ShaftGrab();
            Assert.IsTrue(grab.TryGrab(new CellPoint(11.5f, 9), layout));
            Assert.AreEqual(("s1", ShaftEnd.Top), (grab.ShaftId, grab.End));
            Assert.IsTrue(grab.TryGrab(new CellPoint(11.5f, 1), layout));
            Assert.AreEqual(ShaftEnd.Bottom, grab.End);
            Assert.IsTrue(grab.TryGrab(new CellPoint(11.5f, 8), layout));
            Assert.AreEqual(ShaftEnd.Top, grab.End, "level 8 is nearer the top");
            Assert.IsTrue(grab.TryGrab(new CellPoint(11.5f, 2), layout));
            Assert.AreEqual(ShaftEnd.Bottom, grab.End, "level 2 is nearer the base");
            Assert.IsTrue(grab.TryGrab(new CellPoint(11.5f, 5), layout));
            Assert.AreEqual(ShaftEnd.Top, grab.End, "the middle takes the top, as a one-level shaft does");
            Assert.IsTrue(grab.TryGrab(new CellPoint(11.5f, 10), layout));
            Assert.AreEqual(ShaftEnd.Top, grab.End, "the machine room over the top");
            Assert.IsTrue(grab.TryGrab(new CellPoint(11.5f, -1), layout));
            Assert.AreEqual(ShaftEnd.Bottom, grab.End, "the pit under the base");
            Assert.AreEqual(1, grab.Bottom);
            Assert.AreEqual(9, grab.Top);

            Assert.IsFalse(grab.TryGrab(new CellPoint(11.5f, 11), layout), "two levels over the top is not near");
            Assert.IsFalse(grab.TryGrab(new CellPoint(30f, 2), layout));
            Assert.IsFalse(grab.Active);
        }

        [Test]
        public void AGrabNearAnEndMovesThatEndByAsManyLevelsAsThePointer()
        {
            var layout = new UiTestTower().Shaft("s1", "standard", 10, 1, 9).Layout();
            var grab = new ShaftGrab();
            Assert.IsTrue(grab.TryGrab(new CellPoint(11.5f, 8), layout));
            Assert.AreEqual(9, grab.Preview.Levels, "a press alone changes nothing");
            Assert.IsNull(grab.Release(), "a click without a drag sends nothing");

            Assert.IsTrue(grab.TryGrab(new CellPoint(11.5f, 8), layout));
            grab.Move(new CellPoint(11.5f, 12));
            var command = grab.Release();
            Assert.IsNotNull(command);
            Assert.AreEqual((1d, 13d), (command!.Bottom, command.Top), "four levels up from the top");

            Assert.IsTrue(grab.TryGrab(new CellPoint(11.5f, 2), layout));
            grab.Move(new CellPoint(11.5f, -1));
            command = grab.Release();
            Assert.IsNotNull(command);
            Assert.AreEqual((-2d, 9d), (command!.Bottom, command.Top), "level 2 to -1 is two dense levels down (there is no level 0), so the base goes from 1 to -2");
        }

        [Test]
        public void GrowsAOneLevelShaftDownIntoTheBasementOrUpTheWayItIsDragged()
        {
            var layout = new UiTestTower().Shaft("s1", "standard", 10, 1, 1).Layout();
            var grab = new ShaftGrab();
            Assert.IsTrue(grab.TryGrab(new CellPoint(11, 1), layout));
            grab.Move(new CellPoint(11, -2));
            var down = grab.Release()!;
            Assert.AreEqual(("s1", -2.0, 1.0), (down.ShaftId, down.Bottom, down.Top));

            grab.TryGrab(new CellPoint(11, 1), layout);
            grab.Move(new CellPoint(11, 4));
            var up = grab.Release()!;
            Assert.AreEqual((1.0, 4.0), (up.Bottom, up.Top));

            grab.TryGrab(new CellPoint(11, 1), layout);
            Assert.IsNull(grab.Release());
        }

        [Test]
        public void StretchesTheGrabbedEndAndSendsNothingWhenItCrossesTheOtherOne()
        {
            var layout = new UiTestTower().Shaft("s4", "standard", 30, 1, 10).Layout();
            var grab = new ShaftGrab();
            grab.TryGrab(new CellPoint(30, 10), layout);
            grab.Move(new CellPoint(30, 12));
            Assert.AreEqual((30, 1, 12, true), (grab.Preview.Footprint.X, grab.Preview.Footprint.Level, grab.Preview.Footprint.Floors, grab.Preview.Ok));
            var command = grab.Release()!;
            Assert.AreEqual((1.0, 12.0), (command.Bottom, command.Top));

            grab.TryGrab(new CellPoint(30, 1), layout);
            grab.Move(new CellPoint(30, 3));
            var bottom = grab.Release()!;
            Assert.AreEqual((3.0, 10.0), (bottom.Bottom, bottom.Top));

            grab.TryGrab(new CellPoint(30, 10), layout);
            grab.Move(new CellPoint(30, -2));
            Assert.IsFalse(grab.Preview.Ok);
            Assert.IsNull(grab.Release());
        }

        [Test]
        public void ShowsAResizeRedPastTheShaftLimitAndKeepsNothingAfterCancel()
        {
            var layout = new UiTestTower().Shaft("s4", "standard", 30, 1, 10).Layout();
            var grab = new ShaftGrab();
            grab.TryGrab(new CellPoint(30, 10), layout);
            grab.Move(new CellPoint(30, 31));
            Assert.IsFalse(grab.Preview.Ok);
            Assert.AreEqual(ErrorCodes.ShaftTooTall, grab.Preview.Error);
            grab.Cancel();
            Assert.IsFalse(grab.Active);
            Assert.IsNull(grab.Release());
        }

        [Test]
        public void SnapsExpressEndsToTheBasementsTheMainLobbyAndTheSkyLobbies()
        {
            Assert.AreEqual(1, BuildPlan.SnapExpressLevel(1));
            Assert.AreEqual(1, BuildPlan.SnapExpressLevel(5));
            Assert.AreEqual(15, BuildPlan.SnapExpressLevel(12));
            Assert.AreEqual(30, BuildPlan.SnapExpressLevel(29));
            Assert.AreEqual(-3, BuildPlan.SnapExpressLevel(-3));
            Assert.AreEqual(90, BuildPlan.SnapExpressLevel(104));
        }

        [Test]
        public void GivesTheNextColumnsToTheRightAndToTheLeftOfTheBuiltOnes()
        {
            var into = new List<int>();
            BuildPlan.AdjacentSlots(10, 30, 9, 0, 0, into);
            CollectionAssert.AreEqual(new[] { 19, 28 }, into);
            into.Clear();
            BuildPlan.AdjacentSlots(10, 5, 9, 0, 0, into);
            CollectionAssert.AreEqual(new[] { 1 }, into);
            into.Clear();
            BuildPlan.AdjacentSlots(10, 5, 9, -1, 2, into);
            CollectionAssert.IsEmpty(into);
            BuildPlan.AdjacentSlots(10, 18, 9, 0, 0, into);
            CollectionAssert.IsEmpty(into);
        }

        [Test]
        public void PredictsTheChargeOfAFloorRunFromItsNewCellsOnly()
        {
            var tower = new UiTestTower().Row(2, 10, new string('f', 30)).Row(3, 12, "fff");
            var input = new PlacementInput(tower.Layout(), 1e12, 6, false, new int[LayoutSnapshot.LevelCount]);
            var floorPrice = ((PerCellCost)Balance.UnitCatalog["floor"].Cost).Amount;
            Assert.AreEqual(5 * floorPrice, PlacementCheck.Cost(new BuildFloorCommand { Level = 3, X0 = 10, X1 = 17 }, input));
        }
    }
}
