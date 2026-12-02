using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of news.ts. The news event type is `Shared.NewsEvent`.</summary>
    public static class News
    {
        /// <summary>
        /// The one way a notice leaves the engine (messages.md 2 and 4). Returns the news event to report,
        /// or nothing when the rate limit drops it; a dropped notice changes no state.
        /// </summary>
        public static List<NewsEvent> EmitNews(TowerState state, string key, NewsTarget? target = null)
        {
            var resolved = target ?? new NewsTarget();
            if (!NewsLimit.IsNewsAllowed(state.NewsSent, key, resolved, state.Step)) return new List<NewsEvent>();
            state.NewsSent = NewsLimit.RememberNews(state.NewsSent, key, resolved, state.Step);
            return new List<NewsEvent>
            {
                new NewsEvent
                {
                    Step = state.Step,
                    Key = key,
                    UnitId = resolved.UnitId,
                    Params = Notices.CopyParams(resolved.Params),
                },
            };
        }

        /// <summary>
        /// The balance notice for a change that took the balance from `balanceBefore` below zero.
        /// A charge with its own notice, such as the weekly upkeep, is passed as `ignoredCharge`.
        /// </summary>
        public static List<NewsEvent> BalanceNegativeNews(TowerState state, double balanceBefore, double ignoredCharge = 0)
        {
            if (balanceBefore < 0 || state.Money + ignoredCharge >= 0) return new List<NewsEvent>();
            return EmitNews(state, "news.balanceNegative");
        }
    }
}
