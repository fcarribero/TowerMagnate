using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>Ports of bindBuildInput.test.ts. The host is played by Answer, which hands each sent command its result in order.</summary>
    public sealed class BuildInputTests
    {
        sealed class Harness
        {
            public readonly BuildInput Input;
            public readonly List<Command> Sent = new List<Command>();
            public readonly List<string> Batches = new List<string>();
            readonly Queue<Command> waiting = new Queue<Command>();
            readonly Func<Command, bool>? refuse;

            public Harness(string tool, int lobbyHeight = 1, Func<Command, string?>? check = null, Func<Command, bool>? refuse = null,
                Func<int, int>? lobbyHeightAt = null, Func<Command, double>? cost = null)
            {
                this.refuse = refuse;
                Input = new BuildInput(tool, check ?? (_ => null), () => lobbyHeight, cost, lobbyHeightAt);
                Input.Send += (command, batch) =>
                {
                    Sent.Add(command);
                    Batches.Add(batch);
                    waiting.Enqueue(command);
                };
            }

            /// <summary>The host's results, in order, until nothing waits; a result can make the input send more.</summary>
            public void Answer()
            {
                while (waiting.Count > 0)
                {
                    var command = waiting.Dequeue();
                    Input.OnResult(refuse != null && refuse(command)
                        ? CommandResult.Rejected("c", 0, ErrorCodes.InsufficientFunds)
                        : CommandResult.Accepted("c", 0, 10, 0));
                }
            }

            public void Press(float x, int level) => Input.Press(new CellPoint(x, level));
            public void Move(float x, int level) => Input.Move(new CellPoint(x, level));
            public void Release(float x, int level) => Input.Release(new CellPoint(x, level));
        }

        static int[] OfficeXs(IEnumerable<Command> sent) => sent.Cast<BuildUnitCommand>().Select(command => (int)command.X).ToArray();

        [Test]
        public void SendsOneBuildFloorForADrag()
        {
            var t = new Harness("floor");
            t.Press(2, 3);
            t.Move(5, 3);
            t.Move(8.7f, 3);
            t.Release(8, 3);
            var command = (BuildFloorCommand)t.Sent.Single();
            Assert.AreEqual((3.0, 2.0, 8.0), (command.Level, command.X0, command.X1));
        }

        [Test]
        public void ShowsTheDraggedRunAndClearsItOnRelease()
        {
            var t = new Harness("floor");
            t.Press(2, 3);
            t.Move(4, 3);
            Assert.IsTrue(t.Input.Preview.Visible);
            Assert.AreEqual(new CellRect(2, 3, 3, 1), t.Input.Preview.Footprint);
            t.Release(4, 3);
            Assert.IsTrue(t.Input.Preview.Visible, "the hover ghost stays after the release");
            Assert.IsFalse(t.Input.Preview.Dragging);
        }

        [Test]
        public void CountsOnlyTheNewCellsInTheFloorDragCost()
        {
            var tower = new UiTestTower().Row(2, 0, new string('f', 40)).Row(3, 4, "fff");
            var input = new PlacementInput(tower.Layout(), 1e12, 6, false, new int[LayoutSnapshot.LevelCount]);
            var t = new Harness("floor", check: command => PlacementCheck.Check(command, input), cost: command => PlacementCheck.Cost(command, input));
            var floorPrice = ((PerCellCost)Balance.UnitCatalog["floor"].Cost).Amount;
            t.Press(2, 3);
            t.Move(9, 3);
            Assert.AreEqual(5 * floorPrice, t.Input.Preview.Cost);
            Assert.IsTrue(t.Input.Preview.Ok);
            t.Move(6, 3);
            Assert.AreEqual(2 * floorPrice, t.Input.Preview.Cost);
        }

        [Test]
        public void ShowsTheFloorRunRedWithTheEngineError()
        {
            var t = new Harness("floor", check: _ => ErrorCodes.NoSupport);
            t.Press(2, 3);
            t.Move(4, 3);
            Assert.IsFalse(t.Input.Preview.Ok);
            Assert.AreEqual(ErrorCodes.NoSupport, t.Input.Preview.Error);
        }

        [Test]
        public void CancelsADragAndSendsNothing()
        {
            var t = new Harness("floor");
            t.Press(2, 3);
            Assert.IsTrue(t.Input.Active);
            t.Input.Cancel();
            Assert.IsFalse(t.Input.Active);
            t.Release(6, 3);
            CollectionAssert.IsEmpty(t.Sent);
        }

        [Test]
        public void IsNotActiveWithoutADragSoEscGoesThrough() => Assert.IsFalse(new Harness("floor").Input.Active);

        [Test]
        public void SendsBuildUnitOnPress()
        {
            var t = new Harness("office");
            t.Press(7.4f, 4);
            var command = (BuildUnitCommand)t.Sent.Single();
            Assert.AreEqual(("office", 7.0, 4.0), (command.UnitType, command.X, command.Level));
        }

        [Test]
        public void DoesNothingWithTheInspectTool()
        {
            var t = new Harness("inspect");
            t.Press(7, 4);
            t.Release(7, 4);
            CollectionAssert.IsEmpty(t.Sent);
        }

        [Test]
        public void SendsBuildShaftFromTheLowestToTheHighestDraggedLevel()
        {
            var t = new Harness("standard-elevator");
            t.Press(30, 10);
            t.Move(30, 4);
            t.Release(30, 4);
            var command = (BuildShaftCommand)t.Sent.Single();
            Assert.AreEqual(("standard", 30.0, 4.0, 10.0), (command.ShaftType, command.X, command.Bottom, command.Top));
        }

        [Test]
        public void DrawsTheShaftGhostGreenUpTo30LevelsAndRedPastThat()
        {
            var t = new Harness("standard-elevator");
            t.Press(30, 1);
            t.Move(30, 30);
            Assert.AreEqual((1, 30, true), (t.Input.Preview.Footprint.Level, t.Input.Preview.Levels, t.Input.Preview.Ok));
            Assert.AreEqual(280_000, t.Input.Preview.Cost);
            t.Move(30, 31);
            Assert.AreEqual((31, false), (t.Input.Preview.Levels, t.Input.Preview.Ok));
            Assert.AreEqual(ErrorCodes.ShaftTooTall, t.Input.Preview.Error);
        }

        [Test]
        public void DoesNotCountLevelZeroWhenSizingAShaft()
        {
            var t = new Harness("standard-elevator");
            t.Press(30, -2);
            t.Move(30, 2);
            Assert.AreEqual((-2, 4), (t.Input.Preview.Footprint.Level, t.Input.Preview.Levels));
        }

        [Test]
        public void SnapsTheEndsOfAnExpressShaftToItsStops()
        {
            var t = new Harness("express-elevator");
            t.Press(30, 3);
            t.Move(30, 28);
            Assert.AreEqual((1, 30), (t.Input.Preview.Footprint.Level, t.Input.Preview.Levels));
            t.Release(30, 28);
            var command = (BuildShaftCommand)t.Sent.Single();
            Assert.AreEqual(("express", 1.0, 30.0), (command.ShaftType, command.Bottom, command.Top));
        }

        [Test]
        public void CancelsAShaftDrag()
        {
            var t = new Harness("service-elevator");
            t.Press(30, 1);
            t.Input.Cancel();
            t.Release(30, 5);
            CollectionAssert.IsEmpty(t.Sent);
        }

        [Test]
        public void LobbyTakesTheHeightFromTheDetailBox()
        {
            var t = new Harness("lobby", lobbyHeight: 2);
            t.Press(2, 1);
            t.Release(4, 1);
            var command = (BuildLobbyCommand)t.Sent.Single();
            Assert.AreEqual((1.0, 2.0, 4.0, 2.0), (command.Level, command.X0, command.X1, command.Height));
        }

        [Test]
        public void BuildsALobbyAtTheHeightAlreadyFixedOnThatLevel()
        {
            var t = new Harness("lobby", lobbyHeight: 1, lobbyHeightAt: level => level == 1 ? 3 : 0);
            t.Press(2, 1);
            t.Release(4, 1);
            Assert.AreEqual(3.0, ((BuildLobbyCommand)t.Sent.Single()).Height);
        }

        [Test]
        public void BuildsAdjacentUnitsToTheRightInOrderInOneBatch()
        {
            var t = new Harness("office");
            t.Press(10, 4);
            t.Move(30, 4);
            t.Answer();
            t.Release(30, 4);
            t.Answer();
            CollectionAssert.AreEqual(new[] { 10, 19, 28 }, OfficeXs(t.Sent));
            Assert.AreEqual(1, t.Batches.Distinct().Count());
            StringAssert.StartsWith("build-run-", t.Batches[0]);
        }

        [Test]
        public void SendsTheNextUnitOnlyAfterTheResultOfThePreviousOne()
        {
            var t = new Harness("office");
            t.Press(10, 4);
            t.Move(30, 4);
            Assert.AreEqual(1, t.Sent.Count);
            t.Answer();
            Assert.AreEqual(3, t.Sent.Count);
        }

        [Test]
        public void BuildsToTheLeftAndDoesNotRebuildWhenDraggedBack()
        {
            var t = new Harness("office");
            t.Press(30, 4);
            t.Move(25, 4);
            t.Answer();
            t.Move(35, 4);
            t.Move(30, 4);
            t.Answer();
            t.Release(30, 4);
            CollectionAssert.AreEqual(new[] { 30, 21 }, OfficeXs(t.Sent));
        }

        [Test]
        public void BuildsEverySlotBetweenWhenThePointerJumps()
        {
            var t = new Harness("office");
            t.Press(0, 4);
            t.Release(30, 4);
            t.Answer();
            CollectionAssert.AreEqual(new[] { 0, 9, 18, 27 }, OfficeXs(t.Sent));
            Assert.IsFalse(t.Input.Active);
        }

        [Test]
        public void BuildsOneUnitForAClick()
        {
            var t = new Harness("office");
            t.Press(10, 4);
            t.Move(12, 4);
            t.Release(12, 4);
            t.Answer();
            CollectionAssert.AreEqual(new[] { 10 }, OfficeXs(t.Sent));
        }

        [Test]
        public void IgnoresOtherLevels()
        {
            var t = new Harness("office");
            t.Press(10, 4);
            t.Move(40, 5);
            t.Answer();
            CollectionAssert.AreEqual(new[] { 10 }, OfficeXs(t.Sent));
        }

        [Test]
        public void StopsAfterARefusalUntilRelease()
        {
            var t = new Harness("office", refuse: command => ((BuildUnitCommand)command).X == 19);
            t.Press(10, 4);
            t.Move(50, 4);
            t.Answer();
            t.Move(60, 4);
            t.Answer();
            CollectionAssert.AreEqual(new[] { 10, 19 }, OfficeXs(t.Sent));
        }

        [Test]
        public void StopsAtTheFirstSlotTheCheckShowsRed()
        {
            // No floor anywhere: the press goes out as a click, the next slot is red.
            var t = new Harness("office", check: _ => ErrorCodes.NoSupport);
            t.Press(10, 4);
            t.Move(40, 4);
            t.Answer();
            CollectionAssert.AreEqual(new[] { 10 }, OfficeXs(t.Sent));
        }

        [Test]
        public void KeepsBuiltUnitsOnCancelAndBuildsNoMore()
        {
            var t = new Harness("office");
            t.Press(10, 4);
            t.Move(20, 4);
            t.Answer();
            t.Input.Cancel();
            t.Move(50, 4);
            t.Answer();
            CollectionAssert.AreEqual(new[] { 10, 19 }, OfficeXs(t.Sent));
        }

        [Test]
        public void ACancelWhileAResultIsOutstandingSendsNothingMore()
        {
            var t = new Harness("office");
            t.Press(10, 4);
            t.Move(40, 4);
            t.Input.Cancel();
            t.Answer();
            CollectionAssert.AreEqual(new[] { 10 }, OfficeXs(t.Sent));
            // A new run after the stale result still works.
            t.Press(10, 6);
            t.Move(20, 6);
            t.Answer();
            Assert.AreEqual(3, t.Sent.Count);
            Assert.AreNotEqual(t.Batches[0], t.Batches[1]);
        }

        [Test]
        public void DoesNotRepeatStairs()
        {
            var t = new Harness("stairs");
            t.Press(10, 4);
            t.Move(40, 4);
            t.Answer();
            Assert.AreEqual(1, t.Sent.Count);
            Assert.IsInstanceOf<BuildTransportCommand>(t.Sent[0]);
        }

        [Test]
        public void ShowsTheHoverGhostOfAUnitToolWithItsPriceAndStairsOverTwoLevels()
        {
            var office = new Harness("office", check: _ => ErrorCodes.NoSupport);
            office.Move(10.6f, 4);
            Assert.AreEqual(new CellRect(10, 4, 9, 1), office.Input.Preview.Footprint);
            Assert.IsFalse(office.Input.Preview.Ok);
            Assert.AreEqual(((PerUnitCost)Balance.UnitCatalog["office"].Cost).Amount, office.Input.Preview.Cost);
            Assert.IsFalse(office.Input.Preview.TwoLevels);

            var stairs = new Harness("stairs");
            stairs.Move(10, 4);
            Assert.IsTrue(stairs.Input.Preview.TwoLevels);
            Assert.IsTrue(stairs.Input.Preview.Ok);
        }

        [Test]
        public void MovingOverTheSameCellAllocatesNothing()
        {
            var tower = new UiTestTower().Row(2, 0, new string('f', 60));
            var input = new PlacementInput(tower.Layout(), 1e12, 6, false, new int[LayoutSnapshot.LevelCount]);
            Func<Command, string?> check = command => PlacementCheck.Check(command, input);
            Func<Command, double> cost = command => PlacementCheck.Cost(command, input);
            var floor = new BuildInput("floor", check, () => 1, cost);
            var office = new BuildInput("office", check, () => 1, cost);
            floor.Press(new CellPoint(2, 3));
            for (var x = 2; x < 40; x++)
            {
                floor.Move(new CellPoint(x, 3));
                office.Move(new CellPoint(x, 3));
            }
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var frame = 0; frame < 200; frame++)
            {
                var x = 2 + frame % 38;
                floor.Move(new CellPoint(x + 0.5f, 3));
                office.Move(new CellPoint(x + 0.5f, 3));
            }
            Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);
        }
    }
}
