using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TowerMagnate.Engine;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>The step after the current rank (starsModel.ts NextStep).</summary>
    public readonly struct StarsNextStep
    {
        public StarsNextStep(string titleKey, int? rank, string requirementKey, int targetPopulation)
        {
            TitleKey = titleKey;
            Rank = rank;
            RequirementKey = requirementKey;
            TargetPopulation = targetPopulation;
        }

        public string TitleKey { get; }

        /// <summary>The next rank in stars, or null when the next rank is Torre.</summary>
        public int? Rank { get; }

        /// <summary>The <c>stars.req.*</c> key that lists everything the step needs.</summary>
        public string RequirementKey { get; }

        public int TargetPopulation { get; }
    }

    /// <summary>One line of the next-star checklist (starsModel.ts ChecklistItem): a key, its parameters and whether it is met.</summary>
    public readonly struct StarsChecklistItem
    {
        public StarsChecklistItem(string id, string key, (string Name, string Value)[] parameters, bool met)
        {
            Id = id;
            Key = key;
            Params = parameters;
            Met = met;
        }

        /// <summary>"population" or the requirement id, such as "security".</summary>
        public string Id { get; }

        public string Key { get; }

        public (string Name, string Value)[] Params { get; }

        public bool Met { get; }
    }

    /// <summary>A requirement line of the Estrellas window, filled in.</summary>
    public sealed class StarsCheckLine
    {
        public string Id = "";
        public string Text = "";
        public bool Met;
    }

    /// <summary>A segment of the Reputación list: its name, the 0 to 100 value for the bar and its level word.</summary>
    public sealed class StarsReputationLine
    {
        public string Segment = "";
        public string Name = "";
        public int Value;
        public string Level = "";
    }

    /// <summary>A line of the Hitos list, keyed by its milestone group.</summary>
    public sealed class StarsMilestoneLine
    {
        public string Group = "";
        public string Text = "";
    }

    /// <summary>What the Estrellas window shows, every text filled in.</summary>
    public sealed class StarsView
    {
        public string Current = "";

        /// <summary>True at Torre: the window shows <see cref="MaxText"/> and no next step.</summary>
        public bool IsTop;

        public string MaxText = "";

        /// <summary>"Para 4 estrellas:" or "Para el rango Torre:"; empty at Torre.</summary>
        public string NextTitle = "";

        /// <summary>The <c>stars.req.*</c> text of the next step; empty at Torre.</summary>
        public string Requirement = "";

        public int TargetPopulation;

        /// <summary>Share of the target population reached, 0 to 1.</summary>
        public double Progress;

        /// <summary>"Población 120 de 300"; empty at Torre.</summary>
        public string PopulationText = "";

        /// <summary>The next step's requirements besides population (the bar shows it), met or not.</summary>
        public readonly List<StarsCheckLine> Checklist = new List<StarsCheckLine>();

        public readonly List<StarsReputationLine> Reputation = new List<StarsReputationLine>();

        public readonly List<StarsMilestoneLine> Milestones = new List<StarsMilestoneLine>();
    }

    /// <summary>
    /// The Estrellas window (ui.md 6.8, the web's starsModel.ts and StarsWindow.tsx): the current
    /// rank, the next step with its <c>stars.req.*</c> text, the population bar and the checklist
    /// of the next step's requirements, or the top-rank line at Torre; then the reputation of each
    /// segment and the milestone lines when the goals block is given. Reads the UI state blocks
    /// only; the requirement ids and whether each is met come from the status block.
    /// </summary>
    public static class StarsModel
    {
        public const int TowerRank = 6;
        public const string RequirementPrefix = "stars.req.";
        public const string CheckPrefix = "stars.check.";
        public const string GroupPrefix = "window.stars.group.";
        public const string SegmentPrefix = "window.stars.reputation.segment.";
        public const string LevelPrefix = "window.stars.reputation.level.";

        /// <summary>The lines of the stars block's hover text (StatusPanel.tsx StarsButton).</summary>
        public const string BarTitleKey = "stars.bar.title";
        public const string BarReadyKey = "stars.bar.ready";
        public const string BarMissingKey = "stars.bar.missing";

        /// <summary>The id of the checklist's population line.</summary>
        public const string PopulationId = "population";

        /// <summary>starsModel.ts currentRankLabel.</summary>
        public static string CurrentRankKey(int stars)
        {
            if (stars == TowerRank) return StringKeys.StarsCurrentTower;
            return stars == 1 ? StringKeys.StarsCurrentOne : StringKeys.StarsCurrent;
        }

        /// <summary>Population needed to rise from <paramref name="stars"/> (1 to 5) to the next rank.</summary>
        public static int TargetPopulation(int stars) =>
            (int)Balance.StarPopulationThresholds[stars.ToString(CultureInfo.InvariantCulture)];

        /// <summary>starsModel.ts starsView's next step: null at Torre.</summary>
        public static StarsNextStep? NextStep(int stars)
        {
            if (stars == TowerRank) return null;
            var target = TargetPopulation(stars);
            if (stars == TowerRank - 1) return new StarsNextStep(StringKeys.StarsNextTower, null, StringKeys.StarsRequirementTower, target);
            var rank = stars + 1;
            return new StarsNextStep(StringKeys.StarsNext, rank, RequirementPrefix + rank.ToString(CultureInfo.InvariantCulture), target);
        }

        /// <summary>starsModel.ts populationProgress: share of the target reached, from 0 to 1.</summary>
        public static double PopulationProgress(double population, double target) => Math.Min(1, Math.Max(0, population / target));

        /// <summary>
        /// starsModel.ts nextStarChecklist: the population line, capped at the target, then each
        /// requirement with whether the tower meets it now. Empty at Torre.
        /// </summary>
        public static List<StarsChecklistItem> Checklist(int stars, long population, IReadOnlyList<(string Requirement, bool Met)> requirements,
            Func<long, string> formatCount)
        {
            var items = new List<StarsChecklistItem>();
            if (stars == TowerRank) return items;
            var target = TargetPopulation(stars);
            items.Add(new StarsChecklistItem(PopulationId, StringKeys.StarsCheckPopulation,
                new[] { ("n", formatCount(Math.Min(population, target))), ("target", formatCount(target)) }, population >= target));
            foreach (var (requirement, met) in requirements)
            {
                items.Add(new StarsChecklistItem(requirement, CheckPrefix + requirement, Array.Empty<(string, string)>(), met));
            }
            return items;
        }

        /// <summary>
        /// StatusPanel.tsx StarsButton's title: the current rank; below Torre, then the count of the
        /// next star's checklist lines met and the lines still missing, or that all is ready.
        /// </summary>
        public static string BlockTitle(StringTable strings, StatusBlock status, long population)
        {
            if (strings == null) throw new ArgumentNullException(nameof(strings));
            if (status == null) throw new ArgumentNullException(nameof(status));
            var stars = status.TowerRank ? TowerRank : Math.Max(1, Math.Min(TowerRank, status.Stars));
            var rank = strings.Format(CurrentRankKey(stars), ("n", stars.ToString(CultureInfo.InvariantCulture)));
            var items = Checklist(stars, population, Requirements(status), value => UiFormat.Count(value));
            if (items.Count == 0) return rank;
            var done = 0;
            var missing = new StringBuilder();
            foreach (var item in items)
            {
                if (item.Met)
                {
                    done++;
                    continue;
                }
                if (missing.Length > 0) missing.Append(", ");
                missing.Append(strings.Format(item.Key, item.Params));
            }
            var title = strings.Format(BarTitleKey, ("done", done.ToString(CultureInfo.InvariantCulture)),
                ("total", items.Count.ToString(CultureInfo.InvariantCulture)));
            var last = missing.Length == 0 ? strings.Get(BarReadyKey) : strings.Format(BarMissingKey, ("list", missing.ToString()));
            return rank + "\n" + title + "\n" + last;
        }

        /// <summary>The requirements of the status block's next step, each with whether it is met.</summary>
        public static List<(string Requirement, bool Met)> Requirements(StatusBlock status)
        {
            var result = new List<(string, bool)>(status.NextStarRequirements.Count);
            foreach (var requirement in status.NextStarRequirements) result.Add((requirement, !status.MissingRequirements.Contains(requirement)));
            return result;
        }

        /// <summary>
        /// starsModel.ts milestoneLines: a family's built units against its next threshold and the
        /// bonus it already earned, or the top bonus once the last threshold is met.
        /// </summary>
        public static string MilestoneText(StringTable strings, MilestoneEntry milestone)
        {
            var name = strings.Get(GroupPrefix + milestone.Group);
            var count = milestone.Count.ToString(CultureInfo.InvariantCulture);
            var bonus = JsNumber.ToJsString(Progress.MilestoneBonusPercent(milestone.Tier));
            var thresholds = Progress.MilestoneThresholds;
            if (milestone.Tier >= thresholds.Length)
                return strings.Format(StringKeys.StarsMilestoneMax, ("name", name), ("count", count), ("bonus", bonus));
            return strings.Format(StringKeys.StarsMilestone, ("name", name), ("count", count),
                ("next", JsNumber.ToJsString(thresholds[Math.Max(0, milestone.Tier)])), ("bonus", bonus));
        }

        /// <summary>The window without the reputation and milestone lists.</summary>
        public static StarsView Build(StatusBlock status, int population, StringTable strings) => Build(status, null, population, strings);

        /// <summary>The whole window; <paramref name="goals"/> fills the reputation and milestone lists.</summary>
        public static StarsView Build(StatusBlock status, GoalsBlock? goals, int population, StringTable strings)
        {
            if (status == null) throw new ArgumentNullException(nameof(status));
            if (strings == null) throw new ArgumentNullException(nameof(strings));
            var stars = status.TowerRank ? TowerRank : Math.Max(1, Math.Min(TowerRank, status.Stars));
            var view = new StarsView();
            var currentKey = CurrentRankKey(stars);
            view.Current = currentKey == StringKeys.StarsCurrent
                ? strings.Format(currentKey, ("n", stars.ToString(CultureInfo.InvariantCulture)))
                : strings.Get(currentKey);
            var next = NextStep(stars);
            if (next == null)
            {
                view.IsTop = true;
                view.MaxText = strings.Get(StringKeys.StarsMax);
            }
            else
            {
                var step = next.Value;
                view.NextTitle = step.Rank.HasValue
                    ? strings.Format(step.TitleKey, ("n", step.Rank.Value.ToString(CultureInfo.InvariantCulture)))
                    : strings.Get(step.TitleKey);
                view.Requirement = strings.Get(step.RequirementKey);
                view.TargetPopulation = step.TargetPopulation;
                view.Progress = PopulationProgress(population, step.TargetPopulation);
                view.PopulationText = strings.Format(StringKeys.StarsPopulation,
                    ("n", UiFormat.Count(population)), ("target", UiFormat.Count(step.TargetPopulation)));
                var items = Checklist(stars, population, Requirements(status), value => UiFormat.Count(value));
                // The bar above already shows the population.
                for (var index = 1; index < items.Count; index++)
                {
                    var item = items[index];
                    view.Checklist.Add(new StarsCheckLine { Id = item.Id, Text = strings.Get(item.Key), Met = item.Met });
                }
            }
            if (goals != null)
            {
                foreach (var entry in goals.Reputation)
                {
                    view.Reputation.Add(new StarsReputationLine
                    {
                        Segment = entry.Segment,
                        Name = strings.Get(SegmentPrefix + entry.Segment),
                        Value = Math.Max(0, Math.Min(100, entry.Value)),
                        Level = strings.Get(LevelPrefix + JsNumber.ToJsString(Progress.ReputationLevelOf(entry.Value))),
                    });
                }
                foreach (var milestone in goals.Milestones)
                    view.Milestones.Add(new StarsMilestoneLine { Group = milestone.Group, Text = MilestoneText(strings, milestone) });
            }
            return view;
        }
    }
}
