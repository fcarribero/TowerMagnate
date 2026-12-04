using System;
using System.Collections.Generic;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>The words of a notice (noticeText.ts).</summary>
    public static class NoticeText
    {
        /// <summary>The weekday and game time of a step, such as <c>Lun 08:30</c>.</summary>
        public static string Stamp(StringTable strings, double step)
        {
            var weekday = CalendarText.WeekdayOf((int)Math.Floor(step / CalendarText.StepsPerDay));
            return CalendarText.WeekdayAbbr(strings, weekday) + " " + UiFormat.Time(step);
        }

        /// <summary>The text of a news key with its params filled in; the key itself when the table has no text for it.</summary>
        public static string Body(StringTable strings, string key, IReadOnlyDictionary<string, string> texts)
        {
            if (!strings.Has(key)) return key;
            var values = new (string Name, string Value)[texts.Count];
            var index = 0;
            foreach (var pair in texts) values[index++] = (pair.Key, pair.Value);
            return strings.Format(key, values);
        }
    }
}
