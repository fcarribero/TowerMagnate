using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>
    /// The engine events a player's screen turns into news (client-events.ts, notice-params.ts and
    /// noticeText.ts): the text of a news line and its weekday and time stamp.
    /// </summary>
    public static class ClientEvents
    {
        /// <summary>The key of a decision that ran out of time. The server's line carries the raw choice; the web words it from the decision's kind instead.</summary>
        const string DecisionDefault = StringKeys.NewsDecisionDefault;

        /// <summary>
        /// False for the news the client words itself (useNotices.ts isServerNotice): a stored or live
        /// <c>news.decisionDefault</c> is dropped, so Avisos does not show it twice.
        /// </summary>
        public static bool IsServerNotice(string key) => !string.Equals(key, DecisionDefault, StringComparison.Ordinal);

        /// <summary>
        /// The notice for a news event; null for every other event, and for the news the client words
        /// itself. <paramref name="step"/> is the step the stamp shows.
        /// </summary>
        public static Notice? ToNotice(EngineEvent e, double step, StringTable strings)
        {
            if (!(e is NewsEvent news) || !IsServerNotice(news.Key)) return null;
            var texts = NoticesQuery.ParamTexts(news.Params);
            return Make(null, news.Key, texts, step, news.UnitId, IsAlert(news.Key), strings);
        }

        /// <summary>The notice for one the tower stored (the saved notices that seed Avisos).</summary>
        public static Notice FromStored(StoredNotice stored, StringTable strings) =>
            Make(stored.Id, stored.Key, stored.Params, stored.Step, stored.UnitId, stored.Alert, strings);

        internal static Notice Make(string? id, string key, IReadOnlyDictionary<string, string> texts, double step, string? unitId, bool alert, StringTable strings) =>
            new Notice
            {
                Id = id,
                Key = key,
                Text = NoticeText.Body(strings, key, texts),
                Stamp = NoticeText.Stamp(strings, step),
                Alert = alert,
                UnitId = unitId,
                Step = step,
            };

        /// <summary>noticeModel.ts isAlertKey: the news rules marked as alerts.</summary>
        internal static bool IsAlert(string key) =>
            NewsRules.Rules.TryGetValue(key, out var rule) && rule != null && rule.Alert;
    }
}
