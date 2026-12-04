using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>
    /// WeatherModel against the web's weatherModel.ts rules: the icon and the condition name (a
    /// sunny night is clear), today from the weather now, and the 7 days from tomorrow with whole
    /// degrees rounded as JS Math.round, on the every-unit tower built through UiStateRefresher.
    /// </summary>
    public sealed class WeatherModelTests
    {
        static StringTable Strings => StringTableTests.Table;

        static int Whole(double degrees) => (int)Math.Floor(degrees + 0.5);

        static (TowerState State, UiState Ui) Fill(string name)
        {
            var state = EngineApi.DeserializeState(File.ReadAllText(Path.Combine(FixturePaths.Root, "states", "state-" + name + ".json")));
            var ui = new UiState();
            new UiStateRefresher().Refresh(state, 0, true, false, ui);
            return (state, ui);
        }

        [Test]
        public void IconIsRainCloudOrSunByDayAndMoonByNight()
        {
            Assert.AreEqual("weatherRain", WeatherModel.IconOf(2, true));
            Assert.AreEqual("weatherCloud", WeatherModel.IconOf(1, true));
            Assert.AreEqual("weatherSun", WeatherModel.IconOf(0));
            Assert.AreEqual("weatherMoon", WeatherModel.IconOf(0, true));
        }

        [Test]
        public void ASunnyNightIsClear()
        {
            Assert.AreEqual("Despejado", Strings.Get(WeatherModel.ConditionKey(0, true)));
            Assert.AreEqual("Soleado", Strings.Get(WeatherModel.ConditionKey(0)));
            Assert.AreEqual("Nublado", Strings.Get(WeatherModel.ConditionKey(1, true)));
            Assert.AreEqual("Lluvia", Strings.Get(WeatherModel.ConditionKey(2)));
        }

        [Test]
        public void EverySeasonHasAName()
        {
            foreach (var season in new[] { "spring", "summer", "autumn", "winter" }) Assert.IsTrue(Strings.Has(WeatherModel.SeasonKey(season)), season);
        }

        [Test]
        public void TodayIsTheWeatherNowWithItsIconAndSeason()
        {
            var (state, ui) = Fill("every-unit");
            var now = Weather.WeatherAt(state.Step);
            var view = WeatherModel.Build(ui.Forecast, ui.Status, Strings);

            var code = (byte)(now.Condition == "rain" ? 2 : now.Condition == "cloudy" ? 1 : 0);
            Assert.AreEqual(WeatherModel.IconOf(code, now.IsNight), view.TodayIcon);
            var condition = Strings.Get(WeatherModel.ConditionKey(code, now.IsNight));
            Assert.AreEqual("Hoy: " + condition + ", " + Whole(now.Temperature) + "°", view.Today);
            Assert.AreEqual("Estación: " + Strings.Get("window.weather.season." + now.Season), view.Season);
        }

        [Test]
        public void SevenRowsFromTomorrowWithWeekdayIconMinimumAndMaximum()
        {
            var (state, ui) = Fill("every-unit");
            var tomorrow = Calendar.DateOfStep(state.Step).DayNumber + 1;
            var expected = Weather.Forecast(tomorrow, 7);
            var view = WeatherModel.Build(ui.Forecast, ui.Status, Strings);

            Assert.AreEqual(7, view.Rows.Count);
            for (var index = 0; index < 7; index++)
            {
                var day = expected[index];
                var row = view.Rows[index];
                var code = (byte)(day.Condition == "rain" ? 2 : day.Condition == "cloudy" ? 1 : 0);
                Assert.AreEqual((int)day.DayNumber, row.DayIndex, "day " + index);
                Assert.AreEqual(Strings.Get("calendar.weekday." + (int)day.Weekday), row.Weekday, "weekday " + index);
                Assert.AreEqual(WeatherModel.IconOf(code), row.Icon, "icon " + index);
                Assert.AreEqual(Strings.Get("window.weather.condition." + day.Condition), row.Condition, "condition " + index);
                Assert.AreEqual(Whole(day.MinTemperature), row.Min, "min " + index);
                Assert.AreEqual(Whole(day.MaxTemperature), row.Max, "max " + index);
                Assert.AreEqual(Whole(day.MinTemperature) + "°", row.MinText, "min text " + index);
                Assert.AreEqual(Whole(day.MaxTemperature) + "°", row.MaxText, "max text " + index);
            }
        }

        [Test]
        public void TheFirstRowIsTomorrowsWeekday()
        {
            var (_, ui) = Fill("every-unit");
            var view = WeatherModel.Build(ui.Forecast, ui.Status, Strings);
            // every-unit is on day 4, a Friday: the list starts on Saturday.
            Assert.AreEqual(4, ui.Status.DayIndex);
            CollectionAssert.AreEqual(new[] { "Sábado", "Domingo", "Lunes", "Martes", "Miércoles", "Jueves", "Viernes" },
                view.Rows.Select(row => row.Weekday).ToArray());
        }

        [Test]
        public void AnEmptyForecastGivesTodayOnly()
        {
            var view = WeatherModel.Build(new ForecastBlock(), new StatusBlock { Weather = 1, Temperature = -3 }, Strings);
            Assert.AreEqual("Hoy: Nublado, -3°", view.Today);
            Assert.AreEqual("", view.Season);
            CollectionAssert.IsEmpty(view.Rows);
        }
    }
}
