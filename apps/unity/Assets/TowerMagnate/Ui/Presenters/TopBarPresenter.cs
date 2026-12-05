using System;
using System.Collections.Generic;
using System.Globalization;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// The top bar (the web's StatusPanel), from Uxml/TopBar: logo (opens the Menú), date, money
    /// (opens Finanzas), population, stars (opens Estrellas), weather (opens Pronóstico), the
    /// save-failing and offline tags, a spacer, the overlay selector slot and the window buttons
    /// Mapa, Objetivos, Seguidos, Avisos and Música. When
    /// StatusLayout says the window buttons do not fit, they leave the bar and their rows show in
    /// the Menú. The values come from the frame while the tower runs; each is written only when
    /// it changed, and texts that change come from strings made once, so a steady frame allocates
    /// nothing.
    /// </summary>
    public sealed class TopBarPresenter
    {
        public const string UssClassName = "tm-topbar";
        public const string ItemUssClassName = "tm-topbar__item";
        public const string FirstItemUssClassName = "tm-topbar__item--first";
        public const string LogoOpenUssClassName = "tm-topbar__logo--open";
        public const string WeekendUssClassName = "tm-topbar__weekday--weekend";
        public const string NegativeUssClassName = "tm-topbar__money--negative";
        public const string MoneyOpenUssClassName = "tm-topbar__money--open";
        public const string WeatherOpenUssClassName = "tm-topbar__weather--open";
        public const string WindowUssClassName = "tm-topbar__window";
        public const string WindowOpenUssClassName = "tm-topbar__window--open";
        public const string StarUssClassName = "tm-topbar__star";
        public const string StarFilledUssClassName = "tm-topbar__star--filled";
        public const string NextStarReadyUssClassName = "tm-topbar__next-star--ready";
        public const string BadgeUssClassName = "tm-topbar__badge";

        /// <summary>The Menú rows of the window buttons, in the bar's order; group 0, the first of the list.</summary>
        public static readonly string[] WindowRowIds = { "window.map", "window.goals", "window.followed", "window.avisos", "window.music" };

        public const int WindowRowGroup = 0;

        /// <summary>Above this the badge shows <c>9+</c>.</summary>
        public const int MaxBadgeCount = 9;

        const string UxmlPath = "Uxml/TopBar";
        const string WeatherLabelKey = "ui.weather";
        const string ShadowToken = "--shadow-control";
        const int StarSlots = 5;

        static readonly string[] WindowLabelKeys = { StringKeys.WindowMap, StringKeys.WindowGoals, StringKeys.WindowFollowed, StringKeys.WindowNotices, StringKeys.WindowMusic };
        static readonly string[] WindowIcons = { "map", "check", "eye", "bell", "music" };

        /// <summary>The window each button opens and closes.</summary>
        static readonly WindowKind[] WindowKinds = { WindowKind.Map, WindowKind.Goals, WindowKind.Followed, WindowKind.Avisos, WindowKind.Music };

        const int AvisosButton = 3;

        static VisualTreeAsset? template;

        readonly StringTable strings;
        readonly WindowHost windows;
        readonly MenuPresenter menu;
        readonly Func<Vector2> sizeUi;

        readonly VisualElement dateBlock;
        readonly VisualElement moneyBlock;
        readonly VisualElement populationBlock;
        readonly VisualElement starsBlock;
        readonly VisualElement weatherBlock;
        readonly VisualElement moneyFace;
        readonly VisualElement weatherFace;
        readonly Label weekdayLabel;
        readonly Label dayLineLabel;
        readonly Label towerTag;
        readonly VisualElement nextStar;
        readonly VisualElement nextStarFill;
        readonly Label saveFailing;
        readonly Label offline;
        readonly DigitText time = new DigitText();
        readonly DigitText year = new DigitText();
        readonly DigitText money = new DigitText();
        readonly DigitText population = new DigitText();
        readonly DigitText temperature = new DigitText();
        readonly ObraIcon weatherIcon = new ObraIcon();
        readonly StarMark[] stars = new StarMark[StarSlots];
        readonly VisualElement[] windowFaces = new VisualElement[WindowRowIds.Length];
        readonly Shadowed[] windowBlocks = new Shadowed[WindowRowIds.Length];
        readonly bool[] windowOpen = new bool[WindowRowIds.Length];
        readonly Action[] windowClicks = new Action[WindowRowIds.Length];
        readonly Label badge;

        readonly string[] weekdays = new string[7];
        readonly string[] badgeTexts = new string[MaxBadgeCount + 2];
        readonly Dictionary<string, string> upperDayLines = new Dictionary<string, string>(StringComparer.Ordinal);

        bool? running;
        int epoch = -1;
        int statusVersion = -1;
        int weekday = -1;
        int day = -1;
        int filled = -1;
        bool? towerRank;
        int nextDone = -1;
        int nextTotal = -1;
        string? weatherIconName;
        double shownMoney = double.NaN;
        bool? infinite;
        bool? negative;
        int shownPopulation = int.MinValue;
        StatusBlock? shownStatus;
        bool? financeOpen;
        bool? forecastOpen;
        SaveStatus? save;
        int blockCount = StatusLayout.BaseBlockCount;
        // The items left of the spacer and their laid-out width (gaps included); negative until laid out.
        VisualElement[] baseItems = Array.Empty<VisualElement>();
        float measuredBlocks = -1f;
        int unread = -1;
        bool fitKnown;

        public TopBarPresenter(VisualElement layer, StringTable strings, WindowHost windows, MenuPresenter menu, Func<Vector2> sizeUi)
        {
            this.strings = strings ?? throw new ArgumentNullException(nameof(strings));
            this.windows = windows ?? throw new ArgumentNullException(nameof(windows));
            this.menu = menu ?? throw new ArgumentNullException(nameof(menu));
            this.sizeUi = sizeUi ?? throw new ArgumentNullException(nameof(sizeUi));

            var holder = new VisualElement();
            Template().CloneTree(holder);
            Root = Find<VisualElement>(holder, "tm-topbar");
            layer.Add(Root);

            Logo = Find<VisualElement>(Root, "tm-topbar-logo");
            Find<Label>(Root, "tm-topbar-logo-top").text = strings.Get(StringKeys.GameNameTop);
            Find<Label>(Root, "tm-topbar-logo-bottom").text = strings.Get(StringKeys.GameNameBottom);
            Logo.AddManipulator(new Clickable(menu.Toggle));
            Wrap(Logo).AddToClassList(FirstItemUssClassName);
            menu.SetAnchor(Logo);
            menu.OpenChanged += open => Logo.EnableInClassList(LogoOpenUssClassName, open);

            var dateFace = Find<VisualElement>(Root, "tm-topbar-date");
            time.AddToClassList("tm-topbar__time");
            Find<VisualElement>(dateFace, "tm-topbar-time-slot").Add(time);
            // Labels whose text changes in play have rich text off: with it on, each change allocates.
            weekdayLabel = Find<Label>(dateFace, "tm-topbar-weekday");
            weekdayLabel.enableRichText = false;
            dayLineLabel = Find<Label>(dateFace, "tm-topbar-day-line");
            dayLineLabel.enableRichText = false;
            // A label drops a trailing space from its width, so the space before the year is a margin.
            var yearLead = Find<Label>(dateFace, "tm-topbar-year-lead");
            var lead = strings.UpperOf(CalendarText.YearLead);
            yearLead.text = lead.TrimEnd();
            yearLead.EnableInClassList("tm-topbar__year-lead--spaced", yearLead.text.Length < lead.Length);
            year.AddToClassList("tm-topbar__day-text");
            Find<VisualElement>(dateFace, "tm-topbar-day").Add(year);
            for (var index = 0; index < weekdays.Length; index++) weekdays[index] = strings.UpperOf(CalendarText.Weekday(strings, index));
            dateBlock = Wrap(dateFace);

            moneyFace = Find<VisualElement>(Root, "tm-topbar-money");
            money.AddToClassList("tm-topbar__money-value");
            moneyFace.Add(money);
            moneyFace.AddManipulator(new Clickable(() => windows.Toggle(WindowKind.Finance)));
            moneyFace.tooltip = strings.Get(StringKeys.WindowFinance);
            moneyBlock = Wrap(moneyFace);

            var populationFace = Find<VisualElement>(Root, "tm-topbar-population");
            Find<Label>(populationFace, "tm-topbar-population-label").text = PopulationWord(strings);
            population.AddToClassList("tm-topbar__population-value");
            populationFace.Add(population);
            populationBlock = Wrap(populationFace);

            var starsFace = Find<VisualElement>(Root, "tm-topbar-stars");
            for (var index = 0; index < StarSlots; index++)
            {
                var star = new StarMark();
                star.AddToClassList(StarUssClassName);
                if (index == 0) star.AddToClassList("tm-topbar__star--first");
                stars[index] = star;
                starsFace.Insert(index, star);
            }
            towerTag = Find<Label>(starsFace, "tm-topbar-tower");
            towerTag.text = strings.Upper(StringKeys.TowerRank);
            towerTag.style.display = DisplayStyle.None;
            nextStar = Find<VisualElement>(starsFace, "tm-topbar-next-star");
            nextStarFill = Find<VisualElement>(nextStar, "tm-topbar-next-star-fill");
            nextStar.style.display = DisplayStyle.None;
            starsFace.AddManipulator(new Clickable(() => windows.Toggle(WindowKind.Stars)));
            // The hover texts are made when the pointer comes over the block (TooltipPresenter.ShowTitlesUnder reads them after).
            starsFace.RegisterCallback<PointerOverEvent>(_ => starsFace.tooltip = StarsTitle());
            starsBlock = Wrap(starsFace);

            weatherFace = Find<VisualElement>(Root, "tm-topbar-weather");
            weatherIcon.AddToClassList("tm-topbar__weather-icon");
            weatherFace.Add(weatherIcon);
            temperature.AddToClassList("tm-topbar__temperature");
            weatherFace.Add(temperature);
            weatherFace.AddManipulator(new Clickable(() => windows.Toggle(WindowKind.Forecast)));
            weatherFace.RegisterCallback<PointerOverEvent>(_ => weatherFace.tooltip = WeatherTitle());
            weatherBlock = Wrap(weatherFace);

            saveFailing = Find<Label>(Root, "tm-topbar-save-failing");
            saveFailing.text = strings.Get(StringKeys.SaveFailing);
            saveFailing.style.display = DisplayStyle.None;
            offline = Find<Label>(Root, "tm-topbar-offline");
            offline.text = strings.Get(StringKeys.Offline);
            offline.style.display = DisplayStyle.None;

            OverlaySlot = Find<VisualElement>(Root, "tm-topbar-overlay");
            WindowGroup = Find<VisualElement>(Root, "tm-topbar-windows");
            badge = new Label { name = "tm-topbar-badge", pickingMode = PickingMode.Ignore, enableRichText = false };
            badge.AddToClassList(BadgeUssClassName);
            badge.style.display = DisplayStyle.None;
            for (var index = 0; index < badgeTexts.Length; index++)
            {
                badgeTexts[index] = index <= MaxBadgeCount
                    ? index.ToString(CultureInfo.InvariantCulture)
                    : MaxBadgeCount.ToString(CultureInfo.InvariantCulture) + "+";
            }
            BuildWindowButtons();

            var spacer = Find<VisualElement>(Root, "tm-topbar-spacer");
            var items = new List<VisualElement>();
            for (var index = 0; index < Root.childCount && Root[index] != spacer; index++) items.Add(Root[index]);
            baseItems = items.ToArray();
            foreach (var item in baseItems) item.RegisterCallback<GeometryChangedEvent>(OnBaseGeometry);

            SetValuesShown(false);
            UpdateFit();
        }

        /// <summary>The bar: 38 tall, 8 in from the top and both sides.</summary>
        public VisualElement Root { get; }

        /// <summary>The logo block's face, which opens the Menú.</summary>
        public VisualElement Logo { get; }

        /// <summary>Where the overlay selector goes, between the spacer and the window buttons.</summary>
        public VisualElement OverlaySlot { get; }

        /// <summary>
        /// True while the overlay selector has room for its names; false shows the digits 1 to 6.
        /// The window buttons give way first, so the names show wherever the buttons fit.
        /// </summary>
        public bool OverlayNamesShown { get; private set; } = true;

        /// <summary>Raised when the window buttons or the overlay names come or go.</summary>
        public event Action? FitChanged;

        /// <summary>The five window buttons, hidden when they moved into the Menú.</summary>
        public VisualElement WindowGroup { get; }

        /// <summary>True while the window buttons are on the bar; false while they are rows of the Menú.</summary>
        public bool WindowButtonsShown { get; private set; } = true;

        /// <summary>Puts the speed row under the date block; it hides with the date while no tower runs.</summary>
        public void HostSpeedRow(VisualElement row)
        {
            if (row == null) throw new ArgumentNullException(nameof(row));
            // In the block's hierarchy, beside its face: the row is placed absolutely under it.
            dateBlock.hierarchy.Add(row);
        }

        /// <summary>The unread count on the Avisos button (tests).</summary>
        internal Label Badge => badge;

        /// <summary>The unread notices on the Avisos button: hidden at 0, the count up to 9, 9+ above.</summary>
        public void SetUnread(int count)
        {
            if (count < 0) count = 0;
            if (count > MaxBadgeCount) count = MaxBadgeCount + 1;
            if (count == unread) return;
            unread = count;
            badge.style.display = count == 0 ? DisplayStyle.None : DisplayStyle.Flex;
            if (count > 0) badge.text = badgeTexts[count];
        }

        /// <summary>Moves the window buttons between the bar and the Menú; UiRoot calls it when the scale changes.</summary>
        public void UpdateFit()
        {
            var width = sizeUi().x;
            // The blocks' real width once they are laid out (statusFits measures them too), else the nominal one.
            var blocks = measuredBlocks >= 0f ? measuredBlocks : StatusLayout.NominalBlocks(blockCount);
            var fits = StatusLayout.WindowButtonsFitBlocks(width, blocks);
            var names = fits || StatusLayout.OverlayNamesFitBlocks(width, blocks);
            if (fitKnown && fits == WindowButtonsShown && names == OverlayNamesShown) return;
            fitKnown = true;
            WindowButtonsShown = fits;
            OverlayNamesShown = names;
            WindowGroup.style.display = fits ? DisplayStyle.Flex : DisplayStyle.None;
            foreach (var id in WindowRowIds) menu.SetRowShown(id, !fits);
            FitChanged?.Invoke();
        }

        /// <summary>The width of the blocks left of the spacer as laid out, or a negative number before the first layout.</summary>
        public float MeasuredBlocks => measuredBlocks;

        /// <summary>
        /// A block left of the spacer changed size (a longer amount, a tag that came or went): measures
        /// them again, from the left edge of the first to the right edge of the last one shown.
        /// </summary>
        void OnBaseGeometry(GeometryChangedEvent _)
        {
            var left = float.MaxValue;
            var right = float.MinValue;
            foreach (var item in baseItems)
            {
                if (item.resolvedStyle.display == DisplayStyle.None) continue;
                var box = item.layout;
                if (float.IsNaN(box.width) || box.width <= 0f) continue;
                if (box.xMin < left) left = box.xMin;
                if (box.xMax > right) right = box.xMax;
            }
            if (right < left) return;
            var width = right - left;
            if (Math.Abs(width - measuredBlocks) < 0.01f) return;
            measuredBlocks = width;
            UpdateFit();
        }

        /// <summary>Writes what changed since the last frame. UiRoot calls it once a frame.</summary>
        public void Refresh(RenderFrame frame)
        {
            var isRunning = frame.Phase == HostPhase.Running;
            if (running != isRunning)
            {
                running = isRunning;
                SetValuesShown(isRunning);
            }
            ShowSave(ForcedSave ?? frame.Save);
            ShowOpenWindows();
            // The UI blocks of a frame that is not Running may still hold the last tower's values.
            if (!isRunning) return;

            var status = frame.Ui.Status;
            if (status.Version != statusVersion || frame.TowerEpoch != epoch)
            {
                statusVersion = status.Version;
                epoch = frame.TowerEpoch;
                ShowStatus(status);
            }
            ShowMoney(frame.Money, status.InfiniteMoney);
            if (frame.Population != shownPopulation)
            {
                shownPopulation = frame.Population;
                population.SetCount(frame.Population);
            }
        }

        /// <summary>The blocks on the bar now, left to right, each window button on its own (tests).</summary>
        internal List<VisualElement> ShownBlocks()
        {
            var shown = new List<VisualElement>();
            foreach (var child in Root.Children())
            {
                if (child.resolvedStyle.display == DisplayStyle.None) continue;
                if (child.ClassListContains("tm-topbar__spacer")) continue;
                if (child == OverlaySlot && child.childCount == 0) continue;
                if (child == WindowGroup)
                {
                    foreach (var button in WindowGroup.Children()) shown.Add(button);
                    continue;
                }
                shown.Add(child);
            }
            return shown;
        }

        void BuildWindowButtons()
        {
            for (var index = 0; index < WindowRowIds.Length; index++)
            {
                var face = new VisualElement { name = "tm-topbar-window-" + WindowIcons[index] };
                face.AddToClassList("tm-block");
                face.AddToClassList("tm-block--press");
                face.AddToClassList(WindowUssClassName);
                face.tooltip = strings.Get(WindowLabelKeys[index]);
                var icon = new ObraIcon { Icon = WindowIcons[index] };
                face.Add(icon);
                if (index == AvisosButton) face.Add(badge);
                WindowGroup.Add(face);
                var block = Wrap(face);
                if (index == 0) block.AddToClassList(FirstItemUssClassName);
                windowFaces[index] = face;
                windowBlocks[index] = block;

                var kind = WindowKinds[index];
                Action onClick = () => windows.Toggle(kind);
                windowClicks[index] = onClick;
                face.AddManipulator(new Clickable(onClick));
                menu.AddRow(WindowRowIds[index], strings.Get(WindowLabelKeys[index]), onClick, WindowRowGroup);
            }
        }

        /// <summary>
        /// Runs what a click on the window button of this kind runs (tests: a batch run cannot send
        /// a pointer click a Clickable takes). False when the button is off or not in the bar.
        /// </summary>
        internal bool PressWindowButton(WindowKind kind)
        {
            var index = Array.IndexOf(WindowKinds, kind);
            if (index < 0 || !windowFaces[index].enabledInHierarchy) return false;
            windowClicks[index]();
            return true;
        }

        void SetValuesShown(bool shown)
        {
            var display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            dateBlock.style.display = display;
            moneyBlock.style.display = display;
            populationBlock.style.display = display;
            starsBlock.style.display = display;
            weatherBlock.style.display = display;
        }

        /// <summary>StatusPanel.tsx StarsButton's title, or empty before a tower runs.</summary>
        internal string StarsTitle() =>
            shownStatus != null ? StarsModel.BlockTitle(strings, shownStatus, Math.Max(0, shownPopulation)) : "";

        /// <summary>StatusPanel.tsx WeatherButton's title, or empty before a tower runs.</summary>
        internal string WeatherTitle() =>
            shownStatus != null
                ? strings.Format(WeatherLabelKey,
                    ("condition", strings.Get(WeatherModel.ConditionKey(shownStatus.Weather, shownStatus.Night))),
                    ("temperature", shownStatus.Temperature.ToString(CultureInfo.InvariantCulture)))
                : "";

        void ShowStatus(StatusBlock status)
        {
            shownStatus = status;
            time.SetTime(status.MinuteIndex * CalendarText.StepsPerMinute);
            if (status.Weekday != weekday)
            {
                weekday = status.Weekday;
                weekdayLabel.text = weekdays[weekday];
                weekdayLabel.EnableInClassList(WeekendUssClassName, weekday >= CalendarText.Saturday);
            }
            if (status.DayIndex != day)
            {
                day = status.DayIndex;
                dayLineLabel.text = UpperDayLine(CalendarText.DayLine(day));
                year.SetInt(status.Year);
            }

            var filledNow = Math.Min(status.Stars, StarSlots);
            if (filledNow != filled)
            {
                filled = filledNow;
                for (var index = 0; index < StarSlots; index++) stars[index].Filled = index < filled;
            }
            if (towerRank != status.TowerRank)
            {
                towerRank = status.TowerRank;
                towerTag.style.display = status.TowerRank ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (status.NextStarDone != nextDone || status.NextStarTotal != nextTotal)
            {
                nextDone = status.NextStarDone;
                nextTotal = status.NextStarTotal;
                nextStar.style.display = nextTotal > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                if (nextTotal > 0) nextStarFill.style.width = Length.Percent(100f * nextDone / nextTotal);
                nextStar.EnableInClassList(NextStarReadyUssClassName, nextTotal > 0 && nextDone == nextTotal);
            }

            var icon = WeatherModel.IconOf(status.Weather, status.Night);
            if (!ReferenceEquals(icon, weatherIconName))
            {
                weatherIconName = icon;
                weatherIcon.Icon = icon;
            }
            temperature.SetTemperature(status.Temperature);
        }

        void ShowMoney(double amount, bool infiniteMoney)
        {
            if (amount.Equals(shownMoney) && infinite == infiniteMoney) return;
            shownMoney = amount;
            infinite = infiniteMoney;
            money.SetMoney(amount, infiniteMoney);
            // DigitBuffer drops the minus of an amount that rounds to 0.
            var below = !infiniteMoney && amount < 0 && Math.Floor(-amount + 0.5) != 0;
            if (below == negative) return;
            negative = below;
            moneyFace.EnableInClassList(NegativeUssClassName, below);
        }

        /// <summary>A save state a shot shows in place of the frame's (<c>open: ["saveFailing"]</c>); null in play.</summary>
        internal SaveStatus? ForcedSave { get; set; }

        void ShowSave(SaveStatus status)
        {
            if (save == status) return;
            save = status;
            var failing = status == SaveStatus.Failing;
            var isOffline = status == SaveStatus.Offline;
            saveFailing.style.display = failing ? DisplayStyle.Flex : DisplayStyle.None;
            offline.style.display = isOffline ? DisplayStyle.Flex : DisplayStyle.None;
            var count = StatusLayout.BaseBlockCount + (failing ? 1 : 0) + (isOffline ? 1 : 0);
            if (count == blockCount) return;
            blockCount = count;
            UpdateFit();
        }

        void ShowOpenWindows()
        {
            var finance = windows.IsOpen(WindowKind.Finance);
            if (finance != financeOpen)
            {
                financeOpen = finance;
                moneyFace.EnableInClassList(MoneyOpenUssClassName, finance);
            }
            var forecast = windows.IsOpen(WindowKind.Forecast);
            if (forecast != forecastOpen)
            {
                forecastOpen = forecast;
                weatherFace.EnableInClassList(WeatherOpenUssClassName, forecast);
            }
            for (var index = 0; index < WindowKinds.Length; index++)
            {
                var isOpen = windows.IsOpen(WindowKinds[index]);
                if (isOpen == windowOpen[index]) continue;
                windowOpen[index] = isOpen;
                windowFaces[index].EnableInClassList(WindowOpenUssClassName, isOpen);
            }
        }

        /// <summary>The day line in upper case, made once per line (366 at most).</summary>
        string UpperDayLine(string line)
        {
            if (upperDayLines.TryGetValue(line, out var upper)) return upper;
            upper = strings.UpperOf(line);
            upperDayLines[line] = upper;
            return upper;
        }

        /// <summary>The word of ui.population without the number, upper-cased (<c>POBLACIÓN</c>).</summary>
        static string PopulationWord(StringTable strings) =>
            strings.UpperOf(strings.Get(StringKeys.Population).Replace("{n}", "").Trim());

        Shadowed Wrap(VisualElement face)
        {
            var parent = face.parent;
            var index = parent.IndexOf(face);
            var block = new Shadowed { ShadowToken = ShadowToken, name = face.name + "-block" };
            block.AddToClassList(ItemUssClassName);
            parent.Insert(index, block);
            block.Add(face);
            return block;
        }

        static T Find<T>(VisualElement root, string name) where T : VisualElement =>
            root.Q<T>(name) ?? throw new InvalidOperationException(UxmlPath + " has no " + name);

        static VisualTreeAsset Template()
        {
            if (template == null) template = Resources.Load<VisualTreeAsset>(UxmlPath) ?? throw new InvalidOperationException("Resources/" + UxmlPath + ".uxml is missing");
            return template;
        }

        /// <summary>
        /// A star of the stars block, drawn from the web's polygon on a 24 grid: filled with the
        /// resolved color (rule when empty, ink when filled) and outlined in the left border color.
        /// </summary>
        internal sealed class StarMark : VisualElement
        {
            const float Grid = 24f;
            const float StrokeWidth = 1.6f;

            static readonly Vector2[] Points =
            {
                new Vector2(12f, 2f), new Vector2(15f, 9f), new Vector2(22f, 9.5f), new Vector2(16.5f, 14.5f), new Vector2(18.5f, 22f),
                new Vector2(12f, 18f), new Vector2(5.5f, 22f), new Vector2(7.5f, 14.5f), new Vector2(2f, 9.5f), new Vector2(9f, 9f),
            };

            bool filledStar;

            public StarMark()
            {
                pickingMode = PickingMode.Ignore;
                generateVisualContent += Draw;
            }

            public bool Filled
            {
                get => filledStar;
                set
                {
                    if (value == filledStar) return;
                    filledStar = value;
                    EnableInClassList(StarFilledUssClassName, value);
                    MarkDirtyRepaint();
                }
            }

            void Draw(MeshGenerationContext context)
            {
                var box = contentRect;
                var size = Mathf.Min(box.width, box.height);
                if (size <= 0f) return;
                var scale = size / Grid;
                var origin = new Vector2(box.x + (box.width - size) * 0.5f, box.y + (box.height - size) * 0.5f);
                var painter = context.painter2D;
                painter.fillColor = resolvedStyle.color;
                painter.strokeColor = resolvedStyle.borderLeftColor;
                painter.lineWidth = StrokeWidth * scale;
                painter.lineJoin = LineJoin.Round;
                painter.BeginPath();
                painter.MoveTo(origin + Points[0] * scale);
                for (var index = 1; index < Points.Length; index++) painter.LineTo(origin + Points[index] * scale);
                painter.ClosePath();
                painter.Fill();
                painter.Stroke();
            }
        }
    }
}
