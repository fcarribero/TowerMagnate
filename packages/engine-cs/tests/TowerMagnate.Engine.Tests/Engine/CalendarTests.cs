using System;
using System.Collections.Generic;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    public class CalendarTests
    {
        // Weekday of 1 January (0 = Monday) from a proleptic Gregorian calendar tool.
        public static IEnumerable<object[]> JanuaryFirstWeekdays()
        {
            var rows = new double[][]
            {
                new double[] { 1, 0 }, new double[] { 26, 3 }, new double[] { 51, 6 }, new double[] { 76, 2 },
                new double[] { 100, 4 }, new double[] { 101, 5 }, new double[] { 126, 1 }, new double[] { 151, 4 },
                new double[] { 176, 0 }, new double[] { 201, 3 }, new double[] { 226, 6 }, new double[] { 251, 2 },
                new double[] { 276, 5 }, new double[] { 301, 1 }, new double[] { 326, 4 }, new double[] { 351, 0 },
                new double[] { 376, 3 }, new double[] { 400, 5 }, new double[] { 401, 0 }, new double[] { 426, 3 },
                new double[] { 451, 6 }, new double[] { 476, 2 }, new double[] { 501, 5 }, new double[] { 526, 1 },
                new double[] { 551, 4 }, new double[] { 576, 0 }, new double[] { 601, 3 }, new double[] { 626, 6 },
                new double[] { 651, 2 }, new double[] { 676, 5 }, new double[] { 701, 1 }, new double[] { 726, 4 },
                new double[] { 751, 0 }, new double[] { 776, 3 }, new double[] { 801, 0 }, new double[] { 826, 3 },
                new double[] { 851, 6 }, new double[] { 876, 2 }, new double[] { 901, 5 }, new double[] { 926, 1 },
                new double[] { 951, 4 }, new double[] { 976, 0 }, new double[] { 1000, 2 }, new double[] { 1001, 3 },
            };
            foreach (var row in rows) yield return new object[] { row[0], row[1] };
        }

        // [year, month, day, weekday, days since 0001-01-01] from the same tool.
        public static IEnumerable<object[]> KnownDates()
        {
            var rows = new double[][]
            {
                new double[] { 999, 12, 31, 1, 364_876 },
                new double[] { 1000, 1, 1, 2, 364_877 },
                new double[] { 1582, 10, 15, 4, 577_735 },
                new double[] { 1776, 7, 4, 3, 648_490 },
                new double[] { 1900, 3, 1, 3, 693_654 },
                new double[] { 1969, 7, 20, 6, 718_997 },
                new double[] { 2000, 2, 29, 1, 730_178 },
                new double[] { 2024, 12, 24, 1, 739_243 },
                new double[] { 2026, 11, 13, 4, 739_932 },
            };
            foreach (var row in rows) yield return new object[] { row[0], row[1], row[2], row[3], row[4] };
        }

        private static bool IsNextDay(GameDate previous, GameDate current)
        {
            var weekdayAdvances = current.Weekday == (previous.Weekday + 1) % 7;
            var monthEnded = previous.Day == Calendar.DaysInMonth(previous.Year, previous.Month);
            if (!monthEnded)
            {
                return weekdayAdvances && current.Day == previous.Day + 1 && current.Month == previous.Month;
            }
            var yearEnded = previous.Month == 12;
            var expectedMonth = yearEnded ? 1 : previous.Month + 1;
            var expectedYear = yearEnded ? previous.Year + 1 : previous.Year;
            return weekdayAdvances && current.Day == 1 && current.Month == expectedMonth && current.Year == expectedYear;
        }

        private static void AssertDate(GameDate date, double? year = null, double? month = null, double? day = null,
            double? hour = null, double? minute = null, double? second = null)
        {
            if (year != null) Assert.Equal(year, date.Year);
            if (month != null) Assert.Equal(month, date.Month);
            if (day != null) Assert.Equal(day, date.Day);
            if (hour != null) Assert.Equal(hour, date.Hour);
            if (minute != null) Assert.Equal(minute, date.Minute);
            if (second != null) Assert.Equal(second, date.Second);
        }

        [Fact(DisplayName = "starts on Monday 1 January of year 1 at midnight")]
        public void StartsOnMonday()
        {
            var date = Calendar.DateOfStep(0);
            Assert.Equal(0, date.DayNumber);
            Assert.Equal(1, date.Year);
            Assert.Equal(1, date.Month);
            Assert.Equal(1, date.Day);
            Assert.Equal(Calendar.Weekdays.Monday, date.Weekday);
            Assert.False(date.IsWeekend);
            Assert.Equal(0, date.Hour);
            Assert.Equal(0, date.Minute);
            Assert.Equal(0, date.Second);
        }

        [Fact(DisplayName = "reaches Tuesday 2 January after 8640 steps")]
        public void ReachesTuesday()
        {
            var date = Calendar.DateOfStep(8_640);
            Assert.Equal(new double[] { 1, 1, 2, Calendar.Weekdays.Tuesday }, new[] { date.Year, date.Month, date.Day, date.Weekday });
            Assert.Equal(new double[] { 0, 0 }, new[] { date.Hour, date.Minute });
        }

        [Fact(DisplayName = "counts 360 steps per hour and 6 per minute")]
        public void StepsPerHourAndMinute()
        {
            Assert.Equal(360, Calendar.StepsPerHour);
            Assert.Equal(6, Calendar.StepsPerMinute);
            Assert.Equal(1, Calendar.DateOfStep(360).Hour);
            AssertDate(Calendar.DateOfStep(359), hour: 0, minute: 59, second: 50);
        }

        [Fact(DisplayName = "reads the last step of a day as 23:59:50")]
        public void LastStepOfDay()
        {
            AssertDate(Calendar.DateOfStep(Clock.StepsPerDay - 1), day: 1, hour: 23, minute: 59, second: 50);
        }

        [Fact(DisplayName = "marks Saturday and Sunday as the weekend")]
        public void WeekendFlags()
        {
            var flags = new List<bool>();
            for (var day = 0; day < 7; day++) flags.Add(Calendar.DateOfStep(day * Clock.StepsPerDay).IsWeekend);
            Assert.Equal(new[] { false, false, false, false, false, true, true }, flags);
        }

        [Fact(DisplayName = "rolls over from 31 December to 1 January")]
        public void RollsOver()
        {
            var newYear = Calendar.StepOfDate(new CalendarDateTime { Year = 2, Month = 1, Day = 1 });
            AssertDate(Calendar.DateOfStep(newYear - 1), year: 1, month: 12, day: 31, hour: 23, minute: 59);
            AssertDate(Calendar.DateOfStep(newYear), year: 2, month: 1, day: 1, hour: 0);
        }

        [Theory(DisplayName = "gives the right weekday for 1 January of a year")]
        [MemberData(nameof(JanuaryFirstWeekdays))]
        public void JanuaryFirstWeekday(double year, double weekday)
        {
            var step = Calendar.StepOfDate(new CalendarDateTime { Year = year, Month = 1, Day = 1 });
            Assert.Equal(weekday, Calendar.DateOfStep(step).Weekday);
        }

        [Theory(DisplayName = "matches the reference for a known date")]
        [MemberData(nameof(KnownDates))]
        public void KnownDate(double year, double month, double day, double weekday, double dayNumber)
        {
            var date = Calendar.DateOfStep(dayNumber * Clock.StepsPerDay + 12 * Calendar.StepsPerHour);
            AssertDate(date, year: year, month: month, day: day, hour: 12);
            Assert.Equal(weekday, date.Weekday);
            Assert.Equal(dayNumber, date.DayNumber);
        }

        [Fact(DisplayName = "advances one calendar day at a time across 1,000 years")]
        public void AdvancesAcross1000Years()
        {
            var previous = Calendar.DateOfStep(0);
            var lastDay = Calendar.StepOfDate(new CalendarDateTime { Year = 1001, Month = 1, Day = 1 }) / Clock.StepsPerDay;
            var badDays = new List<double>();
            for (double dayNumber = 1; dayNumber <= lastDay; dayNumber += 1)
            {
                var current = Calendar.DateOfStep(dayNumber * Clock.StepsPerDay);
                if (!IsNextDay(previous, current)) badDays.Add(dayNumber);
                previous = current;
            }
            Assert.Empty(badDays);
            AssertDate(previous, year: 1001, month: 1, day: 1);
        }

        [Fact(DisplayName = "rejects negative and fractional steps")]
        public void RejectsBadSteps()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Calendar.DateOfStep(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => Calendar.DateOfStep(1.5));
        }

        [Fact(DisplayName = "follows the Gregorian rule")]
        public void GregorianRule()
        {
            Assert.True(Calendar.IsLeapYear(4));
            Assert.False(Calendar.IsLeapYear(100));
            Assert.True(Calendar.IsLeapYear(400));
            Assert.True(Calendar.IsLeapYear(2000));
            Assert.False(Calendar.IsLeapYear(1900));
            Assert.False(Calendar.IsLeapYear(3));
        }

        [Fact(DisplayName = "has 29 February in year 4 and year 400 but not in year 100")]
        public void LeapDays()
        {
            AssertDate(Calendar.DateOfStep(Calendar.StepOfDate(new CalendarDateTime { Year = 4, Month = 2, Day = 28 }) + Clock.StepsPerDay), month: 2, day: 29);
            AssertDate(Calendar.DateOfStep(Calendar.StepOfDate(new CalendarDateTime { Year = 400, Month = 2, Day = 28 }) + Clock.StepsPerDay), month: 2, day: 29);
            AssertDate(Calendar.DateOfStep(Calendar.StepOfDate(new CalendarDateTime { Year = 100, Month = 2, Day = 28 }) + Clock.StepsPerDay), month: 3, day: 1);
        }

        [Fact(DisplayName = "places 31 December of a leap year on day 366")]
        public void Day366()
        {
            var lastDay = Calendar.DateOfStep(Calendar.StepOfDate(new CalendarDateTime { Year = 400, Month = 12, Day = 31 }));
            var firstDay = Calendar.DateOfStep(Calendar.StepOfDate(new CalendarDateTime { Year = 400, Month = 1, Day = 1 }));
            Assert.Equal(366, lastDay.DayNumber - firstDay.DayNumber + 1);
            Assert.Equal(new double[] { 12, 31 }, new[] { lastDay.Month, lastDay.Day });
        }

        [Fact(DisplayName = "round-trips with dateOfStep")]
        public void RoundTrips()
        {
            var step = Calendar.StepOfDate(new CalendarDateTime { Year = 2026, Month = 12, Day = 24, Hour = 18, Minute = 30, Second = 20 });
            var date = Calendar.DateOfStep(step);
            AssertDate(date, year: 2026, month: 12, day: 24, hour: 18, minute: 30, second: 20);
            Assert.Equal(Calendar.Weekdays.Thursday, date.Weekday);
        }

        [Fact(DisplayName = "rejects dates that do not exist")]
        public void RejectsBadDates()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Calendar.StepOfDate(new CalendarDateTime { Year = 100, Month = 2, Day = 29 }));
            Assert.Throws<ArgumentOutOfRangeException>(() => Calendar.StepOfDate(new CalendarDateTime { Year = 0, Month = 1, Day = 1 }));
            Assert.Throws<ArgumentOutOfRangeException>(() => Calendar.StepOfDate(new CalendarDateTime { Year = 1, Month = 13, Day = 1 }));
        }

        [Fact(DisplayName = "rejects times that are not on a step boundary")]
        public void RejectsBadTimes()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Calendar.StepOfDate(new CalendarDateTime { Year = 1, Month = 1, Day = 1, Second = 5 }));
            Assert.Throws<ArgumentOutOfRangeException>(() => Calendar.StepOfDate(new CalendarDateTime { Year = 1, Month = 1, Day = 1, Hour = 24 }));
        }
    }
}
