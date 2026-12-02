using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests.Scenarios
{
    internal sealed class PlayLog
    {
        public List<EngineEvent> Events { get; } = new List<EngineEvent>();
        public List<double> HotelPopulationAt23 { get; } = new List<double>();
        /// <summary>Days whose 12:00 VIP booking found at least one suite with no stay and no booking.</summary>
        public HashSet<double> FreeSuiteAtNoon { get; } = new HashSet<double>();
        public int UnitsAtEnd { get; set; }
    }

    /// <summary>The tower and the player of scenarios/hotel-housekeeping-two-weeks.test.ts.</summary>
    internal static class HotelHousekeeping
    {
        public const int Days = 14;
        private static readonly HashSet<double> VipDays = new HashSet<double> { 3, 7, 11 };
        public const double CheckDay = 3;

        public static double At(double day, double hour, double minute = 0) =>
            day * Clock.StepsPerDay + (hour * 60 + minute) * Calendar.StepsPerMinute;

        public static double DayOf(double stepNumber) => Math.Floor(stepNumber / Clock.StepsPerDay);

        /// <summary>TM-139 playtest layout: 10 rooms with 2 suites on levels 2 and 3, one housekeeping unit.</summary>
        private static readonly (string Type, double Level, double X)[] Rooms =
        {
            ("single-room", 2, 40),
            ("single-room", 2, 44),
            ("double-room", 2, 50),
            ("double-room", 2, 56),
            ("suite", 2, 70),
            ("single-room", 3, 20),
            ("single-room", 3, 24),
            ("double-room", 3, 30),
            ("double-room", 3, 36),
            ("suite", 3, 50),
        };

        public static TowerState ThreeStarHotel()
        {
            var plan = TowerBuilder.PlainTowerPlan(3, 0, 119);
            plan.Seed = 8;
            plan.Units.Add(new PlannedUnit { Type = "housekeeping", Level = 2, X = 20 });
            foreach (var room in Rooms) plan.Units.Add(new PlannedUnit { Type = room.Type, Level = room.Level, X = room.X });
            plan.Flights.Add(new PlannedFlight { Type = "stairs", X = 0, Level = 1 });
            plan.Flights.Add(new PlannedFlight { Type = "stairs", X = 10, Level = 2 });
            var state = TowerBuilder.BuildTower(plan).State;
            state.Stars = 3;
            state.Money = 50_000_000;
            return state;
        }

        private static List<string> SuitesOf(TowerState state) =>
            state.Units.Values.Where(unit => unit.Type == "suite").Select(unit => unit.Id).ToList();

        private static bool IsFreeSuite(TowerState state, string id)
        {
            var hotel = state.Units.TryGetValue(id, out var unit) ? unit.Hotel : null;
            return hotel != null && hotel.StayEndStep == null && hotel.ArrivalStep == null;
        }

        public static int MaidsCleaning(TowerState state)
        {
            var count = 0;
            for (var slot = 0; slot < state.People.Id.Count; slot++)
            {
                if (Housekeeping.MaidTaskAt(state.People, slot)?.Phase == "cleaning") count += 1;
            }
            return count;
        }

        /// <summary>The player pays every ransom and calls every helicopter, so no event destroys the hotel.</summary>
        private static List<QueuedCommand> AnswersToOpenDecisions(TowerState state)
        {
            var answers = new List<QueuedCommand>();
            foreach (var active in state.ActiveEvents.Where(active => active.Decision.Choice == null))
            {
                answers.Add(new QueuedCommand
                {
                    Id = "answer-" + JsNumber.ToJsString(state.Step) + "-" + answers.Count,
                    Command = new AnswerEventCommand { EventId = active.Id, Choice = active.Decision.Options[0] },
                });
            }
            return answers;
        }

        /// <summary>Stops on every hour, just before 12:00 and at the given extra steps.</summary>
        private static double NextStop(double current, IReadOnlyList<double> extraStops)
        {
            var nextHour = (Math.Floor(current / Calendar.StepsPerHour) + 1) * Calendar.StepsPerHour;
            var beforeNoon = At(DayOf(current), 12) - 1;
            var candidates = new List<double> { nextHour };
            candidates.AddRange(extraStops);
            if (beforeNoon > current) candidates.Add(beforeNoon);
            return candidates.Where(stop => stop > current).Min();
        }

        /// <summary>Plays `start` in place to `end`.</summary>
        public static (TowerState State, PlayLog Log) Play(TowerState start, double end, IReadOnlyList<double>? extraStops = null)
        {
            extraStops ??= Array.Empty<double>();
            var state = start;
            var log = new PlayLog();
            while (state.Step < end)
            {
                var day = DayOf(state.Step);
                if (VipDays.Contains(day) && state.Step == At(day, 0)) Vip.OpenVipVisit(state, day);
                if (state.Step == At(day, 12) - 1 && SuitesOf(state).Any(id => IsFreeSuite(state, id))) log.FreeSuiteAtNoon.Add(day);
                if (state.Step == At(day, 23)) log.HotelPopulationAt23.Add(Population.PopulationOf(state).Hotel);
                var stop = Math.Min(NextStop(state.Step, extraStops), end);
                var run = Step.Run(state, AnswersToOpenDecisions(state), (int)(stop - state.Step));
                log.Events.AddRange(run.Events);
                state = run.State;
            }
            log.UnitsAtEnd = state.Units.Count;
            return (state, log);
        }

        public static List<double> NewsDays(IEnumerable<EngineEvent> events, string key) =>
            events.OfType<NewsEvent>().Where(news => news.Key == key).Select(news => DayOf(news.Step)).ToList();
    }

    public sealed class HotelHousekeepingFixture
    {
        public HotelHousekeepingFixture()
        {
            Start = HotelHousekeeping.ThreeStarHotel();
            UnitsAtStart = Start.Units.Count;
            SaveSteps = new[] { HotelHousekeeping.At(HotelHousekeeping.CheckDay, 8, 15), HotelHousekeeping.At(HotelHousekeeping.CheckDay, 12, 55) };
            // The C# engine plays the state it is given, so the straight run plays a copy of the start.
            Straight = HotelHousekeeping.Play(Start.Clone(), HotelHousekeeping.At(HotelHousekeeping.Days, 0), SaveSteps);
        }

        internal TowerState Start { get; }
        internal int UnitsAtStart { get; }
        internal double[] SaveSteps { get; }
        internal (TowerState State, PlayLog Log) Straight { get; }
    }

    /// <summary>Port of scenarios/hotel-housekeeping-two-weeks.test.ts.</summary>
    [Trait("Category", "Slow")]
    public class HotelHousekeepingTwoWeeksTests : IClassFixture<HotelHousekeepingFixture>
    {
        private readonly HotelHousekeepingFixture _fixture;

        public HotelHousekeepingTwoWeeksTests(HotelHousekeepingFixture fixture)
        {
            _fixture = fixture;
        }

        private IEnumerable<DisasterEvent> Fires => _fixture.Straight.Log.Events.OfType<DisasterEvent>().Where(disaster => disaster.Kind == "fire");

        [Fact(DisplayName = "keeps every unit standing but those a fire burned before the helicopter came")]
        public void KeepsUnitsStanding()
        {
            // A fire burns its first cells in the step it starts, before any answer; the helicopter the
            // player calls puts out the rest. Whether a fire starts depends on the seed.
            var burned = Fires.SelectMany(fire => fire.Cells).ToList();
            var lost = _fixture.Start.Units.Values.Where(unit => !_fixture.Straight.State.Units.ContainsKey(unit.Id)).ToList();
            foreach (var unit in lost)
            {
                Assert.Contains(burned, cell => cell.Level == unit.Level && cell.X0 <= unit.X + 1);
            }
            Assert.True(_fixture.Straight.Log.UnitsAtEnd >= _fixture.UnitsAtStart - burned.Count);
        }

        [Fact(DisplayName = "cleans every room left at check-out by 13:00 the same day, when the shift ends")]
        public void CleansByOnePm()
        {
            var events = _fixture.Straight.Log.Events;
            var checkOuts = events.OfType<HotelCheckOutEvent>().ToList();
            Assert.True(checkOuts.Count > 20);
            var fires = Fires.SelectMany(fire => fire.Cells.Select(cell => (Day: HotelHousekeeping.DayOf(fire.Step), cell.Level))).ToList();
            foreach (var checkOut in checkOuts)
            {
                var day = HotelHousekeeping.DayOf(checkOut.Step);
                // From the day a fire burns part of a level, the burned cells can cut the maids off from
                // the rooms on that level, and a burned room is gone.
                double? level = _fixture.Start.Units.TryGetValue(checkOut.UnitId, out var unit) ? unit.Level : (double?)null;
                if (fires.Any(fire => fire.Level == level && fire.Day <= day)) continue;
                var cleaned = events.OfType<RoomStateChangedEvent>().FirstOrDefault(change =>
                    change.UnitId == checkOut.UnitId && change.State == "clean" && change.Step > checkOut.Step);
                Assert.True(cleaned != null && cleaned.Step <= HotelHousekeeping.At(day, 13), checkOut.UnitId + " left on day " + day);
            }
        }

        [Fact(DisplayName = "never lets the hotel population fall to 0")]
        public void HotelNeverEmpty()
        {
            Assert.Equal(HotelHousekeeping.Days, _fixture.Straight.Log.HotelPopulationAt23.Count);
            Assert.All(_fixture.Straight.Log.HotelPopulationAt23, population => Assert.True(population > 0));
        }

        [Fact(DisplayName = "never sends the VIP away while a suite is free")]
        public void VipNotSentAway()
        {
            var events = _fixture.Straight.Log.Events;
            Assert.NotEmpty(HotelHousekeeping.NewsDays(events, "news.vipArrives"));
            foreach (var day in HotelHousekeeping.NewsDays(events, "news.vipNoSuite"))
            {
                Assert.False(_fixture.Straight.Log.FreeSuiteAtNoon.Contains(day), "VIP day " + day);
            }
        }

        [Theory(DisplayName = "gives the same 14 days after a save and restore at step %i")]
        [InlineData(0)]
        [InlineData(1)]
        public void SaveAndRestore(int saveIndex)
        {
            var saveStep = _fixture.SaveSteps[saveIndex];
            var before = HotelHousekeeping.Play(_fixture.Start.Clone(), saveStep, _fixture.SaveSteps);
            if (saveStep == HotelHousekeeping.At(HotelHousekeeping.CheckDay, 8, 15)) Assert.True(HotelHousekeeping.MaidsCleaning(before.State) > 0);
            var restored = Serialization.DeserializeState(Serialization.SerializeState(before.State));
            var after = HotelHousekeeping.Play(restored, HotelHousekeeping.At(HotelHousekeeping.Days, 0), _fixture.SaveSteps);
            Assert.True(JToken.DeepEquals(
                JToken.Parse(Serialization.SerializeState(_fixture.Straight.State)),
                JToken.Parse(Serialization.SerializeState(after.State))));
        }
    }
}
