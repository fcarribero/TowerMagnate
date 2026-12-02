using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of commands/shaft-backing.test.ts.</summary>
    public class ShaftBackingTests
    {
        /// <summary>A shaft on levels 90 to 99 under a tower whose levels 100 and 101 have no structure.</summary>
        private static TowerState Tower()
        {
            var state = CommandTestKit.FullSiteTower(new PlannedShaft { Type = "standard", X = 40, Bottom = 90, Top = 99 });
            Grid.ClearStructure(state.Grid, 100, 0, 374);
            Grid.ClearStructure(state.Grid, 101, 0, 374);
            return state;
        }

        private static Command Grow() => new ResizeShaftCommand { ShaftId = "s1", Bottom = 90, Top = 101 };

        [Fact(DisplayName = "leaves levels with no structure behind them out of the stops when the shaft grows")]
        public void LeavesUnbackedLevelsOut()
        {
            var state = CommandTestKit.Accept(Tower(), Grow()).State;
            Assert.Contains(99d, state.Shafts["s1"].Stops);
            Assert.DoesNotContain(100d, state.Shafts["s1"].Stops);
            Assert.DoesNotContain(101d, state.Shafts["s1"].Stops);
        }

        [Fact(DisplayName = "enables the stop on a level once structure is built behind the shaft")]
        public void EnablesStopOnceBuilt()
        {
            var grown = CommandTestKit.Accept(Tower(), Grow());
            var state = CommandTestKit.Accept(grown.State, new BuildFloorCommand { Level = 100, X0 = 36, X1 = 50 }).State;
            Assert.Contains(100d, state.Shafts["s1"].Stops);
            Assert.DoesNotContain(101d, state.Shafts["s1"].Stops);
        }

        [Fact(DisplayName = "keeps a stop the player turned off on a level that is already built")]
        public void KeepsStopTurnedOff()
        {
            var grown = CommandTestKit.Accept(Tower(), Grow());
            var shaft = grown.State.Shafts["s1"];
            shaft.Stops = shaft.Stops.Where(level => level != 95).ToList();
            var state = CommandTestKit.Accept(grown.State, new BuildFloorCommand { Level = 100, X0 = 36, X1 = 50 }).State;
            Assert.DoesNotContain(95d, state.Shafts["s1"].Stops);
            Assert.Contains(100d, state.Shafts["s1"].Stops);
        }
    }

    /// <summary>Port of commands/shaft-enabled.test.ts.</summary>
    public class ShaftEnabledTests
    {
        private static Command Off(string shaftId = "s1") => new SetShaftEnabledCommand { ShaftId = shaftId, Enabled = false };

        private static Command On(string shaftId = "s1") => new SetShaftEnabledCommand { ShaftId = shaftId, Enabled = true };

        private static TowerState Tower() =>
            CommandTestKit.FullSiteTower(new PlannedShaft { Type = "standard", X = 40, Bottom = 1, Top = 10 });

        [Fact(DisplayName = "switches a shaft off for free: queues and pending calls go, riders stay")]
        public void SwitchesOffForFree()
        {
            var start = Tower();
            var shaft = start.Shafts["s1"];
            var car = shaft.Cars[0];
            ElevatorQueues.JoinQueue(shaft, 4, "up", "p1", 8, 0);
            car.Assigned = new List<HallCall> { new HallCall { Level = 4, Direction = "up" } };
            car.Trips = new List<RiderTrip> { new RiderTrip { Destination = 9 } };
            var accepted = CommandTestKit.Accept(start, Off());
            Assert.Equal(0, accepted.Spent);
            var state = accepted.State;
            Assert.Equal(true, state.Shafts["s1"].Disabled);
            Assert.Equal(0, state.Shafts["s1"].Queues.Count);
            Assert.Empty(state.Shafts["s1"].Cars[0].Assigned);
            Assert.Single(state.Shafts["s1"].Cars[0].Trips);
            Assert.Equal(start.Shafts["s1"].Stops, state.Shafts["s1"].Stops);
        }

        [Fact(DisplayName = "switches it back on, with the stops it had")]
        public void SwitchesBackOn()
        {
            var state = CommandTestKit.Accept(CommandTestKit.Accept(Tower(), Off()).State, On()).State;
            Assert.Null(state.Shafts["s1"].Disabled);
            Assert.Equal(new List<double> { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 }, state.Shafts["s1"].Stops);
        }

        private static double? Planned(TowerState state, TrekPlace from, TrekPlace to) =>
            Trek.PlannedTripSteps(new StepContext(state), from, to);

        [Fact(DisplayName = "leaves no route through a disabled shaft")]
        public void NoRouteThroughDisabledShaft()
        {
            var from = new TrekPlace(1, 30);
            var to = new TrekPlace(8, 30);
            var enabled = Tower();
            Assert.NotNull(Planned(enabled, from, to));
            var disabled = CommandTestKit.Accept(enabled, Off()).State;
            Assert.Null(Planned(disabled, from, to));
            var again = CommandTestKit.Accept(disabled, On()).State;
            Assert.NotNull(Planned(again, from, to));
        }

        [Fact(DisplayName = "keeps the switch through a save and restore")]
        public void KeepsSwitchThroughSave()
        {
            var state = CommandTestKit.Accept(Tower(), Off()).State;
            Assert.Equal(true, Serialization.DeserializeState(Serialization.SerializeState(state)).Shafts["s1"].Disabled);
        }

        [Fact(DisplayName = "rejects an unknown shaft")]
        public void RejectsUnknownShaft()
        {
            Assert.Equal("UNKNOWN_ENTITY", CommandTestKit.Rejection(Tower(), Off("s9")));
        }
    }
}
