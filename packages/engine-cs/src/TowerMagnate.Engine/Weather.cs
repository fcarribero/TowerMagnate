using System;
using System.Collections.Generic;

namespace TowerMagnate.Engine
{
    public sealed class WeatherReading
    {
        /// <summary>"sunny", "cloudy" or "rain".</summary>
        public string Condition { get; set; } = "";
        /// <summary>In degrees Celsius, not rounded.</summary>
        public double Temperature { get; set; }
        /// <summary>"spring", "summer", "autumn" or "winter".</summary>
        public string Season { get; set; } = "";
        /// <summary>Before sunrise or after sunset; a sunny night is a clear night.</summary>
        public bool IsNight { get; set; }
    }

    public sealed class ForecastDay
    {
        public double DayNumber { get; set; }
        public double Weekday { get; set; }
        public string Season { get; set; } = "";
        /// <summary>What most of the day is: rain when at least 2 of its 4 blocks are rainy.</summary>
        public string Condition { get; set; } = "";
        public double MinTemperature { get; set; }
        public double MaxTemperature { get; set; }
        /// <summary>Share of the day's blocks that are rainy: 0, 0.25, 0.5, 0.75 or 1.</summary>
        public double RainChance { get; set; }
    }

    /// <summary>
    /// Port of weather.ts. Weather is a pure function of (seed, step). It stores nothing and draws
    /// nothing from the simulation RNG. See docs/design/weather.md.
    /// </summary>
    public static class Weather
    {
        /// <summary>Fixed salt: every tower has the same weather. A tower seed can be passed instead.</summary>
        public const double WeatherSalt = 0x7e474e12;

        /// <summary>The day is cut into blocks; a block has one condition, so rain lasts at least 6 hours.</summary>
        public const double BlocksPerDay = 4;
        public const double StepsPerBlock = Clock.StepsPerDay / BlocksPerDay;

        /// <summary>Hour of the coldest and of the warmest point of a day.</summary>
        public const double ColdestHour = 5;
        public const double WarmestHour = 15;

        private const double DaytimeFirstHour = 6;
        private const double DaytimeEndHour = 20;

        private const double YearMeanC = 18;
        private const double YearSwingC = 6.5;
        private const double WarmestDayOfYear = 20;
        private const double DailyHalfRangeC = 4.2;
        private const double DailyHalfRangeSwingC = 0.8;
        private const double DayOffsetSpanC = 8;

        private static double HighAdjust(string condition) => condition == "sunny" ? 2 : condition == "cloudy" ? -1 : -3.5;

        private static double LowAdjust(string condition) => condition == "sunny" ? -1.5 : condition == "cloudy" ? 1 : 0;

        /// <summary>A block of cloudiness above the first limit is cloudy, and above the second is rain.</summary>
        private static void Thresholds(string season, out double cloudy, out double rain)
        {
            switch (season)
            {
                case "winter":
                    cloudy = 0.51;
                    rain = 0.75;
                    break;
                case "spring":
                    cloudy = 0.53;
                    rain = 0.7;
                    break;
                case "summer":
                    cloudy = 0.55;
                    rain = 0.69;
                    break;
                default:
                    cloudy = 0.51;
                    rain = 0.68;
                    break;
            }
        }

        /// <summary>Southern hemisphere, by calendar month: summer is December to February, autumn March to May.</summary>
        public static string SeasonOfMonth(double month)
        {
            if (month >= 3 && month <= 5) return "autumn";
            if (month >= 6 && month <= 8) return "winter";
            if (month >= 9 && month <= 11) return "spring";
            return "summer";
        }

        public static string SeasonOfStep(double step) => SeasonOfMonth(Calendar.DateOfStep(step).Month);

        public static bool IsNightHour(double hour) => hour < DaytimeFirstHour || hour >= DaytimeEndHour;

        /// <summary>An integer hash of three numbers, mapped to [0, 1).</summary>
        private static double UnitHash(double seed, double a, double b)
        {
            unchecked
            {
                var h = (uint)(JsMath.ToInt32(seed)
                    ^ JsMath.Imul(JsMath.ToInt32(a), (int)0x9e3779b1u)
                    ^ JsMath.Imul(JsMath.ToInt32(b), (int)0x85ebca6bu));
                h = (h ^ (h >> 16)) * 0x85ebca6bu;
                h = (h ^ (h >> 13)) * 0xc2b2ae35u;
                h = h ^ (h >> 16);
                return h / 4_294_967_296.0;
            }
        }

        /// <summary>Cloudiness of a block, 0 to 1. Averaging with the neighbors makes weather last across blocks.</summary>
        private static double Cloudiness(double seed, double block)
        {
            var before = UnitHash(seed, block - 1, 1);
            var here = UnitHash(seed, block, 1);
            var after = UnitHash(seed, block + 1, 1);
            return (before + 2 * here + after) / 4;
        }

        private static double BlockOfStep(double step) => Math.Floor(step / StepsPerBlock);

        private static string SeasonOfDay(double dayNumber) => SeasonOfStep(dayNumber * Clock.StepsPerDay);

        private static string ConditionOfBlock(double block, double seed)
        {
            var season = SeasonOfDay(Math.Floor(block / BlocksPerDay));
            Thresholds(season, out var cloudy, out var rain);
            var value = Cloudiness(seed, block);
            if (value >= rain) return "rain";
            return value >= cloudy ? "cloudy" : "sunny";
        }

