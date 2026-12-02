using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>Port of notices.ts.</summary>
    public static class Notices
    {
        /// <summary>Copies the values a news text fills in. TS spreads the object: `{ ...params }`.</summary>
        internal static NoticeParams CopyParams(NoticeParams? source) =>
            source == null
                ? new NoticeParams()
                : new NoticeParams { Level = source.Level, Amount = source.Amount, N = source.N, M = source.M, Option = source.Option };

        /// <summary>Keeps the news of a step as notices, so a client that connects later still sees them.</summary>
        public static void RecordNotices(TowerState state, IEnumerable<EngineEvent> events)
        {
            foreach (var engineEvent in events)
            {
                if (!(engineEvent is NewsEvent news)) continue;
                double sameStep = 0;
                foreach (var existing in state.Notices)
                {
                    if (existing.Step == news.Step) sameStep += 1;
                }
                var notice = new Notice
                {
                    Id = "n" + JsNumber.ToJsString(news.Step) + "." + JsNumber.ToJsString(sameStep),
                    Step = news.Step,
                    Key = news.Key,
                    UnitId = news.UnitId,
                    Params = CopyParams(news.Params),
                };
                state.Notices.Add(notice);
            }
            var excess = (int)Math.Max(0, state.Notices.Count - Balance.NoticesKept);
            state.Notices.RemoveRange(0, excess);
        }
    }
}
