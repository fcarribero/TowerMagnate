using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    public class EvaluationReasonsTests
    {
        private static (TowerState State, Unit Unit) Office()
        {
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 120);
            plan.Units.Add(new PlannedUnit { Type = "office", Level = 2, X = 40 });
            var built = TowerBuilder.BuildTower(plan);
            var id = built.UnitIds[0];
            People.AddPeopleForUnit(built.State, id);
            return (built.State, built.State.Units[id]);
        }

        private static List<int> WorkerSlots(TowerState state, Unit unit)
        {
            var slots = new List<int>();
            for (var slot = 0; slot < state.People.Id.Count; slot++)
            {
                if (state.People.HomeUnit[slot] == Units.UnitNumber(unit.Id)) slots.Add(slot);
            }
            return slots;
        }

        [Fact(DisplayName = "has the neutral score, the base price as fair price and no noise in a quiet new tower")]
        public void NeutralInQuietTower()
        {
            var (state, unit) = Office();
            unit.Price = unit.Appraisal;
            var parts = EvaluationReasons.EvaluationParts(state, unit);
            Assert.Equal(3, parts.OccupantScore);
            Assert.Equal(10_000, parts.FairPrice);
            Assert.Equal(10_000, parts.Price);
            Assert.False(parts.Noisy);
            Assert.Null(parts.MainCause);
            Assert.Null(parts.PulledBy);
            Assert.Empty(parts.Synergies);
            Assert.Null(parts.Parking);
        }

        [Fact(DisplayName = "names the worse neighbor that pulls the office down")]
        public void NamesWorseNeighbor()
        {
            var (state, unit) = Office();
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 120);
            plan.Units.Add(new PlannedUnit { Type = "office", Level = 2, X = 40 });
            plan.Units.Add(new PlannedUnit { Type = "office", Level = 2, X = 49 });
            var next = TowerBuilder.BuildTower(plan).State;
            var offices = next.Units.Values.Where(other => other.Type == "office").ToList();
            if (offices.Count < 2) throw new InvalidOperationException("no offices");
            var (mine, theirs) = (offices[0], offices[1]);
            theirs.Lease = new Lease { AnchorStep = 0, NextDueStep = 1e9, WeekVisits = 0, Rent = 1 };
            theirs.Price = theirs.Appraisal * 2;
            mine.Price = mine.Appraisal;
            Assert.Equal(theirs.Id, EvaluationReasons.EvaluationParts(next, mine).PulledBy);
            Assert.Null(EvaluationReasons.EvaluationParts(state, unit).PulledBy);
        }

        [Fact(DisplayName = "names the cause that weighs most on the office workers, never calm")]
        public void NamesMainCause()
        {
            var (state, unit) = Office();
            var slots = WorkerSlots(state, unit);
            if (slots.Count < 2) throw new InvalidOperationException("office has no workers");
            var (first, second) = (slots[0], slots[1]);
            TripLedger.AddFlight(state.People, first, "stairs");
            TripLedger.AddAmbient(state.People, second, 10);
            TripLedger.AddAmbient(state.People, second, -500);
            Assert.Equal("stairs", EvaluationReasons.EvaluationParts(state, unit).MainCause);
        }
    }
}
