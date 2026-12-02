using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests.Scenarios
{
    /// <summary>Port of scenarios/trip-replan.test.ts.</summary>
    [Trait("Category", "Slow")]
    public class TripReplanTests
    {
        private const int OfficesPerFloor = 6;
        private const double OfficeWidth = 9;
        private static readonly double PlannedDay = Clock.StepsPerDay;
        private const double MorningRushSteps = 8.5 * 360;
        private const double StuckSteps = 360;

        private static TowerPlan TowerPlan()
        {
            var plan = TowerBuilder.PlainTowerPlan(4, 100, 179);
            for (double level = 2; level <= 4; level++)
            {
                for (var slot = 0; slot < OfficesPerFloor; slot++)
                {
                    plan.Units.Add(new PlannedUnit { Type = "office", Level = level, X = 110 + slot * OfficeWidth });
                }
            }
            plan.Shafts.Add(new PlannedShaft { Type = "standard", X = 100, Bottom = 1, Top = 4 });
            return plan;
        }

        private static (TowerState State, List<string> StairIds) TowerWithStairs()
        {
            var built = TowerBuilder.BuildTower(TowerPlan());
            foreach (var id in built.UnitIds) People.AddPeopleForUnit(built.State, id);
            var stairIds = new[] { 1.0, 2, 3 }.Select(level => RoutingTowers.AddFlight(built.State, "stairs", 104, level)).ToList();
            return (built.State, stairIds);
        }

        private static int MovingPeople(TowerState state)
        {
            var pool = state.People;
            var moving = 0;
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                if (Trek.IsOnTrek(pool, slot)) moving += 1;
            }
            return moving;
        }

        private sealed class DayRun
        {
            public string Hash = "";
            public List<EngineEvent> Events = new List<EngineEvent>();
            public int MovingAtBreak;
            public bool Demolished;
            public int Moving;
            public double LongestStuck;
        }

        /// <summary>Runs one weekday, demolishing the stairs in the middle of the morning rush.</summary>
        private static DayRun WeekdayWithDemolish()
        {
            var (start, stairIds) = TowerWithStairs();
            var events = new List<EngineEvent>();
            var rush = Step.Run(start, Array.Empty<QueuedCommand>(), (int)(PlannedDay + MorningRushSteps));
            events.AddRange(rush.Events);

            var demolish = stairIds
                .Select((id, index) => new QueuedCommand { Id = "d" + index, Command = new DemolishCommand { Target = new DemolishTransport { Id = id } } })
                .ToList();
            var state = rush.State;
            var movingAtBreak = MovingPeople(state);
            var breakStep = Step.Run(state, demolish, 1);
            state = breakStep.State;
            events.AddRange(breakStep.Events);

            double longestStuck = 0;
            // Looked up by person id only, never enumerated.
            var lastPlace = new Dictionary<double, string>();
            var stuckSince = new Dictionary<double, double>();
            var remaining = Clock.StepsPerDay - MorningRushSteps - 1;
            for (double done = 0; done < remaining; done += StuckSteps / 4)
            {
                var run = Step.Run(state, Array.Empty<QueuedCommand>(), (int)Math.Min(StuckSteps / 4, remaining - done));
                state = run.State;
                events.AddRange(run.Events);
                var pool = state.People;
                for (var slot = 0; slot < pool.Id.Count; slot++)
                {
                    var id = pool.Id[slot];
                    var place = JsNumber.ToJsString(pool.Level[slot]) + ":" + JsNumber.ToJsString(pool.Column[slot]) + ":" + JsNumber.ToJsString(pool.Trek[slot]);
                    if (!Trek.IsOnTrek(pool, slot) || !lastPlace.TryGetValue(id, out var last) || last != place)
                    {
                        stuckSince.Remove(id);
                    }
                    else
                    {
                        var since = stuckSince.TryGetValue(id, out var known) ? known : state.Step - StuckSteps / 4;
                        stuckSince[id] = since;
                        longestStuck = Math.Max(longestStuck, state.Step - since);
                    }
                    lastPlace[id] = place;
                }
            }
            return new DayRun
            {
                Hash = Hash.HashState(state),
                Events = events,
                MovingAtBreak = movingAtBreak,
                Demolished = breakStep.Results.All(result => result.Ok),
                Moving = MovingPeople(state),
                LongestStuck = longestStuck,
            };
        }

        [Fact(DisplayName = "re-plans the people on the stairs and reports their trips")]
        public void Replans()
        {
            var run = WeekdayWithDemolish();
            var finished = run.Events.Where(engineEvent => engineEvent.Type == "tripFinished").ToList();
            Assert.True(run.Demolished);
            Assert.True(run.MovingAtBreak > 0);
            Assert.NotEmpty(finished);
            Assert.Equal(0, run.Moving);
        }

        [Fact(DisplayName = "leaves nobody on one spot for more than a game hour")]
        public void NobodyStuck()
        {
            Assert.True(WeekdayWithDemolish().LongestStuck <= StuckSteps);
        }

        [Fact(DisplayName = "gives the same results for the same seed")]
        public void SameResults()
        {
            var first = WeekdayWithDemolish();
            var second = WeekdayWithDemolish();
            Assert.Equal(first.Hash, second.Hash);
            Assert.Equal(
                JsonConvert.SerializeObject(first.Events, Serialization.Settings),
                JsonConvert.SerializeObject(second.Events, Serialization.Settings));
        }
    }
}
