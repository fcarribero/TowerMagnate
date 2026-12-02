using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of awards.ts.</summary>
    public static class Awards
    {
        private static readonly IReadOnlyDictionary<string, string> SegmentOfAward = new Dictionary<string, string>
        {
            ["hotel"] = "hotel",
            ["business"] = "business",
            ["housing"] = "residential",
        };

        private static double ByStars(double[] table, double stars) =>
            JsMath.IsInteger(stars) && stars >= 0 && stars < table.Length ? table[(int)stars] : 0;

        /// <summary>The awards the tower earned over the month that just ended, in AWARD_IDS order.</summary>
        public static List<string> MonthAwards(TowerState state, double population)
        {
            var month = state.Progress?.Month;
            return Shared.Progress.AwardIds.Where(award =>
            {
                if (SegmentOfAward.TryGetValue(award, out var segment))
                {
                    return Reputation.ReputationOf(state, segment) >= Shared.Progress.AwardReputationNeeded;
                }
                if (award == "growth")
                {
                    if (month == null) return false;
                    var gained = population - month.StartPopulation;
                    return gained >= Shared.Progress.AwardGrowthMinPeople &&
                        gained * 100 >= month.StartPopulation * Shared.Progress.AwardGrowthPercent;
                }
                return month != null && month.Net > 0;
            }).ToList();
        }

        private static void HoldCeremony(StepContext context, double population)
        {
            var state = context.State;
            var won = MonthAwards(state, population);
            var prize = ByStars(Shared.Progress.AwardPrizeByStars, state.Stars);
            double paid = 0;
            foreach (var award in won)
            {
                paid += Money.CreditMoney(state, "events", prize);
                if (SegmentOfAward.TryGetValue(award, out var segment)) Reputation.AddReputation(state, segment, Shared.Progress.AwardReputation);
            }
            var date = Calendar.DateOfStep(state.Step - 1);
            var progress = Milestones.ProgressOf(state);
            progress.LastAwards = new AwardsResult { Year = date.Year, Month = date.Month, Won = won };
            progress.AwardsWon = (progress.AwardsWon ?? 0) + won.Count;
            context.Events.AddRange(won.Count > 0
                ? News.EmitNews(state, "news.awardsWon", new NewsTarget { Params = new NoticeParams { N = won.Count, Amount = paid } })
                : News.EmitNews(state, "news.awardsNone"));
        }

        /// <summary>
        /// Every day at 00:00 yesterday's result adds to the month. On the first of a month the awards of
        /// the month that ended are handed out and a new month starts from today's population.
        /// </summary>
        public static readonly ScheduledHook AwardsHook = new ScheduledHook(
            "awards",
            HookSchedule.EveryDay(0, 0),
            (context, _) =>
            {
                var state = context.State;
                var progress = Milestones.ProgressOf(state);
                var yesterday = state.Ledger.Yesterday;
                if (progress.Month != null && yesterday != null)
                {
                    progress.Month = new MonthRecord
                    {
                        StartPopulation = progress.Month.StartPopulation,
                        Net = progress.Month.Net + yesterday.Income + yesterday.Expense,
                    };
                }
                if (Calendar.DateOfStep(state.Step).Day != 1 && progress.Month != null) return;
                var population = Population.PopulationOf(state).Total;
                if (progress.Month != null) HoldCeremony(context, population);
                progress.Month = new MonthRecord { StartPopulation = population, Net = 0 };
            });
    }
}
