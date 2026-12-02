using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests.Scenarios
{
    internal static class SliceChecks
    {
        public static List<Unit> Offices(TowerState state) => state.Units.Values.Where(unit => unit.Type == "office").ToList();

        public static List<(Unit Unit, Lease Lease)> Leases(TowerState state) =>
            Offices(state).Where(unit => unit.Lease != null).Select(unit => (unit, unit.Lease!)).ToList();

        public static double DayOf(double stepNumber) => Math.Floor(stepNumber / Clock.StepsPerDay);

        public static double MinuteOfDay(double stepNumber) => (stepNumber % Clock.StepsPerDay) / Calendar.StepsPerMinute;

        public static bool IsWeekday(double day) => !Calendar.IsWeekendDay(Calendar.WeekdayOfDay(day));

        public static double NextWeekday(double day)
        {
            var next = day + 1;
            while (!IsWeekday(next)) next += 1;
            return next;
        }

        public static double RentThisWeek(TowerState state) => state.Ledger.CurrentWeek["rent"].Income;

        public static string Json(object value) => JsonConvert.SerializeObject(value, Serialization.Settings);
    }

    public sealed class VerticalSlicePartAFixture
    {
        internal SliceRun Run { get; } = VerticalSlice.RunVerticalSlice(VerticalSlicePartATests.PartADays);
    }

    /// <summary>Port of scenarios/vertical-slice.test.ts.</summary>
    [Trait("Category", "Slow")]
    public class VerticalSlicePartATests : IClassFixture<VerticalSlicePartAFixture>
    {
        internal const int PartADays = 7;
        private const double WeekSteps = 60_480;
        private const double MondayFivePm = 6_120;
        private const double OfficeRent = 10_000;

        private readonly SliceRun _run;

        public VerticalSlicePartATests(VerticalSlicePartAFixture fixture)
        {
            _run = fixture.Run;
        }

        [Fact(DisplayName = "starts from the stars 8.6 tower with stairs and no tenants")]
        public void StartsFromTower()
        {
            var tower = VerticalSlice.VerticalSliceTower();
            Assert.Equal(0, tower.Step);
            Assert.Equal(2_000_000, tower.Money);
            Assert.Equal("lobby", tower.Grid.Levels["1"].Structure[0].Kind);
            Assert.Equal(
                new[] { ("standard", 1.0, 10.0) },
                tower.Shafts.Values.Select(shaft => (shaft.Type, shaft.Bottom, shaft.Top)));
            Assert.Equal(new double[] { 1, 2, 3, 4, 5, 6, 7, 8, 9 }, tower.Transports.Values.Select(flight => flight.Level).OrderBy(level => level));
            Assert.All(tower.Transports.Values, flight => Assert.Equal("stairs", flight.Type));
            for (double level = 2; level <= 10; level++)
            {
                Assert.Equal(10, SliceChecks.Offices(tower).Count(unit => unit.Level == level));
            }
            Assert.Equal(90, SliceChecks.Offices(tower).Count);
            Assert.All(SliceChecks.Offices(tower), unit => Assert.Equal(OfficeRent, unit.Price));
            Assert.Empty(SliceChecks.Leases(tower));
            Assert.Empty(tower.People.Id);
        }

        [Fact(DisplayName = "leases at least 50 offices through prospects by Monday 17:00")]
        public void LeasesFifty()
        {
            var signed = SliceChecks.Leases(_run.State);
            var byFivePm = signed.Where(entry => entry.Lease.AnchorStep <= MondayFivePm).ToList();
            Assert.True(byFivePm.Count >= 50);
            foreach (var (_, lease) in signed)
            {
                Assert.True(SliceChecks.IsWeekday(SliceChecks.DayOf(lease.AnchorStep)));
                // Rent is counted from 07:00, the start of the window new contracts start in.
                Assert.Equal(7 * 60, SliceChecks.MinuteOfDay(lease.AnchorStep));
            }
        }

        [Fact(DisplayName = "charges rent at move-in and puts the next payment one week later")]
        public void ChargesRent()
        {
            var signed = SliceChecks.Leases(_run.State);
            foreach (var (_, lease) in signed) Assert.Equal(lease.AnchorStep + WeekSteps, lease.NextDueStep);
            var weekRent = _run.Days.Sum(day => day.RentIncome);
            // 90 offices reach the 50 office milestone before the first lease, so rents carry its bonus.
            Assert.Equal(Milestones.WithMilestoneBonus(_run.State, "office", OfficeRent) * signed.Count, weekRent);
            Assert.Equal(0, _run.Days[_run.Days.Count - 1].RentIncome);
        }

        [Fact(DisplayName = "pays the second rent exactly 60,480 steps after move-in")]
        public void PaysSecondRent()
        {
            var anchors = SliceChecks.Leases(_run.State).Select(entry => entry.Lease.AnchorStep).ToList();
            var firstAnchor = anchors.Min();
            var dueTogether = anchors.Count(anchor => anchor == firstAnchor);
            var dueStep = firstAnchor + WeekSteps;
            // The C# step plays the state it is given; TS returns new states and keeps each one.
            var justBefore = Step.Run(_run.State.Clone(), Array.Empty<QueuedCommand>(), (int)(dueStep - 1 - _run.State.Step)).State;
            var justBeforeCopy = justBefore.Clone();
            var atDue = Step.Run(justBefore, Array.Empty<QueuedCommand>(), 1).State;
            Assert.Equal(dueStep, atDue.Step);
            // A tenant whose office grades poor at the lease end leaves instead of paying.
            var renewed = justBeforeCopy.Units.Values.Count(unit =>
                unit.Type == "office"
                && unit.Lease?.AnchorStep == firstAnchor
                && atDue.Units.TryGetValue(unit.Id, out var after) && after.Lease != null);
            Assert.True(renewed > dueTogether / 2.0);
            Assert.Equal(
                Milestones.WithMilestoneBonus(atDue, "office", OfficeRent) * renewed,
                SliceChecks.RentThisWeek(atDue) - SliceChecks.RentThisWeek(justBeforeCopy));
        }

        [Fact(DisplayName = "brings workers from the weekday after move-in, 07:30 to 09:30, home 17:00 to 19:00")]
        public void BringsWorkers()
        {
            // Looked up by unit id; the counts compared below do not depend on order.
            var moveInDay = SliceChecks.Leases(_run.State).ToDictionary(entry => entry.Unit.Id, entry => SliceChecks.DayOf(entry.Lease.AnchorStep));
            var firstDay = new Dictionary<string, double>();
            foreach (var departure in _run.WorkerDepartures)
            {
                var day = SliceChecks.DayOf(departure.Step);
                var minute = SliceChecks.MinuteOfDay(departure.Step);
                var unitId = "u" + JsNumber.ToJsString(departure.HomeUnit);
                Assert.True(SliceChecks.IsWeekday(day));
                if (departure.FromLobby)
                {
                    Assert.True(minute >= 7 * 60 + 30);
                    Assert.True(minute < 9 * 60 + 30);
                }
                else
                {
                    Assert.True(minute >= 17 * 60);
                    Assert.True(minute < 19 * 60);
                }
                firstDay[unitId] = Math.Min(firstDay.TryGetValue(unitId, out var known) ? known : double.PositiveInfinity, day);
            }
            // A lease signed on the last weekday of the run sends its workers on the Monday after it.
            var comingInRun = moveInDay.Values.Count(day => SliceChecks.NextWeekday(day) < PartADays);
            Assert.Equal(comingInRun, firstDay.Count);
            foreach (var entry in firstDay.OrderBy(entry => entry.Key, StringComparer.Ordinal))
            {
                Assert.Equal(SliceChecks.NextWeekday(moveInDay[entry.Key]), entry.Value);
            }
        }

        [Fact(DisplayName = "records stair and elevator trips on every commuting weekday and none at the weekend")]
        public void RecordsTrips()
        {
            var monday = _run.Days[0];
            var rest = _run.Days.Skip(1).ToList();
            var commutingDays = rest.Take(4);
            var weekend = rest.Skip(4);
            Assert.True(monday.ElevatorTrips > 0);
            foreach (var day in commutingDays)
            {
                Assert.True(day.StairTrips > 0);
                Assert.True(day.ElevatorTrips > 0);
            }
            foreach (var day in weekend) Assert.Equal(0, day.StairTrips + day.ElevatorTrips);
        }

        [Fact(DisplayName = "has nobody on the move at 03:00 and nobody stuck over 360 steps")]
        public void NobodyMovingAtThree()
        {
            Assert.Equal(new double[] { 0, 0, 0, 0, 0, 0, 0 }, _run.MovingAtThreeAm);
            Assert.True(_run.LongestStuckSteps <= 360);
        }

        [Fact(DisplayName = "gives the same summaries and state hash at step 60,480 for the same seed")]
        public void SameForSameSeed()
        {
            var again = VerticalSlice.RunVerticalSlice(PartADays);
            Assert.Equal(WeekSteps, again.State.Step);
            Assert.Equal(_run.Days, again.Days);
            Assert.Equal(_run.Hash, again.Hash);
        }

        [Fact(DisplayName = "prints one summary line per day")]
        public void PrintsSummary()
        {
            var lines = VerticalSlice.FormatSliceDays(_run.Days).Split('\n');
            Assert.Equal("Day  Leased  Population  Stair trips  Elevator trips  Rent income  Stars", lines[0]);
            Assert.Equal(8, lines.Length);
            var monday = _run.Days[0];
            Assert.Contains("$" + VerticalSlice.EnUs(monday.RentIncome), lines[1]);
            Assert.StartsWith("Mon", lines[1]);
        }
    }

    public sealed class VerticalSlicePartBFixture
    {
        internal SliceRun Run { get; } = VerticalSlice.RunVerticalSlice();
    }

    /// <summary>Port of scenarios/vertical-slice-part-b.test.ts.</summary>
    [Trait("Category", "Slow")]
    public class VerticalSlicePartBTests : IClassFixture<VerticalSlicePartBFixture>
    {
        private static readonly double LastStep = 14 * Clock.StepsPerDay;
        private const double FridayCheck = 40_680;
        private const double ThreatStep = 115_560;
        private const double DeadlineStep = 115_920;
        private const double ExplodeStep = 117_000;
        private const double Ransom = 200_000;
        private const double OfficeRent = 10_000;
        private static readonly double MondayFivePm = 17 * Calendar.StepsPerHour;

        private readonly SliceRun _run;

        public VerticalSlicePartBTests(VerticalSlicePartBFixture fixture)
        {
            _run = fixture.Run;
        }

        /// <summary>The forced event as the scenario expects it, one entry per engine event.</summary>
        private static List<string> EventStory(IEnumerable<EngineEvent> events) =>
            events.Where(engineEvent => engineEvent.Step >= ThreatStep).Select(engineEvent =>
            {
                var step = JsNumber.ToJsString(engineEvent.Step);
                switch (engineEvent)
                {
                    case DecisionOpenedEvent opened:
                        return step + " decisionOpened " + opened.Kind + " " + JsNumber.ToJsString(opened.DeadlineStep) + " " + string.Join("/", opened.Options);
                    case DecisionClosedEvent closed:
                        return step + " decisionClosed " + closed.Choice;
                    case DisasterEvent disaster:
                        return step + " disaster " + disaster.Kind;
                    case NewsEvent news:
                        return step + " " + news.Key;
                    default:
                        return step + " " + engineEvent.Type;
                }
            }).ToList();

        /// <summary>The slice tower at Monday 17:00 with the first `count` offices leased, before the check runs.</summary>
        private static StepContext TowerWithLeases(int count)
        {
            var state = VerticalSlice.VerticalSliceTower();
            state.Step = MondayFivePm;
            var context = new StepContext(state);
            var offices = state.Units.Values.Where(unit => unit.Type == "office").Select(unit => unit.Id).ToList();
            foreach (var office in offices.Take(count)) TowerMagnate.Engine.Leases.MoveInTenant(context, office);
            context.Events.Clear();
            return context;
        }

        [Fact(DisplayName = "runs 14 days, steps 0 to 120,959")]
        public void Runs14Days()
        {
            Assert.Equal(LastStep, _run.State.Step);
            Assert.Equal(14, _run.Days.Count);
        }

        [Fact(DisplayName = "reaches 2 stars as soon as the population allows, no later than the Friday check")]
        public void ReachesTwoStars()
        {
            var changes = _run.Events.OfType<StarsChangedEvent>().ToList();
            Assert.Single(changes);
            var change = changes[0];
            Assert.Equal(2, change.Stars);
            Assert.True(change.Step <= FridayCheck);
            var news = _run.Events.Where(engineEvent => engineEvent is NewsEvent && engineEvent.Step == change.Step).ToList();
            var expected = Newtonsoft.Json.Linq.JToken.Parse(
                "[{\"type\":\"news\",\"step\":" + JsNumber.ToJsString(change.Step) + ",\"key\":\"news.starsUp\",\"unitId\":null,\"params\":{\"n\":2}}]");
            Assert.Equal(CanonicalJson.Write(expected), CanonicalJson.Write(Newtonsoft.Json.Linq.JToken.Parse(SliceChecks.Json(news))));
        }

        [Fact(DisplayName = "keeps 2 stars to the end of day 14")]
        public void KeepsTwoStars()
        {
            var promotionDay = SliceChecks.DayOf(_run.Events.OfType<StarsChangedEvent>().FirstOrDefault()?.Step ?? 0);
            Assert.All(_run.Days.Skip((int)promotionDay), day => Assert.Equal(2, day.Stars));
            Assert.Equal(2, _run.State.Stars);
        }

        [Fact(DisplayName = "needs population 300: 49 offices stay at 1 star, 50 reach 2")]
        public void NeedsPopulation300()
        {
            var fortyNine = TowerWithLeases(49);
            Assert.Equal(294, Population.PopulationOf(fortyNine.State).Total);
            Stars.RunStarCheck(fortyNine);
            Assert.Equal(1, fortyNine.State.Stars);
            Assert.Empty(fortyNine.Events);

            var fifty = TowerWithLeases(50);
            Assert.Equal(300, Population.PopulationOf(fifty.State).Total);
            Stars.RunStarCheck(fifty);
            Assert.Equal(2, fifty.State.Stars);
            Assert.Equal(new double[] { 2 }, fifty.Events.OfType<StarsChangedEvent>().Select(engineEvent => engineEvent.Stars));
        }

        [Fact(DisplayName = "opens no bomb threat before the forced one on day 13")]
        public void NoEarlierThreat()
        {
            Assert.Equal(new[] { ThreatStep }, _run.Events.OfType<DecisionOpenedEvent>().Select(engineEvent => engineEvent.Step));
        }

        [Fact(DisplayName = "plays the forced bomb threat in the order of EV-41")]
        public void PlaysForcedThreat()
        {
            Assert.Equal(
                new[]
                {
                    ThreatStep + " decisionOpened bomb " + DeadlineStep + " pay/refuse",
                    ThreatStep + " news.bombThreat",
                    DeadlineStep + " decisionClosed refuse",
                    DeadlineStep + " news.decisionDefault",
                    DeadlineStep + " news.bombSearch",
                    ExplodeStep + " disaster bomb",
                    ExplodeStep + " news.bombExploded",
                },
                EventStory(_run.Events));
        }

        [Fact(DisplayName = "asks a $200,000 ransom and explodes on the bomb level")]
        public void RansomAndLevel()
        {
            Assert.Single(_run.BombThreats);
            var threat = _run.BombThreats[0];
            Assert.Equal(Ransom, threat.Ransom);
            var exploded = _run.Events.OfType<NewsEvent>().First(news => news.Key == "news.bombExploded");
            Assert.Equal(threat.Bomb.Level, exploded.Params.Level);
            Assert.Empty(_run.State.ActiveEvents);
            var ruinedOffices = 90 - _run.Days[13].LeasedOffices;
            Assert.True(ruinedOffices > 0);
        }

        [Fact(DisplayName = "charges the day 7 rent like the day 0 rent, plus any office signed that day")]
        public void ChargesDaySevenRent()
        {
            var signedOnMonday = _run.Days[0].RentIncome;
            Assert.True(signedOnMonday > 0);
            // Rent counts from 07:00 of the start day, so each week-0 lease pays again on day 7.
            var extra = _run.Days[7].RentIncome - signedOnMonday;
            // The offices reach a milestone before the first lease, so every rent carries its bonus.
            var paidRent = Milestones.WithMilestoneBonus(_run.State, "office", OfficeRent);
            // A tenant whose office grades poor at the lease end leaves, so day 7 may bring in less.
            Assert.Equal(0, Math.Abs(extra) % paidRent);
            double WeekRent(int from) => _run.Days.Skip(from).Take(7).Sum(day => day.RentIncome);
            Assert.True(WeekRent(7) > 0);
            Assert.True(WeekRent(0) <= paidRent * 90);
        }

        [Fact(DisplayName = "gives the same summaries, events and state hash for the same seed")]
        public void SameForSameSeed()
        {
            var again = VerticalSlice.RunVerticalSlice();
            Assert.Equal(_run.Days, again.Days);
            Assert.Equal(SliceChecks.Json(_run.Events), SliceChecks.Json(again.Events));
            Assert.Equal(_run.Hash, again.Hash);
        }

        [Fact(DisplayName = "prints the days with stars and the events with their steps")]
        public void PrintsDaysAndEvents()
        {
            var days = VerticalSlice.FormatSliceDays(_run.Days).Split('\n');
            Assert.Equal(15, days.Length);
            Assert.EndsWith("2", days[14].Trim());
            var events = VerticalSlice.FormatSliceEvents(_run.Events).Split('\n');
            Assert.Equal(_run.Events.Count, events.Length);
            Assert.Matches(@"^117000 {2}news\.bombExploded on level \d+$", events[events.Length - 1].Trim());
        }
    }
}
