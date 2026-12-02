using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>
    /// Port of wedding.test.ts. The TS test mocks population.ts so the tower counts 15,000 people; here
    /// Population.ReplaceForTests does the same for the running test only. Where TS spreads a state into
    /// a new object before a step, the C# test steps a clone, because the C# step changes its input in
    /// place.
    /// </summary>
    public class WeddingTests : IDisposable
    {
        private const double Friday = 4;
        private const double Saturday = 5;
        private const double Sunday = 6;
        private const double CathedralX = 170;
        private const double Guests = PeopleSchedules.WeddingGuests;

        private double? populationTotal = 15_000;

        public WeddingTests()
        {
            Population.ReplaceForTests(_ => populationTotal == null
                ? null
                : new PopulationBreakdown { Offices = populationTotal.Value, Total = populationTotal.Value });
        }

        public void Dispose() => Population.ReplaceForTests(null);

        private static double At(double day, double hour, double minute = 0) =>
            day * Clock.StepsPerDay + (hour * 60 + minute) * Calendar.StepsPerMinute;

        /// <summary>Route test tower C: an express to 90 and, when reachable, a standard shaft from 90 to 101.</summary>
        private static TowerState CathedralTower(bool reachable, double stars = 5, IEnumerable<PlannedUnit>? units = null)
        {
            var plan = new TowerPlan
            {
                Lobby = (40, 339, null),
                Floors =
                {
                    new PlannedFloors { From = 2, To = 100, X0 = 40, X1 = 339 },
                    new PlannedFloors { From = 101, To = 104, X0 = 140, X1 = 200 },
                },
                Units = { new PlannedUnit { Type = "cathedral", Level = 101, X = CathedralX } },
                Shafts = { new PlannedShaft { Type = "express", X = 60, Bottom = 1, Top = 90 } },
            };
            if (units != null) plan.Units.AddRange(units);
            if (reachable) plan.Shafts.Add(new PlannedShaft { Type = "standard", X = 150, Bottom = 90, Top = 101 });
            var state = TowerBuilder.BuildTower(plan).State;
            state.Stars = stars;
            return state;
        }

        private static string CathedralId(TowerState state) =>
            state.Units.Values.First(unit => unit.Type == "cathedral").Id;

        /// <summary>Steps from where the state is until the step `target` has run.</summary>
        private static StepResult RunUntil(TowerState state, double target) =>
            Step.Run(state, new QueuedCommand[0], (int)(target - state.Step));

        /// <summary>Runs the 00:00 step of `day` on a copy of the state.</summary>
        private static StepResult RunMidnight(TowerState state, double day)
        {
            var copy = state.Clone();
            copy.Step = day * Clock.StepsPerDay - 1;
            return RunUntil(copy, day * Clock.StepsPerDay);
        }

        /// <summary>News keys, without the parking notices of the guests who drive to a tower with no parking.</summary>
        private static List<string> NewsKeys(IEnumerable<EngineEvent> events) =>
            events.OfType<NewsEvent>()
                .Where(news => !news.Key.StartsWith("news.parking", StringComparison.Ordinal) && !ProgressNews.IsProgressNews(news.Key))
                .Select(news => news.Key)
                .ToList();

        private static int CountOf(IEnumerable<EngineEvent> events, string type) => events.Count(engineEvent => engineEvent.Type == type);

        private static double GuestCount(TowerState state) =>
            People.CountPeopleByKind(state.People).TryGetValue("weddingGuest", out var count) ? count : 0;

        [Fact(DisplayName = "starts on Saturday with 40 guests due between 08:00 and 10:30")]
        public void StartsOnSaturday()
        {
            var state = RunMidnight(CathedralTower(true), Saturday).State;
            Assert.NotNull(state.Wedding);
            Assert.Equal(Saturday, state.Wedding!.Day);
            Assert.Equal(0, state.Wedding.Inside);
            Assert.Equal("pending", state.Wedding.Outcome);
            var arrivals = state.Wedding.Arrivals;
            Assert.Equal((int)Guests, arrivals.Count);
            Assert.Equal(arrivals.OrderBy(step => step).ToList(), arrivals);
            Assert.True(arrivals.Min() >= At(Saturday, 8));
            Assert.True(arrivals.Max() < At(Saturday, 10, 30));
        }

        [Fact(DisplayName = "starts on Sunday as well")]
        public void StartsOnSunday() => Assert.NotNull(RunMidnight(CathedralTower(true), Sunday).State.Wedding);

        [Fact(DisplayName = "needs 15,000 people: 14,999 makes no attempt")]
        public void Needs15000()
        {
            populationTotal = 14_999;
            Assert.Null(RunMidnight(CathedralTower(true), Saturday).State.Wedding);
        }

        [Fact(DisplayName = "never starts on a weekday")]
        public void NeverOnWeekday() => Assert.Null(RunMidnight(CathedralTower(true), Friday).State.Wedding);

        [Fact(DisplayName = "needs the cathedral and a rating of exactly 5")]
        public void NeedsCathedralAndFiveStars()
        {
            var noCathedral = CathedralTower(true);
            noCathedral.Units.Remove(CathedralId(noCathedral));
            Assert.Null(RunMidnight(noCathedral, Saturday).State.Wedding);
            Assert.Null(RunMidnight(CathedralTower(true, 4), Saturday).State.Wedding);
            Assert.Null(RunMidnight(CathedralTower(true, 6), Saturday).State.Wedding);
        }

        [Fact(DisplayName = "appear at a street entrance, never the subway, and are not counted in population")]
        public void GuestsAppearAtStreet()
        {
            var start = RunMidnight(CathedralTower(true), Saturday).State;
            populationTotal = null;
            var before = Population.PopulationOf(start).Total;
            var firstArrival = start.Wedding?.Arrivals[0] ?? 0;
            var state = RunUntil(start, firstArrival).State;
            var guests = People.ListPeople(state.People).Where(person => person.Kind == "weddingGuest").ToList();
            Assert.NotEmpty(guests);
            foreach (var guest in guests)
            {
                Assert.Equal(CathedralId(state), guest.HomeUnit);
                Assert.Equal(1, guest.Level);
            }
            Assert.Equal(before, Population.PopulationOf(state).Total);
        }

        [Fact(DisplayName = "reaches Torre once all 40 are inside, then every guest leaves at 15:00")]
        public void ReachesTorre()
        {
            var saturday = RunMidnight(CathedralTower(true), Saturday).State;
            var morning = RunUntil(saturday, At(Saturday, 12, 30));
            Assert.Equal(6, morning.State.Stars);
            Assert.Equal(Guests, morning.State.Wedding!.Inside);
            Assert.Equal("completed", morning.State.Wedding.Outcome);
            Assert.Equal(1, CountOf(morning.Events, "weddingCompleted"));
            Assert.Equal(6, Assert.Single(morning.Events.OfType<StarsChangedEvent>()).Stars);
            Assert.Equal(new List<string> { "news.towerRank" }, NewsKeys(morning.Events));

            var afternoon = RunUntil(morning.State, At(Saturday, 15));
            Assert.Equal(0, GuestCount(afternoon.State));
            Assert.Null(afternoon.State.Wedding);
            Assert.Null(RunMidnight(afternoon.State, Sunday).State.Wedding);
        }

        /// <summary>Tower C with a basement on S1: a ramp, `spaces` parking spaces and the express down to it.</summary>
        private static TowerState ParkingTower(int spaces)
        {
            var plan = new TowerPlan
            {
                Lobby = (40, 339, null),
                Floors =
                {
                    new PlannedFloors { From = -1, To = -1, X0 = 40, X1 = 339 },
                    new PlannedFloors { From = 2, To = 100, X0 = 40, X1 = 339 },
                    new PlannedFloors { From = 101, To = 104, X0 = 140, X1 = 200 },
                },
                Units =
                {
                    new PlannedUnit { Type = "cathedral", Level = 101, X = CathedralX },
                    new PlannedUnit { Type = "parking-ramp", Level = -1, X = 40 },
                },
                Shafts =
                {
                    new PlannedShaft { Type = "express", X = 300, Bottom = -1, Top = 90 },
                    new PlannedShaft { Type = "standard", X = 150, Bottom = 90, Top = 101 },
                },
            };
            for (var index = 0; index < spaces; index++)
                plan.Units.Add(new PlannedUnit { Type = "parking-space", Level = -1, X = 56 + index * 4 });
            var state = TowerBuilder.BuildTower(plan).State;
            state.Stars = 5;
            return state;
        }

        [Fact(DisplayName = "mostly come by car, and leave the lot free after 15:00")]
        public void ComeByCar()
        {
            var state = RunMidnight(ParkingTower(30), Saturday).State;
            var mostParked = 0;
            while (state.Step < At(Saturday, 12))
            {
                state = RunUntil(state, state.Step + 60 * Calendar.StepsPerMinute).State;
                mostParked = Math.Max(mostParked, state.Parking.Spaces.Count);
            }
            Assert.True(mostParked > Guests / 4);
            Assert.Equal(6, state.Stars);
            Assert.Null(state.LastParkingFailureStep);

            var afternoon = RunUntil(state, At(Saturday, 15)).State;
            Assert.Equal(0, GuestCount(afternoon));
            Assert.Equal(0, afternoon.Parking.Spaces.Count);
        }

        [Fact(DisplayName = "fails at 12:30, keeps 5 stars, and a Sunday attempt still happens")]
        public void BrokenRoute()
        {
            var saturday = RunMidnight(CathedralTower(false), Saturday).State;
            var beforeDeadline = RunUntil(saturday, At(Saturday, 12, 29));
            Assert.Empty(NewsKeys(beforeDeadline.Events));
            var deadline = RunUntil(beforeDeadline.State, At(Saturday, 12, 30));
            Assert.Equal(new List<string> { "news.weddingFailed" }, NewsKeys(deadline.Events));
            Assert.Equal(5, deadline.State.Stars);
            Assert.Equal("failed", deadline.State.Wedding?.Outcome);
            Assert.Equal(Guests, GuestCount(deadline.State));

            var afternoon = RunUntil(deadline.State, At(Saturday, 15));
            Assert.Equal(0, GuestCount(afternoon.State));
            Assert.Empty(NewsKeys(afternoon.Events));
            Assert.Equal(Sunday, RunMidnight(afternoon.State, Sunday).State.Wedding?.Day);
        }

        [Fact(DisplayName = "makes no draw at 15:00, after the guests have left")]
        public void NoFireDrawAfterWedding()
        {
            // On this seed the 15:00 fire draw hits when the tower reaches it.
            const double fireSeed = 95;
            var tower = CathedralTower(true, units: new[] { new PlannedUnit { Type = "office", Level = 12, X = 120 } });
            var saturday = RunMidnight(tower, Saturday).State;
            var beforeRoll = RunUntil(saturday, At(Saturday, 15) - 1).State;
            beforeRoll.Rng = Rng.CreateRng(fireSeed);
            var unrecordedStart = beforeRoll.Clone();
            unrecordedStart.LastWeddingDay = null;

            var weddingDay = RunUntil(beforeRoll, At(Saturday, 15));
            Assert.Null(weddingDay.State.Wedding);
            Assert.Empty(weddingDay.State.ActiveEvents);
            Assert.DoesNotContain("news.fire", NewsKeys(weddingDay.Events));

            var unrecorded = RunUntil(unrecordedStart, At(Saturday, 15));
            Assert.Equal("fire", Assert.Single(unrecorded.State.ActiveEvents).Kind);
        }

        /// <summary>An attempt with 39 guests inside and the 40th arriving at `arrivalStep`.</summary>
        private static TowerState LastGuestArrivingAt(double arrivalStep)
        {
            var state = RunMidnight(CathedralTower(true), Saturday).State;
            var cathedral = state.Units[CathedralId(state)];
            Assert.NotNull(state.Wedding);
            state.Wedding!.Arrivals = new List<double>();
            state.Wedding.Inside = Guests - 1;
            People.AddPerson(state, new NewPerson
            {
                Kind = "weddingGuest",
                HomeUnit = Units.UnitNumber(cathedral.Id),
                Level = cathedral.Level,
                Column = cathedral.X,
            });
            var slot = state.People.Id.Count - 1;
            state.People.Trip[slot] = Wedding.GuestOnTheWay;
            state.People.DueStep[slot] = arrivalStep;
            return state;
        }

        [Fact(DisplayName = "gives Torre when the 40th guest enters at 12:29")]
        public void TorreAt1229()
        {
            var result = RunUntil(LastGuestArrivingAt(At(Saturday, 12, 29)), At(Saturday, 12, 30));
            Assert.Equal(6, result.State.Stars);
            Assert.Equal(new List<string> { "news.towerRank" }, NewsKeys(result.Events));
            Assert.Equal(1, CountOf(result.Events, "weddingCompleted"));
        }

        [Fact(DisplayName = "fails with 39 inside at 12:30, even if the 40th enters at that step")]
        public void FailsAt1230()
        {
            var result = RunUntil(LastGuestArrivingAt(At(Saturday, 12, 30)), At(Saturday, 12, 31));
            Assert.Equal(5, result.State.Stars);
            Assert.Equal(new List<string> { "news.weddingFailed" }, NewsKeys(result.Events));
            Assert.Equal(0, CountOf(result.Events, "weddingCompleted"));
        }

        [Fact(DisplayName = "fails the wedding at once and every guest leaves")]
        public void DemolishedCathedral()
        {
            var saturday = RunMidnight(CathedralTower(true), Saturday).State;
            var morning = RunUntil(saturday, At(Saturday, 10, 30)).State;
            Assert.Equal(Guests, GuestCount(morning));
            var demolish = new QueuedCommand
            {
                Id = "c1",
                Command = new DemolishCommand { Target = new DemolishUnit { Id = CathedralId(morning) } },
            };
            var result = Step.Run(morning, new[] { demolish }, 1);
            Assert.True(result.Results[0].Ok);
            Assert.Equal(new List<string> { "news.weddingFailed" }, NewsKeys(result.Events));
            Assert.Equal(0, GuestCount(result.State));
            Assert.Null(result.State.Wedding);
            Assert.Equal(5, result.State.Stars);
        }

        private static List<EventView> WeddingViews(TowerState state) =>
            View.BuildEventViews(state).Where(view => view.Kind == "wedding").ToList();

        private static string Json(object value) => JsonConvert.SerializeObject(value, Serialization.Settings);

        [Fact(DisplayName = "shows the cathedral from the start of the attempt and every guest once they are in")]
        public void ViewShowsCathedralAndGuests()
        {
            var start = RunMidnight(CathedralTower(true), Saturday).State;
            var first = Assert.Single(WeddingViews(start));
            Assert.Equal("wedding", first.Kind);
            Assert.Equal(CathedralId(start), first.Cathedral);
            Assert.Empty(first.Guests!);

            var arrived = RunUntil(start, At(Saturday, 10, 30)).State;
            var view = WeddingViews(arrived)[0];
            Assert.Equal("wedding", view.Kind);
            Assert.Equal(CathedralId(arrived), view.Cathedral);
            Assert.Equal((int)Guests, view.Guests!.Count);
            // EventViewSchema of the wedding view: kind, cathedral and guests, nothing else.
            var keys = JObject.Parse(Json(view)).Properties().Select(property => property.Name).OrderBy(name => name, StringComparer.Ordinal);
            Assert.Equal(new[] { "cathedral", "guests", "kind" }, keys.ToArray());
        }

        [Fact(DisplayName = "disappears when the wedding completes")]
        public void ViewGoneWhenCompleted()
        {
            var start = RunMidnight(CathedralTower(true), Saturday).State;
            var done = RunUntil(start, At(Saturday, 12, 30)).State;
            Assert.Equal("completed", done.Wedding?.Outcome);
            Assert.Empty(WeddingViews(done));
        }

        [Fact(DisplayName = "disappears when the wedding fails")]
        public void ViewGoneWhenFailed()
        {
            var start = RunMidnight(CathedralTower(false), Saturday).State;
            Assert.Single(WeddingViews(RunUntil(start.Clone(), At(Saturday, 12, 29)).State));
            Assert.Empty(WeddingViews(RunUntil(start, At(Saturday, 12, 30)).State));
        }

        [Fact(DisplayName = "is the same after saving and loading mid-wedding")]
        public void ViewSameAfterReload()
        {
            var start = RunMidnight(CathedralTower(true), Saturday).State;
            var midMorning = RunUntil(start, At(Saturday, 9, 30)).State;
            var reloaded = Serialization.DeserializeState(Serialization.SerializeState(midMorning));
            Assert.Equal(Json(WeddingViews(midMorning)), Json(WeddingViews(reloaded)));
            Assert.Single(WeddingViews(reloaded));
        }
    }
}
