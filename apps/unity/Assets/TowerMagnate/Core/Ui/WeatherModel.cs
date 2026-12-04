using System;
using System.Collections.Generic;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>One day of the Pronóstico list, every text filled in.</summary>
    public sealed class WeatherRow
    {
        public int DayIndex;
        /// <summary>"Martes".</summary>
        public string Weekday = "";
        /// <summary>An IconPaths name: weatherSun, weatherCloud or weatherRain.</summary>
        public string Icon = "";
        /// <summary>The condition's name, for the icon's tooltip.</summary>
        public string Condition = "";
        public int Min;
        public int Max;
        /// <summary>"12°".</summary>
        public string MinText = "";
        public string MaxText = "";
    }

    /// <summary>What the Pronóstico window shows.</summary>
    public sealed class WeatherView
    {
        /// <summary>The icon of the weather now (a sunny night is the moon).</summary>
        public string TodayIcon = "";
        /// <summary>"Hoy: Soleado, 18°".</summary>
        public string Today = "";
        /// <summary>"Estación: Verano"; empty before the forecast block is filled.</summary>
        public string Season = "";
        /// <summary>The next <see cref="WeatherModel.ForecastDays"/> days, starting tomorrow.</summary>
        public readonly List<WeatherRow> Rows = new List<WeatherRow>(WeatherModel.ForecastDays);
    }

    /// <summary>
    /// The Pronóstico window (ui.md 6.8.1, the web's weatherModel.ts and WeatherWindow.tsx): today's
    /// condition and temperature with its icon, the season, and one row per day for the next 7
    /// days with the weekday, the icon, the minimum and the maximum. The weather now (condition,
    /// night, temperature) comes from the status block, as the top bar's; the days from the
    /// forecast block, whose first day is today.
    /// </summary>
    public static class WeatherModel
    {
        public const int ForecastDays = 7;
        public const string ConditionPrefix = "window.weather.condition.";
        public const string SeasonPrefix = "window.weather.season.";

        /// <summary>The block's condition codes as the engine names them.</summary>
        static readonly string[] Conditions = { "sunny", "cloudy", "rain" };

        /// <summary>"sunny", "cloudy" or "rain" for the codes 0, 1 and 2 of the UI state blocks.</summary>
        public static string ConditionName(byte condition) =>
            condition < Conditions.Length ? Conditions[condition] : throw new ArgumentOutOfRangeException(nameof(condition), condition, "no such condition");

        /// <summary>weatherModel.ts weatherIcon: rain, cloud, or sun by day and moon by night.</summary>
        public static string IconOf(byte condition, bool night = false)
        {
            if (condition == 2) return "weatherRain";
            if (condition == 1) return "weatherCloud";
            return night ? "weatherMoon" : "weatherSun";
        }

        /// <summary>weatherModel.ts conditionLabel: the condition's key; a sunny night is a clear one.</summary>
        public static string ConditionKey(byte condition, bool night = false) =>
            condition == 0 && night ? StringKeys.WeatherConditionClear : ConditionPrefix + ConditionName(condition);

        /// <summary>weatherModel.ts seasonLabel.</summary>
        public static string SeasonKey(string season) => SeasonPrefix + season;

        /// <summary>The window from the forecast block and the weather now in the status block.</summary>
        public static WeatherView Build(ForecastBlock forecast, StatusBlock status, StringTable strings)
        {
            if (forecast == null) throw new ArgumentNullException(nameof(forecast));
            if (status == null) throw new ArgumentNullException(nameof(status));
            if (strings == null) throw new ArgumentNullException(nameof(strings));
            var view = new WeatherView
            {
                TodayIcon = IconOf(status.Weather, status.Night),
                Today = strings.Format(StringKeys.WeatherToday,
                    ("condition", strings.Get(ConditionKey(status.Weather, status.Night))),
                    ("temperature", UiFormat.Temperature(status.Temperature))),
            };
            var days = forecast.Days;
            if (days.Count > 0)
                view.Season = strings.Format(StringKeys.WeatherSeasonLine, ("season", strings.Get(SeasonKey(days[0].Season))));
            for (var index = 1; index < days.Count && view.Rows.Count < ForecastDays; index++)
            {
                var day = days[index];
                view.Rows.Add(new WeatherRow
                {
                    DayIndex = day.DayIndex,
                    Weekday = CalendarText.Weekday(strings, CalendarText.WeekdayOf(day.DayIndex)),
                    Icon = IconOf(day.Condition),
                    Condition = strings.Get(ConditionKey(day.Condition)),
                    Min = day.Min,
                    Max = day.Max,
                    MinText = UiFormat.Temperature(day.Min),
                    MaxText = UiFormat.Temperature(day.Max),
                });
            }
            return view;
        }
    }
}
