using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine.Shared;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>What a unit body needs from the rest of the UI: the strings, the commands, the dialogs and the tooltip.</summary>
    public sealed class UnitServices
    {
        public UnitServices(StringTable strings, UiCommands commands, DialogHost dialogs, TooltipPresenter tooltip, Func<RenderFrame?> frame,
            Action<InspectTarget, string, string?> rename)
        {
            Strings = strings ?? throw new ArgumentNullException(nameof(strings));
            Commands = commands ?? throw new ArgumentNullException(nameof(commands));
            Dialogs = dialogs ?? throw new ArgumentNullException(nameof(dialogs));
            Tooltip = tooltip ?? throw new ArgumentNullException(nameof(tooltip));
            Frame = frame ?? throw new ArgumentNullException(nameof(frame));
            Rename = rename ?? throw new ArgumentNullException(nameof(rename));
        }

        public StringTable Strings { get; }

        /// <summary>Every command goes through here (UiRoot.Commands).</summary>
        public UiCommands Commands { get; }

        public DialogHost Dialogs { get; }

        public TooltipPresenter Tooltip { get; }

        /// <summary>The newest frame, for the money and the names of other units.</summary>
        public Func<RenderFrame?> Frame { get; }

        /// <summary>Opens the rename window for a target with a placeholder and the current name.</summary>
        public Action<InspectTarget, string, string?> Rename { get; }

        /// <summary>The portrait bakes of the people row; without them a unit window shows no people row.</summary>
        public PortraitServices? Portraits { get; set; }

        /// <summary>Opens a person's window beside a panel point (a click in the people row).</summary>
        public Action<string, Vector2?>? OpenPerson { get; set; }
    }

    /// <summary>
    /// The body of a unit window and of the fixed unit panel (the web's UnitWindow.tsx inside its
    /// Window): Uxml/UnitWindow cloned once, then filled from UnitWindowModel each time Show gets a
    /// new build of the slot. Its controls send their commands through UiCommands; the film change
    /// and the condo buyback ask first. A unit that left the tower keeps its last rows under the
    /// "Ya no está en la torre." note, with every control off.
    /// </summary>
    public sealed class UnitBody
    {
        public const string UssClassName = "tm-unit";
        public const string HiddenUssClassName = "tm-unit--hidden";
        const string UxmlPath = "Uxml/UnitWindow";
        const string ToneGood = "tm-unit--good";
        const string ToneWarn = "tm-unit--warn";
        const string ToneBad = "tm-unit--bad";
        const string TonePlain = "tm-unit--plain";

        static VisualTreeAsset? template;

        readonly UnitServices services;
        readonly StringTable strings;
        readonly VisualElement gone;
        readonly VisualElement venueTable;
        readonly VisualElement finances;
        readonly FinanceWeeksTable financeTable;
        readonly VisualElement tiles;
        readonly VisualElement chart;
        readonly Sparkline sparkline;
        readonly Label chartTip;
        readonly Label chartMax;
        readonly VisualElement lines;
        readonly VisualElement price;
        readonly Label priceTitle;
        readonly Slider priceSlider;
        readonly VisualElement priceMark;
        readonly IntegerField priceInput;
        readonly Label priceBand;
        readonly Toggle listed;
        readonly Toggle priority;
        readonly VisualElement chips;
        readonly VisualElement venue;
        readonly Toggle enabled;
        readonly Label enabledNote;
        readonly Label hoursTitle;
        readonly SliderInt hoursOpen;
        readonly SliderInt hoursClose;
        readonly VisualElement upgrades;
        readonly VisualElement upgradeRows;
        readonly VisualElement actions;
        readonly VisualElement filmHolder;
        readonly Button film;
        readonly VisualElement buybackHolder;
        readonly Button buyback;
        readonly List<VisualElement> controls = new List<VisualElement>();
        readonly Dictionary<string, string?> upgradeTips = new Dictionary<string, string?>();
        readonly PeopleRow? people;

        string unitId = "";
        UnitRows? rows;
        VenueChart? shownChart;
        PriceControl? shownPrice;
        string? markTip;
        string? goodReasons;
        string? badReasons;
        string? filmTip;
        bool isGone;
        bool priceDragging;
        /// <summary>True while Show writes the controls: a slider's new limits clamp its value with a change event, which must not send a price.</summary>
        bool filling;
        bool hoursDragging;
        int shownOpen;
        int shownClose;
        DialogSpec? asking;
        bool loadingBuyBack;

        public UnitBody(VisualElement parent, UnitServices services)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.services = services ?? throw new ArgumentNullException(nameof(services));
            strings = services.Strings;
            Root = new VisualElement { name = "tm-unit" };
            Root.AddToClassList(UssClassName);
            Template().CloneTree(Root);
            parent.Add(Root);

            PeopleRowSlot = Find<VisualElement>("tm-unit-people");
            if (services.Portraits != null && services.OpenPerson != null) people = new PeopleRow(PeopleRowSlot, services.Portraits, strings, services.OpenPerson);
            gone = Find<Label>("tm-unit-gone");
            ((Label)gone).text = strings.Get(StringKeys.GoneFromTower);
            venueTable = Find<VisualElement>("tm-unit-venue-table");
            finances = Find<VisualElement>("tm-unit-finances");
            financeTable = new FinanceWeeksTable(strings) { name = "tm-unit-finance-table" };
            finances.Add(financeTable);
            tiles = Find<VisualElement>("tm-unit-tiles");
            chart = Find<VisualElement>("tm-unit-chart");
            Find<Label>("tm-unit-chart-title").text = strings.Upper(StringKeys.UnitChartTitle);
            Find<Label>("tm-unit-chart-today").text = strings.Get(StringKeys.UnitChartToday);
            Find<Label>("tm-unit-chart-average").text = strings.Get(StringKeys.UnitChartAverage);
            Find<Label>("tm-unit-chart-from").text = UnitWindowModel.HourText(0);
            Find<Label>("tm-unit-chart-to").text = UnitWindowModel.HourText(VenueChart.DayHours);
            chartMax = Find<Label>("tm-unit-chart-max");
            chartTip = Find<Label>("tm-unit-chart-tip");
            chartTip.enableRichText = false;
            var plot = Find<VisualElement>("tm-unit-chart-plot");
            sparkline = new Sparkline { name = "tm-unit-sparkline" };
            plot.Insert(0, sparkline);
            plot.RegisterCallback<PointerMoveEvent>(evt => OverChart(evt.localPosition.x));
            plot.RegisterCallback<PointerLeaveEvent>(_ => HideChartTip());
            lines = Find<VisualElement>("tm-unit-lines");

            price = Find<VisualElement>("tm-unit-price");
            priceTitle = Find<Label>("tm-unit-price-title");
            priceSlider = Find<Slider>("tm-unit-price-slider");
            priceMark = Find<VisualElement>("tm-unit-price-mark");
            priceMark.RegisterCallback<PointerEnterEvent>(_ => { if (markTip != null) services.Tooltip.ShowAfterDelay(priceMark, markTip, true); });
            priceMark.RegisterCallback<PointerLeaveEvent>(_ => services.Tooltip.HideFor(priceMark));
            priceInput = Find<IntegerField>("tm-unit-price-input");
            priceInput.isDelayed = true;
            priceBand = Find<Label>("tm-unit-price-band");
            priceSlider.RegisterCallback<PointerDownEvent>(_ => priceDragging = true, TrickleDown.TrickleDown);
            priceSlider.RegisterCallback<PointerUpEvent>(_ => EndPriceDrag(), TrickleDown.TrickleDown);
            priceSlider.RegisterValueChangedCallback(evt =>
            {
                var shown = shownPrice;
                if (shown == null || filling) return;
                var next = UnitWindowModel.ClampPrice(evt.newValue, shown.Value.Min, shown.Value.Max, shown.Value.Step);
                priceInput.SetValueWithoutNotify((int)next);
                if (!priceDragging) CommitPrice(next);
            });
            priceInput.RegisterValueChangedCallback(evt =>
            {
                if (!filling) CommitPrice(evt.newValue);
            });

            listed = Find<Toggle>("tm-unit-listed");
            listed.RegisterValueChangedCallback(evt => Send(new SetListedCommand { UnitId = unitId, Listed = evt.newValue }));
            priority = Find<Toggle>("tm-unit-priority");
            priority.text = strings.Get(StringKeys.UnitSitePriority);
            priority.RegisterValueChangedCallback(evt => Send(new SetSitePriorityCommand { UnitId = unitId, Priority = evt.newValue }));
            chips = Find<VisualElement>("tm-unit-chips");

            venue = Find<VisualElement>("tm-unit-venue");
            enabled = Find<Toggle>("tm-unit-enabled");
            enabled.text = strings.Get(StringKeys.UnitEnabled);
            enabled.RegisterValueChangedCallback(evt => Send(new SetVenueEnabledCommand { UnitId = unitId, Enabled = evt.newValue }));
            enabledNote = Find<Label>("tm-unit-enabled-note");
            enabledNote.text = strings.Get(StringKeys.UnitEnabledFromTomorrow);
            hoursTitle = Find<Label>("tm-unit-hours-title");
            Find<Label>("tm-unit-hours-open-label").text = strings.Get(StringKeys.UnitHoursOpen);
            Find<Label>("tm-unit-hours-close-label").text = strings.Get(StringKeys.UnitHoursClose);
            hoursOpen = Find<SliderInt>("tm-unit-hours-open");
            hoursClose = Find<SliderInt>("tm-unit-hours-close");
            WireHours(hoursOpen, true);
            WireHours(hoursClose, false);

            upgrades = Find<VisualElement>("tm-unit-upgrades");
            Find<Label>("tm-unit-upgrades-title").text = strings.Get(StringKeys.UnitUpgrades);
            upgradeRows = Find<VisualElement>("tm-unit-upgrade-rows");
            actions = Find<VisualElement>("tm-unit-actions");
            filmHolder = Find<VisualElement>("tm-unit-film-holder");
            film = Find<Button>("tm-unit-film");
            film.text = strings.Upper(StringKeys.UnitChangeFilm);
            film.clicked += AskFilm;
            filmHolder.RegisterCallback<PointerEnterEvent>(_ => { if (filmTip != null) services.Tooltip.ShowAfterDelay(filmHolder, filmTip, true); });
            filmHolder.RegisterCallback<PointerLeaveEvent>(_ => services.Tooltip.HideFor(filmHolder));
            buybackHolder = Find<VisualElement>("tm-unit-buyback-holder");
            buyback = Find<Button>("tm-unit-buyback");
            buyback.text = strings.Upper(StringKeys.UnitBuyBack);
            buyback.clicked += AskBuyBack;

            controls.AddRange(new VisualElement[] { priceSlider, priceInput, listed, priority, enabled, hoursOpen, hoursClose, film, buyback });
            foreach (var label in Root.Query<Label>().ToList()) label.enableRichText = false;
            ShowNothing();
        }

        /// <summary>The body's element, inside the window body or the panel.</summary>
        public VisualElement Root { get; }

        /// <summary>Where the people row goes.</summary>
        public VisualElement PeopleRowSlot { get; }

        /// <summary>The portraits of the unit's people, or null without portrait services.</summary>
        public PeopleRow? People => people;

        /// <summary>Once a frame: the people row bakes again after a change of the UI scale; nothing otherwise.</summary>
        public void RefreshPortraits() => people?.Refresh();

        /// <summary>The weeks table of a unit that keeps its own finances (venues, parking).</summary>
        public FinanceWeeksTable WeeksTable => financeTable;

        /// <summary>True while the weeks table shows.</summary>
        public bool ShowsFinances => !finances.ClassListContains(HiddenUssClassName);

        /// <summary>The model of the last build shown, or null before the first.</summary>
        public UnitRows? Rows => rows;

        /// <summary>True when the unit left the tower.</summary>
        public bool Gone => isGone;

        /// <summary>The unit the body is about.</summary>
        public string UnitId
        {
            get => unitId;
            set => unitId = value ?? "";
        }

        /// <summary>A slot that has not been built yet: a blank body, never "gone".</summary>
        public void ShowNothing()
        {
            rows = null;
            isGone = false;
            foreach (var child in Root.Children()) Show(child, false);
        }

        /// <summary>The unit left the tower: the note, the last rows kept, every control off.</summary>
        public void ShowGone()
        {
            isGone = true;
            Show(gone, true);
            foreach (var control in controls) control.SetEnabled(false);
            foreach (var button in upgradeRows.Query<Button>().ToList()) button.SetEnabled(false);
            CloseAsking();
        }

        /// <summary>A new build of the slot. Allocates; called only when the slot's version moved.</summary>
        public void Show(UnitInspection view, double money)
        {
            if (view == null) throw new ArgumentNullException(nameof(view));
            isGone = false;
            unitId = view.Id;
            var built = UnitWindowModel.Build(view, strings, LabelOf);
            rows = built;
            filling = true;
            try
            {
                Fill(view, money, built);
            }
            finally
            {
                filling = false;
            }
        }

        void Fill(UnitInspection view, double money, UnitRows built)
        {
            Show(PeopleRowSlot, true);
            people?.Show(built.People, view.Inside, view.PersonKinds);
            Show(gone, false);
            foreach (var control in controls) control.SetEnabled(true);
            buyback.SetEnabled(!loadingBuyBack);

            FillVenueTable(built);
            FillFinances(view);
            FillTiles(built, view);
            FillChart(built.Chart);
            FillLines(built);
            FillPrice(built);
            Show(listed, built.Listed.HasValue);
            if (built.Listed.HasValue)
            {
                listed.text = built.ListedLabel;
                listed.SetValueWithoutNotify(built.Listed.Value);
            }
            Show(priority, built.Priority.HasValue);
            if (built.Priority.HasValue) priority.SetValueWithoutNotify(built.Priority.Value);
            FillChips(built);
            FillVenue(built);
            FillUpgrades(view, money);
            var filmState = UnitWindowModel.FilmChange(money, false, strings);
            filmTip = filmState.Tooltip;
            Show(filmHolder, built.FilmChange);
            film.SetEnabled(!filmState.Disabled);
            Show(buybackHolder, built.BuyBack);
            Show(actions, built.FilmChange || built.BuyBack);
        }

        static void Show(VisualElement element, bool shown) => element.EnableInClassList(HiddenUssClassName, !shown);

        static void Tone(VisualElement element, RowTone tone)
        {
            element.EnableInClassList(ToneGood, tone == RowTone.Good);
            element.EnableInClassList(ToneWarn, tone == RowTone.Warn);
            element.EnableInClassList(ToneBad, tone == RowTone.Bad);
            element.EnableInClassList(TonePlain, tone == RowTone.Plain);
        }

        static Label Text(string text, string className)
        {
            var label = new Label(text) { enableRichText = false };
            label.AddToClassList(className);
            return label;
        }

        /// <summary>The title of another unit of the tower from the newest layout (the parking holder's unit).</summary>
        string? LabelOf(string otherId)
        {
            var layout = services.Frame()?.Layout;
            if (layout == null) return null;
            foreach (var unit in layout.Units)
            {
                if (unit.Id == otherId) return UnitWindowModel.UnitTitle(strings, null, unit.Type, unit.Level);
            }
            return null;
        }

        // ---- Sections ----

        /// <summary>
        /// True when the container's children are the rows of these ids in this order, so a build
        /// with the same shape updates them in place: the element under the pointer stays, with its
        /// handlers and its tooltip. Each row's element keeps its id in userData.
        /// </summary>
        static bool SameShape(VisualElement container, int count, Func<int, string> idAt)
        {
            if (container.childCount != count) return false;
            for (var index = 0; index < count; index++)
            {
                if (!(container[index].userData is string id) || id != idAt(index)) return false;
            }
            return true;
        }

        static void SetText(VisualElement label, string text)
        {
            var shown = (Label)label;
            if (shown.text != text) shown.text = text;
        }

        /// <summary>A fast food's or restaurant's day: the result row, as the finance window's last line.</summary>
        void FillVenueTable(UnitRows built)
        {
            var isVenue = built.Chart != null;
            Show(venueTable, isVenue && built.Tiles.Count > 0);
            if (!isVenue)
            {
                venueTable.Clear();
                return;
            }
            var rows = built.Tiles;
            if (!SameShape(venueTable, rows.Count, index => rows[index].Id))
            {
                venueTable.Clear();
                foreach (var row in rows)
                {
                    var line = new VisualElement { userData = row.Id };
                    line.AddToClassList("tm-unit__table-row");
                    if (row.Id == "result") line.AddToClassList("tm-unit__table-result");
                    line.Add(Text("", "tm-unit__table-label"));
                    line.Add(Text("", "tm-unit__table-value"));
                    venueTable.Add(line);
                }
            }
            for (var index = 0; index < rows.Count; index++)
            {
                var line = venueTable[index];
                Tone(line, rows[index].Tone);
                SetText(line[0], rows[index].Label);
                SetText(line[1], rows[index].Value);
            }
        }

        /// <summary>
        /// The unit's weeks (the web's unitFinanceTable in UnitWindow.tsx): the categories its type
        /// always shows and any other it moved money in, updated in place by row id.
        /// </summary>
        void FillFinances(UnitInspection view)
        {
            Show(finances, view.HasFinances);
            if (!view.HasFinances) return;
            financeTable.Show(FinanceTable.UnitRows(view.Finances, UnitWindowModel.FinanceCategoriesOf(view.Type)));
        }

        void FillTiles(UnitRows built, UnitInspection view)
        {
            var shown = built.Chart == null && built.Tiles.Count > 0;
            Show(tiles, shown);
            goodReasons = Join(built.Reasons, RowTone.Good);
            badReasons = Join(built.Reasons, RowTone.Bad);
            if (!shown)
            {
                tiles.Clear();
                return;
            }
            var rows = built.Tiles;
            if (!SameShape(tiles, rows.Count, index => rows[index].Id))
            {
                tiles.Clear();
                foreach (var row in rows)
                {
                    var tile = new VisualElement { name = "tm-unit-tile-" + row.Id, userData = row.Id };
                    tile.AddToClassList("tm-unit__tile");
                    tile.Add(Text("", "tm-unit__tile-label"));
                    tile.Add(Text("", "tm-unit__tile-value"));
                    if (row.Id == "evaluation")
                    {
                        // The reasons are read when the tooltip opens, so a new build needs no new handler.
                        tile.focusable = true;
                        tile.RegisterCallback<PointerEnterEvent>(_ => ShowReasons(tile));
                        tile.RegisterCallback<FocusInEvent>(_ => ShowReasons(tile));
                        tile.RegisterCallback<PointerLeaveEvent>(_ => services.Tooltip.HideFor(tile));
                        tile.RegisterCallback<FocusOutEvent>(_ => services.Tooltip.HideFor(tile));
                    }
                    tiles.Add(tile);
                }
            }
            for (var index = 0; index < rows.Count; index++)
            {
                var tile = tiles[index];
                Tone(tile, rows[index].Tone);
                SetText(tile[0], strings.UpperOf(rows[index].Label));
                SetText(tile[1], rows[index].Value);
            }
        }

        void ShowReasons(VisualElement tile)
        {
            if (goodReasons == null && badReasons == null) return;
            services.Tooltip.ShowLinesAfterDelay(tile, goodReasons, badReasons, false);
        }

        /// <summary>The lines of one tone, one per line, or null when there are none.</summary>
        static string? Join(List<ReasonLine> reasons, RowTone tone)
        {
            StringBuilder? text = null;
            foreach (var line in reasons)
            {
                if (line.Tone != tone) continue;
                if (text == null) text = new StringBuilder();
                else text.Append('\n');
                text.Append(line.Text);
            }
            return text?.ToString();
        }

        void FillChart(VenueChart? venueChart)
        {
            shownChart = venueChart;
            Show(chart, venueChart != null);
            HideChartTip();
            if (venueChart == null) return;
            sparkline.SetChart(venueChart);
            chartMax.text = strings.Format(StringKeys.ChartMax, ("n", UnitWindowModel.NumberText(venueChart.Max)));
        }

        void OverChart(float localX)
        {
            var shown = shownChart;
            if (shown == null) return;
            var x = sparkline.ChartX(localX - sparkline.layout.x);
            // Hours of the day across the plot; a closed hour shows no tip.
            var index = (int)Math.Floor(x / VenueChart.Width * VenueChart.DayHours) - shown.StartHour;
            if (index < 0 || index >= shown.Hours)
            {
                HideChartTip();
                return;
            }
            var text = UnitWindowModel.HourText(shown.StartHour + index) + "\n"
                + strings.Format(StringKeys.UnitChartTipToday, ("n", UnitWindowModel.NumberText(index < shown.TodayValues.Count ? shown.TodayValues[index] : 0)));
            if (shown.AverageValues.Count > 0)
            {
                text += "\n" + strings.Format(StringKeys.UnitChartTipAverage, ("n", UnitWindowModel.NumberText(index < shown.AverageValues.Count ? shown.AverageValues[index] : 0)));
            }
            if (chartTip.text != text) chartTip.text = text;
            chartTip.style.left = sparkline.layout.x + sparkline.LocalX(shown.PointX[index]);
            chartTip.style.display = DisplayStyle.Flex;
        }

        void HideChartTip() => chartTip.style.display = DisplayStyle.None;

        void FillLines(UnitRows built)
        {
            var rows = built.Lines;
            Show(lines, rows.Count > 0);
            if (!SameShape(lines, rows.Count, index => rows[index].Id))
            {
                lines.Clear();
                foreach (var row in rows)
                {
                    var line = new VisualElement { name = "tm-unit-row-" + row.Id, userData = row.Id };
                    line.AddToClassList("tm-unit__row");
                    line.Add(Text("", "tm-unit__row-label"));
                    line.Add(Text("", "tm-unit__row-value"));
                    lines.Add(line);
                }
            }
            for (var index = 0; index < rows.Count; index++)
            {
                SetText(lines[index][0], rows[index].Label);
                SetText(lines[index][1], rows[index].Value);
            }
        }

        void FillPrice(UnitRows built)
        {
            shownPrice = built.Price;
            var shown = built.PriceLabel != null && built.Price.HasValue;
            Show(price, shown);
            if (!shown) return;
            var control = built.Price!.Value;
            priceTitle.text = built.PriceLabel;
            priceSlider.lowValue = (float)control.Min;
            priceSlider.highValue = (float)control.Max;
            if (!priceDragging) priceSlider.SetValueWithoutNotify((float)control.Price);
            if (priceInput.focusController?.focusedElement != priceInput) priceInput.SetValueWithoutNotify((int)control.Price);
            markTip = built.AppraisalMark;
            Show(priceMark, control.Appraisal > 0);
            priceMark.style.left = Length.Percent((float)UnitWindowModel.AppraisalPercent(control.Appraisal, control.Min, control.Max));
            Show(priceBand, built.PriceBandLabel != null);
            priceBand.text = built.PriceBandLabel ?? "";
        }

        void EndPriceDrag()
        {
            if (!priceDragging) return;
            priceDragging = false;
            var shown = shownPrice;
            if (shown == null) return;
            CommitPrice(UnitWindowModel.ClampPrice(priceSlider.value, shown.Value.Min, shown.Value.Max, shown.Value.Step));
        }

        /// <summary>A typed or dragged price, kept to the limits and the step, sent when it differs from the unit's.</summary>
        void CommitPrice(double value)
        {
            var shown = shownPrice;
            if (shown == null || isGone) return;
            var next = UnitWindowModel.ClampPrice(value, shown.Value.Min, shown.Value.Max, shown.Value.Step);
            priceInput.SetValueWithoutNotify((int)next);
            priceSlider.SetValueWithoutNotify((float)next);
            if (next == shown.Value.Price) return;
            Send(new SetPriceCommand { UnitId = unitId, Price = next });
        }

        void FillChips(UnitRows built)
        {
            var rows = built.Chips;
            Show(chips, rows.Count > 0);
            if (!SameShape(chips, rows.Count, index => rows[index].Id))
            {
                chips.Clear();
                foreach (var row in rows)
                {
                    var chip = Text("", "tm-unit__chip");
                    chip.userData = row.Id;
                    chips.Add(chip);
                }
            }
            for (var index = 0; index < rows.Count; index++) SetText(chips[index], rows[index].Label + " · " + rows[index].Value);
        }

        void FillVenue(UnitRows built)
        {
            Show(venue, built.VenueControls);
            if (!built.VenueControls) return;
            enabled.SetValueWithoutNotify(built.VenueEnabled);
            Show(enabledNote, built.VenueEnabled != built.VenueActiveToday);
            if (hoursDragging) return;
            shownOpen = built.HoursOpen;
            shownClose = built.HoursClose;
            hoursOpen.SetValueWithoutNotify(shownOpen);
            hoursClose.SetValueWithoutNotify(shownClose);
            HoursTitle(shownOpen, shownClose);
        }

        void HoursTitle(int open, int close)
        {
            hoursTitle.text = strings.Format(StringKeys.UnitHoursSlider, ("from", UnitWindowModel.HourText(open)), ("to", UnitWindowModel.HourText(close)));
        }

        void WireHours(SliderInt slider, bool isOpen)
        {
            slider.RegisterCallback<PointerDownEvent>(_ => hoursDragging = true, TrickleDown.TrickleDown);
            slider.RegisterCallback<PointerUpEvent>(_ =>
            {
                if (!hoursDragging) return;
                hoursDragging = false;
                CommitHours(isOpen);
            }, TrickleDown.TrickleDown);
            slider.RegisterValueChangedCallback(_ =>
            {
                if (filling) return;
                var (open, close) = UnitWindowModel.ClampHours(hoursOpen.value, hoursClose.value, isOpen);
                HoursTitle(open, close);
                if (!hoursDragging) CommitHours(isOpen);
            });
        }

        /// <summary>The hours after one end moved, kept an hour apart, sent when they changed.</summary>
        void CommitHours(bool movedOpen)
        {
            var (open, close) = UnitWindowModel.ClampHours(hoursOpen.value, hoursClose.value, movedOpen);
            hoursOpen.SetValueWithoutNotify(open);
            hoursClose.SetValueWithoutNotify(close);
            HoursTitle(open, close);
            if (isGone || (open == shownOpen && close == shownClose)) return;
            shownOpen = open;
            shownClose = close;
            Send(new SetVenueHoursCommand { UnitId = unitId, Open = open, Close = close });
        }

        void FillUpgrades(UnitInspection view, double money)
        {
            var list = UnitWindowModel.UpgradeRows(view, money, false, strings);
            Show(upgrades, list.Count > 0);
            upgradeTips.Clear();
            foreach (var row in list) upgradeTips[row.Id] = row.Tooltip;
            if (!SameShape(upgradeRows, list.Count, index => list[index].Id))
            {
                upgradeRows.Clear();
                foreach (var row in list)
                {
                    var upgradeId = row.Id;
                    var line = new VisualElement { name = "tm-unit-upgrade-" + upgradeId, userData = upgradeId };
                    line.AddToClassList("tm-unit__upgrade");
                    line.Add(Text("", "tm-unit__upgrade-name"));
                    line.Add(Text("", "tm-unit__upgrade-level"));
                    var holder = new VisualElement();
                    holder.AddToClassList("tm-unit__action");
                    var button = new Button { name = "tm-unit-upgrade-buy-" + upgradeId };
                    button.AddToClassList("tm-button");
                    button.clicked += () => Send(new BuyUpgradeCommand { UnitId = unitId, UpgradeId = upgradeId });
                    // The tooltip is read when the pointer comes in, so a new build keeps the handlers.
                    holder.RegisterCallback<PointerEnterEvent>(_ =>
                    {
                        if (upgradeTips.TryGetValue(upgradeId, out var tip) && tip != null) services.Tooltip.ShowAfterDelay(holder, tip, true);
                    });
                    holder.RegisterCallback<PointerLeaveEvent>(_ => services.Tooltip.HideFor(holder));
                    holder.Add(button);
                    line.Add(holder);
                    upgradeRows.Add(line);
                }
            }
            for (var index = 0; index < list.Count; index++)
            {
                var row = list[index];
                var line = upgradeRows[index];
                SetText(line[0], row.Label);
                SetText(line[1], row.LevelText);
                var button = (Button)line[2][0];
                var text = row.PriceText == null
                    ? strings.Upper(StringKeys.UnitUpgradeMax)
                    : strings.UpperOf(strings.Get(StringKeys.UnitUpgradeBuy) + " " + row.PriceText);
                if (button.text != text) button.text = text;
                button.SetEnabled(!row.Disabled);
            }
        }

        // ---- Commands and questions ----

        void Send(Command command)
        {
            if (isGone || filling || unitId.Length == 0) return;
            services.Commands.Submit(command);
        }

        /// <summary>The film change asks first (dialog.changeFilm); Cambiar sends it.</summary>
        void AskFilm()
        {
            if (isGone) return;
            var id = unitId;
            Ask(new DialogSpec(DialogIds.ChangeFilm, DialogKind.Confirm,
                strings.Upper(StringKeys.ChangeFilmTitle),
                strings.Get(StringKeys.ChangeFilmBody),
                new[]
                {
                    new DialogButton(strings.Upper(StringKeys.ChangeFilmConfirm), () => Answered(() => services.Commands.Submit(new ChangeFilmCommand { UnitId = id }))),
                    new DialogButton(strings.Upper(StringKeys.Cancel), () => Answered(null)),
                }, 1));
        }

        /// <summary>
        /// The buyback of a sold condo asks first, with today's buyback price read from the host
        /// (UnitDealsQuery), which BuyBackCondoCommand must carry.
        /// </summary>
        void AskBuyBack()
        {
            if (isGone || loadingBuyBack) return;
            var id = unitId;
            // The button waits for the price; without a real one nothing is asked or sent.
            loadingBuyBack = true;
            buyback.SetEnabled(false);
            services.Commands.Load(new[] { id }, deals =>
            {
                loadingBuyBack = false;
                if (id != unitId || isGone) return;
                buyback.SetEnabled(true);
                var amount = deals?.BuyBackPrice(id) ?? 0;
                if (!(amount > 0)) return;
                Ask(new DialogSpec(DialogIds.BuyBack, DialogKind.Confirm,
                    strings.Upper(StringKeys.BuyBackUnitTitle),
                    strings.Get(StringKeys.BuyBackUnitBody),
                    new[]
                    {
                        new DialogButton(strings.UpperOf(strings.Format(StringKeys.BuyBackCondoConfirm, ("price", UiFormat.Money(amount)))),
                            () => Answered(() => services.Commands.Submit(new BuyBackCondoCommand { UnitId = id, Price = amount })), true),
                        new DialogButton(strings.Upper(StringKeys.Cancel), () => Answered(null)),
                    }, 1));
            });
        }

        void Ask(DialogSpec spec)
        {
            CloseAsking();
            asking = spec;
            services.Dialogs.Show(spec);
        }

        void Answered(Action? then)
        {
            asking = null;
            then?.Invoke();
        }

        /// <summary>Closes the question this body asked, unanswered (the window closed or the unit left).</summary>
        public void CloseAsking()
        {
            if (asking == null) return;
            services.Dialogs.Close(asking);
            asking = null;
        }

        T Find<T>(string name) where T : VisualElement =>
            Root.Q<T>(name) ?? throw new InvalidOperationException(UxmlPath + " has no " + name);

        static VisualTreeAsset Template()
        {
            if (template == null) template = Resources.Load<VisualTreeAsset>(UxmlPath) ?? throw new InvalidOperationException("Resources/" + UxmlPath + ".uxml is missing");
            return template;
        }
    }

    /// <summary>The ids of the unit window's confirm dialogs.</summary>
    public static class DialogIds
    {
        public const string ChangeFilm = "changeFilm";
        public const string BuyBack = "buyBackUnit";
    }
}