        public static string ConditionAt(double step, double seed = WeatherSalt) => ConditionOfBlock(BlockOfStep(step), seed);

        private static double DayOfYear(double dayNumber)
        {
            var date = Calendar.DateOfStep(dayNumber * Clock.StepsPerDay);
            var days = date.Day;
            for (double before = 1; before < date.Month; before += 1)
            {
                days += Calendar.DaysInMonth(date.Year, before);
            }
            return days;
        }

        /// <summary>The daily mean for a day, from the season curve and a per-day offset.</summary>
        private static double DayMean(double dayNumber, double seed)
        {
            var phase = (2 * Math.PI * (DayOfYear(dayNumber) - WarmestDayOfYear)) / 365;
            var offset = (UnitHash(seed, dayNumber, 2) - 0.5) * DayOffsetSpanC;
            return YearMeanC + YearSwingC * DetMath.Cos(phase) + offset;
        }

        /// <summary>Half the gap between the low and the high of a day: wider near the warmest day of the year.</summary>
        private static double DayHalfRange(double dayNumber)
        {
            var phase = (2 * Math.PI * (DayOfYear(dayNumber) - WarmestDayOfYear)) / 365;
            return DailyHalfRangeC + DailyHalfRangeSwingC * DetMath.Cos(phase);
        }

        /// <summary>The afternoon high of a day.</summary>
        private static double DayHigh(double dayNumber, double seed)
        {
            var block = dayNumber * BlocksPerDay + Math.Floor(WarmestHour / 6);
            return
                DayMean(dayNumber, seed) +
                DayHalfRange(dayNumber) +
                HighAdjust(ConditionOfBlock(block, seed));
        }

        /// <summary>The low just before dawn of a day.</summary>
        private static double DayLow(double dayNumber, double seed)
        {
            var block = dayNumber * BlocksPerDay + Math.Floor(ColdestHour / 6);
            return
                DayMean(dayNumber, seed) - DayHalfRange(dayNumber) + LowAdjust(ConditionOfBlock(block, seed));
        }

        /// <summary>
        /// Temperature in Celsius. It falls from each afternoon high to the next dawn low and rises back,
        /// on half cosines, so it is smooth and flat at both turning points.
        /// </summary>
        public static double TemperatureAt(double step, double seed = WeatherSalt)
        {
            var day = Math.Floor(step / Clock.StepsPerDay);
            var hour = ((step % Clock.StepsPerDay) / Clock.StepsPerDay) * 24;
            if (hour < ColdestHour)
            {
                var fall0 = (hour + 24 - WarmestHour) / (24 + ColdestHour - WarmestHour);
                return Blend(DayHigh(JsMath.Max(day - 1, 0), seed), DayLow(day, seed), fall0);
            }
            if (hour < WarmestHour)
            {
                var rise = (hour - ColdestHour) / (WarmestHour - ColdestHour);
                return Blend(DayLow(day, seed), DayHigh(day, seed), rise);
            }
            var fall = (hour - WarmestHour) / (24 + ColdestHour - WarmestHour);
            return Blend(DayHigh(day, seed), DayLow(day + 1, seed), fall);
        }

        /// <summary>Eases from `from` to `to` along half a cosine, flat at both ends.</summary>
        private static double Blend(double from, double to, double share) =>
            from + (to - from) * ((1 - DetMath.Cos(Math.PI * share)) / 2);

        public static WeatherReading WeatherAt(double step, double seed = WeatherSalt)
        {
            var date = Calendar.DateOfStep(step);
            return new WeatherReading
            {
                Condition = ConditionAt(step, seed),
                Temperature = TemperatureAt(step, seed),
                Season = SeasonOfMonth(date.Month),
                IsNight = IsNightHour(date.Hour),
            };
        }

        /// <summary>What a whole day turns out to be. Reads the same functions the game reads as time passes.</summary>
        public static ForecastDay ForecastDay(double dayNumber, double seed = WeatherSalt)
        {
            var first = dayNumber * Clock.StepsPerDay;
            double sunny = 0;
            double cloudy = 0;
            double rain = 0;
            for (double block = 0; block < BlocksPerDay; block += 1)
            {
                var condition = ConditionAt(first + block * StepsPerBlock, seed);
                if (condition == "sunny") sunny += 1;
                else if (condition == "cloudy") cloudy += 1;
                else rain += 1;
            }
            var half = BlocksPerDay / 2;
            var dayCondition = "sunny";
            if (rain >= half) dayCondition = "rain";
            else if (rain + cloudy >= half) dayCondition = "cloudy";
            var edge0 = TemperatureAt(first, seed);
            var edge1 = TemperatureAt(first + Clock.StepsPerDay - 1, seed);
            return new ForecastDay
            {
                DayNumber = dayNumber,
                Weekday = Calendar.WeekdayOfDay(dayNumber),
                Season = SeasonOfDay(dayNumber),
                Condition = dayCondition,
                MinTemperature = JsMath.Min(DayLow(dayNumber, seed), edge0, edge1),
                MaxTemperature = JsMath.Max(DayHigh(dayNumber, seed), edge0, edge1),
                RainChance = rain / BlocksPerDay,
            };
        }

        /// <summary>`count` days starting at `firstDay`.</summary>
        public static List<ForecastDay> Forecast(double firstDay, int count = 7, double seed = WeatherSalt)
        {
            var days = new List<ForecastDay>();
            for (var index = 0; index < count; index++) days.Add(ForecastDay(firstDay + index, seed));
            return days;
        }
    }
}
