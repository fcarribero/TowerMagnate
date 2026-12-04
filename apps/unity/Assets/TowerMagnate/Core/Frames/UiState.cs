using System.Collections.Generic;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// What the UI reads of the tower, one per frame of the triple buffer. Filled by the simulation
    /// thread (UiStateRefresher) while the frame is the buffer's Back, read by the main thread once
    /// taken. Every block has a Version: the refresher keeps a master copy of each block and copies it
    /// into a frame's block only when the frame's Version is behind, so a steady publish copies
    /// nothing. Lists and dictionaries are cleared and refilled, never replaced. Strings are shared
    /// with the master copy, which never writes into a string, so copying a block copies references.
    /// </summary>
    public sealed class UiState
    {
        public StatusBlock Status = new StatusBlock();
        public ForecastBlock Forecast = new ForecastBlock();
        public FinanceBlock Finance = new FinanceBlock();
        public FollowedBlock Followed = new FollowedBlock();
        public GoalsBlock Goals = new GoalsBlock();
        public RequestersBlock Requesters = new RequestersBlock();
        public InspectionBlock Inspections = new InspectionBlock();
        public DealsBlock Deals = new DealsBlock();
    }

    /// <summary>A decision event waiting for the player's choice.</summary>
    public struct ActiveDecision
    {
        /// <summary>"bomb" or "fire".</summary>
        public string Kind;
        /// <summary>The event's id, for the decision command.</summary>
        public string Id;
        public double DeadlineStep;
        /// <summary>The ransom of a bomb threat; 0 for a fire.</summary>
        public double Amount;
        /// <summary>The level a fire burns on; 0 for a bomb threat.</summary>
        public int Level;
    }

    /// <summary>The status bar, the stars line and the loan. Refreshed each game minute and at once after a command or event.</summary>
    public sealed class StatusBlock
    {
        public int Version;
        /// <summary>Whole game minutes since step 0 (step / Calendar.StepsPerMinute, rounded down).</summary>
        public int MinuteIndex;
        /// <summary>Whole days since Monday 1 January of year 1 (GameDate.DayNumber).</summary>
        public int DayIndex;
        /// <summary>0 for Monday to 6 for Sunday.</summary>
        public int Weekday;
        public int DayOfMonth;
        /// <summary>1 for January to 12.</summary>
        public int Month;
        public int Year;
        public int Stars;
        /// <summary>True at the top rank (Torre, 6 stars).</summary>
        public bool TowerRank;
        /// <summary>The next-star checklist as starsModel.ts nextStarChecklist counts it: population first, then the requirements. 0 and 0 at Torre.</summary>
        public int NextStarDone;
        public int NextStarTotal;
        /// <summary>The ids of the unmet checklist lines in order: "population", then requirement ids such as "security".</summary>
        public List<string> MissingRequirements = new List<string>();
        /// <summary>0 sunny, 1 cloudy, 2 rain.</summary>
        public byte Weather;
        public bool Night;
        /// <summary>Whole degrees Celsius, rounded as JS Math.round.</summary>
        public int Temperature;
        /// <summary>The main lobby's height in levels, 0 before the first lobby.</summary>
        public int MainLobbyHeight;
        public List<ActiveDecision> Decisions = new List<ActiveDecision>();
        /// <summary>A bomb event is active, its choice made or not: no security office can be built (C-57).</summary>
        public bool BombActive;
        public double LoanOwed;
        public double LoanLimit;
        /// <summary>The dev switch of DevContext, not a part of the tower.</summary>
        public bool InfiniteMoney;

        public void CopyFrom(StatusBlock source)
        {
            Version = source.Version;
            MinuteIndex = source.MinuteIndex;
            DayIndex = source.DayIndex;
            Weekday = source.Weekday;
            DayOfMonth = source.DayOfMonth;
            Month = source.Month;
            Year = source.Year;
            Stars = source.Stars;
            TowerRank = source.TowerRank;
            NextStarDone = source.NextStarDone;
            NextStarTotal = source.NextStarTotal;
            UiCopy.List(source.MissingRequirements, MissingRequirements);
            Weather = source.Weather;
            Night = source.Night;
            Temperature = source.Temperature;
            MainLobbyHeight = source.MainLobbyHeight;
            UiCopy.List(source.Decisions, Decisions);
            BombActive = source.BombActive;
            LoanOwed = source.LoanOwed;
            LoanLimit = source.LoanLimit;
            InfiniteMoney = source.InfiniteMoney;
        }
    }

    /// <summary>One day of the forecast.</summary>
    public struct ForecastDay
    {
        public int DayIndex;
        /// <summary>0 sunny, 1 cloudy, 2 rain.</summary>
        public byte Condition;
        /// <summary>Whole degrees Celsius.</summary>
        public int Min;
        public int Max;
        /// <summary>"spring", "summer", "autumn" or "winter".</summary>
        public string Season;
    }

    /// <summary>Today and the 7 days after it. Refreshed each game day.</summary>
    public sealed class ForecastBlock
    {
        /// <summary>Today plus 7.</summary>
        public const int DayCount = 8;

        public int Version;
        public List<ForecastDay> Days = new List<ForecastDay>(DayCount);

        public void CopyFrom(ForecastBlock source)
        {
            Version = source.Version;
            UiCopy.List(source.Days, Days);
        }
    }

    /// <summary>One week of the tower's ledger, by ledger category.</summary>
    public sealed class FinanceWeek
    {
        /// <summary>Every LedgerCategories.All key, always present; whole dollars.</summary>
        public readonly Dictionary<string, double> Income = NewTotals();
        /// <summary>Every LedgerCategories.All key, always present; as the ledger keeps it (CategoryTotals.Expense).</summary>
        public readonly Dictionary<string, double> Expense = NewTotals();
        public double IncomeTotal;
        public double ExpenseTotal;
        /// <summary>The day index of the week's Monday.</summary>
        public int MondayDayIndex;

        static Dictionary<string, double> NewTotals()
        {
            var totals = new Dictionary<string, double>(LedgerCategories.All.Length);
            foreach (var category in LedgerCategories.All) totals[category] = 0;
            return totals;
        }

        public void CopyFrom(FinanceWeek source)
        {
            foreach (var category in LedgerCategories.All)
            {
                Income[category] = source.Income[category];
                Expense[category] = source.Expense[category];
            }
            IncomeTotal = source.IncomeTotal;
            ExpenseTotal = source.ExpenseTotal;
            MondayDayIndex = source.MondayDayIndex;
        }
    }

    /// <summary>This week and last week of the ledger. Refreshed each game minute.</summary>
    public sealed class FinanceBlock
    {
        public int Version;
        public readonly FinanceWeek This = new FinanceWeek();
        public readonly FinanceWeek Last = new FinanceWeek();
        /// <summary>False in the tower's first week, which has no week before it (the web's null lastWeek); Last is then all zeros.</summary>
        public bool HasLast;

        public void CopyFrom(FinanceBlock source)
        {
            Version = source.Version;
            This.CopyFrom(source.This);
            Last.CopyFrom(source.Last);
            HasLast = source.HasLast;
        }
    }

    /// <summary>A followed person.</summary>
    public struct FollowedEntry
    {
        /// <summary>"p12".</summary>
        public string Id;
        /// <summary>The name the player gave, or the id.</summary>
        public string Name;
        /// <summary>The person kind, such as "resident".</summary>
        public string Kind;
        /// <summary>The 0 to 10 stress score (StressScore.Score).</summary>
        public double Stress;
    }

    /// <summary>The followed people, up to 20, in the state's order. Refreshed each game minute.</summary>
    public sealed class FollowedBlock
    {
        public const int MaxPeople = 20;

        public int Version;
        public List<FollowedEntry> People = new List<FollowedEntry>(MaxPeople);

        public void CopyFrom(FollowedBlock source)
        {
            Version = source.Version;
            UiCopy.List(source.People, People);
        }
    }

    /// <summary>One milestone family: its built units and the tier it reached for good.</summary>
    public struct MilestoneEntry
    {
        public string Group;
        public int Count;
        public int Tier;
    }

    /// <summary>One segment's reputation, 0 to 100.</summary>
    public struct ReputationEntry
    {
        public string Segment;
        public int Value;
    }

    /// <summary>An open city contract and where the tower stands on it now.</summary>
    public struct ContractEntry
    {
        public int Id;
        public string Kind;
        /// <summary>For a "units" contract only, else null.</summary>
        public string? UnitType;
        public int Target;
        public int Current;
        public double Reward;
        /// <summary>The segment the contract raises, or null.</summary>
        public string? Segment;
        public double DeadlineStep;
    }

    /// <summary>An open request of the tower's people.</summary>
    public struct RequestEntry
    {
        public int Id;
        public string Wants;
        /// <summary>"p12", or null when nobody of the kind was in.</summary>
        public string? Asker;
        public double DeadlineStep;
    }

    /// <summary>The C# shape of progress-view.ts ProgressView. Refreshed each game minute.</summary>
    public sealed class GoalsBlock
    {
        public int Version;
        public List<MilestoneEntry> Milestones = new List<MilestoneEntry>();
        public List<ReputationEntry> Reputation = new List<ReputationEntry>();
        public List<ContractEntry> Contracts = new List<ContractEntry>();
        public int ContractsDone;
        /// <summary>False before the first monthly ceremony; the LastAwards fields are then 0 and empty.</summary>
        public bool HasLastAwards;
        public int LastAwardsYear;
        public int LastAwardsMonth;
        public List<string> LastAwardsWon = new List<string>();
        public int AwardsWon;
        public double LoanOwed;
        public double LoanLimit;
        public List<RequestEntry> Requests = new List<RequestEntry>();
        public int RequestsDone;
        /// <summary>False when no visitor is in the tower; the Story fields are then empty.</summary>
        public bool HasStory;
        public string StoryKind = "";
        public double StoryEndStep;
        public bool StoryPleased;
        public int StoriesDone;

        public void CopyFrom(GoalsBlock source)
        {
            Version = source.Version;
            UiCopy.List(source.Milestones, Milestones);
            UiCopy.List(source.Reputation, Reputation);
            UiCopy.List(source.Contracts, Contracts);
            ContractsDone = source.ContractsDone;
            HasLastAwards = source.HasLastAwards;
            LastAwardsYear = source.LastAwardsYear;
            LastAwardsMonth = source.LastAwardsMonth;
            UiCopy.List(source.LastAwardsWon, LastAwardsWon);
            AwardsWon = source.AwardsWon;
            LoanOwed = source.LoanOwed;
            LoanLimit = source.LoanLimit;
            UiCopy.List(source.Requests, Requests);
            RequestsDone = source.RequestsDone;
            HasStory = source.HasStory;
            StoryKind = source.StoryKind;
            StoryEndStep = source.StoryEndStep;
            StoryPleased = source.StoryPleased;
            StoriesDone = source.StoriesDone;
        }
    }

    /// <summary>The people who carry a request balloon. Refreshed each game minute.</summary>
    public sealed class RequestersBlock
    {
        public int Version;
        /// <summary>"p12" ids, in request order.</summary>
        public List<string> PersonIds = new List<string>();

        public void CopyFrom(RequestersBlock source)
        {
            Version = source.Version;
            UiCopy.List(source.PersonIds, PersonIds);
        }
    }

    /// <summary>
    /// The inspection slots of the watched targets (SimHost.Watch): 4 units, 4 people, 2 shafts and 1
    /// lobby, as many as the WindowStack lets open. Version moves whenever any slot does; a frame then
    /// copies only the slots whose own Version differs.
    /// </summary>
    public sealed class InspectionBlock
    {
        public const int UnitSlots = 4;
        public const int PersonSlots = 4;
        public const int ShaftSlots = 2;
        public const int LobbySlots = 1;

        public int Version;
        public readonly InspectionSlot<UnitInspection>[] Units = Slots<UnitInspection>(UnitSlots);
        public readonly InspectionSlot<PersonInspection>[] People = Slots<PersonInspection>(PersonSlots);
        public readonly InspectionSlot<ShaftInspection>[] Shafts = Slots<ShaftInspection>(ShaftSlots);
        public readonly InspectionSlot<LobbyInspection>[] Lobbies = Slots<LobbyInspection>(LobbySlots);

        static InspectionSlot<T>[] Slots<T>(int count) where T : class, IInspectionView<T>, new()
        {
            var slots = new InspectionSlot<T>[count];
            for (var index = 0; index < count; index++) slots[index] = new InspectionSlot<T>();
            return slots;
        }

        /// <summary>The slot that watches this target, Live or Gone; false when none does.</summary>
        public bool TryFind(InspectTarget target, out InspectionSlot<UnitInspection> slot) => Find(Units, InspectKind.Unit, target, out slot);

        public bool TryFind(InspectTarget target, out InspectionSlot<PersonInspection> slot) => Find(People, InspectKind.Person, target, out slot);

        public bool TryFind(InspectTarget target, out InspectionSlot<ShaftInspection> slot) => Find(Shafts, InspectKind.Shaft, target, out slot);

        public bool TryFind(InspectTarget target, out InspectionSlot<LobbyInspection> slot) => Find(Lobbies, InspectKind.Lobby, target, out slot);

        static bool Find<T>(InspectionSlot<T>[] slots, InspectKind kind, InspectTarget target, out InspectionSlot<T> found)
            where T : class, IInspectionView<T>, new()
        {
            if (target.Kind == kind && target.IsSet)
            {
                foreach (var slot in slots)
                {
                    if (slot.Status != SlotStatus.Empty && slot.Target == target)
                    {
                        found = slot;
                        return true;
                    }
                }
            }
            found = null!;
            return false;
        }

        public void CopyFrom(InspectionBlock source)
        {
            Version = source.Version;
            CopySlots(source.Units, Units);
            CopySlots(source.People, People);
            CopySlots(source.Shafts, Shafts);
            CopySlots(source.Lobbies, Lobbies);
        }

        static void CopySlots<T>(InspectionSlot<T>[] source, InspectionSlot<T>[] target) where T : class, IInspectionView<T>, new()
        {
            for (var index = 0; index < source.Length; index++)
            {
                if (target[index].Version != source[index].Version) target[index].CopyFrom(source[index]);
            }
        }
    }

    /// <summary>
    /// What the Topadora must know of units that the layout does not carry: the weekly rent locked in
    /// each lease and the price a condo buyback pays (the condo's appraisal, which BuyBackCondo
    /// checks). Looked at each game minute and after a command or event; Version moves only when an
    /// entry changed, so a steady minute copies nothing.
    /// </summary>
    public sealed class DealsBlock
    {
        public int Version;
        /// <summary>Unit id to the weekly rent of its lease, for every unit with a lease.</summary>
        public readonly Dictionary<string, double> LeaseRents = new Dictionary<string, double>();
        /// <summary>Unit id to today's appraisal, for every condo.</summary>
        public readonly Dictionary<string, double> BuyBackPrices = new Dictionary<string, double>();

        public void CopyFrom(DealsBlock source)
        {
            Version = source.Version;
            UiCopy.Dictionary(source.LeaseRents, LeaseRents);
            UiCopy.Dictionary(source.BuyBackPrices, BuyBackPrices);
        }
    }

    static class UiCopy
    {
        /// <summary>Clears target and adds source's entries.</summary>
        public static void Dictionary<TKey, TValue>(Dictionary<TKey, TValue> source, Dictionary<TKey, TValue> target)
        {
            target.Clear();
            foreach (var entry in source) target[entry.Key] = entry.Value;
        }

        /// <summary>Clears target and adds source's items; the list keeps its array once it is large enough.</summary>
        public static void List<T>(List<T> source, List<T> target)
        {
            target.Clear();
            for (var index = 0; index < source.Count; index++) target.Add(source[index]);
        }
    }
}
