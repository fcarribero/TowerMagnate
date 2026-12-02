using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of security-upgrades.test.ts.</summary>
    public class SecurityUpgradesTests
    {
        private static double At(double day, double hour, double minute = 0) =>
            day * Clock.StepsPerDay + (hour * 60 + minute) * Calendar.StepsPerMinute;

        private static (TowerState State, List<string> Ids) SecurityTower(int offices = 1)
        {
            var plan = TowerBuilder.PlainTowerPlan(4, 0, 199);
            for (var index = 0; index < offices; index++)
                plan.Units.Add(new PlannedUnit { Type = "security", Level = 2, X = 100 + index * 20 });
            plan.Units.Add(new PlannedUnit { Type = "fast-food", Level = 3, X = 40 });
            plan.Units.Add(new PlannedUnit { Type = "retail-shop", Level = 3, X = 70 });
            plan.Units.Add(new PlannedUnit { Type = "condo", Level = 4, X = 20 });
            plan.Flights.Add(new PlannedFlight { Type = "stairs", X = 10, Level = 1 });
            plan.Flights.Add(new PlannedFlight { Type = "stairs", X = 20, Level = 2 });
            plan.Flights.Add(new PlannedFlight { Type = "stairs", X = 30, Level = 3 });
            var built = TowerBuilder.BuildTower(plan);
            var ids = built.UnitIds.Take(offices).ToList();
            foreach (var id in ids) People.AddPeopleForUnit(built.State, id);
            built.State.Money = 1_000_000_000;
            return (built.State, ids);
        }

        private static TowerState RunTo(TowerState state, double target) =>
            Step.Run(state, new List<QueuedCommand>(), (int)(target - state.Step)).State;

        private static int OnDuty(TowerState state, string office)
        {
            var pool = state.People;
            var count = 0;
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                if (!PolicePhase.IsPolice(pool, slot) || pool.HomeUnit[slot] != Units.UnitNumber(office)) continue;
                if (PolicePhase.IsPhaseOnDuty(PolicePhase.PolicePhaseAt(pool, slot))) count += 1;
            }
            return count;
        }

        private static TowerState Buy(TowerState state, string unitId, string upgradeId)
        {
            var command = new QueuedCommand { Id = "c1", Command = new BuyUpgradeCommand { UnitId = unitId, UpgradeId = upgradeId } };
            var outcome = Step.Run(state, new List<QueuedCommand> { command }, 1);
            Assert.True(outcome.Results[0].Ok);
            return outcome.State;
        }

        [Fact(DisplayName = "each office brings its own 21 officers, so two offices put twice as many on duty")]
        public void EachOfficeBringsOfficers()
        {
            var one = RunTo(SecurityTower(1).State, At(1, 12));
            var (state, ids) = SecurityTower(2);
            var two = RunTo(state, At(1, 12));
            Assert.Equal((int)(Balance.SecurityShifts * Balance.SecuritySpots), Police.PoliceRosterOf(two.People, Units.UnitNumber(ids[1])).Count);
            var first = OnDuty(one, SecurityTower(1).Ids[0]);
            Assert.Equal(first * 2, OnDuty(two, ids[0]) + OnDuty(two, ids[1]));
        }

        [Fact(DisplayName = "the guards upgrade adds one officer to every shift at once, and one more is on duty")]
        public void GuardsUpgrade()
        {
            var plain = SecurityTower(1);
            var before = OnDuty(RunTo(plain.State, At(1, 12)), plain.Ids[0]);
            var (state, ids) = SecurityTower(1);
            var office = ids[0];
            var bought = Buy(state, office, "guards");
            Assert.Equal((int)(Balance.SecurityShifts * (Balance.SecuritySpots + 1)), Police.PoliceRosterOf(bought.People, Units.UnitNumber(office)).Count);
            Assert.Equal(before + 1, OnDuty(RunTo(bought, At(1, 12)), office));
        }

        [Fact(DisplayName = "cameras watch the cells around officers on patrol; without cameras nothing is watched")]
        public void Cameras()
        {
            var plain = RunTo(SecurityTower(1).State, At(1, 12));
            Assert.Null(Police.WatchedCells(plain));

            var (state, ids) = SecurityTower(1);
            var watching = RunTo(Buy(state, ids[0], "cameras"), At(1, 12));
            var pool = watching.People;
            int? patrol = null;
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                var phase = PolicePhase.IsPolice(pool, slot) ? PolicePhase.PolicePhaseAt(pool, slot) : "off";
                if (phase == "patrolling" || phase == "lingering")
                {
                    patrol = slot;
                    break;
                }
            }
            Assert.NotNull(patrol);
            var level = pool.Level[patrol!.Value];
            var column = pool.Column[patrol.Value];
            var row = Police.WatchedCells(watching)![level];
            Assert.Equal(1, row[(int)column]);
            Assert.Equal(1, row[(int)Math.Min(199, column + Balance.SecurityCameraColumns)]);
        }

        [Fact(DisplayName = "a fire system works on every fire front a minute, on top of the guards")]
        public void FireSystem()
        {
            double Contained(double fireSystem)
            {
                var (state, ids) = SecurityTower(1);
                var office = state.Units[ids[0]];
                if (fireSystem > 0)
                {
                    office.Upgrades = new JsRecord<double>();
                    office.Upgrades.Set("fireSystem", fireSystem);
                }
                state.Step = At(1, 15);
                var burning = new BurningLevel
                {
                    IgnitionStep = state.Step - 6,
                    IgnitionColumn = 80,
                    Left = new FireFront { X = 80, Progress = 0, Out = false },
                    Right = new FireFront { X = 80, Progress = 0, Out = false },
                };
                var fire = new Shared.Fire { Level = 3 };
                fire.Levels.Set("3", burning);
                FireGuards.TickFireFronts(new StepContext(state), fire);
                return burning.Left.Progress;
            }
            Assert.Equal(0, Contained(0));
            Assert.Equal(2, Contained(2));
        }

        [Fact(DisplayName = "access control takes stress off condos and suites only, never below 0")]
        public void AccessControl()
        {
            var plan = TowerBuilder.PlainTowerPlan(4, 0, 199);
            plan.Units.Add(new PlannedUnit { Type = "security", Level = 2, X = 100 });
            plan.Units.Add(new PlannedUnit { Type = "fast-food", Level = 3, X = 40 });
            plan.Units.Add(new PlannedUnit { Type = "retail-shop", Level = 3, X = 70 });
            plan.Units.Add(new PlannedUnit { Type = "condo", Level = 4, X = 20 });
            plan.Flights.Add(new PlannedFlight { Type = "stairs", X = 10, Level = 1 });
            plan.Flights.Add(new PlannedFlight { Type = "stairs", X = 20, Level = 2 });
            plan.Flights.Add(new PlannedFlight { Type = "stairs", X = 30, Level = 3 });
            var built = TowerBuilder.BuildTower(plan);
            var state = built.State;
            People.AddPeopleForUnit(state, built.UnitIds[0]);
            state.Money = 1_000_000_000;
            var condo = state.Units.Values.First(unit => unit.Type == "condo");
            var fastFood = state.Units.Values.First(unit => unit.Type == "fast-food");

            Assert.Equal(100, UnitEvaluation.GuardedBase(state, condo, 100));
            var upgrades = new JsRecord<double>();
            upgrades.Set("accessControl", 2);
            state.Units[built.UnitIds[0]].Upgrades = upgrades;
            Assert.Equal(100 - 2 * Balance.SecurityAccessControlScore, UnitEvaluation.GuardedBase(state, condo, 100));
            Assert.Equal(0, UnitEvaluation.GuardedBase(state, condo, 10));
            Assert.Equal(100, UnitEvaluation.GuardedBase(state, fastFood, 100));
        }

        // Supplementary: bestSecurityUpgrade reads only the units of the state.
        [Fact(DisplayName = "gives the best level of an upgrade among the security offices, 0 with none")]
        public void BestLevel()
        {
            var state = new TowerState();
            Assert.Equal(0, SecurityUpgrades.BestSecurityUpgrade(state, "cameras"));
            var first = Units.NewUnit("u1", "security", 100, 2);
            first.Upgrades = new JsRecord<double>();
            first.Upgrades.Set("cameras", 1);
            var second = Units.NewUnit("u2", "security", 120, 2);
            second.Upgrades = new JsRecord<double>();
            second.Upgrades.Set("cameras", 3);
            second.Upgrades.Set("guards", 2);
            var office = Units.NewUnit("u3", "office", 10, 2);
            office.Upgrades = new JsRecord<double>();
            office.Upgrades.Set("cameras", 9);
            state.Units.Set("u1", first);
            state.Units.Set("u2", second);
            state.Units.Set("u3", office);
            Assert.Equal(3, SecurityUpgrades.BestSecurityUpgrade(state, "cameras"));
            Assert.Equal(2, SecurityUpgrades.BestSecurityUpgrade(state, "guards"));
            Assert.Equal(0, SecurityUpgrades.BestSecurityUpgrade(state, "fireSystem"));
        }
    }
}
