using System;
using System.Collections.Generic;
using System.Diagnostics;
using TowerMagnate.Client.Core.Ui;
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
    /// with nothing changed and no block left to refresh reads nothing and copies nothing.
    /// </summary>
    /// <remarks>
    /// The minute refresh is spread over the publishes that follow the new minute: each publish
    /// refreshes one of the five minute blocks, round robin, until none is left, so no publish
    /// carries the whole refresh. The two slow parts, the next-star checklist of the status block
    /// and the goals block (each about 0.3 ms on the 15k tower), refresh at a new minute only once
    /// SlowPartIntervalMs of real time passed since their last refresh (two seconds: with an inspection
    /// slot built about once a second, more frequent slow parts put over 5% of publishes above the
    /// 0.3 ms p95 budget). A command result or event still refreshes every block, slow parts included,
    /// at once.
    /// </remarks>
    /// <remarks>
    /// The engine reads are those of progress-view.ts and of the web's status, weather, finance and
    /// followed views. A refresh allocates (dates, requirement lists, person names); a steady publish
    /// does not. Person ids ("p12") are made once per person and kept.
    ///
    /// The inspection slots follow the watch list (Watch, Unwatch, DropWatches, which SimHost calls
    /// from its inbound queue): each watched target is built when it is first watched, again once
    /// InspectIntervalMs of real time passed since its last build, and at once after any command
    /// result (InspectNow), as session/inspections.ts answers a target. A target that is not in the
    /// tower turns its slot Gone, which is not built again unless the target is watched anew.
    /// </remarks>
    public sealed class UiStateRefresher
    {
        readonly UiState master = new UiState();
        double minuteIndex = double.NaN;
        double dayIndex = double.NaN;
        readonly Dictionary<double, string> personIds = new Dictionary<double, string>();
        /// <summary>Above this many kept person ids the cache starts again, so a long run does not grow it for ever.</summary>
        const int PersonIdLimit = 8192;

        /// <summary>session/inspections.ts INSPECT_INTERVAL_MS: a watched target is built again after this much real time.</summary>
        public const double InspectIntervalMs = 1000;

        /// <summary>Progress.MilestoneGroups index of each unit type seen so far, -1 for a type in no group.</summary>
        readonly Dictionary<string, int> milestoneGroupOfType = new Dictionary<string, int>();
        readonly int[] milestoneCounts = new int[Progress.MilestoneGroups.Length];

        /// <summary>The minute blocks in the order a spread refresh takes them.</summary>
        const int StatusPart = 0, FinancePart = 1, FollowedPart = 2, GoalsPart = 3, MinuteBlocks = 5;
        readonly bool[] pending = new bool[MinuteBlocks];
        int nextBlock;
        /// <summary>The last time of each block's full refresh (slow parts included), in ticks; 0 before the first.</summary>
        readonly long[] blockTicks = new long[MinuteBlocks];

        /// <summary>The next-star checklist and the goals block refresh at a new minute at most this often (real time).</summary>
        public const double SlowPartIntervalMs = 2000;
        double nextStarAt = double.NegativeInfinity;
        double goalsAt = double.NegativeInfinity;

        /// <summary>True while a minute block waits for its turn; the host publishes again until none does.</summary>
        public bool BlocksPending
        {
            get
            {
                foreach (var waiting in pending)
                {
                    if (waiting) return true;
                }
                return false;
            }
        }

        /// <summary>
        /// Milliseconds a whole minute refresh takes: the sum of each minute block's last full refresh
        /// (slow parts included), wherever it was spread. NaN until every block has had one.
        /// </summary>
        public double LastMinuteRefreshMs { get; private set; } = double.NaN;

        readonly WatchList<UnitInspection> unitWatches;
        readonly WatchList<PersonInspection> personWatches;
        readonly WatchList<ShaftInspection> shaftWatches;
        readonly WatchList<LobbyInspection> lobbyWatches;

        public UiStateRefresher()
        {
            var inspections = master.Inspections;
            unitWatches = new WatchList<UnitInspection>(inspections.Units, InspectionBuilders.FillUnit);
            personWatches = new WatchList<PersonInspection>(inspections.People, InspectionBuilders.FillPerson);
            shaftWatches = new WatchList<ShaftInspection>(inspections.Shafts, InspectionBuilders.FillShaft);
            lobbyWatches = new WatchList<LobbyInspection>(inspections.Lobbies, InspectionBuilders.FillLobby);
        }

        /// <summary>
        /// Adds a target to the watch list; it is built at the next Refresh. Watching a target again
        /// builds it again. False when every slot of its kind is in use: the target is not watched.
        /// </summary>
        public bool Watch(InspectTarget target)
        {
            if (!target.IsSet) throw new ArgumentException("No target", nameof(target));
            switch (target.Kind)
            {
                case InspectKind.Unit: return Changed(unitWatches.Watch(target));
                case InspectKind.Person: return Changed(personWatches.Watch(target));
                case InspectKind.Shaft: return Changed(shaftWatches.Watch(target));
                default: return Changed(lobbyWatches.Watch(target));
            }
        }

        /// <summary>Empties the target's slot; nothing happens when it is not watched.</summary>
        public void Unwatch(InspectTarget target)
        {
            if (!target.IsSet) return;
            switch (target.Kind)
            {
                case InspectKind.Unit: Changed(unitWatches.Unwatch(target)); break;
                case InspectKind.Person: Changed(personWatches.Unwatch(target)); break;
                case InspectKind.Shaft: Changed(shaftWatches.Unwatch(target)); break;
                default: Changed(lobbyWatches.Unwatch(target)); break;
            }
        }

        /// <summary>Empties every slot: a new tower keeps none of the old one's watches.</summary>
        public void DropWatches()
        {
            Changed(unitWatches.DropAll() | personWatches.DropAll() | shaftWatches.DropAll() | lobbyWatches.DropAll());
        }

        /// <summary>Builds every watched target again at the next Refresh: a command result may have changed any of them.</summary>
        public void InspectNow()
        {
            unitWatches.MarkDue();
            personWatches.MarkDue();
            shaftWatches.MarkDue();
            lobbyWatches.MarkDue();
        }

        /// <summary>True while any target is watched. The host reads the clock for InspectionsDue only then.</summary>
        public bool HasWatches => unitWatches.Count + personWatches.Count + shaftWatches.Count + lobbyWatches.Count > 0;

        /// <summary>True when the next Refresh at this time would build a watched target. Allocates nothing.</summary>
        public bool InspectionsDue(double realTimeMs) =>
            unitWatches.AnyDue(realTimeMs) || personWatches.AnyDue(realTimeMs) || shaftWatches.AnyDue(realTimeMs) || lobbyWatches.AnyDue(realTimeMs);

        bool Changed(bool changed)
        {
            if (changed) master.Inspections.Version++;
            return changed;
        }

        void RefreshInspections(TowerState state, double realTimeMs)
        {
            var changed = unitWatches.Refresh(state, realTimeMs);
            changed |= personWatches.Refresh(state, realTimeMs);
            changed |= shaftWatches.Refresh(state, realTimeMs);
            changed |= lobbyWatches.Refresh(state, realTimeMs);
            Changed(changed);
        }

        /// <summary>
        /// Brings the masters up to date and copies the ones that moved into back, counting the
        /// population itself when a block needs it. See the other overload.
        /// </summary>
        public void Refresh(TowerState state, double realTimeMs, bool commandOrEventChanged, bool infiniteMoney, UiState back) =>
            Refresh(state, double.NaN, realTimeMs, commandOrEventChanged, infiniteMoney, back);

        /// <summary>
        /// Brings the masters up to date and copies the ones that moved into back. population is the
        /// host's latest count, or NaN to have the refresher count it when the status or goals block
        /// refreshes. realTimeMs is the simulation thread's clock in milliseconds, for the inspections.
        /// commandOrEventChanged is true after a command result, an engine event that may change a
        /// block or a new tower: every minute block refreshes at once. infiniteMoney is DevContext's
        /// switch, and a change of it does the same. A new game minute marks the minute blocks due,
        /// and each call refreshes the next due one.
        /// </summary>
        public void Refresh(TowerState state, double population, double realTimeMs, bool commandOrEventChanged, bool infiniteMoney, UiState back)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (back == null) throw new ArgumentNullException(nameof(back));
            var step = state.Step;
            var minute = Math.Floor(step / Calendar.StepsPerMinute);
            var day = Math.Floor(step / EngineClock.StepsPerDay);
            if (commandOrEventChanged || infiniteMoney != master.Status.InfiniteMoney)
            {
                minuteIndex = minute;
                if (double.IsNaN(population)) population = TowerMagnate.Engine.Population.PopulationOf(state).Total;
                nextStarAt = realTimeMs;
                goalsAt = realTimeMs;
                for (var block = 0; block < MinuteBlocks; block++)
                {
                    pending[block] = false;
                    RefreshBlock(block, state, population, infiniteMoney, true);
                }
            }
            else
            {
                if (minute != minuteIndex)
                {
                    minuteIndex = minute;
                    // A goals refresh still waiting its turn from the minute before stays due.
                    var goalsDue = !pending[GoalsPart] && realTimeMs - goalsAt >= SlowPartIntervalMs;
                    if (goalsDue) goalsAt = realTimeMs;
                    for (var block = 0; block < MinuteBlocks; block++) pending[block] = block != GoalsPart || pending[block] || goalsDue;
                }
                if (BlocksPending) RefreshNextBlock(state, population, realTimeMs, infiniteMoney);
            }
            if (day != dayIndex)
            {
                dayIndex = day;
                RefreshForecast(day);
            }
            RefreshInspections(state, realTimeMs);
            CopyInto(back);
        }

        /// <summary>Refreshes the first due minute block from nextBlock on, round robin.</summary>
        void RefreshNextBlock(TowerState state, double population, double realTimeMs, bool infiniteMoney)
        {
            for (var offset = 0; offset < MinuteBlocks; offset++)
            {
                var block = (nextBlock + offset) % MinuteBlocks;
                if (!pending[block]) continue;
                pending[block] = false;
                if (double.IsNaN(population) && (block == StatusPart || block == GoalsPart))
                    population = TowerMagnate.Engine.Population.PopulationOf(state).Total;
                var nextStar = block == StatusPart && realTimeMs - nextStarAt >= SlowPartIntervalMs;
                if (nextStar) nextStarAt = realTimeMs;
                RefreshBlock(block, state, population, infiniteMoney, nextStar);
                nextBlock = (block + 1) % MinuteBlocks;
                return;
            }
        }

        /// <summary>Refreshes one minute block; the status block's next-star checklist only with nextStar. A full refresh updates LastMinuteRefreshMs.</summary>
        void RefreshBlock(int block, TowerState state, double population, bool infiniteMoney, bool nextStar)
        {
            var started = Stopwatch.GetTimestamp();
            switch (block)
            {
                case StatusPart: RefreshStatus(state, population, infiniteMoney, nextStar); break;
                case FinancePart: RefreshFinance(state); break;
                case FollowedPart: RefreshFollowed(state); break;
                case GoalsPart: RefreshGoals(state, population); break;
                default: RefreshRequesters(state); break;
            }
            if (block == StatusPart && !nextStar) return;
            blockTicks[block] = Math.Max(1, Stopwatch.GetTimestamp() - started);
            long total = 0;
            foreach (var ticks in blockTicks)
            {
                if (ticks == 0) return;
                total += ticks;
            }
            LastMinuteRefreshMs = total * 1000.0 / Stopwatch.Frequency;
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
            if (back.Inspections.Version != master.Inspections.Version) back.Inspections.CopyFrom(master.Inspections);
        }

        /// <summary>The status block; the next-star checklist (an engine read of about 0.3 ms on the 15k tower) only with nextStar, else it keeps the last one.</summary>
        void RefreshStatus(TowerState state, double population, bool infiniteMoney, bool nextStar)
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
            if (nextStar) RefreshNextStar(state, population, status);
            var weather = Weather.WeatherAt(step);
            status.Weather = WeatherCode(weather.Condition);
            status.Night = weather.IsNight;
            status.Temperature = WholeDegrees(weather.Temperature);
            status.MainLobbyHeight = (int)(state.Grid.MainLobbyHeight ?? 0);
            status.Decisions.Clear();
            // Forget the options of decisions that are no longer open (none in most refreshes).
            if (decisionOptions.Count > 0 && decisionOptions.Count != OpenDecisionCount(state)) decisionOptions.Clear();
            status.BombActive = false;
            foreach (var active in state.ActiveEvents)
            {
                if (active.Kind == "bomb") status.BombActive = true;
                if (active.Decision.Choice != null) continue;
                status.Decisions.Add(new ActiveDecision
                {
                    Kind = active.Kind,
                    Id = active.Id,
                    DeadlineStep = active.Decision.DeadlineStep,
                    Amount = active is BombThreat bomb ? bomb.Ransom : 0,
                    Level = active is TowerMagnate.Engine.Shared.Fire fire ? (int)fire.Level : 0,
                    Options = OptionsOf(active.Id, active.Decision.Options),
                });
            }
            status.LoanOwed = Loans.LoanOwed(state);
            status.LoanLimit = Loans.LoanLimit(state);
            status.InfiniteMoney = infiniteMoney;
            status.Version++;
        }

        /// <summary>
        /// The options of an open decision as an array the frames share. A decision's options never
        /// change, so the array of each event id is made once and kept while the decision is open.
        /// The host keeps this refresher across towers and two towers can use the same event id, so
        /// a kept array is used only while its items still equal the decision's options.
        /// </summary>
        string[] OptionsOf(string eventId, List<string> options)
        {
            if (!decisionOptions.TryGetValue(eventId, out var kept) || !SameOptions(kept, options))
            {
                kept = options.ToArray();
                decisionOptions[eventId] = kept;
            }
            return kept;
        }

        static bool SameOptions(string[] kept, List<string> options)
        {
            if (kept.Length != options.Count) return false;
            for (var index = 0; index < kept.Length; index++)
            {
                if (!string.Equals(kept[index], options[index], StringComparison.Ordinal)) return false;
            }
            return true;
        }

        static int OpenDecisionCount(TowerState state)
        {
            var count = 0;
            foreach (var active in state.ActiveEvents)
            {
                if (active.Decision.Choice == null) count++;
            }
            return count;
        }

        /// <summary>The options arrays of the decisions open at the last status refresh, by event id.</summary>
        readonly Dictionary<string, string[]> decisionOptions = new Dictionary<string, string[]>(StringComparer.Ordinal);

        /// <summary>starsModel.ts nextStarChecklist: the population line, then the requirements; nothing at Torre.</summary>
        static void RefreshNextStar(TowerState state, double population, StatusBlock status)
        {
            status.MissingRequirements.Clear();
            status.NextStarRequirements.Clear();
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
                status.NextStarRequirements.Add(requirement.Requirement);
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
            CountMilestones(state);
            var groups = Progress.MilestoneGroups;
            for (var index = 0; index < groups.Length; index++)
            {
                var group = groups[index];
                double tier = 0;
                if (progress != null && progress.Milestones.TryGetValue(group, out var reached)) tier = reached;
                goals.Milestones.Add(new MilestoneEntry { Group = group, Count = milestoneCounts[index], Tier = (int)tier });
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

        /// <summary>
        /// Milestones.MilestoneCounts into milestoneCounts: the units of each family. The engine's version
        /// looks every unit's type up in each family's type list and took 0.3 ms on the 15k save; this one
        /// keeps the family of each type it has seen.
        /// </summary>
        void CountMilestones(TowerState state)
        {
            Array.Clear(milestoneCounts, 0, milestoneCounts.Length);
            foreach (var unit in state.Units.Values)
            {
                if (!milestoneGroupOfType.TryGetValue(unit.Type, out var index))
                {
                    var group = Progress.MilestoneGroupOf(unit.Type);
                    index = group == null ? -1 : Array.IndexOf(Progress.MilestoneGroups, group);
                    milestoneGroupOfType.Add(unit.Type, index);
                }
                if (index >= 0) milestoneCounts[index]++;
            }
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

        /// <summary>The master slots of one kind, with when each was last built and whether it must be built now.</summary>
        sealed class WatchList<T> where T : class, IInspectionView<T>, new()
        {
            readonly InspectionSlot<T>[] slots;
            readonly double[] builtAt;
            readonly bool[] due;
            /// <summary>True for a slot with a target, including one not built yet (still Empty).</summary>
            readonly bool[] watched;
            readonly Func<TowerState, string, T, bool> fill;

            public WatchList(InspectionSlot<T>[] slots, Func<TowerState, string, T, bool> fill)
            {
                this.slots = slots;
                this.fill = fill;
                builtAt = new double[slots.Length];
                due = new bool[slots.Length];
                watched = new bool[slots.Length];
            }

            /// <summary>How many slots have a target.</summary>
            public int Count
            {
                get
                {
                    var count = 0;
                    foreach (var on in watched)
                    {
                        if (on) count++;
                    }
                    return count;
                }
            }

            int IndexOf(InspectTarget target)
            {
                for (var index = 0; index < slots.Length; index++)
                {
                    if (watched[index] && slots[index].Target == target) return index;
                }
                return -1;
            }

            /// <summary>True when the target has a slot now. A new target's slot stays Empty until its first build.</summary>
            public bool Watch(InspectTarget target)
            {
                var index = IndexOf(target);
                if (index >= 0)
                {
                    due[index] = true;
                    return true;
                }
                for (index = 0; index < slots.Length; index++)
                {
                    if (watched[index]) continue;
                    var slot = slots[index];
                    // Empty until the first build, so no frame shows the view of an earlier target or a false Gone.
                    slot.Target = target;
                    slot.Status = SlotStatus.Empty;
                    slot.Version++;
                    watched[index] = true;
                    due[index] = true;
                    return true;
                }
                return false;
            }

            public bool Unwatch(InspectTarget target)
            {
                var index = IndexOf(target);
                if (index < 0) return false;
                Empty(index);
                return true;
            }

            public bool DropAll()
            {
                var dropped = false;
                for (var index = 0; index < slots.Length; index++)
                {
                    if (!watched[index]) continue;
                    Empty(index);
                    dropped = true;
                }
                return dropped;
            }

            void Empty(int index)
            {
                var slot = slots[index];
                slot.Target = default;
                slot.Status = SlotStatus.Empty;
                slot.Version++;
                watched[index] = false;
                due[index] = false;
            }

            public void MarkDue()
            {
                for (var index = 0; index < slots.Length; index++)
                {
                    if (slots[index].Status == SlotStatus.Live) due[index] = true;
                }
            }

            bool IsDue(int index, double now) =>
                watched[index] && (due[index] || (slots[index].Status == SlotStatus.Live && now - builtAt[index] >= InspectIntervalMs));

            public bool AnyDue(double now)
            {
                for (var index = 0; index < slots.Length; index++)
                {
                    if (IsDue(index, now)) return true;
                }
                return false;
            }

            /// <summary>Builds the slots that are due; true when any slot changed.</summary>
            public bool Refresh(TowerState state, double now)
            {
                var changed = false;
                for (var index = 0; index < slots.Length; index++)
                {
                    if (!IsDue(index, now)) continue;
                    var slot = slots[index];
                    slot.Status = fill(state, slot.Target.Id, slot.View) ? SlotStatus.Live : SlotStatus.Gone;
                    slot.Version++;
                    builtAt[index] = now;
                    due[index] = false;
                    changed = true;
                }
                return changed;
            }
        }

        /// <summary>0 sunny, 1 cloudy, 2 rain, as RenderFrame.Weather.</summary>
        internal static byte WeatherCode(string condition) => condition == "rain" ? (byte)2 : condition == "cloudy" ? (byte)1 : (byte)0;

        /// <summary>weatherModel.ts wholeDegrees: JS Math.round, half toward positive infinity.</summary>
        static int WholeDegrees(double value) => (int)Math.Floor(value + 0.5);
    }
}
