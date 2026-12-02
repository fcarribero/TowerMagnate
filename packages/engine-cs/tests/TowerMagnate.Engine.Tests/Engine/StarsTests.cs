using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>
    /// Port of stars.test.ts. Where TS spreads a state into a new object before a step, the C# test
    /// steps a clone, because the C# step changes its input in place.
    /// </summary>
    public class StarsTests
    {
        private const double StepsPerHour = 360;
        private const double FivePm = 17 * StepsPerHour;
        private const double FarFuture = 1_000 * Clock.StepsPerDay;
        private const int OfficesPerLevel = 41;
        private const int OtherUnitRows = 5;
        private const double Tuesday = 1;
        private const double Saturday = 5;

        private static readonly string[] EnoughFor4 =
        {
            "suite", "suite", "recycling-center", "recycling-center", "recycling-center", "medical-center",
        };

        private static readonly string[] EnoughFor5 =
        {
            "recycling-center", "recycling-center", "recycling-center", "recycling-center", "recycling-center",
            "medical-center", "subway-station",
        };

        private static TowerState TowerWith(double stars, int leasedOffices, params string[] others)
        {
            var units = new List<PlannedUnit>();
            for (var index = 0; index < leasedOffices; index++)
            {
                var level = 2 + Math.Floor((double)index / OfficesPerLevel);
                units.Add(new PlannedUnit { Type = "office", Level = level, X = (index % OfficesPerLevel) * 9 });
            }
            var firstOtherLevel = 2 + Math.Ceiling((double)leasedOffices / OfficesPerLevel);
            for (var index = 0; index < others.Length; index++)
            {
                var level = firstOtherLevel + Math.Floor(index / 10.0);
                units.Add(new PlannedUnit { Type = others[index], Level = level, X = (index % 10) * 30 });
            }
            var plan = new TowerPlan
            {
                Lobby = (0, 374, null),
                Floors = { new PlannedFloors { From = 2, To = firstOtherLevel + OtherUnitRows, X0 = 0, X1 = 374 } },
                Units = units,
            };
            var state = TowerBuilder.BuildTower(plan).State;
            foreach (var unit in state.Units.Values)
            {
                if (unit.Type == "office")
                {
                    unit.Lease = new Lease { AnchorStep = 0, NextDueStep = FarFuture, WeekVisits = 0, Rent = 10_000 };
                }
            }
            state.Stars = stars;
            return state;
        }

        /// <summary>A copy of the state with the changes made, as TS `{ ...state, ... }`.</summary>
        private static TowerState With(TowerState state, Action<TowerState> change)
        {
            var copy = state.Clone();
            change(copy);
            return copy;
        }

        /// <summary>Runs the one step that ends at hh:00 on the given day (day 0 is Monday).</summary>
        private static (TowerState State, List<EngineEvent> Events) RunCheckAt(TowerState state, double day)
        {
            var checkStep = day * Clock.StepsPerDay + FivePm;
            var before = With(state, copy => copy.Step = checkStep - 1);
            var result = Step.Run(before, new QueuedCommand[0], 1);
            return (result.State, ProgressNews.WithoutProgressNews(result.Events));
        }

        private static StepResult RunFrom(TowerState state, double start, int steps) =>
            Step.Run(With(state, copy => copy.Step = start), new QueuedCommand[0], steps);

        private static List<string> NewsKeys(IEnumerable<EngineEvent> events) =>
            ProgressNews.NewsKeys(ProgressNews.WithoutProgressNews(events));

        [Fact(DisplayName = "raises 1 star to 2 at 300 population and reports the unlocked units once")]
        public void RaisesOneToTwo()
        {
            var (state, events) = RunCheckAt(TowerWith(1, 50), Tuesday);
            Assert.Equal(2, state.Stars);
            var changed = Assert.Single(events.OfType<StarsChangedEvent>());
            Assert.Equal(Tuesday * Clock.StepsPerDay + FivePm, changed.Step);
            Assert.Equal(2, changed.Stars);
            var unlocked = Shared.Units.UnitTypes.Where(type => Balance.UnitCatalog[type].UnlockStars == 2).ToList();
            Assert.Equal(unlocked, changed.Unlocked);
            Assert.Equal(new List<string> { "news.starsUp" }, NewsKeys(events));
        }

        [Fact(DisplayName = "does nothing below the population threshold, not even alerts")]
        public void NothingBelowThreshold()
        {
            var (state, events) = RunCheckAt(TowerWith(2, 100), Tuesday);
            Assert.Equal(2, state.Stars);
            Assert.Empty(events);
        }

        [Fact(DisplayName = "blocks 2 to 3 without security and alerts, then promotes once security exists")]
        public void BlocksWithoutSecurity()
        {
            var blocked = RunCheckAt(TowerWith(2, 170), Tuesday);
            Assert.Equal(2, blocked.State.Stars);
            Assert.Equal(new List<string> { "news.starBlockedSecurity" }, NewsKeys(blocked.Events));

            var secured = RunCheckAt(TowerWith(2, 170, "security"), Tuesday + 1);
            Assert.Equal(3, secured.State.Stars);
        }

        [Fact(DisplayName = "raises the rating on Saturday and Sunday too, as soon as everything is met")]
        public void RaisesOnWeekends()
        {
            var tower = TowerWith(1, 50);
            foreach (var day in new[] { Saturday, Saturday + 1 })
            {
                Assert.Equal(2, RunCheckAt(tower, day).State.Stars);
            }
        }

        [Fact(DisplayName = "raises the rating at once, not at 17:00, and holds the clock until the player accepts")]
        public void RaisesAtOnceAndHolds()
        {
            var tower = With(TowerWith(2, 170, "security"), copy => copy.Step = 0);
            var tenAm = Tuesday * Clock.StepsPerDay + 10 * StepsPerHour;
            var rose = RunFrom(tower, tenAm - 1, 1);
            Assert.Equal(3, rose.State.Stars);
            Assert.True(rose.State.StarsPending);
            Assert.Equal(tenAm, rose.State.Step);
            var held = Step.Run(rose.State, new QueuedCommand[0], 500);
            Assert.Equal(tenAm, held.State.Step);
            Assert.Equal(3, held.State.Stars);
            var accepted = Step.Run(held.State, new[] { new QueuedCommand { Id = "a1", Command = new AcceptStarsCommand() } }, 12);
            Assert.True(accepted.Results[0].Ok);
            Assert.False(accepted.State.StarsPending);
            Assert.Equal(tenAm + 12, accepted.State.Step);
        }

        [Fact(DisplayName = "stops the steps of a long run at the step the rating rises")]
        public void StopsLongRun()
        {
            var tower = TowerWith(2, 170, "security");
            var start = Tuesday * Clock.StepsPerDay + 9 * StepsPerHour;
            var run = RunFrom(tower, start, (int)(2 * StepsPerHour));
            Assert.Equal(3, run.State.Stars);
            // The population is checked every game minute, six steps, and the clock stops there.
            Assert.Equal(start + 6, run.State.Step);
        }

        [Fact(DisplayName = "checks on Monday and Friday")]
        public void MondayAndFriday()
        {
            foreach (var day in new double[] { 0, 4 })
            {
                Assert.Equal(2, RunCheckAt(TowerWith(1, 50), day).State.Stars);
            }
        }

        [Fact(DisplayName = "rises one step per check even when the next step is also met")]
        public void OneStepPerCheck()
        {
            var tower = TowerWith(1, 170, "security");
            var first = RunCheckAt(tower, Tuesday);
            Assert.Equal(2, first.State.Stars);
            Assert.Equal(2, RunCheckAt(first.State, Tuesday + 1).State.Stars);
            var accepted = With(first.State, copy => copy.StarsPending = false);
            Assert.Equal(3, RunCheckAt(accepted, Tuesday + 1).State.Stars);
        }

        [Fact(DisplayName = "runs only at 17:00")]
        public void OnlyAt1700()
        {
            var tower = TowerWith(1, 50);
            var at1659 = RunFrom(tower, Tuesday * Clock.StepsPerDay + FivePm - 2, 1);
            Assert.Equal(1, at1659.State.Stars);
            var at1700 = RunFrom(tower, Tuesday * Clock.StepsPerDay + FivePm - 1, 1);
            Assert.Equal(2, at1700.State.Stars);
            var at1701 = RunFrom(tower, Tuesday * Clock.StepsPerDay + FivePm, 1);
            Assert.Equal(1, at1701.State.Stars);
        }

        [Fact(DisplayName = "skips towers at 5 stars and Torre")]
        public void SkipsTopRanks()
        {
            foreach (var stars in new double[] { 5, 6 })
            {
                var (state, events) = RunCheckAt(TowerWith(stars, 100), Tuesday);
                Assert.Equal(stars, state.Stars);
                Assert.Empty(events);
            }
        }

        [Fact(DisplayName = "draws no random numbers")]
        public void DrawsNoRandomNumbers()
        {
            var tower = TowerWith(1, 50);
            Assert.Equal(JsonConvert.SerializeObject(tower.Rng), JsonConvert.SerializeObject(RunCheckAt(tower, Tuesday).State.Rng));
        }

        [Fact(DisplayName = "lists every missing requirement in table order")]
        public void ListsMissingRequirements()
        {
            var (state, events) = RunCheckAt(TowerWith(3, 840), Tuesday);
            Assert.Equal(3, state.Stars);
            Assert.Equal(
                new List<string> { "news.starBlockedVip", "news.starBlockedSuites", "news.starBlockedRecycling", "news.starBlockedMedical" },
                NewsKeys(events));
        }

        private static TowerState Enough4Approved() => With(TowerWith(3, 840, EnoughFor4), copy => copy.VipApproved = true);

        [Fact(DisplayName = "promotes when all are met")]
        public void PromotesWhenMet() => Assert.Equal(4, RunCheckAt(Enough4Approved(), Tuesday).State.Stars);

        [Fact(DisplayName = "blocks on a medical failure since the previous check but not before it")]
        public void BlocksOnRecentMedicalFailure()
        {
            var baseTower = Enough4Approved();
            var monday17 = FivePm;
            var recent = RunCheckAt(With(baseTower, copy => copy.LastMedicalFailureStep = monday17), Tuesday);
            Assert.Equal(new List<string> { "news.starBlockedMedical" }, NewsKeys(recent.Events));
            var old = RunCheckAt(With(baseTower, copy => copy.LastMedicalFailureStep = monday17 - 1), Tuesday);
            Assert.Equal(4, old.State.Stars);
        }

        [Fact(DisplayName = "counts a weekend parking failure in the Monday window")]
        public void WeekendParkingFailure()
        {
            var baseTower = Enough4Approved();
            var saturday06 = Saturday * Clock.StepsPerDay + 6 * StepsPerHour;
            var monday = RunCheckAt(With(baseTower, copy => copy.LastParkingFailureStep = saturday06), 7);
            Assert.Equal(new List<string> { "news.starBlockedParking" }, NewsKeys(monday.Events));
            var tuesday = RunCheckAt(With(baseTower, copy => copy.LastParkingFailureStep = saturday06), 8);
            Assert.Equal(4, tuesday.State.Stars);
        }

        [Fact(DisplayName = "blocks on a missing VIP approval alone")]
        public void BlocksOnVipAlone()
        {
            var (state, events) = RunCheckAt(TowerWith(3, 840, EnoughFor4), Tuesday);
            Assert.Equal(3, state.Stars);
            Assert.Equal(new List<string> { "news.starBlockedVip" }, NewsKeys(events));
        }

        [Fact(DisplayName = "does not count an infested suite")]
        public void InfestedSuite()
        {
            var tower = Enough4Approved();
            var suite = tower.Units.Values.First(unit => unit.Type == "suite");
            Assert.NotNull(suite.Hotel);
            suite.Hotel!.State = "infested";
            Assert.Equal(new List<string> { "news.starBlockedSuites" }, NewsKeys(RunCheckAt(tower, Tuesday).Events));
        }

        [Fact(DisplayName = "blocks when the recycling centers hold fewer people than the population")]
        public void TooFewRecyclingCenters()
        {
            var twoCenters = EnoughFor4.Where((type, index) => type != "recycling-center" || index > 2).ToArray();
            var tower = With(TowerWith(3, 840, twoCenters), copy => copy.VipApproved = true);
            Assert.Equal(new List<string> { "news.starBlockedRecycling" }, NewsKeys(RunCheckAt(tower, Tuesday).Events));
        }

        [Fact(DisplayName = "blocks without a medical center even with no failed visit")]
        public void NoMedicalCenter()
        {
            var noMedical = EnoughFor4.Where(type => type != "medical-center").ToArray();
            var tower = With(TowerWith(3, 840, noMedical), copy => copy.VipApproved = true);
            Assert.Equal(new List<string> { "news.starBlockedMedical" }, NewsKeys(RunCheckAt(tower, Tuesday).Events));
        }

        [Fact(DisplayName = "leaves a failure at the check step itself to the next check")]
        public void FailureAtCheckStep()
        {
            var tuesdayCheck = Tuesday * Clock.StepsPerDay + FivePm;
            var baseTower = With(Enough4Approved(), copy =>
            {
                copy.LastMedicalFailureStep = tuesdayCheck;
                copy.LastParkingFailureStep = tuesdayCheck;
            });
            Assert.Equal(4, RunCheckAt(baseTower, Tuesday).State.Stars);
            Assert.Equal(
                new List<string> { "news.starBlockedMedical", "news.starBlockedParking" },
                NewsKeys(RunCheckAt(baseTower, Tuesday + 1).Events));
        }

        [Fact(DisplayName = "promotes at 10,000 population with subway, medical, recycling and parking met")]
        public void PromotesToFive() => Assert.Equal(5, RunCheckAt(TowerWith(4, 1_667, EnoughFor5), Tuesday).State.Stars);

        [Fact(DisplayName = "blocks without a subway station")]
        public void BlocksWithoutSubway()
        {
            var noSubway = EnoughFor5.Where(type => type != "subway-station").ToArray();
            var (state, events) = RunCheckAt(TowerWith(4, 1_667, noSubway), Tuesday);
            Assert.Equal(4, state.Stars);
            Assert.Equal(new List<string> { "news.starBlockedSubway" }, NewsKeys(events));
        }

        [Fact(DisplayName = "blocks after one of five recycling centers is removed at 10,002 population")]
        public void BlocksAfterRemovingCenter()
        {
            var tower = TowerWith(4, 1_667, EnoughFor5);
            var center = tower.Units.Values.First(unit => unit.Type == "recycling-center");
            tower.Units.Remove(center.Id);
            Assert.Equal(new List<string> { "news.starBlockedRecycling" }, NewsKeys(RunCheckAt(tower, Tuesday).Events));
        }

        [Fact(DisplayName = "blocks on medical and parking failures in the window")]
        public void BlocksOnFailuresInWindow()
        {
            var monday20 = 20 * StepsPerHour;
            var tower = With(TowerWith(4, 1_667, EnoughFor5), copy =>
            {
                copy.LastMedicalFailureStep = monday20;
                copy.LastParkingFailureStep = monday20;
            });
            Assert.Equal(
                new List<string> { "news.starBlockedMedical", "news.starBlockedParking" },
                NewsKeys(RunCheckAt(tower, Tuesday).Events));
        }

        private static List<string> Statuses(IEnumerable<RequirementStatus> statuses) =>
            statuses.Select(status => status.Requirement + ":" + (status.Met ? "met" : "unmet")).ToList();

        [Fact(DisplayName = "reports each requirement of the next step with whether it is met")]
        public void ReportsNextRequirements()
        {
            var tower = TowerWith(3, 10, "suite", "suite");
            Assert.Equal(
                new List<string> { "vip:unmet", "suites:met", "recycling:unmet", "medical:unmet", "parking:met" },
                Statuses(Stars.NextStarRequirements(tower)));
        }

        [Fact(DisplayName = "needs the cathedral and a wedding for the Torre rank")]
        public void TorreRequirements()
        {
            var withCathedral = TowerWith(5, 10, "cathedral");
            Assert.Equal(new List<string> { "cathedral:met", "wedding:unmet" }, Statuses(Stars.NextStarRequirements(withCathedral)));
            var without = TowerWith(5, 10);
            Assert.Equal("cathedral:unmet", Statuses(Stars.NextStarRequirements(without))[0]);
        }

        [Fact(DisplayName = "is empty at the Torre rank")]
        public void EmptyAtTorre() => Assert.Empty(Stars.NextStarRequirements(TowerWith(6, 10)));

        [Fact(DisplayName = "counts failures since the last check, including one after it today")]
        public void CountsFailuresSinceLastCheck()
        {
            var tuesday20 = Tuesday * Clock.StepsPerDay + 20 * StepsPerHour;
            var tower = With(TowerWith(4, 10), copy => copy.Step = tuesday20);
            bool? Parking(double failureStep) =>
                Stars.NextStarRequirements(With(tower, copy => copy.LastParkingFailureStep = failureStep))
                    .FirstOrDefault(status => status.Requirement == "parking")?.Met;
            Assert.False(Parking(tuesday20 - StepsPerHour));
            Assert.True(Parking(Tuesday * Clock.StepsPerDay + FivePm - 1));
        }

        private static double At(double day, double hour) => day * Clock.StepsPerDay + hour * StepsPerHour;

        [Fact(DisplayName = "is the latest weekday 17:00 at or before the step")]
        public void LatestWeekday1700()
        {
            Assert.Equal(At(0, 17), Stars.NextCheckWindowStart(At(Tuesday, 10)));
            Assert.Equal(At(Tuesday, 17), Stars.NextCheckWindowStart(At(Tuesday, 17)));
            Assert.Equal(At(4, 17), Stars.NextCheckWindowStart(At(Saturday, 9)));
            Assert.Equal(At(4, 17), Stars.NextCheckWindowStart(At(7, 16)));
        }

        [Fact(DisplayName = "is step 0 before the first check")]
        public void ZeroBeforeFirstCheck() => Assert.Equal(0, Stars.NextCheckWindowStart(At(0, 10)));
    }
}
