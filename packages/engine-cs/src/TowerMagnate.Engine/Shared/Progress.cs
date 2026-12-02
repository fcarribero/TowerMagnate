using System;
using System.Collections.Generic;
using System.Linq;

namespace TowerMagnate.Engine.Shared
{
    /// <summary>When a request rule applies: the tower has at least `AtLeast` units of `Type`.</summary>
    public sealed class RequestCondition
    {
        public RequestCondition(string type, double atLeast)
        {
            Type = type;
            AtLeast = atLeast;
        }

        public string Type { get; }
        public double AtLeast { get; }
    }

    /// <summary>
    /// What people of the tower may ask for: `Asker` people want a `Wants` unit once the tower has at
    /// least `When.AtLeast` units of `When.Type` and none of what they want.
    /// </summary>
    public sealed class RequestRule
    {
        public RequestRule(string wants, string asker, string segment, double minStars, RequestCondition when)
        {
            Wants = wants;
            Asker = asker;
            Segment = segment;
            MinStars = minStars;
            When = when;
        }

        public string Wants { get; }
        public string Asker { get; }
        public string Segment { get; }
        public double MinStars { get; }
        public RequestCondition When { get; }
    }

    /// <summary>Port of progress.ts: its constants, the small functions on them and createProgress.</summary>
    public static class Progress
    {
        /// <summary>Families of units that reach milestones together.</summary>
        public static readonly string[] MilestoneGroups = { "office", "condo", "hotel", "food", "shop" };

        public static readonly IReadOnlyDictionary<string, string[]> MilestoneGroupTypes = new Dictionary<string, string[]>
        {
            ["office"] = new[] { "office" },
            ["condo"] = new[] { "condo" },
            ["hotel"] = new[] { "single-room", "double-room", "suite" },
            ["food"] = new[] { "fast-food", "restaurant" },
            ["shop"] = new[] { "retail-shop" },
        };

        /// <summary>Units of a family needed for each milestone tier, lowest first.</summary>
        public static readonly double[] MilestoneThresholds = { 10, 25, 50, 100 };
        /// <summary>Extra income of the family's units at each tier, in percent. Tier 0 has none.</summary>
        public static readonly double[] MilestoneBonusPercents = { 5, 10, 15, 25 };

        public static string? MilestoneGroupOf(string type)
        {
            foreach (var group in MilestoneGroups)
            {
                if (Array.IndexOf(MilestoneGroupTypes[group], type) >= 0) return group;
            }
            return null;
        }

        /// <summary>The extra income in percent for a family at `tier` (0 to 4).</summary>
        public static double MilestoneBonusPercent(double tier) =>
            tier <= 0 ? 0 : MilestoneBonusPercents[(int)Math.Min(tier, MilestoneBonusPercents.Length) - 1];

        /// <summary>The tier a family with `count` units has reached: how many thresholds it meets.</summary>
        public static double MilestoneTierFor(double count) => MilestoneThresholds.Count(threshold => count >= threshold);

        /// <summary>Loans go up and down in steps of this many dollars.</summary>
        public const double LoanStep = 500000;

        /// <summary>Interest charged every Monday on what is owed, in percent.</summary>
        public const double LoanInterestPercent = 2;
        /// <summary>The most the tower may owe, by its rating (index 1 to 6).</summary>
        public static readonly double[] LoanLimitByStars = { 0, 1000000, 2000000, 4000000, 8000000, 12000000, 16000000 };

        /// <summary>The interest a Monday charges on `owed`, rounded up to whole dollars.</summary>
        public static double LoanInterestOf(double owed) => Math.Ceiling(owed * LoanInterestPercent / 100);

        /// <summary>The three markets the tower has a reputation in.</summary>
        public static readonly string[] ReputationSegments = { "hotel", "business", "residential" };

        public const double ReputationStart = 50;
        public const double ReputationMax = 100;
        /// <summary>Share of the gap to where the grades point that a segment closes each day.</summary>
        public const double ReputationDailyShare = 0.2;
        /// <summary>Upper bounds of the reputation words, lowest first; the last word goes up to 100.</summary>
        public static readonly double[] ReputationLevels = { 20, 40, 60, 80 };

        private static readonly IReadOnlyDictionary<string, string> SegmentOfType = new Dictionary<string, string>
        {
            ["single-room"] = "hotel",
            ["double-room"] = "hotel",
            ["suite"] = "hotel",
            ["office"] = "business",
            ["retail-shop"] = "business",
            ["condo"] = "residential",
        };

        public static string? ReputationSegmentOf(string type) =>
            SegmentOfType.TryGetValue(type, out var segment) ? segment : null;

