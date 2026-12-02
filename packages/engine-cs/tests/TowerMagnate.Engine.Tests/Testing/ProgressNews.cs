using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>
    /// Port of testing/progress-news.ts. Notices of the meta progress systems (milestones, contracts,
    /// awards, requests, visits, loans and the morning report). Tests of older systems leave them out
    /// so they keep checking their own news.
    /// </summary>
    internal static class ProgressNews
    {
        private static readonly Regex Pattern =
            new Regex("^news\\.(milestone|contract|awards|request|story|loan|morningReport|report)[A-Z]");

        public static bool IsProgressNews(string key) => Pattern.IsMatch(key) || key == "news.morningReport";

        /// <summary>The events without the meta progress notices.</summary>
        public static List<EngineEvent> WithoutProgressNews(IEnumerable<EngineEvent> events) =>
            events.Where(engineEvent => !(engineEvent is NewsEvent news) || !IsProgressNews(news.Key)).ToList();

        /// <summary>The keys of the news events, in order.</summary>
        public static List<string> NewsKeys(IEnumerable<EngineEvent> events) =>
            events.OfType<NewsEvent>().Select(news => news.Key).ToList();
    }
}
