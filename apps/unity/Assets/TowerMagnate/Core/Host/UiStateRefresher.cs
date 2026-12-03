using System;
using System.Collections.Generic;
using TowerMagnate.Engine;
using TowerMagnate.Engine.Shared;
using EngineClock = TowerMagnate.Engine.Clock;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// Fills the UI state blocks of a frame from the tower. Simulation thread only: SimHost calls it
    /// inside Publish, with the buffer's Back frame. It keeps a master copy of every block, refreshes
    /// the masters on their schedule (status, finance, followed, goals and requesters each game minute
    /// and at once after a command or event; the forecast each game day) and copies a master into the
    /// frame only when the frame's block has an older version. A publish within the same game minute
    /// with nothing changed reads nothing and copies nothing.
    /// </summary>
    /// <remarks>
    /// The engine reads are those of progress-view.ts and of the web's status, weather, finance and
    /// followed views. A refresh allocates (dates, requirement lists, person names); a steady publish
    /// does not. Person ids ("p12") are made once per person and kept.
    /// </remarks>
    public sealed class UiStateRefresher
    {
        readonly UiState master = new UiState();
        double minuteIndex = double.NaN;
        double dayIndex = double.NaN;
        readonly Dictionary<double, string> personIds = new Dictionary<double, string>();
        /// <summary>Above this many kept person ids the cache starts again, so a long run does not grow it for ever.</summary>
        const int PersonIdLimit = 8192;

        /// <summary>
        /// Brings the masters up to date and copies the ones that moved into back. realTimeMs is the
        /// simulation thread's clock in milliseconds, for the inspections of Task 7.
        /// commandOrEventChanged is true after a command result, an engine event that may change a
        /// block or a new tower; infiniteMoney is DevContext's switch, and a change of it refreshes the status.
        /// </summary>
        public void Refresh(TowerState state, double realTimeMs, bool commandOrEventChanged, bool infiniteMoney, UiState back)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (back == null) throw new ArgumentNullException(nameof(back));
            var step = state.Step;
            var minute = Math.Floor(step / Calendar.StepsPerMinute);
            var day = Math.Floor(step / EngineClock.StepsPerDay);
            if (commandOrEventChanged || minute != minuteIndex || infiniteMoney != master.Status.InfiniteMoney)
            {
                minuteIndex = minute;
                var population = Population.PopulationOf(state).Total;
                RefreshStatus(state, population, infiniteMoney);
                RefreshFinance(state);
                RefreshFollowed(state);
                RefreshGoals(state, population);
                RefreshRequesters(state);
            }
            if (day != dayIndex)
            {
                dayIndex = day;
                RefreshForecast(day);
            }
            CopyInto(back);
        }

        /// <summary>Copies each master block whose version the frame's block does not have.</summary>
        void CopyInto(UiState back)
        {
            if (back.Status.Version != master.Status.Version) back.Status.CopyFrom(master.Status);
            if (back.Forecast.Version != master.Forecast.Version) back.Forecast.CopyFrom(master.Forecast);
            if (back.Finance.Version != master.Finance.Version) back.Finance.CopyFrom(master.Finance);
            if (back.Followed.Version != master.Followed.Version) back.Followed.CopyFrom(master.Followed);
            if (back.Goals.Version != master.Goals.Version) back.Goals.CopyFrom(master.Goals);
            if (back.Requesters.Version != master.Requesters.Version) back.Requesters.CopyFrom(master.Requesters);
        }

        void RefreshStatus(TowerState state, double population, bool infiniteMoney)
        {
            var status = master.Status;
            var step = state.Step;
            var date = Calendar.DateOfStep(step);
            status.MinuteIndex = (int)Math.Floor(step / Calendar.StepsPerMinute);
            status.DayIndex = (int)date.DayNumber;
            status.Weekday = (int)date.Weekday;
            status.DayOfMonth = (int)date.Day;
            status.Month = (int)date.Month;
            status.Year = (int)date.Year;
            status.Stars = (int)state.Stars;
            status.TowerRank = state.Stars == 6;
            RefreshNextStar(state, population, status);
            var weather = Weather.WeatherAt(step);
            status.Weather = WeatherCode(weather.Condition);
            status.Night = weather.IsNight;
            status.Temperature = WholeDegrees(weather.Temperature);
            status.MainLobbyHeight = (int)(state.Grid.MainLobbyHeight ?? 0);
            status.Decisions.Clear();
            foreach (var active in state.ActiveEvents)
            {
                if (active.Decision.Choice != null) continue;
                status.Decisions.Add(new ActiveDecision
                {
                    Kind = active.Kind,
                    Id = active.Id,
                    DeadlineStep = active.Decision.DeadlineStep,
                    Amount = active is BombThreat bomb ? bomb.Ransom : 0,
                    Level = active is TowerMagnate.Engine.Shared.Fire fire ? (int)fire.Level : 0,
                });
            }
            status.LoanOwed = Loans.LoanOwed(state);
            status.LoanLimit = Loans.LoanLimit(state);
            status.InfiniteMoney = infiniteMoney;
            status.Version++;
        }

        /// <summary>starsModel.ts nextStarChecklist: the population line, then the requirements; nothing at Torre.</summary>
        static void RefreshNextStar(TowerState state, double population, StatusBlock status)
        {
            status.MissingRequirements.Clear();
            status.NextStarDone = 0;
            status.NextStarTotal = 0;
            if (state.Stars == 6) return;
            var target = Balance.StarPopulationThresholds[JsNumber.ToJsString(state.Stars)];
            status.NextStarTotal = 1;
            if (population >= target) status.NextStarDone++;
            else status.MissingRequirements.Add(PopulationRequirement);
            foreach (var requirement in Stars.NextStarRequirements(state))
            {
                status.NextStarTotal++;
                if (requirement.Met) status.NextStarDone++;
                else status.MissingRequirements.Add(requirement.Requirement);
            }
        }

        /// <summary>The id of the checklist's population line in StatusBlock.MissingRequirements.</summary>
        public const string PopulationRequirement = "population";

        void RefreshForecast(double today)
        {
            var forecast = master.Forecast;
            forecast.Days.Clear();
            foreach (var day in Weather.Forecast(today, ForecastBlock.DayCount))
            {
                forecast.Days.Add(new ForecastDay
                {
                    DayIndex = (int)day.DayNumber,
                    Condition = WeatherCode(day.Condition),
                    Min = WholeDegrees(day.MinTemperature),
                    Max = WholeDegrees(day.MaxTemperature),
                    Season = day.Season,
                });
            }
            forecast.Version++;
        }

        /// <summary>snapshot.ts weekSummary: this week from its Monday, and last week unless this is the first.</summary>
        void RefreshFinance(TowerState state)
        {
            var finance = master.Finance;
            var stepsPerWeek = EngineClock.StepsPerDay * Calendar.DaysPerWeek;
            var weekStart = state.Step - state.Step % stepsPerWeek;
            var monday = (int)(weekStart / EngineClock.StepsPerDay);
            FillWeek(finance.This, state.Ledger.CurrentWeek, monday);
            finance.HasLast = weekStart != 0;
            FillWeek(finance.Last, finance.HasLast ? state.Ledger.PreviousWeek : null, monday - (int)Calendar.DaysPerWeek);
            finance.Version++;
        }

        static void FillWeek(FinanceWeek week, JsRecord<CategoryTotals>? totals, int monday)
        {
            double income = 0, expense = 0;
            foreach (var category in LedgerCategories.All)
            {
                CategoryTotals? entry = null;
                if (totals != null && totals.TryGetValue(category, out var found)) entry = found;
                var earned = entry?.Income ?? 0;
                var spent = entry?.Expense ?? 0;
                week.Income[category] = earned;
                week.Expense[category] = spent;
                income += earned;
                expense += spent;
            }
            week.IncomeTotal = income;
            week.ExpenseTotal = expense;
            week.MondayDayIndex = monday;
        }

        /// <summary>snapshot.ts followedPeople, with the stress as its 0 to 10 score.</summary>
        void RefreshFollowed(TowerState state)
        {
            var followed = master.Followed;
            followed.People.Clear();
            var pool = state.People;
            foreach (var personId in pool.Followed)
            {
                if (followed.People.Count == FollowedBlock.MaxPeople) break;
                var slot = TowerMagnate.Engine.People.SlotOfPerson(pool, personId);
                if (slot < 0) continue;
                var id = PersonId(personId);
                var kind = (int)pool.Kind[slot];
                followed.People.Add(new FollowedEntry
                {
                    Id = id,
                    Name = TowerMagnate.Engine.People.NameOfPerson(pool, personId) ?? id,
                    Kind = kind >= 0 && kind < TowerMagnate.Engine.Shared.People.PersonKinds.Length ? TowerMagnate.Engine.Shared.People.PersonKinds[kind] : "",
                    Stress = StressScore.Score(pool.Stress[slot]),
                });
            }
            followed.Version++;
        }

        /// <summary>progress-view.ts progressView.</summary>
        void RefreshGoals(TowerState state, double population)
        {
            var goals = master.Goals;
            var progress = state.Progress;

            goals.Milestones.Clear();
            var counts = Milestones.MilestoneCounts(state);
            foreach (var group in Progress.MilestoneGroups)
            {
                double tier = 0;
                if (progress != null && progress.Milestones.TryGetValue(group, out var reached)) tier = reached;
                goals.Milestones.Add(new MilestoneEntry { Group = group, Count = (int)counts[group], Tier = (int)tier });
            }

            goals.Reputation.Clear();
            foreach (var segment in Progress.ReputationSegments)
                goals.Reputation.Add(new ReputationEntry { Segment = segment, Value = (int)Reputation.ReputationOf(state, segment) });

            goals.Contracts.Clear();
            if (progress?.Contracts != null)
            {
                foreach (var contract in progress.Contracts)
                {
                    goals.Contracts.Add(new ContractEntry
                    {
                        Id = (int)contract.Id,
                        Kind = contract.Kind,
                        UnitType = contract.UnitType,
                        Target = (int)contract.Target,
                        Current = (int)Contracts.ContractProgress(state, contract, population),
                        Reward = contract.Reward,
                        Segment = contract.Segment,
                        DeadlineStep = contract.DeadlineStep,
                    });
                }
            }
            goals.ContractsDone = (int)(progress?.ContractsDone ?? 0);

            var awards = progress?.LastAwards;
            goals.HasLastAwards = awards != null;
            goals.LastAwardsYear = awards == null ? 0 : (int)awards.Year;
            goals.LastAwardsMonth = awards == null ? 0 : (int)awards.Month;
            goals.LastAwardsWon.Clear();
            if (awards != null) goals.LastAwardsWon.AddRange(awards.Won);
            goals.AwardsWon = (int)(progress?.AwardsWon ?? 0);
            goals.LoanOwed = Loans.LoanOwed(state);
            goals.LoanLimit = Loans.LoanLimit(state);

            goals.Requests.Clear();
            if (progress?.Requests != null)
            {
                foreach (var request in progress.Requests)
                {
                    goals.Requests.Add(new RequestEntry
                    {
                        Id = (int)request.Id,
                        Wants = request.Wants,
                        Asker = request.Asker == null ? null : PersonId(request.Asker.Value),
                        DeadlineStep = request.DeadlineStep,
                    });
                }
            }
            goals.RequestsDone = (int)(progress?.RequestsDone ?? 0);

            var story = progress?.Story;
            goals.HasStory = story != null;
            goals.StoryKind = story?.Kind ?? "";
            goals.StoryEndStep = story?.EndStep ?? 0;
            goals.StoryPleased = story != null && Stories.StoryOutlook(state, story.Kind);
            goals.StoriesDone = (int)(progress?.StoriesDone ?? 0);
            goals.Version++;
        }

        /// <summary>requestBalloons.ts bindRequesters: the askers of the open requests.</summary>
        void RefreshRequesters(TowerState state)
        {
            var requesters = master.Requesters;
            requesters.PersonIds.Clear();
            var requests = state.Progress?.Requests;
            if (requests != null)
            {
                foreach (var request in requests)
                {
                    if (request.Asker != null) requesters.PersonIds.Add(PersonId(request.Asker.Value));
                }
            }
            requesters.Version++;
        }

        string PersonId(double personId)
        {
            if (personIds.TryGetValue(personId, out var id)) return id;
            if (personIds.Count >= PersonIdLimit) personIds.Clear();
            id = TowerMagnate.Engine.People.PersonEntityId(personId);
            personIds.Add(personId, id);
            return id;
        }

        /// <summary>0 sunny, 1 cloudy, 2 rain, as RenderFrame.Weather.</summary>
        internal static byte WeatherCode(string condition) => condition == "rain" ? (byte)2 : condition == "cloudy" ? (byte)1 : (byte)0;

        /// <summary>weatherModel.ts wholeDegrees: JS Math.round, half toward positive infinity.</summary>
        static int WholeDegrees(double value) => (int)Math.Floor(value + 0.5);
    }
}
