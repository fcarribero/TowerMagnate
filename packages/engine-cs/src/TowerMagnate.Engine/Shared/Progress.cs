using System;
using System.Collections.Generic;
using System.Linq;

namespace TowerMagnate.Engine.Shared
{
    /// <summary>
    /// Port of the milestone and reputation parts of progress.ts, and createProgress, plus the loan
    /// limits and step that the loan commands read (Task 11). The contract, award, request and story
    /// constants come with their modules (Task 14).
    /// </summary>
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

        /// <summary>The most the tower may owe, by its rating (index 1 to 6).</summary>
        public static readonly double[] LoanLimitByStars = { 0, 1000000, 2000000, 4000000, 8000000, 12000000, 16000000 };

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

        public static ProgressState CreateProgress() => new ProgressState();
    }
}
