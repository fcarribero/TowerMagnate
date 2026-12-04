using System;
using System.Globalization;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>
    /// The date line of the top bar, cut into the pieces the HUD shows without making strings: the
    /// weekday, the day and month (<c>11 de noviembre</c>, one of 366 strings made once by
    /// <see cref="Build"/>), and <see cref="YearLead"/> before the year. The calendar is the
    /// engine's (calendar.ts): day 0 is Monday 1 January of year 1, Gregorian leap years.
    /// A day index is the whole number of days since step 0.
    /// </summary>
    public static class CalendarText
    {
        /// <summary>Clock.SecondsPerStep is 10, so 6 steps make a game minute.</summary>
        public const double StepsPerMinute = 6;
        public const double StepsPerDay = StepsPerMinute * MinutesPerDay;
        public const int MinutesPerDay = 24 * 60;
        public const int Saturday = 5;

        const int DaysPer400Years = 146_097;
        const int DaysPer100Years = 36_524;
        const int DaysPer4Years = 1_461;
        const int DaysPerYear = 365;
        const int DaysPerWeek = 7;

        const string WeekdayField = "{weekday}";
        const string DayField = "{day}";
        const string MonthField = "{month}";
        const string YearField = "{year}";

        static readonly int[] DaysInMonth = { 31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31 };

        /// <summary>Where each month starts in the 366 day lines, with 29 days for February.</summary>
        static readonly int[] LineOfMonth = { 0, 31, 60, 91, 121, 152, 182, 213, 244, 274, 305, 335 };

        static readonly string[] WeekdayKeys = KeysOf("calendar.weekday.", 0, 7);
        static readonly string[] WeekdayShortKeys = KeysOf("calendar.weekdayShort.", 0, 7);
        static readonly string[] MonthKeys = KeysOf("calendar.month.", 1, 12);

        static string[]? dayLines;
        static string? yearLead;

        /// <summary>The text between the month and the year in <c>ui.date</c> (<c>, año </c>).</summary>
        public static string YearLead => yearLead ?? throw NotBuilt();

        /// <summary>
        /// Makes the 366 day lines and the year lead from <c>ui.date</c> and the month names. Run
        /// once at startup, before <see cref="DayLine"/>.
        /// </summary>
        public static void Build(StringTable strings)
        {
            var template = strings.Get(StringKeys.Date);
            var weekdayEnd = FieldIndex(template, WeekdayField) + WeekdayField.Length;
            var monthStart = FieldIndex(template, MonthField);
            var monthEnd = monthStart + MonthField.Length;
            var yearStart = FieldIndex(template, YearField);
            FieldIndex(template, DayField);
            if (!(weekdayEnd <= monthStart && monthEnd <= yearStart))
            {
                throw new FormatException(StringKeys.Date + " must name the weekday, the day and month, then the year, in that order");
            }

            var dayPart = template.Substring(weekdayEnd, monthEnd - weekdayEnd).TrimStart();
            var lines = new string[366];
            for (var month = 0; month < 12; month += 1)
            {
                var monthName = strings.Get(MonthKeys[month]);
                var length = month == 1 ? 29 : DaysInMonth[month];
                for (var day = 1; day <= length; day += 1)
                {
                    lines[LineOfMonth[month] + day - 1] = dayPart
                        .Replace(DayField, day.ToString(CultureInfo.InvariantCulture))
                        .Replace(MonthField, monthName);
                }
            }
            dayLines = lines;
            yearLead = template.Substring(monthEnd, yearStart - monthEnd);
        }

        /// <summary>0 for Monday to 6 for Sunday.</summary>
        public static int WeekdayOf(int dayIndex) => dayIndex % DaysPerWeek;

        public static bool IsWeekend(int dayIndex) => WeekdayOf(dayIndex) >= Saturday;

        /// <summary><c>Lunes</c> for 0 to <c>Domingo</c> for 6.</summary>
        public static string Weekday(StringTable strings, int weekday) => strings.Get(WeekdayKeys[weekday]);

        /// <summary><c>Lun</c> for 0 to <c>Dom</c> for 6.</summary>
        public static string WeekdayAbbr(StringTable strings, int weekday) => strings.Get(WeekdayShortKeys[weekday]);

        /// <summary>The day and month of a day index (<c>11 de noviembre</c>); the same string each time.</summary>
        public static string DayLine(int dayIndex)
        {
            var lines = dayLines ?? throw NotBuilt();
            var (day, month) = DayAndMonth(dayIndex);
            return lines[LineOfMonth[month - 1] + day - 1];
        }

        /// <summary>The day of the month (1 to 31) and the month (1 to 12) of a day index.</summary>
        public static (int Day, int Month) DayAndMonth(int dayIndex)
        {
            if (dayIndex < 0) throw new ArgumentOutOfRangeException(nameof(dayIndex), dayIndex, "day index below 0");

            var remaining = dayIndex;
            var cycles400 = remaining / DaysPer400Years;
            remaining -= cycles400 * DaysPer400Years;
            // The fourth century of a cycle is one day longer, so its last day caps at 3.
            var centuries = Math.Min(remaining / DaysPer100Years, 3);
            remaining -= centuries * DaysPer100Years;
            var cycles4 = remaining / DaysPer4Years;
            remaining -= cycles4 * DaysPer4Years;
            // Same for the leap year that closes a 4-year cycle.
            var years = Math.Min(remaining / DaysPerYear, 3);
            remaining -= years * DaysPerYear;

            var year = 1 + cycles400 * 400 + centuries * 100 + cycles4 * 4 + years;
            var leap = year % 400 == 0 || (year % 100 != 0 && year % 4 == 0);
            var month = 0;
            while (true)
            {
                var length = month == 1 && leap ? 29 : DaysInMonth[month];
                if (remaining < length) break;
                remaining -= length;
                month += 1;
            }
            return (remaining + 1, month + 1);
        }

        /// <summary><c>enero</c> for 1 to <c>diciembre</c> for 12.</summary>
        public static string MonthName(StringTable strings, int month) => strings.Get(MonthKeys[month - 1]);

        static int FieldIndex(string template, string field)
        {
            var index = template.IndexOf(field, StringComparison.Ordinal);
            if (index < 0) throw new FormatException(StringKeys.Date + " has no " + field);
            return index;
        }

        static string[] KeysOf(string prefix, int first, int count)
        {
            var keys = new string[count];
            for (var index = 0; index < count; index += 1)
            {
                keys[index] = prefix + (first + index).ToString(CultureInfo.InvariantCulture);
            }
            return keys;
        }

        static InvalidOperationException NotBuilt() =>
            new InvalidOperationException("CalendarText.Build has not run");
    }
}
