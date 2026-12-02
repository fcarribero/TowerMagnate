using System;

namespace TowerMagnate.Engine
{
    public sealed class GameDate
    {
        /// <summary>Whole days since Monday 1 January of year 1.</summary>
        public double DayNumber { get; set; }
        public double Year { get; set; }
        /// <summary>1 for January, 12 for December.</summary>
        public double Month { get; set; }
        public double Day { get; set; }
        /// <summary>0 for Monday to 6 for Sunday.</summary>
        public double Weekday { get; set; }
        public bool IsWeekend { get; set; }
        public double Hour { get; set; }
        public double Minute { get; set; }
        public double Second { get; set; }
    }

    /// <summary>A calendar date and time; the TS optional hour, minute and second default to 0.</summary>
    public sealed class CalendarDateTime
    {
        public double Year { get; set; }
        public double Month { get; set; }
        public double Day { get; set; }
        public double Hour { get; set; }
        public double Minute { get; set; }
        public double Second { get; set; }
    }

    /// <summary>Port of calendar.ts. A weekday is a number from 0 (Monday) to 6 (Sunday).</summary>
    public static class Calendar
    {
        public const double StepsPerMinute = 60 / Clock.SecondsPerStep;
        public const double StepsPerHour = 60 * StepsPerMinute;
        public const double DaysPerWeek = 7;

        private const double DaysPer400Years = 146_097;
        private const double DaysPer100Years = 36_524;
        private const double DaysPer4Years = 1_461;
        private const double DaysPerYear = 365;

        private static readonly double[] DaysBeforeMonth = { 0, 31, 59, 90, 120, 151, 181, 212, 243, 273, 304, 334 };
        private static readonly double[] DaysInMonthTable = { 31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31 };

        public static class Weekdays
        {
            public const double Monday = 0;
            public const double Tuesday = 1;
            public const double Wednesday = 2;
            public const double Thursday = 3;
            public const double Friday = 4;
            public const double Saturday = 5;
            public const double Sunday = 6;
        }

        public static bool IsLeapYear(double year)
        {
            if (year % 400 == 0) return true;
            if (year % 100 == 0) return false;
            return year % 4 == 0;
        }

        public static double DaysInMonth(double year, double month)
        {
            if (month == 2 && IsLeapYear(year)) return 29;
            return TableAt(DaysInMonthTable, month - 1);
        }

        public static double WeekdayOfDay(double dayNumber) => dayNumber % DaysPerWeek;

        public static bool IsWeekendDay(double weekday) => weekday == Weekdays.Saturday || weekday == Weekdays.Sunday;

        public static GameDate DateOfStep(double step)
        {
            AssertStep(step);
            var dayNumber = Math.Floor(step / Clock.StepsPerDay);
            var secondOfDay = (step % Clock.StepsPerDay) * Clock.SecondsPerStep;
            CivilDateOfDay(dayNumber, out var year, out var month, out var day);
            var weekday = WeekdayOfDay(dayNumber);
            return new GameDate
            {
                DayNumber = dayNumber,
                Year = year,
                Month = month,
                Day = day,
                Weekday = weekday,
                IsWeekend = IsWeekendDay(weekday),
                Hour = Math.Floor(secondOfDay / 3600),
                Minute = Math.Floor((secondOfDay % 3600) / 60),
                Second = secondOfDay % 60,
            };
        }

        public static double StepOfDate(CalendarDateTime date)
        {
            AssertDate(date.Year, date.Month, date.Day);
            AssertTime(date.Hour, date.Minute, date.Second);
            var dayNumber = DayOfCivilDate(date.Year, date.Month, date.Day);
            var secondOfDay = date.Hour * 3600 + date.Minute * 60 + date.Second;
            return dayNumber * Clock.StepsPerDay + secondOfDay / Clock.SecondsPerStep;
        }

        /// <summary>A JS array read with `?? 0` for an index outside the table.</summary>
        private static double TableAt(double[] table, double index) =>
            JsMath.IsInteger(index) && index >= 0 && index < table.Length ? table[(int)index] : 0;

        private static void CivilDateOfDay(double dayNumber, out double year, out double month, out double day)
        {
            var remaining = dayNumber;

            var cycles400 = Math.Floor(remaining / DaysPer400Years);
            remaining -= cycles400 * DaysPer400Years;

            // The fourth century of a cycle is one day longer, so its last day caps at 3.
            var centuries = Math.Min(Math.Floor(remaining / DaysPer100Years), 3);
            remaining -= centuries * DaysPer100Years;

            var cycles4 = Math.Floor(remaining / DaysPer4Years);
            remaining -= cycles4 * DaysPer4Years;

            // Same for the leap year that closes a 4-year cycle.
            var years = Math.Min(Math.Floor(remaining / DaysPerYear), 3);
            remaining -= years * DaysPerYear;

            year = 1 + cycles400 * 400 + centuries * 100 + cycles4 * 4 + years;
            month = 1;
            while (remaining >= DaysInMonth(year, month))
            {
                remaining -= DaysInMonth(year, month);
                month += 1;
            }
            day = remaining + 1;
        }

        private static double DayOfCivilDate(double year, double month, double day)
        {
            var previousYears = year - 1;
            var leapDaysBefore =
                Math.Floor(previousYears / 4) -
                Math.Floor(previousYears / 100) +
                Math.Floor(previousYears / 400);
            var leapDayThisYear = month > 2 && IsLeapYear(year) ? 1 : 0;
            return
                previousYears * DaysPerYear +
                leapDaysBefore +
                TableAt(DaysBeforeMonth, month - 1) +
                leapDayThisYear +
                day -
                1;
        }

        private static void AssertStep(double step)
        {
            if (!JsMath.IsSafeInteger(step) || step < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(step), "Step must be a non-negative integer, got " + JsNumber.ToJsString(step));
            }
        }

        private static void AssertDate(double year, double month, double day)
        {
            var valid =
                JsMath.IsInteger(year) &&
                year >= 1 &&
                JsMath.IsInteger(month) &&
                month >= 1 &&
                month <= 12 &&
                JsMath.IsInteger(day) &&
                day >= 1 &&
                day <= DaysInMonth(year, month);
            if (!valid)
            {
                throw new ArgumentOutOfRangeException(nameof(year), "Invalid calendar date " + JsNumber.ToJsString(year) + "-" + JsNumber.ToJsString(month) + "-" + JsNumber.ToJsString(day));
            }
        }

        private static void AssertTime(double hour, double minute, double second)
        {
            var valid =
                JsMath.IsInteger(hour) &&
                hour >= 0 &&
                hour < 24 &&
                JsMath.IsInteger(minute) &&
                minute >= 0 &&
                minute < 60 &&
                JsMath.IsInteger(second) &&
                second >= 0 &&
                second < 60 &&
                second % Clock.SecondsPerStep == 0;
            if (!valid)
            {
                throw new ArgumentOutOfRangeException(nameof(hour), "Invalid time of day " + JsNumber.ToJsString(hour) + ":" + JsNumber.ToJsString(minute) + ":" + JsNumber.ToJsString(second));
            }
        }
    }
}
