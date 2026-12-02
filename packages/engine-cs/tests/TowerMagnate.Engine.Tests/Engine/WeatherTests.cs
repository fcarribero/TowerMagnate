using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    public class WeatherTests
    {
        private static double At(double month, double day, double hour = 0) =>
            Calendar.StepOfDate(new CalendarDateTime { Year = 1, Month = month, Day = day, Hour = hour, Minute = 0, Second = 0 });

        private static List<double> HourlyDay(double month, double day)
        {
            var first = At(month, day);
            var samples = new List<double>();
            for (var i = 0; i < 24 * 6; i++) samples.Add(Weather.TemperatureAt(first + i * (Calendar.StepsPerHour / 6)));
            return samples;
        }

        private static double Mean(double month)
        {
            var values = new List<double>();
            for (var i = 0; i < 28; i++) values.Add(HourlyDay(month, i + 1).Aggregate(0.0, (a, b) => a + b) / 144);
            return values.Aggregate(0.0, (a, b) => a + b) / values.Count;
        }

        [Fact(DisplayName = "follow the calendar month in the southern hemisphere")]
        public void SeasonsFollowMonths()
        {
            Assert.Equal(new[] { "summer", "summer", "summer" }, new double[] { 12, 1, 2 }.Select(Weather.SeasonOfMonth));
            Assert.Equal(new[] { "autumn", "autumn", "autumn" }, new double[] { 3, 4, 5 }.Select(Weather.SeasonOfMonth));
            Assert.Equal(new[] { "winter", "winter", "winter" }, new double[] { 6, 7, 8 }.Select(Weather.SeasonOfMonth));
            Assert.Equal(new[] { "spring", "spring", "spring" }, new double[] { 9, 10, 11 }.Select(Weather.SeasonOfMonth));
        }

        [Fact(DisplayName = "are read from the date of a step")]
        public void SeasonsFromStep()
        {
            Assert.Equal("summer", Weather.SeasonOfStep(0));
            Assert.Equal("autumn", Weather.SeasonOfStep(At(3, 1)));
            Assert.Equal("winter", Weather.SeasonOfStep(At(8, 31, 23)));
            Assert.Equal("summer", Weather.SeasonOfStep(At(12, 1)));
        }

        [Fact(DisplayName = "is coldest just before dawn and warmest mid afternoon")]
        public void ColdestAndWarmest()
        {
            foreach (var (month, day) in new[] { (1, 10), (4, 20), (7, 15), (10, 5) })
            {
                var samples = HourlyDay(month, day);
                var lowHour = samples.IndexOf(samples.Min()) / 6.0;
                var highHour = samples.IndexOf(samples.Max()) / 6.0;
                Assert.True(lowHour >= 4, month + "/" + day + " low");
                Assert.True(lowHour <= 6, month + "/" + day + " low");
                Assert.True(highHour >= 14, month + "/" + day + " high");
                Assert.True(highHour <= 16, month + "/" + day + " high");
            }
        }

        [Fact(DisplayName = "changes smoothly from step to step, even across midnight")]
        public void ChangesSmoothly()
        {
            var last = Weather.TemperatureAt(0);
            for (double step = 1; step < Clock.StepsPerDay * 20; step += 1)
            {
                var now = Weather.TemperatureAt(step);
                Assert.True(Math.Abs(now - last) < 0.1);
                last = now;
            }
        }

        [Fact(DisplayName = "is warmer in summer than in winter")]
        public void WarmerInSummer()
        {
            Assert.True(Mean(1) > Mean(7) + 9);
            Assert.True(Mean(1) > Mean(4));
            Assert.True(Mean(4) > Mean(7));
            Assert.True(Mean(10) > Mean(7));
            Assert.True(Mean(1) > 21);
            Assert.True(Mean(1) < 28);
            Assert.True(Mean(7) > 8);
            Assert.True(Mean(7) < 15);
        }

        [Fact(DisplayName = "stays in a realistic range over a year")]
        public void RealisticRange()
        {
            var min = double.PositiveInfinity;
            var max = double.NegativeInfinity;
            for (double step = 0; step < Clock.StepsPerDay * 365; step += Calendar.StepsPerHour)
            {
                var value = Weather.TemperatureAt(step);
                min = Math.Min(min, value);
                max = Math.Max(max, value);
            }
            Assert.True(min > -10);
            Assert.True(min < 5);
            Assert.True(max > 24);
            Assert.True(max < 40);
        }

        private sealed class Conditions
        {
            public double Blocks = 365 * Weather.BlocksPerDay * 3;
            public int Sunny;
            public int Cloudy;
            public int Rain;
            public List<double> Runs = new List<double>();

            public Conditions()
            {
                double run = 0;
                string? previous = null;
                for (double block = 0; block < Blocks; block += 1)
                {
                    var condition = Weather.ConditionAt(block * Weather.StepsPerBlock);
                    if (condition == "sunny") Sunny++;
                    else if (condition == "cloudy") Cloudy++;
                    else Rain++;
                    if (condition == "rain")
                    {
                        run += 1;
                    }
                    else if (previous == "rain")
                    {
                        Runs.Add(run);
                        run = 0;
                    }
                    previous = condition;
                }
            }
        }

        [Fact(DisplayName = "mix sun, clouds and rain over the years")]
        public void MixesConditions()
        {
            var c = new Conditions();
            Assert.True(c.Sunny / c.Blocks > 0.3);
            Assert.True(c.Cloudy / c.Blocks > 0.15);
            Assert.True(c.Rain / c.Blocks > 0.05);
            Assert.True(c.Rain / c.Blocks < 0.3);
        }

        [Fact(DisplayName = "hold for a whole block, so rain lasts hours and does not flicker")]
        public void HoldsForABlock()
        {
            var c = new Conditions();
            var block = 37 * Weather.StepsPerBlock;
            var first = Weather.ConditionAt(block);
            for (var step = block; step < block + Weather.StepsPerBlock; step += 7)
            {
                Assert.Equal(first, Weather.ConditionAt(step));
            }
            Assert.True(c.Runs.Min() >= 1);
            Assert.Contains(c.Runs, length => length >= 2);
        }

        [Fact(DisplayName = "rain more often in autumn than in winter")]
        public void RainMoreInAutumn()
        {
            double Share(double[] months)
            {
                double rain = 0;
                double total = 0;
                foreach (var month in months)
                {
                    for (double year = 1; year <= 3; year += 1)
                    {
                        var first = Calendar.StepOfDate(new CalendarDateTime { Year = year, Month = month, Day = 1 });
                        for (double block = 0; block < 28 * Weather.BlocksPerDay; block += 1)
                        {
                            total += 1;
                            if (Weather.ConditionAt(first + block * Weather.StepsPerBlock) == "rain") rain += 1;
                        }
                    }
                }
                return rain / total;
            }
            Assert.True(Share(new double[] { 3, 4, 5 }) > Share(new double[] { 6, 7, 8 }));
        }

        [Fact(DisplayName = "are cooler under rain than under sun on the afternoon of similar days")]
        public void CoolerUnderRain()
        {
            double Afternoon(string condition)
            {
                var values = new List<double>();
                for (double day = 150; day < 250; day += 1)
                {
                    var step = day * Clock.StepsPerDay + 15 * Calendar.StepsPerHour;
                    if (Weather.ConditionAt(step) == condition) values.Add(Weather.TemperatureAt(step));
                }
                return values.Aggregate(0.0, (a, b) => a + b) / values.Count;
            }
            Assert.True(Afternoon("sunny") > Afternoon("rain") + 2);
        }

        private static void AssertSameReading(WeatherReading expected, WeatherReading actual)
        {
            Assert.Equal(expected.Condition, actual.Condition);
            Assert.Equal(expected.Temperature, actual.Temperature);
            Assert.Equal(expected.Season, actual.Season);
            Assert.Equal(expected.IsNight, actual.IsNight);
        }

        [Fact(DisplayName = "gives the same reading for the same step, in any order")]
        public void SameReadingAnyOrder()
        {
            var steps = new double[] { 0, 5000, 123_456, Clock.StepsPerDay * 400 + 77 };
            var forward = steps.Select(step => Weather.WeatherAt(step)).ToList();
            var backward = steps.Reverse().Select(step => Weather.WeatherAt(step)).Reverse().ToList();
            for (var i = 0; i < steps.Length; i++) AssertSameReading(forward[i], backward[i]);
        }

        [Fact(DisplayName = "changes with another seed")]
        public void ChangesWithSeed()
        {
            var differs = Enumerable.Range(0, 200).Select(i => i * Weather.StepsPerBlock)
                .Any(step => Weather.ConditionAt(step, 1) != Weather.ConditionAt(step, 2));
            Assert.True(differs);
        }

        [Fact(DisplayName = "marks the night")]
        public void MarksNight()
        {
            Assert.True(Weather.WeatherAt(At(5, 2, 3)).IsNight);
            Assert.False(Weather.WeatherAt(At(5, 2, 12)).IsNight);
            Assert.True(Weather.WeatherAt(At(5, 2, 21)).IsNight);
        }

        [Fact(DisplayName = "gives 7 days with weekday names in order")]
        public void SevenDays()
        {
            var days = Weather.Forecast(10);
            Assert.Equal(7, days.Count);
            Assert.Equal(new double[] { 10, 11, 12, 13, 14, 15, 16 }, days.Select(day => day.DayNumber));
            Assert.Equal(3, days[0].Weekday);
            Assert.Equal(0, days[4].Weekday);
        }

        [Fact(DisplayName = "equals what happens later: temperatures and conditions")]
        public void EqualsWhatHappens()
        {
            double first = 100;
            var predicted = Weather.Forecast(first, 7);
            foreach (var day in predicted)
            {
                var start = day.DayNumber * Clock.StepsPerDay;
                var low = double.PositiveInfinity;
                var high = double.NegativeInfinity;
                double rainyBlocks = 0;
                for (var step = start; step < start + Clock.StepsPerDay; step += 1)
                {
                    var value = Weather.TemperatureAt(step);
                    low = Math.Min(low, value);
                    high = Math.Max(high, value);
                }
                for (double block = 0; block < Weather.BlocksPerDay; block += 1)
                {
                    if (Weather.ConditionAt(start + block * Weather.StepsPerBlock) == "rain") rainyBlocks += 1;
                }
                // vitest toBeCloseTo(x, 9): the difference is under 5e-10.
                Assert.True(Math.Abs(day.MinTemperature - low) < 5e-10);
                Assert.True(Math.Abs(day.MaxTemperature - high) < 5e-10);
                Assert.Equal(rainyBlocks / Weather.BlocksPerDay, day.RainChance);
                if (rainyBlocks >= 2) Assert.Equal("rain", day.Condition);
            }
        }

        [Fact(DisplayName = "does not depend on when it is asked")]
        public void DoesNotDependOnWhenAsked()
        {
            var alone = Weather.ForecastDay(55);
            var inList = Weather.Forecast(50, 10)[5];
            Assert.Equal(alone.DayNumber, inList.DayNumber);
            Assert.Equal(alone.Weekday, inList.Weekday);
            Assert.Equal(alone.Season, inList.Season);
            Assert.Equal(alone.Condition, inList.Condition);
            Assert.Equal(alone.MinTemperature, inList.MinTemperature);
            Assert.Equal(alone.MaxTemperature, inList.MaxTemperature);
            Assert.Equal(alone.RainChance, inList.RainChance);
        }
    }
}
