using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of medical-visits.test.ts.</summary>
    public class MedicalVisitsTests
    {
        private sealed class Options
        {
            public double Stars { get; set; } = 3;
            public int Centers { get; set; } = 1;
            public int Offices { get; set; } = 20;
            /// <summary>Every worker gets a medical visit instead of 10% of them.</summary>
            public bool Everyone { get; set; } = true;
        }

        private static TowerState Tower(Options options)
        {
            var units = new List<PlannedUnit>();
            for (var index = 0; index < options.Centers; index++)
                units.Add(new PlannedUnit { Type = "medical-center", Level = 2, X = index * 26 });
            for (var index = 0; index < options.Offices; index++)
                units.Add(new PlannedUnit { Type = "office", Level = 3 + Math.Floor(index / 8.0), X = (index % 8) * 9 });
            var top = 3 + Math.Ceiling(options.Offices / 8.0);
            var built = TowerBuilder.BuildTower(new TowerPlan
            {
                Seed = 7,
                Lobby = (0, 79, null),
                Floors = { new PlannedFloors { From = 2, To = top, X0 = 0, X1 = 79 } },
                Units = units,
            });
            built.State.Stars = options.Stars;
            foreach (var officeId in built.UnitIds.Skip(options.Centers)) People.AddPeopleForUnit(built.State, officeId);
            return built.State;
        }

        private static void FlagEveryone(StepContext context)
        {
            var pool = context.State.People;
            for (var slot = 0; slot < pool.Id.Count; slot++)
            {
                var routine = OfficeRoutine.DecodeRoutine(slot < pool.Trip.Count ? pool.Trip[slot] : 0);
                if (routine?.Phase == "waitingToArrive" && !routine.Medical)
                {
                    routine.Medical = true;
                    pool.Trip[slot] = OfficeRoutine.EncodeRoutine(routine);
                }
            }
        }

        /// <summary>Day 0 has no plans (they start at the first 00:00 step), so the run covers days 1 to `days`.</summary>
        private static StepResult RunWeekday(Options options, int days = 1)
        {
            var routine = OfficeRoutine.CreateOfficeRoutine(OfficeRoutine.StraightLineRoutes);
            var systems = new List<SimulationSystem>
            {
                Scheduler.CreateScheduler(new[] { Money.LedgerWeekRollHook, routine.PlanHook }),
            };
            if (options.Everyone) systems.Add(FlagEveryone);
            systems.Add(routine.System);
            var engine = Step.CreateEngine(new EngineRules(new Dictionary<string, CommandHandler>(), systems));
            return engine.Step(Tower(options), new QueuedCommand[0], (int)(Clock.StepsPerDay * (days + 1) - 1));
        }

        private static int News(IEnumerable<EngineEvent> events, string key) =>
            events.OfType<NewsEvent>().Count(news => news.Key == key);

        private static double TotalVisits(TowerState state) => state.MedicalDay.Visits.Values.Sum();

        [Fact(DisplayName = "keeps the flag when a routine is packed and read back")]
        public void KeepsTheFlag()
        {
            var routine = new OfficeRoutineData
            {
                Phase = "atMedical",
                LunchHandled = true,
                EntranceOnRight = true,
                Venue = 12,
                Medical = true,
                LunchMinute = 750,
                LeaveMinute = 1050,
            };
            var back = OfficeRoutine.DecodeRoutine(OfficeRoutine.EncodeRoutine(routine))!;
            Assert.Equal(routine.Phase, back.Phase);
            Assert.Equal(routine.LunchHandled, back.LunchHandled);
            Assert.Equal(routine.EntranceOnRight, back.EntranceOnRight);
            Assert.Equal(routine.Venue, back.Venue);
            Assert.Equal(routine.Medical, back.Medical);
            Assert.Equal(routine.LunchMinute, back.LunchMinute);
            Assert.Equal(routine.LeaveMinute, back.LeaveMinute);
            routine.Medical = false;
            Assert.False(OfficeRoutine.DecodeRoutine(OfficeRoutine.EncodeRoutine(routine))?.Medical);
        }

        [Fact(DisplayName = "sends some workers to the center from 3 stars")]
        public void SomeWorkersFrom3Stars()
        {
            var result = RunWeekday(new Options { Everyone = false, Offices = 40 });
            var total = TotalVisits(result.State);
            Assert.True(total > 0);
            Assert.True(total < 240 * 0.25);
            Assert.Null(result.State.LastMedicalFailureStep);
        }

        [Fact(DisplayName = "sends nobody below 3 stars")]
        public void NobodyBelow3Stars()
        {
            var result = RunWeekday(new Options { Stars = 2, Everyone = false, Offices = 40 });
            Assert.Equal(0, result.State.MedicalDay.Visits.Count);
            Assert.Null(result.State.LastMedicalFailureStep);
        }

        [Fact(DisplayName = "records a failure and one notice a day when the tower has no center")]
        public void NoCenter()
        {
            var result = RunWeekday(new Options { Centers = 0 });
            Assert.NotNull(result.State.LastMedicalFailureStep);
            Assert.Equal(1, News(result.Events, "news.medicalDemanded"));
            Assert.Equal(0, News(result.Events, "news.medicalFull"));
        }

        [Fact(DisplayName = "shows the notice again on the next day")]
        public void NoticeNextDay()
        {
            var result = RunWeekday(new Options { Centers = 0 }, 2);
            Assert.Equal(2, News(result.Events, "news.medicalDemanded"));
        }

        [Fact(DisplayName = "sends nobody to the center on the weekend")]
        public void NobodyOnWeekend()
        {
            var result = RunWeekday(new Options { Centers = 0, Offices = 2 }, 7);
            Assert.Equal(5, News(result.Events, "news.medicalDemanded"));
        }

        [Fact(DisplayName = "takes 100 visits a day and fails the 101st")]
        public void HundredVisits()
        {
            var result = RunWeekday(new Options { Offices = 20 });
            var count = result.State.MedicalDay.Visits.Values.First();
            Assert.Equal(Balance.MedicalCenterDailyVisits, count);
            Assert.NotNull(result.State.LastMedicalFailureStep);
            Assert.Equal(1, News(result.Events, "news.medicalFull"));
        }

        [Fact(DisplayName = "spreads the visits over a second center and fails nobody")]
        public void SecondCenter()
        {
            var result = RunWeekday(new Options { Centers = 2 });
            Assert.Equal(120, TotalVisits(result.State));
            Assert.Null(result.State.LastMedicalFailureStep);
        }

        private const double Columns = 375;
        private static readonly double OfficesPerFloor = Math.Floor(Columns / 9);
        private static readonly double CentersPerFloor = Math.Floor(Columns / 26);

        /// <summary>Medical centers on the lowest floors, then offices across the full site width; 3 stars.</summary>
        private static TowerState PlaytestTower(int offices, int centers)
        {
            var units = new List<PlannedUnit>();
            for (var index = 0; index < centers; index++)
            {
                var level = 2 + Math.Floor(index / CentersPerFloor);
                units.Add(new PlannedUnit { Type = "medical-center", Level = level, X = (index % CentersPerFloor) * 26 });
            }
            var firstOfficeLevel = 3 + Math.Floor((centers - 1) / CentersPerFloor);
            for (var index = 0; index < offices; index++)
            {
                var level = firstOfficeLevel + Math.Floor(index / OfficesPerFloor);
                units.Add(new PlannedUnit { Type = "office", Level = level, X = (index % OfficesPerFloor) * 9 });
            }
            var top = firstOfficeLevel + Math.Ceiling(offices / OfficesPerFloor);
            var built = TowerBuilder.BuildTower(new TowerPlan
            {
                Seed = 11,
                Lobby = (0, Columns - 1, null),
                Floors = { new PlannedFloors { From = 2, To = top, X0 = 0, X1 = Columns - 1 } },
                Units = units,
            });
            built.State.Stars = 3;
            foreach (var officeId in built.UnitIds.Skip(centers)) People.AddPeopleForUnit(built.State, officeId);
            return built.State;
        }

        private sealed class PlaytestLog
        {
            /// <summary>Most visits any center had on any day.</summary>
            public double MostVisits { get; set; }
            public HashSet<double> FailureDays { get; } = new HashSet<double>();
        }

        private static SimulationSystem LogSystem(PlaytestLog log) => context =>
        {
            var state = context.State;
            foreach (var count in state.MedicalDay.Visits.Values) log.MostVisits = Math.Max(log.MostVisits, count);
            if (state.LastMedicalFailureStep == state.Step) log.FailureDays.Add(Math.Floor(state.Step / Clock.StepsPerDay));
        };

        private static Engine PlaytestEngine(PlaytestLog log)
        {
            var routine = OfficeRoutine.CreateOfficeRoutine(OfficeRoutine.StraightLineRoutes);
            return Step.CreateEngine(new EngineRules(
                new Dictionary<string, CommandHandler>(),
                new[]
                {
                    Scheduler.CreateScheduler(new[] { Money.LedgerWeekRollHook, routine.PlanHook }),
                    routine.System,
                    LogSystem(log),
                }));
        }

        /// <summary>Days 1 to 7 from Tuesday: five weekdays (days 1 to 4 and 7) and a weekend.</summary>
        private static readonly double PlaytestSteps = Clock.StepsPerDay * 8 - 1;

        private static (StepResult Result, PlaytestLog Log) Playtest(int offices, int centers)
        {
            var log = new PlaytestLog();
            var result = PlaytestEngine(log).Step(PlaytestTower(offices, centers), new QueuedCommand[0], (int)PlaytestSteps);
            return (result, log);
        }

        /// <summary>Medical notices per day; the workers who drive in and find no parking get notices of their own.</summary>
        private static List<int> NoticesByDay(IEnumerable<EngineEvent> events)
        {
            var counts = new SortedDictionary<double, int>();
            foreach (var news in events.OfType<NewsEvent>())
            {
                if (!news.Key.StartsWith("news.medical", StringComparison.Ordinal)) continue;
                var day = Math.Floor(news.Step / Clock.StepsPerDay);
                counts[day] = counts.TryGetValue(day, out var count) ? count + 1 : 1;
            }
            return counts.Values.ToList();
        }

        [Trait("Category", "Slow")]
        [Fact(DisplayName = "fails no visit with 918 offices and 9 centers over five weekdays")]
        public void Playtest918()
        {
            var (result, log) = Playtest(918, 9);
            Assert.Empty(log.FailureDays);
            Assert.Null(result.State.LastMedicalFailureStep);
            Assert.True(log.MostVisits <= Balance.MedicalCenterDailyVisits);
        }

        [Trait("Category", "Slow")]
        [Fact(DisplayName = "fails no visit with 565 offices and 5 centers over five weekdays")]
        public void Playtest565()
        {
            var (result, log) = Playtest(565, 5);
            Assert.Empty(log.FailureDays);
            Assert.Null(result.State.LastMedicalFailureStep);
            Assert.True(log.MostVisits <= Balance.MedicalCenterDailyVisits);
        }

        [Trait("Category", "Slow")]
        [Fact(DisplayName = "fails visits with 1,000 offices and 5 centers, with one notice a day at most")]
        public void Playtest1000()
        {
            var (result, log) = Playtest(1000, 5);
            Assert.Equal(new double[] { 1, 2, 3, 4, 7 }, log.FailureDays.OrderBy(day => day).ToArray());
            Assert.Equal(Balance.MedicalCenterDailyVisits, log.MostVisits);
            Assert.All(NoticesByDay(result.Events), count => Assert.Equal(1, count));
        }

        [Trait("Category", "Slow")]
        [Fact(DisplayName = "gives the same state after a save and restore while workers travel to a center")]
        public void SaveAndRestoreMidway()
        {
            var straight = Playtest(565, 5);
            var engine = PlaytestEngine(new PlaytestLog());
            var midway = engine.Step(PlaytestTower(565, 5), new QueuedCommand[0], (int)(Clock.StepsPerDay * 2 + 17 * 360));
            var travelling = midway.State.People.Trip.Count(trip => OfficeRoutine.DecodeRoutine(trip)?.Phase == "toMedical");
            Assert.True(travelling > 0);
            var restored = Serialization.DeserializeState(Serialization.SerializeState(midway.State));
            var resumed = engine.Step(restored, new QueuedCommand[0], (int)(PlaytestSteps - midway.State.Step));
            Assert.Equal(Hash.HashState(straight.Result.State), Hash.HashState(resumed.State));
        }

        [Trait("Category", "Slow")]
        [Fact(DisplayName = "gives the same state hash for the same seed")]
        public void SameSeedSameHash() =>
            Assert.Equal(Hash.HashState(Playtest(565, 5).Result.State), Hash.HashState(Playtest(565, 5).Result.State));
    }
}
