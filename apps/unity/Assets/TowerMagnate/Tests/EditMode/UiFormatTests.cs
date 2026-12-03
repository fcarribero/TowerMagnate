using System;
using System.Globalization;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TowerMagnate.Client.Core.Ui;
using EngineCalendar = TowerMagnate.Engine.Calendar;
using EngineClock = TowerMagnate.Engine.Clock;
using CalendarDateTime = TowerMagnate.Engine.CalendarDateTime;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class UiFormatTests
    {
        static StringTable Table => StringTableTests.Table;

        [Test]
        public void MoneyUsesDotThousands()
        {
            Assert.AreEqual("$0", UiFormat.Money(0));
            Assert.AreEqual("$500", UiFormat.Money(500));
            Assert.AreEqual("$5.000", UiFormat.Money(5_000));
            Assert.AreEqual("$2.000.000", UiFormat.Money(2_000_000));
            Assert.AreEqual("$99.999.999", UiFormat.Money(99_999_999));
            Assert.AreEqual("-$12.500", UiFormat.Money(-12_500));
            Assert.AreEqual("$1.235", UiFormat.Money(1_234.6));
            Assert.AreEqual("$0", UiFormat.Money(-0.2));
            Assert.AreEqual("+$3.000", UiFormat.SignedMoney(3_000));
            Assert.AreEqual("-$3.000", UiFormat.SignedMoney(-3_000));
        }

        [Test]
        public void MoneyWritesInfinity()
        {
            Span<char> buffer = stackalloc char[DigitBuffer.MaxLength];
            var length = DigitBuffer.WriteMoney(1_000, true, buffer);
            Assert.AreEqual("∞", new string(buffer.Slice(0, length)));
            length = DigitBuffer.WriteMoney(1_000, false, buffer);
            Assert.AreEqual("$1.000", new string(buffer.Slice(0, length)));
        }

        [Test]
        public void CountAndTemperature()
        {
            Assert.AreEqual("999", UiFormat.Count(999));
            Assert.AreEqual("2.345", UiFormat.Count(2_345));
            Assert.AreEqual("15.300", UiFormat.Count(15_300));
            Assert.AreEqual("-1.000", UiFormat.Count(-1_000));
            Assert.AreEqual("18°", UiFormat.Temperature(18));
            Assert.AreEqual("-3°", UiFormat.Temperature(-3));
            Assert.AreEqual("35", UiFormat.Percent(0.35));
            Assert.AreEqual("13", UiFormat.Percent(0.125));
        }

        [Test]
        public void TimeTruncatesToTheMinute()
        {
            Assert.AreEqual("00:00", UiFormat.Time(0));
            Assert.AreEqual("14:35", UiFormat.Time(StepOf(3, 11, 11, 14, 35)));
            var lastStepOfMinute = StepOf(1, 1, 1, 9, 59) + 5;
            Assert.AreEqual("09:59", UiFormat.Time(lastStepOfMinute));
            Assert.AreEqual("10:00", UiFormat.Time(lastStepOfMinute + 1));
            Assert.AreEqual("23:59", UiFormat.Time(StepOf(1, 1, 7, 23, 59)));
        }

        [Test]
        public void TimeUsesTheEngineClock()
        {
            Assert.AreEqual(EngineCalendar.StepsPerMinute, CalendarText.StepsPerMinute);
            Assert.AreEqual(EngineClock.StepsPerDay, CalendarText.StepsPerDay);
        }

        [Test]
        public void StressUsesCommaDecimal()
        {
            Assert.AreEqual("3,4 / 10", UiFormat.Stress(Table, 3.44));
            Assert.AreEqual("0,0 / 10", UiFormat.Stress(Table, 0));
            Assert.AreEqual("10,0 / 10", UiFormat.Stress(Table, 10));
            Assert.AreEqual("7,0 / 10", UiFormat.Stress(Table, 6.96));
        }

        [Test]
        public void LevelLabels()
        {
            Assert.AreEqual("12", UiFormat.LevelLabel(Table, 12));
            Assert.AreEqual("1", UiFormat.LevelLabel(Table, 1));
            Assert.AreEqual("S3", UiFormat.LevelLabel(Table, -3));
            Assert.AreEqual("100", UiFormat.LevelLabel(Table, 100));
            Assert.AreEqual("Catedral", UiFormat.LevelLabel(Table, 101));
            Assert.AreEqual("Catedral", UiFormat.LevelLabel(Table, 104));
        }

        [Test]
        public void DayLineAndWeekendFlag()
        {
            CalendarText.Build(Table);

            var first = DayOf(1, 1, 1);
            Assert.AreEqual(0, first);
            Assert.AreEqual("Lunes", CalendarText.Weekday(Table, CalendarText.WeekdayOf(first)));
            Assert.AreEqual("1 de enero", CalendarText.DayLine(first));
            Assert.IsFalse(CalendarText.IsWeekend(first));

            var later = DayOf(3, 11, 11);
            Assert.AreEqual("Martes", CalendarText.Weekday(Table, CalendarText.WeekdayOf(later)));
            Assert.AreEqual("Mar", CalendarText.WeekdayAbbr(Table, CalendarText.WeekdayOf(later)));
            Assert.AreEqual("11 de noviembre", CalendarText.DayLine(later));

            var saturday = DayOf(1, 1, 6);
            Assert.AreEqual("Sábado", CalendarText.Weekday(Table, CalendarText.WeekdayOf(saturday)));
            Assert.AreEqual("6 de enero", CalendarText.DayLine(saturday));
            Assert.IsTrue(CalendarText.IsWeekend(saturday));
            Assert.IsTrue(CalendarText.IsWeekend(DayOf(1, 1, 7)));
            Assert.IsFalse(CalendarText.IsWeekend(DayOf(1, 1, 8)));

            Assert.AreEqual(", año ", CalendarText.YearLead);
            Assert.AreSame(CalendarText.DayLine(later), CalendarText.DayLine(later + 365 * 4 + 1));
        }

        [Test]
        public void DayLineMatchesTheEngineCalendarOverFourHundredYears()
        {
            CalendarText.Build(Table);
            var wrong = 0;
            for (var day = 0; day < 146_097; day += 1)
            {
                var date = EngineCalendar.DateOfStep(day * EngineClock.StepsPerDay);
                var expected = (int)date.Day + " de " + Table.Get("calendar.month." + (int)date.Month);
                if (CalendarText.DayLine(day) != expected || CalendarText.WeekdayOf(day) != (int)date.Weekday
                    || CalendarText.IsWeekend(day) != date.IsWeekend)
                {
                    wrong += 1;
                }
            }
            Assert.AreEqual(0, wrong);
        }

        [Test]
        public void DigitBufferMatchesUiFormat()
        {
            var random = new Random(4);
            Span<char> buffer = stackalloc char[DigitBuffer.MaxLength];
            for (var index = 0; index < 1_000; index += 1)
            {
                var amount = Sweep(random, index) + (index % 3 == 0 ? 0.5 : index % 3 == 1 ? 0.25 : 0);
                var length = DigitBuffer.WriteMoney(amount, buffer);
                var written = new string(buffer.Slice(0, length));
                Assert.AreEqual(ReferenceMoney(amount), written, "money " + amount.ToString("R", CultureInfo.InvariantCulture));
                Assert.AreEqual(UiFormat.Money(amount), written);

                var count = (long)Sweep(random, index);
                length = DigitBuffer.WriteCount(count, buffer);
                written = new string(buffer.Slice(0, length));
                Assert.AreEqual(Dots(count.ToString(CultureInfo.InvariantCulture)), written, "count " + count);
                Assert.AreEqual(UiFormat.Count(count), written);

                var step = (double)random.Next(0, 8_640 * 400);
                length = DigitBuffer.WriteTime(step, buffer);
                written = new string(buffer.Slice(0, length));
                var date = EngineCalendar.DateOfStep(step);
                Assert.AreEqual(((int)date.Hour).ToString("00", CultureInfo.InvariantCulture) + ":" + ((int)date.Minute).ToString("00", CultureInfo.InvariantCulture), written, "time " + step);
                Assert.AreEqual(UiFormat.Time(step), written);

                var temperature = random.Next(-40, 60);
                length = DigitBuffer.WriteTemperature(temperature, buffer);
                written = new string(buffer.Slice(0, length));
                Assert.AreEqual(temperature.ToString(CultureInfo.InvariantCulture) + "°", written);
                Assert.AreEqual(UiFormat.Temperature(temperature), written);

                var whole = index % 2 == 0 ? random.Next(int.MinValue, int.MaxValue) : random.Next(-1_000, 1_000);
                length = DigitBuffer.WriteInt(whole, buffer);
                Assert.AreEqual(whole.ToString(CultureInfo.InvariantCulture), new string(buffer.Slice(0, length)));
            }

            var max = DigitBuffer.WriteCount(long.MinValue, buffer);
            Assert.AreEqual(Dots(long.MinValue.ToString(CultureInfo.InvariantCulture)), new string(buffer.Slice(0, max)));
            max = DigitBuffer.WriteInt(int.MinValue, buffer);
            Assert.AreEqual(int.MinValue.ToString(CultureInfo.InvariantCulture), new string(buffer.Slice(0, max)));
        }

        [Test]
        public void DigitBufferAllocatesNothing()
        {
            Span<char> buffer = stackalloc char[DigitBuffer.MaxLength];
            // Warm up so the first-call costs (JIT, statics) are not counted.
            Write(buffer, 10);
            long growth = -1;
            for (var run = 0; run < 5; run += 1)
            {
                var collections = GC.CollectionCount(0);
                var before = GC.GetTotalMemory(false);
                Write(buffer, 10_000);
                var after = GC.GetTotalMemory(false);
                if (GC.CollectionCount(0) != collections) continue;
                growth = after - before;
                break;
            }
            Assert.AreEqual(0, growth, "heap growth over 10,000 writes of each kind (-1: every run saw a collection)");
        }

        static int Write(Span<char> buffer, int times)
        {
            var total = 0;
            for (var index = 0; index < times; index += 1)
            {
                total += DigitBuffer.WriteMoney(index * 1_237.5 - 400_000, buffer);
                total += DigitBuffer.WriteMoney(index, true, buffer);
                total += DigitBuffer.WriteCount(index * 7_919L, buffer);
                total += DigitBuffer.WriteTime(index * 37.0, buffer);
                total += DigitBuffer.WriteTemperature(index % 80 - 30, buffer);
                total += DigitBuffer.WriteInt(index * 13 - 5_000, buffer);
            }
            return total;
        }

        static double Sweep(Random random, int index)
        {
            switch (index % 4)
            {
                case 0: return random.Next(-1_000, 1_000);
                case 1: return random.Next(-1_000_000, 1_000_000);
                case 2: return (double)random.Next() * random.Next(1, 100_000) * (random.Next(2) == 0 ? -1 : 1);
                default: return Math.Pow(10, index % 16) * (index % 8 < 4 ? 1 : -1);
            }
        }

        /// <summary>formatMoney in money-text.ts: round the size half up, dots, minus before the dollar.</summary>
        static string ReferenceMoney(double amount)
        {
            var whole = Math.Floor(Math.Abs(amount) + 0.5);
            var digits = Dots(whole.ToString("F0", CultureInfo.InvariantCulture));
            return amount < 0 && whole != 0 ? "-$" + digits : "$" + digits;
        }

        static string Dots(string digits) => Regex.Replace(digits, @"\B(?=(\d{3})+(?!\d))", ".");

        static double StepOf(int year, int month, int day, int hour, int minute) =>
            EngineCalendar.StepOfDate(new CalendarDateTime { Year = year, Month = month, Day = day, Hour = hour, Minute = minute });

        static int DayOf(int year, int month, int day) =>
            (int)(StepOf(year, month, day, 0, 0) / EngineClock.StepsPerDay);
    }
}
