using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Helpers of commands/configure-shaft.test.ts.</summary>
    internal static class ConfigureTestKit
    {
        public static readonly double[] AllLevels = { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 };

        public static Command Configure(string shaftId, double[] stops, double[] carHomes, ShaftSchedule? schedule = null) =>
            new ConfigureShaftCommand
            {
                ShaftId = shaftId,
                Stops = stops.ToList(),
                CarHomes = carHomes.ToList(),
                Schedule = schedule ?? Shafts.DefaultSchedule(),
            };

        public static TowerState TowerWithShafts() =>
            CommandTestKit.FullSiteTower(
                new PlannedShaft { Type = "standard", X = 40, Bottom = 1, Top = 10 },
                new PlannedShaft { Type = "express", X = 100, Bottom = 1, Top = 30 });

        public static ShaftBand Band(string mode, double dwellSeconds, double responseDistance) =>
            new ShaftBand { Mode = mode, DwellSeconds = dwellSeconds, ResponseDistance = responseDistance };
    }

    /// <summary>Port of the new-shaft block of commands/configure-shaft.test.ts.</summary>
    public class NewShaftSettingsTests
    {
        [Fact(DisplayName = "starts with every level a stop and the default schedule")]
        public void StartsWithDefaults()
        {
            var tower = ConfigureTestKit.TowerWithShafts();
            Assert.Equal(ConfigureTestKit.AllLevels.ToList(), tower.Shafts["s1"].Stops);
            TestJson.AssertEqual(Shafts.DefaultSchedule(), tower.Shafts["s1"].Schedule);
            Assert.Equal(6, tower.Shafts["s1"].Schedule.Weekday.Count);
            TestJson.AssertEqual(ConfigureTestKit.Band("normal", 30, 5), tower.Shafts["s1"].Schedule.Weekday[0]);
        }
    }

    /// <summary>Port of the configureShaft block of commands/configure-shaft.test.ts.</summary>
    public class ConfigureShaftTests
    {
        private static Command Configure(string shaftId, double[] stops, double[] carHomes, ShaftSchedule? schedule = null) =>
            ConfigureTestKit.Configure(shaftId, stops, carHomes, schedule);

        private static double[] AllLevels => ConfigureTestKit.AllLevels;

        [Fact(DisplayName = "replaces stops, homes and schedule at no cost")]
        public void ReplacesAtNoCost()
        {
            var schedule = Shafts.DefaultSchedule();
            schedule.Weekday[1] = ConfigureTestKit.Band("expressUp", 10, 8);
            var accepted = CommandTestKit.Accept(ConfigureTestKit.TowerWithShafts(), Configure("s1", new double[] { 1, 5, 10 }, new double[] { 5 }, schedule));
            Assert.Equal(0, accepted.Spent);
            Assert.Equal(new List<double> { 1, 5, 10 }, accepted.State.Shafts["s1"].Stops);
            Assert.Equal(5, accepted.State.Shafts["s1"].Cars[0].HomeLevel);
            Assert.Equal("expressUp", accepted.State.Shafts["s1"].Schedule.Weekday[1].Mode);
        }

        [Fact(DisplayName = "keeps all 12 band rows exactly as sent")]
        public void KeepsAllBandRows()
        {
            var modes = new[] { "normal", "expressUp", "expressDown" };
            ShaftBand Row(int index) => ConfigureTestKit.Band(modes[index % 3], (index % 7) * 10, index + 1);
            var schedule = new ShaftSchedule
            {
                Weekday = new[] { 0, 1, 2, 3, 4, 5 }.Select(Row).ToList(),
                Weekend = new[] { 6, 7, 8, 9, 10, 11 }.Select(Row).ToList(),
            };
            var state = CommandTestKit.Accept(ConfigureTestKit.TowerWithShafts(), Configure("s1", AllLevels, new double[] { 1 }, schedule)).State;
            TestJson.AssertEqual(schedule, state.Shafts["s1"].Schedule);
        }

        [Fact(DisplayName = "refuses invalid settings")]
        public void RefusesInvalidSettings()
        {
            var tower = ConfigureTestKit.TowerWithShafts();
            Command BadBand(Action<ShaftBand> change)
            {
                var schedule = Shafts.DefaultSchedule();
                var band = schedule.Weekend[3];
                schedule.Weekend[3] = ConfigureTestKit.Band(band.Mode, band.DwellSeconds, band.ResponseDistance);
                change(schedule.Weekend[3]);
                return Configure("s1", AllLevels, new double[] { 1 }, schedule);
            }
            Assert.Equal("UNKNOWN_ENTITY", CommandTestKit.Rejection(tower, Configure("s9", AllLevels, new double[] { 1 })));
            Assert.Equal("INVALID_SCHEDULE", CommandTestKit.Rejection(tower, Configure("s1", new double[0], new double[0])));
            Assert.Equal("INVALID_SCHEDULE", CommandTestKit.Rejection(tower, Configure("s1", new double[] { 1, 11 }, new double[] { 1 })));
            Assert.Equal("INVALID_SCHEDULE", CommandTestKit.Rejection(tower, Configure("s1", AllLevels, new double[0])));
            Assert.Equal("INVALID_SCHEDULE", CommandTestKit.Rejection(tower, Configure("s1", new double[] { 1, 2 }, new double[] { 3 })));
            Assert.Equal("INVALID_SCHEDULE", CommandTestKit.Rejection(tower, BadBand(band => band.DwellSeconds = 25)));
            Assert.Equal("INVALID_SCHEDULE", CommandTestKit.Rejection(tower, BadBand(band => band.ResponseDistance = 0)));
            Assert.Equal("INVALID_SCHEDULE", CommandTestKit.Rejection(tower, BadBand(band => band.ResponseDistance = 100)));
            Assert.Equal("INVALID_SCHEDULE", CommandTestKit.Rejection(tower, BadBand(band => band.Mode = "fast")));
            var shortSchedule = Shafts.DefaultSchedule();
            shortSchedule.Weekday = shortSchedule.Weekday.Skip(1).ToList();
            Assert.Equal("INVALID_SCHEDULE", CommandTestKit.Rejection(tower, Configure("s1", AllLevels, new double[] { 1 }, shortSchedule)));
        }

        [Fact(DisplayName = "refuses a non-express stop on an express shaft before other schedule errors")]
        public void RefusesNonExpressStop()
        {
            var tower = ConfigureTestKit.TowerWithShafts();
            Assert.Equal("EXPRESS_STOP_NOT_ALLOWED", CommandTestKit.Rejection(tower, Configure("s2", new double[] { 1, 16 }, new double[] { 1 })));
            Assert.Equal("EXPRESS_STOP_NOT_ALLOWED", CommandTestKit.Rejection(tower, Configure("s2", new double[] { 1, 99 }, new double[] { 1 })));
        }

        [Fact(DisplayName = "reports the first failing check: unknown shaft, express stop, then schedule")]
        public void ReportsFirstFailingCheck()
        {
            var tower = ConfigureTestKit.TowerWithShafts();
            var shortDay = Shafts.DefaultSchedule();
            shortDay.Weekday = shortDay.Weekday.Skip(1).ToList();
            Assert.Equal("UNKNOWN_ENTITY", CommandTestKit.Rejection(tower, Configure("s9", new double[] { 16, 99 }, new double[0], shortDay)));
            Assert.Equal("EXPRESS_STOP_NOT_ALLOWED", CommandTestKit.Rejection(tower, Configure("s2", new double[] { 16, 99 }, new double[0], shortDay)));
            Assert.Equal("INVALID_SCHEDULE", CommandTestKit.Rejection(tower, Configure("s2", new double[] { 1 }, new double[0], shortDay)));
            Assert.Equal("INVALID_SCHEDULE", CommandTestKit.Rejection(tower, Configure("s1", new double[] { 0, 11 }, new double[] { 5 }, shortDay)));
        }

        [Fact(DisplayName = "refuses duplicate stops and a home that is not an integer level")]
        public void RefusesDuplicatesAndFractionalHome()
        {
            var tower = ConfigureTestKit.TowerWithShafts();
            Assert.Equal("INVALID_SCHEDULE", CommandTestKit.Rejection(tower, Configure("s1", new double[] { 1, 1, 2 }, new double[] { 1 })));
            Assert.Equal("INVALID_COMMAND", CommandTestKit.Rejection(tower, Configure("s1", AllLevels, new double[] { 1.5 })));
        }

        [Fact(DisplayName = "accepts the dwell and response distance limits")]
        public void AcceptsLimits()
        {
            var schedule = Shafts.DefaultSchedule();
            schedule.Weekday[0] = ConfigureTestKit.Band("expressDown", 0, 1);
            schedule.Weekend[5] = ConfigureTestKit.Band("normal", 60, 99);
            var state = CommandTestKit.Accept(ConfigureTestKit.TowerWithShafts(), Configure("s1", AllLevels, new double[] { 1 }, schedule)).State;
            TestJson.AssertEqual(schedule, state.Shafts["s1"].Schedule);
        }

        [Fact(DisplayName = "is free and works with a negative balance")]
        public void FreeWithNegativeBalance()
        {
            var tower = ConfigureTestKit.TowerWithShafts();
            tower.Money = -50_000;
            var accepted = CommandTestKit.Accept(tower, Configure("s1", new double[] { 1, 5, 10 }, new double[] { 5 }));
            Assert.Equal(0, accepted.Spent);
            Assert.Equal(new List<double> { 1, 5, 10 }, accepted.State.Shafts["s1"].Stops);
        }

        [Fact(DisplayName = "drops queues and calls at a disabled stop and moves riders to the nearest stop")]
        public void DropsQueuesAndMovesRiders()
        {
            var tower = ConfigureTestKit.TowerWithShafts();
            var shaft = tower.Shafts["s1"];
            ElevatorQueues.JoinQueue(shaft, 4, "up", "p1", 8, 0);
            ElevatorQueues.JoinQueue(shaft, 2, "up", "p2", 8, 0);
            var car = shaft.Cars[0];
            car.Level = 8;
            car.Direction = "up";
            car.Assigned = new List<HallCall>
            {
                new HallCall { Level = 4, Direction = "up" },
                new HallCall { Level = 2, Direction = "up" },
            };
            car.Riders = new List<string> { "p3" };
            car.Trips = new List<RiderTrip> { new RiderTrip { Destination = 11, BoardedStep = 0, WaitSteps = 0 } };

            var state = CommandTestKit.Accept(tower, Configure("s1", new double[] { 1, 2, 3, 10 }, new double[] { 1 })).State;
            var after = state.Shafts["s1"];
            Assert.Equal(new List<string> { "2" }, after.Queues.Keys.ToList());
            var assigned = Assert.Single(after.Cars[0].Assigned);
            Assert.Equal((2d, "up"), (assigned.Level, assigned.Direction));
            Assert.Equal(10, after.Cars[0].Trips[0].Destination);
        }

        [Fact(DisplayName = "breaks a tie toward the direction of travel")]
        public void BreaksTieTowardTravel()
        {
            var tower = ConfigureTestKit.TowerWithShafts();
            var car = tower.Shafts["s1"].Cars[0];
            car.Direction = "up";
            car.Riders = new List<string> { "p1" };
            car.Trips = new List<RiderTrip> { new RiderTrip { Destination = 7, BoardedStep = 0, WaitSteps = 0 } };
            var state = CommandTestKit.Accept(tower, Configure("s1", new double[] { 1, 6, 8 }, new double[] { 1 })).State;
            Assert.Equal(8, state.Shafts["s1"].Cars[0].Trips[0].Destination);
        }
    }

    /// <summary>Port of the resizeShaft block of commands/configure-shaft.test.ts.</summary>
    public class ResizeShaftStopsTests
    {
        [Fact(DisplayName = "adds new levels as stops and drops the ones that leave the range")]
        public void AddsAndDropsStops()
        {
            var tower = ConfigureTestKit.TowerWithShafts();
            Command Resize(double bottom, double top) => new ResizeShaftCommand { ShaftId = "s1", Bottom = bottom, Top = top };
            var trimmed = CommandTestKit.Accept(tower, ConfigureTestKit.Configure("s1", new double[] { 1, 3, 10 }, new double[] { 10 })).State;
            var shrunk = CommandTestKit.Accept(trimmed, Resize(1, 5)).State;
            Assert.Equal(new List<double> { 1, 3 }, shrunk.Shafts["s1"].Stops);
            Assert.Equal(3, shrunk.Shafts["s1"].Cars[0].HomeLevel);
            var grown = CommandTestKit.Accept(shrunk, Resize(1, 7)).State;
            Assert.Equal(new List<double> { 1, 3, 6, 7 }, grown.Shafts["s1"].Stops);
        }
    }

    /// <summary>Port of the trimming block of commands/configure-shaft.test.ts.</summary>
    public class TrimmingShaftTests
    {
        [Fact(DisplayName = "removes the upper stops, moves homes and moves empty cars to the new top")]
        public void TrimsUpperStops()
        {
            var tower = CommandTestKit.FullSiteTower(new PlannedShaft { Type = "standard", X = 40, Bottom = 1, Top = 30 });
            tower = CommandTestKit.Accept(tower, new AddCarCommand { ShaftId = "s1", HomeLevel = 10 }).State;
            tower = CommandTestKit.Accept(tower, new AddCarCommand { ShaftId = "s1", HomeLevel = 28 }).State;
            var shaft = tower.Shafts["s1"];
            var car = shaft.Cars[1];
            car.Level = 27;
            ElevatorQueues.JoinQueue(shaft, 28, "down", "p1", 1, 0);

            var state = CommandTestKit.Accept(tower, new ResizeShaftCommand { ShaftId = "s1", Bottom = 1, Top = 25 }).State;

            var after = state.Shafts["s1"];
            Assert.Equal(Enumerable.Range(1, 25).Select(index => (double)index).ToList(), after.Stops);
            Assert.Equal(new List<double> { 1, 10, 25 }, after.Cars.Select(each => each.HomeLevel).ToList());
            Assert.Equal(25, after.Cars[1].Level);
            Assert.Equal("idle", after.Cars[1].Phase);
            Assert.Empty(after.Queues.Keys);
        }
    }
}
