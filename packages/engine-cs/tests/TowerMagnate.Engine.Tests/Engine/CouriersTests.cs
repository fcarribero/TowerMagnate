using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>
    /// Port of couriers.test.ts. The C# step changes its input in place, so a test that steps the same
    /// state twice steps a clone each time.
    /// </summary>
    public class CouriersTests
    {
        private static readonly double CourierKind = Array.IndexOf(Shared.People.PersonKinds, "courier");
        /// <summary>The earliest and latest an office with its hours drifted by the jitter can send a courier.</summary>
        private const double FirstSendingStep = 10.5 * Calendar.StepsPerHour;
        private const double LastSendingStep = 15.5 * Calendar.StepsPerHour;
        private static readonly double SaturdayStep = 5 * Clock.StepsPerDay;

        private static readonly CourierDemand Demand = Couriers.CreateCouriers();

        private static void LeaseEverything(StepContext context)
        {
            foreach (var unit in context.State.Units.Values.ToList())
            {
                if (unit.Type == "office" && unit.Lease == null) Leases.MoveInTenant(context, unit.Id);
            }
        }

        private static readonly Engine CourierEngine = Step.CreateEngine(new EngineRules(
            Commands.TowerCommandHandlers,
            new[] { Scheduler.CreateScheduler(Demand.Hooks), Trek.CreateTrekSystem(), Demand.System }));

        private static readonly Engine LeasingEngine = Step.CreateEngine(new EngineRules(
            Commands.TowerCommandHandlers,
            new SimulationSystem[] { LeaseEverything, Scheduler.CreateScheduler(Demand.Hooks), Trek.CreateTrekSystem(), Demand.System }));

        private static TowerState OfficeTower(bool reachable = true, bool leased = true)
        {
            var plan = TowerBuilder.PlainTowerPlan(4, 0, 99);
            foreach (var x in new double[] { 40, 52, 64, 76 })
            {
                plan.Units.Add(new PlannedUnit { Type = "office", X = x, Level = 2 });
                plan.Units.Add(new PlannedUnit { Type = "office", X = x, Level = 3 });
            }
            var state = TowerBuilder.BuildTower(plan).State;
            if (reachable)
            {
                RoutingTowers.AddFlight(state, "stairs", 20, 1);
                RoutingTowers.AddFlight(state, "stairs", 20, 2);
                RoutingTowers.AddFlight(state, "stairs", 20, 3);
            }
            if (leased) return LeasingEngine.Step(state, new QueuedCommand[0], 1).State;
            return state;
        }

        private static double CourierCount(TowerState state) =>
            People.CountPeopleByKind(state.People).TryGetValue("courier", out var count) ? count : 0;

        private static TowerState StepOnce(TowerState state) => CourierEngine.Step(state, new QueuedCommand[0], 1).State;

        /// <summary>Steps one step at a time and notes every step at which the number of couriers grew.</summary>
        private static (List<double> SpawnSteps, TowerState State) WatchDay(TowerState state, double steps)
        {
            var spawnSteps = new List<double>();
            var current = state;
            var known = CourierCount(current);
            for (var index = 0; index < steps; index++)
            {
                current = StepOnce(current);
                var now = CourierCount(current);
                if (now > known) spawnSteps.Add(current.Step);
                known = now;
            }
            return (spawnSteps, current);
        }

        [Fact(DisplayName = "sends only between two hours after opening and two hours before closing")]
        public void SendingWindow()
        {
            var hours = new OfficeHours(9 * 60, 17 * 60);
            Assert.False(Couriers.IsCourierSendingMinute(11 * 60 - 1, hours));
            Assert.True(Couriers.IsCourierSendingMinute(11 * 60, hours));
            Assert.True(Couriers.IsCourierSendingMinute(15 * 60 - 1, hours));
            Assert.False(Couriers.IsCourierSendingMinute(15 * 60, hours));
        }

        [Fact(DisplayName = "opens and closes each office a little early or late, never at the exact hour for all")]
        public void JitteredHours()
        {
            var opens = new HashSet<double>();
            var closes = new HashSet<double>();
            for (var unit = 1; unit <= 200; unit++)
            {
                for (var day = 0; day < 5; day++)
                {
                    var hours = Couriers.OfficeHours(unit, day);
                    Assert.True(Math.Abs(hours.Open - Balance.CourierOfficeOpenMinute) <= Balance.CourierHoursJitterMinutes);
                    Assert.True(Math.Abs(hours.Close - Balance.CourierOfficeCloseMinute) <= Balance.CourierHoursJitterMinutes);
                    var again = Couriers.OfficeHours(unit, day);
                    Assert.Equal(hours.Open, again.Open);
                    Assert.Equal(hours.Close, again.Close);
                    opens.Add(hours.Open);
                    closes.Add(hours.Close);
                }
            }
            Assert.True(opens.Count > 30);
            Assert.True(closes.Count > 30);
        }

        [Fact(DisplayName = "decides from a pure hash of unit, day and block")]
        public void PureHash()
        {
            Assert.Equal(Couriers.OfficeWantsCourier(7, 3, 24), Couriers.OfficeWantsCourier(7, 3, 24));
            Assert.Equal(Couriers.KeyedHash(1, 2, 3), Couriers.KeyedHash(1, 2, 3));
            Assert.NotEqual(Couriers.KeyedHash(1, 2, 3), Couriers.KeyedHash(3, 2, 1));
        }

        [Fact(DisplayName = "wants a courier in about COURIER_CHANCE_PER_BLOCK of the blocks, a few per working day")]
        public void ChancePerBlock()
        {
            var wanted = 0;
            const int blocks = 8;
            const int trials = 2000;
            for (var unit = 1; unit <= trials; unit++)
            {
                for (var block = 22; block < 22 + blocks; block++)
                {
                    if (Couriers.OfficeWantsCourier(unit, 4, block)) wanted++;
                }
            }
            var rate = (double)wanted / (trials * blocks);
            Assert.True(rate > Balance.CourierChancePerBlock - 0.03);
            Assert.True(rate < Balance.CourierChancePerBlock + 0.03);
            Assert.True(rate * blocks >= 2);
            Assert.True(rate * blocks <= 5);
        }

        [Fact(DisplayName = "never spawns in the first two hours after opening or the last two before closing")]
        public void SpawnWindow()
        {
            var state = OfficeTower();
            var spawns = new List<double>();
            for (var day = 0; day < 5; day++)
            {
                var watched = WatchDay(state, Clock.StepsPerDay);
                state = watched.State;
                spawns.AddRange(watched.SpawnSteps);
            }
            Assert.True(spawns.Count > 10);
            foreach (var step in spawns)
            {
                var stepOfDay = step % Clock.StepsPerDay;
                Assert.True(stepOfDay >= FirstSendingStep);
                Assert.True(stepOfDay <= LastSendingStep);
            }
        }

        [Fact(DisplayName = "sends nothing to an office with no tenant")]
        public void NoTenant() => Assert.Empty(WatchDay(OfficeTower(leased: false), Clock.StepsPerDay).SpawnSteps);

        [Fact(DisplayName = "sends nothing at the weekend")]
        public void NoWeekend()
        {
            var weekend = OfficeTower();
            weekend.Step = SaturdayStep;
            Assert.Empty(WatchDay(weekend, 2 * Clock.StepsPerDay).SpawnSteps);
        }

        [Fact(DisplayName = "is deterministic and leaves the random stream alone")]
        public void Deterministic()
        {
            var start = OfficeTower();
            var first = WatchDay(start.Clone(), Clock.StepsPerDay);
            var second = WatchDay(start.Clone(), Clock.StepsPerDay);
            Assert.NotEmpty(first.SpawnSteps);
            Assert.Equal(first.SpawnSteps, second.SpawnSteps);
            Assert.Equal(JsonConvert.SerializeObject(start.Rng), JsonConvert.SerializeObject(first.State.Rng));
        }

        [Fact(DisplayName = "walks in by the lobby end, waits at the office door, walks out and disappears")]
        public void Trip()
        {
            var state = OfficeTower();
            state.Step = FirstSendingStep - 1;
            double? followed = null;
            var phases = new List<string>();
            double atDoorColumn = -1;
            for (var index = 0; index < 2 * Calendar.StepsPerHour && !(followed != null && CourierCount(state) == 0); index++)
            {
                state = StepOnce(state);
                var pool = state.People;
                if (followed == null)
                {
                    var first = pool.Kind.IndexOf(CourierKind);
                    if (first < 0) continue;
                    followed = pool.Id[first];
                    var column = pool.Column[first];
                    Assert.True(Math.Min(column, 99 - column) <= 3);
                    Assert.Equal(1, pool.Level[first]);
                }
                var slot = pool.Id.IndexOf(followed.Value);
                if (slot < 0) continue;
                var phase = Couriers.CourierTripAt(pool, slot)?.Phase ?? "none";
                if (phases.Count == 0 || phases[phases.Count - 1] != phase) phases.Add(phase);
                if (phase == "atDoor") atDoorColumn = pool.Column[slot];
            }
            Assert.Equal(new List<string> { "toOffice", "atDoor", "leaving" }, phases);
            Assert.Contains(state.Units.Values, candidate => candidate.Type == "office");
            Assert.True(atDoorColumn >= 40);
            Assert.Equal(0, CourierCount(state));
            Assert.DoesNotContain(followed!.Value, state.People.Id);
        }

        private static TowerState UntilACourier()
        {
            var state = OfficeTower();
            state.Step = FirstSendingStep - 1;
            for (var index = 0; index < Calendar.StepsPerHour && CourierCount(state) == 0; index++) state = StepOnce(state);
            return state;
        }

        [Fact(DisplayName = "is not counted as a person of the office")]
        public void NotCountedInOffice()
        {
            var state = UntilACourier();
            var slot = state.People.Kind.IndexOf(CourierKind);
            Assert.True(slot >= 0);
            Assert.Equal(0, People.CountPeopleOfUnit(state.People, "u" + JsNumber.ToJsString(state.People.HomeUnit[slot])));
        }

        [Fact(DisplayName = "gives up when no route exists and leaves nobody behind over several days")]
        public void GivesUpWithoutRoute()
        {
            var state = OfficeTower(reachable: false);
            for (var day = 0; day < 4; day++)
            {
                state = CourierEngine.Step(state, new QueuedCommand[0], (int)Clock.StepsPerDay).State;
                Assert.Equal(0, CourierCount(state));
            }
        }

        [Fact(DisplayName = "leaves no courier in the pool at the end of any working day")]
        public void NoneLeftAtDayEnd()
        {
            var state = OfficeTower();
            for (var day = 0; day < 7; day++)
            {
                state = CourierEngine.Step(state, new QueuedCommand[0], (int)Clock.StepsPerDay).State;
                Assert.Equal(0, CourierCount(state));
                Assert.Empty(state.People.Id);
            }
        }

        [Fact(DisplayName = "is removed with its office when the unit goes away")]
        public void RemovedWithOffice()
        {
            var state = UntilACourier();
            var slot = state.People.Kind.IndexOf(CourierKind);
            var home = "u" + JsNumber.ToJsString(state.People.HomeUnit[slot]);
            People.RemovePeopleOfUnit(state, home);
            Assert.DoesNotContain(state.People.HomeUnit, unit => "u" + JsNumber.ToJsString(unit) == home);
        }
    }
}
