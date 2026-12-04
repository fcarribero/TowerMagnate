using System;
using System.Globalization;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using UnityEngine;
using UnityEngine.UIElements;
using static TowerMagnate.Client.Ui.TowerWindowParts;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// Pronóstico (ui.md 6.8.1, the web's WeatherWindow.tsx): 240 wide, today's condition and
    /// temperature with its 14 icon in text.body-strong, the season, and one row per day for the
    /// next 7 days over a rule: the weekday, the icon in a 20 wide cell, and a 60 wide range with
    /// the minimum in obra.blue and the maximum in text.body-strong. Opens from the weather block
    /// and never sends a command. The body is written when the forecast block or the weather now
    /// (condition, night, temperature) moves, at most once a real second, and at once on a new
    /// tower; the day rows are kept by day and a refresh writes only what changed.
    /// </summary>
    public sealed class ForecastWindowPresenter : WindowPresenter
    {
        public const float WindowWidth = 240f;
        const double RefreshSeconds = 1.0;

        readonly StringTable strings;
        readonly Func<double> realTime;

        ObraIcon todayIcon = null!;
        Label today = null!;
        Label season = null!;
        KeyedRows<WeatherRow, DayRow> days = null!;
        int shownEpoch = -1;
        int shownForecast = -1;
        byte shownWeather = byte.MaxValue;
        bool shownNight;
        int shownTemperature = int.MinValue;
        bool filled;
        double lastFill = double.NegativeInfinity;

        sealed class DayRow
        {
            public VisualElement Root = null!;
            public Label Weekday = null!;
            public ObraIcon Icon = null!;
            public Label Min = null!;
            public Label Max = null!;
        }

        public ForecastWindowPresenter(WindowEntry entry, StringTable strings, Func<double>? realTime = null) : base(entry)
        {
            this.strings = strings ?? throw new ArgumentNullException(nameof(strings));
            this.realTime = realTime ?? (() => Time.realtimeSinceStartupAsDouble);
        }

        public override float Width => WindowWidth;

        public string TodayText => today.text;

        public string SeasonText => season.text;

        public int DayCount => days.Count;

        protected override void Build(VisualElement body)
        {
            Root.AddToClassList("tm-window--forecast");
            SetTitle(strings.Get(StringKeys.WeatherTitle));
            var root = new VisualElement { name = "tm-forecast" };
            root.AddToClassList("tm-towerwin");
            var todayRow = new VisualElement { name = "tm-forecast-today", pickingMode = PickingMode.Ignore };
            todayRow.AddToClassList("tm-forecast__today");
            todayIcon = new ObraIcon();
            todayIcon.AddToClassList("tm-forecast__icon");
            todayRow.Add(todayIcon);
            today = Text(StrongClass, "tm-forecast__today-text");
            todayRow.Add(today);
            root.Add(todayRow);
            season = Text();
            season.name = "tm-forecast-season";
            root.Add(season);
            var list = new VisualElement { name = "tm-forecast-days" };
            list.AddToClassList("tm-forecast__days");
            root.Add(list);
            days = new KeyedRows<WeatherRow, DayRow>(list, row => row.DayIndex.ToString(CultureInfo.InvariantCulture), NewDayRow, UpdateDayRow, row => row.Root);
            body.Add(root);
        }

        public override void Refresh(RenderFrame frame)
        {
            if (frame.Phase != HostPhase.Running) return;
            var ui = frame.Ui;
            var status = ui.Status;
            var newTower = frame.TowerEpoch != shownEpoch;
            if (!newTower && ui.Forecast.Version == shownForecast && status.Weather == shownWeather && status.Night == shownNight
                && status.Temperature == shownTemperature) return;
            var now = realTime();
            if (!newTower && filled && now - lastFill < RefreshSeconds) return;
            lastFill = now;
            filled = true;
            shownEpoch = frame.TowerEpoch;
            shownForecast = ui.Forecast.Version;
            shownWeather = status.Weather;
            shownNight = status.Night;
            shownTemperature = status.Temperature;
            Show(WeatherModel.Build(ui.Forecast, status, strings));
        }

        /// <summary>Writes a view into the window.</summary>
        public void Show(WeatherView view)
        {
            todayIcon.Icon = view.TodayIcon;
            SetText(today, view.Today);
            SetText(season, view.Season);
            days.Show(view.Rows);
        }

        static DayRow NewDayRow(WeatherRow day)
        {
            var row = new DayRow { Root = new VisualElement { name = "tm-forecast-day-" + day.DayIndex.ToString(CultureInfo.InvariantCulture) } };
            row.Root.AddToClassList("tm-forecast__day");
            row.Weekday = Text("tm-forecast__weekday");
            row.Root.Add(row.Weekday);
            var cell = new VisualElement { pickingMode = PickingMode.Ignore };
            cell.AddToClassList("tm-forecast__condition");
            row.Icon = new ObraIcon();
            row.Icon.AddToClassList("tm-forecast__icon");
            cell.Add(row.Icon);
            row.Root.Add(cell);
            var range = new VisualElement { pickingMode = PickingMode.Ignore };
            range.AddToClassList("tm-forecast__range");
            row.Min = Text("tm-forecast__min");
            row.Max = Text(StrongClass, "tm-forecast__max");
            range.Add(row.Min);
            range.Add(row.Max);
            row.Root.Add(range);
            return row;
        }

        static void UpdateDayRow(DayRow row, WeatherRow day)
        {
            SetText(row.Weekday, day.Weekday);
            row.Icon.Icon = day.Icon;
            SetText(row.Min, day.MinText);
            SetText(row.Max, day.MaxText);
        }
    }
}
