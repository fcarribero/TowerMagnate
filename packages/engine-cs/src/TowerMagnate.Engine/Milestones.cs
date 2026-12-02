using System;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of milestones.ts.</summary>
    public static class Milestones
    {
        private static readonly JsRecord<string> MilestoneNews = CreateMilestoneNews();

        private static JsRecord<string> CreateMilestoneNews()
        {
            var news = new JsRecord<string>();
            news.Set("office", "news.milestoneOffice");
            news.Set("condo", "news.milestoneCondo");
            news.Set("hotel", "news.milestoneHotel");
            news.Set("food", "news.milestoneFood");
            news.Set("shop", "news.milestoneShop");
            return news;
        }

        /// <summary>The tower's progress, created on first use.</summary>
        public static ProgressState ProgressOf(TowerState state)
        {
            state.Progress ??= Shared.Progress.CreateProgress();
            return state.Progress;
        }

        /// <summary>Built units of each milestone family. Sites under construction do not count.</summary>
        public static JsRecord<double> MilestoneCounts(TowerState state)
        {
            var counts = new JsRecord<double>();
            foreach (var group in Shared.Progress.MilestoneGroups) counts.Set(group, 0);
            foreach (var unit in state.Units.Values)
            {
                var group = Shared.Progress.MilestoneGroupOf(unit.Type);
                if (group != null) counts.Set(group, counts[group] + 1);
            }
            return counts;
        }

        private static double ReachedTier(TowerState state, string group) =>
            state.Progress != null && state.Progress.Milestones.TryGetValue(group, out var tier) ? tier : 0;

        /// <summary>`amount` with the milestone bonus of the unit type's family, rounded down.</summary>
        public static double WithMilestoneBonus(TowerState state, string type, double amount)
        {
            var group = Shared.Progress.MilestoneGroupOf(type);
            if (group == null || amount <= 0) return amount;
            var percent = Shared.Progress.MilestoneBonusPercent(ReachedTier(state, group));
            return percent == 0 ? amount : Math.Floor(amount * (100 + percent) / 100);
        }

        /// <summary>
        /// Once a game minute, a family whose built units meet a higher threshold than before reaches
        /// that tier for good, and a notice names the count and the new bonus.
        /// </summary>
        public static void MilestoneSystem(StepContext context)
        {
            var state = context.State;
            if (state.Step % Calendar.StepsPerMinute != 0) return;
            var counts = MilestoneCounts(state);
            foreach (var group in Shared.Progress.MilestoneGroups)
            {
                var reached = ReachedTier(state, group);
                var tier = Shared.Progress.MilestoneTierFor(counts[group]);
                if (tier <= reached) continue;
                var thresholds = Shared.Progress.MilestoneThresholds;
                var index = (int)tier - 1;
                var news = News.EmitNews(state, MilestoneNews[group], new NewsTarget
                {
                    Params = new NoticeParams
                    {
                        N = index >= 0 && index < thresholds.Length ? thresholds[index] : 0,
                        M = Shared.Progress.MilestoneBonusPercent(tier),
                    },
                });
                // A notice held back by the rate limit leaves the tier for a later minute, so none goes unsaid.
                if (news.Count == 0) continue;
                ProgressOf(state).Milestones.Set(group, tier);
                context.Events.AddRange(news);
            }
        }
    }
}