        /// <summary>0 (mala) to 4 (excelente): how many level bounds the value reaches.</summary>
        public static double ReputationLevelOf(double value) => ReputationLevels.Count(bound => value >= bound);

        /// <summary>What a city contract asks for.</summary>
        public static readonly string[] ContractKinds = { "units", "goodGrades", "population", "guests" };

        /// <summary>Contracts open at once.</summary>
        public const double ContractsActive = 3;
        /// <summary>Game days a contract stays open from the day it is offered.</summary>
        public const double ContractDays = 7;
        /// <summary>Reputation points a met contract gives its segment.</summary>
        public const double ContractReputation = 4;
        /// <summary>Money a met contract pays, by the tower's rating (index 1 to 6).</summary>
        public static readonly double[] ContractRewardByStars = { 0, 60000, 150000, 300000, 600000, 1000000, 1500000 };
        /// <summary>Unit types a "build more" contract can name.</summary>
        public static readonly string[] ContractUnitTypes =
        {
            "office",
            "condo",
            "fast-food",
            "single-room",
            "double-room",
            "suite",
            "restaurant",
            "retail-shop",
        };

        /// <summary>The monthly awards, in the order the ceremony reads them.</summary>
        public static readonly string[] AwardIds = { "hotel", "business", "housing", "growth", "profit" };

        /// <summary>Reputation a segment needs at the end of the month to win its award.</summary>
        public const double AwardReputationNeeded = 70;
        /// <summary>Reputation points a segment award adds.</summary>
        public const double AwardReputation = 3;
        /// <summary>The growth award needs this much more population than at the start of the month, in percent.</summary>
        public const double AwardGrowthPercent = 10;
        /// <summary>The growth award also needs at least this many more people.</summary>
        public const double AwardGrowthMinPeople = 100;
        /// <summary>Money each award pays, by the tower's rating (index 1 to 6).</summary>
        public static readonly double[] AwardPrizeByStars = { 0, 30000, 75000, 150000, 300000, 500000, 750000 };

        /// <summary>Requests open at once.</summary>
        public const double RequestsOpen = 2;
        /// <summary>Game days a request stays open.</summary>
        public const double RequestDays = 5;
        /// <summary>Reputation points a met request adds to its segment.</summary>
        public const double RequestReputation = 5;

        public static readonly RequestRule[] RequestRules =
        {
            new RequestRule("garden", "resident", "residential", 1, new RequestCondition("condo", 2)),
            new RequestRule("fast-food", "officeWorker", "business", 1, new RequestCondition("office", 3)),
            new RequestRule("gym", "resident", "residential", 2, new RequestCondition("condo", 4)),
            new RequestRule("coworking", "officeWorker", "business", 2, new RequestCondition("office", 6)),
            new RequestRule("daycare", "resident", "residential", 3, new RequestCondition("condo", 8)),
            new RequestRule("restaurant", "officeWorker", "business", 3, new RequestCondition("office", 10)),
            new RequestRule("spa", "hotelGuest", "hotel", 3, new RequestCondition("suite", 3)),
            new RequestRule("medical-center", "officeWorker", "business", 3, new RequestCondition("office", 10)),
        };

        /// <summary>Visitors who stay a few days and judge part of the tower.</summary>
        public static readonly string[] StoryKinds = { "critic", "inspector", "influencer" };

        /// <summary>Game days a visit lasts.</summary>
        public const double StoryDays = 3;
        /// <summary>Chance in percent that a visitor comes on a Monday when none is visiting.</summary>
        public const double StoryWeeklyChancePercent = 50;
        /// <summary>Reputation a pleased critic or influencer adds.</summary>
        public const double StoryReputationGain = 10;
        /// <summary>Reputation a displeased critic or influencer takes away.</summary>
        public const double StoryReputationLoss = 6;
        /// <summary>The inspector is pleased while at most this share of graded units is graded poor, in percent.</summary>
        public const double StoryInspectorMaxPoorPercent = 20;
        /// <summary>Grant of a pleased inspector, by rating (index 1 to 6).</summary>
        public static readonly double[] StoryInspectorGrantByStars = { 0, 50000, 100000, 200000, 400000, 600000, 800000 };
        /// <summary>Fine of a displeased inspector, by rating (index 1 to 6).</summary>
        public static readonly double[] StoryInspectorFineByStars = { 0, 25000, 50000, 100000, 200000, 300000, 400000 };
        /// <summary>The influencer is pleased when food venues and shops averaged this many customers yesterday.</summary>
        public const double StoryInfluencerVisits = 35;

        public static ProgressState CreateProgress() => new ProgressState();
    }
}
