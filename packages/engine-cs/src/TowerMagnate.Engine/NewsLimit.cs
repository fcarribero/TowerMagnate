using System;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>What a notice is about, for the scope of its key (messages.md 4).</summary>
    public sealed class NewsTarget
    {
        public string? UnitId { get; set; }
        public NoticeParams? Params { get; set; }
        public string? EventId { get; set; }
    }

    /// <summary>Port of news-limit.ts. The news memory is a record of the step each slot was last sent at.</summary>
    public static class NewsLimit
    {
        /// <summary>The scope value of a notice: one string per tower, unit, level or event.</summary>
        public static string NewsScopeValue(string key, NewsTarget target)
        {
            switch (NewsRules.Rules[key].Scope)
            {
                case "tower":
                    return "tower";
                case "unit":
                    return "unit:" + (target.UnitId ?? "");
                case "level":
                    return "level:" + (target.Params?.Level != null ? JsNumber.ToJsString(target.Params.Level.Value) : "");
                case "event":
                    return "event:" + (target.EventId ?? "");
                default:
                    throw new InvalidOperationException("Unknown news scope " + NewsRules.Rules[key].Scope);
            }
        }

        public static string NewsSlot(string key, NewsTarget target) => key + "|" + NewsScopeValue(key, target);

        private static double DayOf(double step) => Math.Floor(step / Clock.StepsPerDay);

        /// <summary>False when the same key and scope value went out less than the gap ago, or today for daily keys.</summary>
        public static bool IsNewsAllowed(JsRecord<double> memory, string key, NewsTarget target, double step)
        {
            if (!memory.TryGetValue(NewsSlot(key, target), out var last)) return true;
            var rule = NewsRules.Rules[key];
            if (step - last < rule.MinGapMinutes * Calendar.StepsPerMinute) return false;
            return !rule.OncePerDay || DayOf(last) != DayOf(step);
        }

        /// <summary>The memory with this notice recorded, minus slots older than a day, which hold nothing back.</summary>
        public static JsRecord<double> RememberNews(JsRecord<double> memory, string key, NewsTarget target, double step)
        {
            var kept = new JsRecord<double>();
            foreach (var entry in memory.Entries)
            {
                if (step - entry.Value < Clock.StepsPerDay) kept.Set(entry.Key, entry.Value);
            }
            kept.Set(NewsSlot(key, target), step);
            return kept;
        }
    }
}
