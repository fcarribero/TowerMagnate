using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Engine;
using TowerMagnate.Engine.Shared;
using EngineClock = TowerMagnate.Engine.Clock;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class UiStateTests
    {
        static string StatePath(string name) => Path.Combine(FixturePaths.Root, "states", "state-" + name + ".json");

        static TowerState LoadState(string name) => EngineApi.DeserializeState(File.ReadAllText(StatePath(name)));

        /// <summary>A refresher's first fill of a new UiState from the state.</summary>
        static UiState Fill(TowerState state, bool infiniteMoney = false)
        {
            var ui = new UiState();
            new UiStateRefresher().Refresh(state, 0, true, infiniteMoney, ui);
            return ui;
        }

        static SimHost NewHost(FakeTicks ticks, TestLog log, bool measure = false) =>
            new SimHost(new SimHostOptions { Ticks = ticks, Log = log, InitialSpeed = 0, MeasureAllocations = measure });

        static string? Text(JToken? token) => token == null || token.Type == JTokenType.Null ? null : (string?)token;

        /// <summary>A tower with its first disaster's decision open again under the event id e412.</summary>
        static TowerState WithOpenDecision(string name, string kind)
        {
            var state = LoadState(name);
            var active = state.ActiveEvents.Single(item => item.Kind == kind);
            active.Id = "e412";
            active.Decision.Choice = null;
            return state;
        }

        static int[] MinuteVersions(UiState ui) =>
            new[] { ui.Status.Version, ui.Finance.Version, ui.Followed.Version, ui.Goals.Version, ui.Requesters.Version };

        [Test]
        public void MinuteRefreshSpreadsOneBlockPerPublish()
        {
            var state = LoadState("every-unit");
            var refresher = new UiStateRefresher();
            var back = new UiState();
            refresher.Refresh(state, 0, true, false, back);
            Assert.IsFalse(refresher.BlocksPending, "a command or event refreshes every block at once");

            // SlowPartIntervalMs later, so the goals block is due too.
            var later = UiStateRefresher.SlowPartIntervalMs;
            state.Step += Calendar.StepsPerMinute;
            var refreshed = new int[5];
            for (var publish = 0; publish < 5; publish++)
            {
                var before = MinuteVersions(back);
                refresher.Refresh(state, later + publish, false, false, back);
                var after = MinuteVersions(back);
                var moved = 0;
                for (var block = 0; block < 5; block++)
                {
                    if (after[block] == before[block]) continue;
                    moved++;
                    refreshed[block]++;
                }
                Assert.AreEqual(1, moved, "publish " + publish + " refreshes one block");
                Assert.AreEqual(publish < 4, refresher.BlocksPending, "publish " + publish);
            }
            CollectionAssert.AreEqual(new[] { 1, 1, 1, 1, 1 }, refreshed, "each block once");

            var steady = MinuteVersions(back);
            refresher.Refresh(state, later + 10, false, false, back);
            CollectionAssert.AreEqual(steady, MinuteVersions(back), "nothing left to refresh in the same minute");
            Assert.Less(refresher.LastMinuteRefreshMs, 100, "the whole minute refresh, summed over its publishes");

            refresher.Refresh(state, later + 20, true, false, back);
            var all = MinuteVersions(back);
            for (var block = 0; block < 5; block++) Assert.Greater(all[block], steady[block], "a command refreshes block " + block + " at once");
        }

        [Test]
        public void GoalsWaitTheSlowIntervalBetweenMinuteRefreshes()
        {
            var state = LoadState("every-unit");
            var refresher = new UiStateRefresher();
            var back = new UiState();
            refresher.Refresh(state, 0, true, false, back);
            var goals = back.Goals.Version;

            // A new minute before SlowPartIntervalMs passed: four blocks, not the goals.
            var early = UiStateRefresher.SlowPartIntervalMs / 2;
            state.Step += Calendar.StepsPerMinute;
            for (var publish = 0; publish < 4; publish++) refresher.Refresh(state, early, false, false, back);
            Assert.IsFalse(refresher.BlocksPending, "four blocks were due");
            Assert.AreEqual(goals, back.Goals.Version, "the goals wait");

            // The next minute SlowPartIntervalMs after the last goals refresh brings them.
            state.Step += Calendar.StepsPerMinute;
            for (var publish = 0; publish < 5; publish++) refresher.Refresh(state, UiStateRefresher.SlowPartIntervalMs, false, false, back);
            Assert.IsFalse(refresher.BlocksPending);
            Assert.Greater(back.Goals.Version, goals, "the goals after a second");
        }

        [Test]
        public void GoalsStillWaitingWhenTheNextMinuteStartsAreNotDropped()
        {
            var state = LoadState("every-unit");
            var refresher = new UiStateRefresher();
            var back = new UiState();
            refresher.Refresh(state, 0, true, false, back);
            var goals = back.Goals.Version;

            // A new minute with the goals due: one publish refreshes the first block, the goals still wait their turn.
            var due = UiStateRefresher.SlowPartIntervalMs;
            state.Step += Calendar.StepsPerMinute;
            refresher.Refresh(state, due, false, false, back);
            Assert.AreEqual(goals, back.Goals.Version, "the goals wait their turn");

            // At speed 5 the next minute can start before the round ends; the goals stay due.
            state.Step += Calendar.StepsPerMinute;
            for (var publish = 0; publish < 5; publish++) refresher.Refresh(state, due + 10 + publish, false, false, back);
            Assert.IsFalse(refresher.BlocksPending);
            Assert.Greater(back.Goals.Version, goals, "the goals refreshed despite the new minute");
        }

        [Test]
        public void DecisionOptionsFollowTheTowerNotAReusedEventId()
        {
            // The host keeps one refresher across towers; two towers can both have an event e412.
            var refresher = new UiStateRefresher();
            var first = new UiState();
            refresher.Refresh(WithOpenDecision("bomb-search", "bomb"), 0, true, false, first);
            CollectionAssert.AreEqual(new[] { "pay", "refuse" }, first.Status.Decisions.Single().Options);

            var second = new UiState();
            refresher.Refresh(WithOpenDecision("event-showcase", "fire"), 0, true, false, second);
            var decision = second.Status.Decisions.Single();
            Assert.AreEqual("fire", decision.Kind);
            CollectionAssert.AreEqual(new[] { "helicopter", "burn" }, decision.Options);
        }

        [TestCase("every-unit")]
        [TestCase("vertical-slice")]
        public void GoalsBlockMatchesProgressFixture(string name)
        {
            var fixture = JObject.Parse(File.ReadAllText(Path.Combine(FixturePaths.Client, "progress-" + name + ".json")));
            var goals = Fill(LoadState(name)).Goals;

            var milestones = (JArray)fixture["milestones"]!;
            Assert.AreEqual(milestones.Count, goals.Milestones.Count, "milestones");
            for (var index = 0; index < milestones.Count; index++)
            {
                Assert.AreEqual((string)milestones[index]["group"]!, goals.Milestones[index].Group, "milestone group " + index);
                Assert.AreEqual((int)milestones[index]["count"]!, goals.Milestones[index].Count, "milestone count " + index);
                Assert.AreEqual((int)milestones[index]["tier"]!, goals.Milestones[index].Tier, "milestone tier " + index);
            }

            var reputation = (JArray)fixture["reputation"]!;
            Assert.AreEqual(reputation.Count, goals.Reputation.Count, "reputation");
            for (var index = 0; index < reputation.Count; index++)
            {
                Assert.AreEqual((string)reputation[index]["segment"]!, goals.Reputation[index].Segment, "segment " + index);
                Assert.AreEqual((int)reputation[index]["value"]!, goals.Reputation[index].Value, "reputation " + index);
            }

            var contracts = (JArray)fixture["contracts"]!;
            Assert.AreEqual(contracts.Count, goals.Contracts.Count, "contracts");
            for (var index = 0; index < contracts.Count; index++)
            {
                var expected = contracts[index];
                var contract = goals.Contracts[index];
                Assert.AreEqual((int)expected["id"]!, contract.Id, "contract id " + index);
                Assert.AreEqual((string)expected["kind"]!, contract.Kind, "contract kind " + index);
                Assert.AreEqual(Text(expected["unitType"]), contract.UnitType, "contract unit type " + index);
                Assert.AreEqual((int)expected["target"]!, contract.Target, "contract target " + index);
                Assert.AreEqual((int)expected["current"]!, contract.Current, "contract current " + index);
                Assert.AreEqual((double)expected["reward"]!, contract.Reward, "contract reward " + index);
                Assert.AreEqual(Text(expected["segment"]), contract.Segment, "contract segment " + index);
                Assert.AreEqual((double)expected["deadlineStep"]!, contract.DeadlineStep, "contract deadline " + index);
            }
            Assert.AreEqual((int)fixture["contractsDone"]!, goals.ContractsDone, "contracts done");

            var awards = fixture["lastAwards"];
            Assert.AreEqual(awards != null, goals.HasLastAwards, "last awards");
            if (awards != null)
            {
                Assert.AreEqual((int)awards["year"]!, goals.LastAwardsYear);
                Assert.AreEqual((int)awards["month"]!, goals.LastAwardsMonth);
                CollectionAssert.AreEqual(awards["won"]!.Select(won => (string)won!).ToArray(), goals.LastAwardsWon);
            }
            else
            {
                CollectionAssert.IsEmpty(goals.LastAwardsWon);
            }
            Assert.AreEqual((int)fixture["awardsWon"]!, goals.AwardsWon, "awards won");
            Assert.AreEqual((double)fixture["loan"]!["owed"]!, goals.LoanOwed, "loan owed");
            Assert.AreEqual((double)fixture["loan"]!["limit"]!, goals.LoanLimit, "loan limit");

            var requests = (JArray)fixture["requests"]!;
            Assert.AreEqual(requests.Count, goals.Requests.Count, "requests");
            for (var index = 0; index < requests.Count; index++)
            {
                Assert.AreEqual((int)requests[index]["id"]!, goals.Requests[index].Id, "request id " + index);
                Assert.AreEqual((string)requests[index]["wants"]!, goals.Requests[index].Wants, "request wants " + index);
                Assert.AreEqual(Text(requests[index]["asker"]), goals.Requests[index].Asker, "request asker " + index);
                Assert.AreEqual((double)requests[index]["deadlineStep"]!, goals.Requests[index].DeadlineStep, "request deadline " + index);
            }
            Assert.AreEqual((int)fixture["requestsDone"]!, goals.RequestsDone, "requests done");

            var story = fixture["story"];
            Assert.AreEqual(story != null, goals.HasStory, "story");
            if (story != null)
            {
                Assert.AreEqual((string)story["kind"]!, goals.StoryKind);
                Assert.AreEqual((double)story["endStep"]!, goals.StoryEndStep);
                Assert.AreEqual((bool)story["pleased"]!, goals.StoryPleased);
            }
            Assert.AreEqual((int)fixture["storiesDone"]!, goals.StoriesDone, "stories done");

            // The requesters are the askers of the requests, in order.
            var askers = requests.Select(request => Text(request["asker"])).Where(asker => asker != null).ToArray();
            CollectionAssert.AreEqual(askers, Fill(LoadState(name)).Requesters.PersonIds);
        }

        [Test]
        public void StatusBlockHasDateStarsWeatherAndLoan()
        {
            var state = LoadState("every-unit");
            var status = Fill(state, true).Status;
            var step = state.Step;
            var date = Calendar.DateOfStep(step);
            var weather = Weather.WeatherAt(step);

            Assert.AreEqual((int)Math.Floor(step / Calendar.StepsPerMinute), status.MinuteIndex, "minute");
            Assert.AreEqual((int)date.DayNumber, status.DayIndex, "day");
            Assert.AreEqual((int)date.Weekday, status.Weekday, "weekday");
            Assert.AreEqual((int)date.Day, status.DayOfMonth, "day of month");
            Assert.AreEqual((int)date.Month, status.Month, "month");
            Assert.AreEqual((int)date.Year, status.Year, "year");
            Assert.AreEqual((int)state.Stars, status.Stars, "stars");
            Assert.AreEqual(state.Stars == 6, status.TowerRank, "tower rank");
            Assert.AreEqual(0, status.NextStarTotal, "no checklist at Torre");
            Assert.AreEqual(0, status.NextStarDone);
            CollectionAssert.IsEmpty(status.MissingRequirements);
            var condition = weather.Condition == "rain" ? 2 : weather.Condition == "cloudy" ? 1 : 0;
            Assert.AreEqual(condition, status.Weather, "weather");
            Assert.AreEqual(weather.IsNight, status.Night, "night");
            Assert.AreEqual((int)Math.Floor(weather.Temperature + 0.5), status.Temperature, "temperature");
            Assert.AreEqual((int)(state.Grid.MainLobbyHeight ?? 0), status.MainLobbyHeight, "main lobby height");
            Assert.AreEqual(state.ActiveEvents.Count(active => active.Decision.Choice == null), status.Decisions.Count, "decisions");
            Assert.AreEqual(Loans.LoanOwed(state), status.LoanOwed, "loan owed");
            Assert.AreEqual(Loans.LoanLimit(state), status.LoanLimit, "loan limit");
            Assert.Greater(status.LoanOwed, 0, "every-unit owes the bank");
            Assert.IsTrue(status.InfiniteMoney, "the flag passed in");

            // Below Torre the checklist is the population line, then the requirements.
            var slice = LoadState("vertical-slice");
            var sliceStatus = Fill(slice).Status;
            var requirements = Stars.NextStarRequirements(slice);
            var population = Population.PopulationOf(slice).Total;
            var populationMet = population >= Balance.StarPopulationThresholds[JsNumber.ToJsString(slice.Stars)];
            Assert.AreEqual(1 + requirements.Count, sliceStatus.NextStarTotal, "checklist lines");
            Assert.AreEqual((populationMet ? 1 : 0) + requirements.Count(item => item.Met), sliceStatus.NextStarDone, "lines met");
            var missing = (populationMet ? new string[0] : new[] { "population" })
                .Concat(requirements.Where(item => !item.Met).Select(item => item.Requirement)).ToArray();
            CollectionAssert.AreEqual(missing, sliceStatus.MissingRequirements);
            Assert.AreEqual(sliceStatus.NextStarTotal - sliceStatus.NextStarDone, sliceStatus.MissingRequirements.Count);
        }

        [Test]
        public void FinanceBlockHasEveryLedgerCategory()
        {
            var state = LoadState("every-unit");
            var stepsPerWeek = EngineClock.StepsPerDay * Calendar.DaysPerWeek;
            // every-unit is saved in its first week, which has no week before it (the web's null lastWeek).
            var first = Fill(state).Finance;
            Assert.IsFalse(first.HasLast, "the first week");
            Assert.AreEqual(0, first.This.MondayDayIndex);
            CollectionAssert.AreEquivalent(LedgerCategories.All, first.Last.Income.Keys);
            Assert.AreEqual(0, first.Last.IncomeTotal);
            Assert.AreEqual(0, first.Last.ExpenseTotal);

            // A week later the same ledger reads as this week and last week.
            state.Step += stepsPerWeek;
            var finance = Fill(state).Finance;
            var weekStart = state.Step - state.Step % stepsPerWeek;
            Assert.IsTrue(finance.HasLast, "past the first week");
            Assert.AreEqual((int)(weekStart / EngineClock.StepsPerDay), finance.This.MondayDayIndex, "this Monday");
            Assert.AreEqual((int)(weekStart / EngineClock.StepsPerDay) - 7, finance.Last.MondayDayIndex, "last Monday");
            Assert.AreEqual(0, finance.This.MondayDayIndex % 7, "a Monday");

            foreach (var (week, totals) in new[] { (finance.This, state.Ledger.CurrentWeek), (finance.Last, state.Ledger.PreviousWeek) })
            {
                CollectionAssert.AreEquivalent(LedgerCategories.All, week.Income.Keys);
                CollectionAssert.AreEquivalent(LedgerCategories.All, week.Expense.Keys);
                double income = 0, expense = 0;
                foreach (var category in LedgerCategories.All)
                {
                    var found = totals.TryGetValue(category, out var entry);
                    Assert.AreEqual(found ? entry.Income : 0, week.Income[category], category + " income");
                    Assert.AreEqual(found ? entry.Expense : 0, week.Expense[category], category + " expense");
                    income += found ? entry.Income : 0;
                    expense += found ? entry.Expense : 0;
                }
                Assert.AreEqual(income, week.IncomeTotal, "income total");
                Assert.AreEqual(expense, week.ExpenseTotal, "expense total");
            }
            Assert.AreNotEqual(0, finance.This.IncomeTotal + finance.Last.IncomeTotal, "every-unit earned something");

            var followed = Fill(state).Followed.People;
            Assert.AreEqual(state.People.Followed.Count, followed.Count, "followed people");
            Assert.AreEqual(TowerMagnate.Engine.People.PersonEntityId(state.People.Followed[0]), followed[0].Id);
        }

        [Test]
        public void SteadyPublishCopiesNothing()
        {
            var ticks = new FakeTicks();
            var log = new TestLog();
            using var host = NewHost(ticks, log, measure: true);
            using var reader = new HostReader(host);
            host.Start(TowerSource.FromJson(File.ReadAllText(StatePath("every-unit"))));
            var loaded = reader.WaitFor(frame => frame.Phase == HostPhase.Running);
            // every-unit is saved one step into a game minute: the next steps stay in it.
            Assert.AreEqual(1, loaded.Step % Calendar.StepsPerMinute, "the fixture's step");
            host.Dev(DevRequest.RunSteps(1));
            var first = reader.WaitFor(frame => frame.Step == loaded.Step + 1);
            host.Dev(DevRequest.RunSteps(1));
            var second = reader.WaitFor(frame => frame.Step == loaded.Step + 2);
            Assert.AreEqual(first.MinuteIndex, second.MinuteIndex, "the same game minute");
            Assert.Greater(first.StatusVersion, 0, "the blocks were filled");
            Assert.AreEqual(first.StatusVersion, second.StatusVersion, "status");
            Assert.AreEqual(first.ForecastVersion, second.ForecastVersion, "forecast");
            Assert.AreEqual(first.FinanceVersion, second.FinanceVersion, "finance");
            Assert.AreEqual(first.FollowedVersion, second.FollowedVersion, "followed");
            Assert.AreEqual(first.GoalsVersion, second.GoalsVersion, "goals");
            Assert.AreEqual(first.RequestersVersion, second.RequestersVersion, "requesters");
            Assert.AreEqual(first.PublishAllocBytes, second.PublishAllocBytes, "publish allocations");
            CollectionAssert.IsEmpty(log.Errors);
        }

        [Test]
        public void AcceptedCommandRefreshesStatusAtOnce()
        {
            var log = new TestLog();
            using var host = NewHost(new FakeTicks(), log);
            using var reader = new HostReader(host);
            host.Start(TowerSource.FromJson(File.ReadAllText(StatePath("every-unit"))));
            var before = reader.WaitFor(frame => frame.Phase == HostPhase.Running && frame.StatusVersion > 0);
            var results = new ConcurrentQueue<CommandResult>();
            host.Submit(new TakeLoanCommand { Amount = Progress.LoanStep }, results.Enqueue);
            HostReader.Until(() => results.Count == 1, "the loan's result");
            results.TryPeek(out var result);
            Assert.IsTrue(result.Ok, result.Error);
            var after = reader.WaitFor(frame => frame.LoanOwed != before.LoanOwed);
            Assert.AreEqual(before.Step, after.Step, "the clock is paused");
            Assert.AreEqual(before.LoanOwed + Progress.LoanStep, after.LoanOwed);
            CollectionAssert.IsEmpty(log.Errors);
        }

        [Test]
        public void ForecastChangesOnlyOnANewDay()
        {
            var log = new TestLog();
            using var host = NewHost(new FakeTicks(), log);
            using var reader = new HostReader(host);
            host.Start(TowerSource.New(1));
            var start = reader.WaitFor(frame => frame.Phase == HostPhase.Running && frame.ForecastVersion > 0);
            Assert.AreEqual(0, start.Step);
            Assert.AreEqual(0, start.ForecastFirstDay, "today first");
            var lastOfDay = EngineClock.StepsPerDay - 1;
            host.Dev(DevRequest.RunSteps((int)lastOfDay));
            var late = reader.WaitFor(frame => frame.Step == lastOfDay, 60);
            Assert.AreEqual(start.ForecastVersion, late.ForecastVersion, "the same day");
            Assert.Greater(late.StatusVersion, start.StatusVersion, "status moved with the minutes");
            host.Dev(DevRequest.RunSteps(1));
            var next = reader.WaitFor(frame => frame.Step == lastOfDay + 1);
            Assert.Greater(next.ForecastVersion, late.ForecastVersion, "a new day");
            Assert.AreEqual(1, next.ForecastFirstDay);
            Assert.AreEqual(1, next.DayIndex);
            CollectionAssert.IsEmpty(log.Errors);
        }

        [Test]
        public void ForecastIsTodayPlusSeven()
        {
            var state = LoadState("vertical-slice");
            var days = Fill(state).Forecast.Days;
            var today = Calendar.DateOfStep(state.Step).DayNumber;
            var expected = Weather.Forecast(today, ForecastBlock.DayCount);
            Assert.AreEqual(8, days.Count);
            for (var index = 0; index < days.Count; index++)
            {
                Assert.AreEqual((int)expected[index].DayNumber, days[index].DayIndex);
                Assert.AreEqual(expected[index].Season, days[index].Season);
                Assert.AreEqual((int)Math.Floor(expected[index].MinTemperature + 0.5), days[index].Min);
                Assert.AreEqual((int)Math.Floor(expected[index].MaxTemperature + 0.5), days[index].Max);
                var condition = expected[index].Condition == "rain" ? 2 : expected[index].Condition == "cloudy" ? 1 : 0;
                Assert.AreEqual(condition, days[index].Condition);
            }
        }

        [Test]
        public void InfiniteMoneyFlagFollowsSetInfiniteMoney()
        {
            var log = new TestLog();
            using var host = NewHost(new FakeTicks(), log);
            using var reader = new HostReader(host);
            host.Start(TowerSource.New(1));
            var start = reader.WaitFor(frame => frame.Phase == HostPhase.Running && frame.StatusVersion > 0);
            Assert.IsFalse(start.InfiniteMoney);
            host.SetInfiniteMoney(true);
            reader.WaitFor(frame => frame.InfiniteMoney);
            host.SetInfiniteMoney(false);
            reader.WaitFor(frame => !frame.InfiniteMoney);
            CollectionAssert.IsEmpty(log.Errors);
        }

        [Test]
        public void UnitDealsQueryReadsTheLeasesAndCondoAppraisalsOfTheAskedUnits()
        {
            var state = LoadState("every-unit");
            var office = state.Units.Values.First(unit => unit.Type == "office");
            office.Lease = new Lease { Rent = 12345 };
            var condo = state.Units.Values.First(unit => unit.Type == "condo");
            condo.Appraisal = 777000;
            var other = state.Units.Values.First(unit => unit.Type == "office" && unit.Id != office.Id);
            other.Lease = new Lease { Rent = 999 };

            var deals = new UnitDealsQuery(new[] { office.Id, condo.Id, "gone" }).Run(state);
            Assert.IsTrue(deals.TryLeaseRent(office.Id, out var rent));
            Assert.AreEqual(12345, rent);
            Assert.AreEqual(777000, deals.BuyBackPrice(condo.Id));
            Assert.AreEqual(0, deals.BuyBackPrice(office.Id), "an office is not a condo");
            Assert.IsFalse(deals.TryLeaseRent(other.Id, out _), "a unit not asked about");
            Assert.IsFalse(deals.TryLeaseRent("gone", out _));
        }

    }
}
