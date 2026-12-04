using System;
using System.Collections.Generic;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine.Shared;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>The elevator window's tabs.</summary>
    public enum ElevatorTab
    {
        Route,
        Cars,
        Schedule,
    }

    /// <summary>
    /// The elevator window (the web's ElevatorWindow.tsx and ScheduleTab.tsx): 310 wide, the shaft's
    /// type and range as the title with an asterisk while the draft has changes, the tabs Recorrido,
    /// Cabinas and Horarios, and the footer Aplicar, Descartar, Deshabilitar or Habilitar and Eliminar
    /// ascensor. It reads the shaft slot WindowHost watches for its entry and does work only when that
    /// slot's Version moved.
    /// <para>
    /// The window holds an ElevatorDraft. A refresh of the slot gives it to ElevatorDraft.Sync, which
    /// keeps the player's edits while the shaft's saved settings stay the same and starts again from
    /// them when they change (a resize, a car added or removed, an Aplicar accepted), as the web does;
    /// the draft's controls are written only then, so a refresh never touches a field being typed in.
    /// Aplicar sends the draft's one ConfigureShaftCommand through UiCommands: a refusal shows its
    /// toast and the draft stays as it was, asterisk included; an acceptance changes the saved
    /// settings, and the next refresh clears the asterisk. Cambiar recorrido, Agregar cabina, Quitar
    /// and Deshabilitar send at once; Eliminar ascensor asks first with the shaft confirm of the
    /// Topadora. A Gone slot keeps the last view under "Ya no está en la torre." with every control off.
    /// </para>
    /// </summary>
    public sealed class ElevatorWindowPresenter : WindowPresenter
    {
        public const float WindowWidth = 310f;
        const string UxmlPath = "Uxml/ElevatorWindow";
        const string HiddenClass = "tm-elevator--hidden";
        const string TabSelectedClass = "tm-tab--selected";
        const string SwitchSelectedClass = "tm-switch__option--selected";
        const string RowNowClass = "tm-elevator-schedule__row--now";
        const string FieldInvalidClass = "tm-elevator-schedule__field--invalid";
        /// <summary>The keys value.elevatorMode.normal, .expressUp and .expressDown.</summary>
        const string ModeKeyPrefix = "value.elevatorMode.";
        const int StopsPerLine = 3;

        static VisualTreeAsset? template;
        static readonly (string From, string To)[] Ranges = ScheduleDraft.BandRanges();

        readonly UnitServices services;
        readonly StringTable strings;
        readonly InspectTarget target;
        readonly ElevatorDraft draft = new ElevatorDraft();
        readonly List<CarInspection> cars = new List<CarInspection>();
        readonly List<VisualElement> controls = new List<VisualElement>();
        readonly List<int> endpointLevels = new List<int>();
        readonly List<int> offeredStops = new List<int>();
        readonly List<int> homeLevels = new List<int>();
        readonly List<string> homeChoices = new List<string>();
        readonly List<BandRow> bandRows = new List<BandRow>();

        VisualElement root = null!;
        Label goneNote = null!;
        VisualElement live = null!;
        Button[] tabs = null!;
        VisualElement[] panes = null!;
        DropdownField from = null!;
        DropdownField to = null!;
        Button resize = null!;
        Button allStops = null!;
        Button noStops = null!;
        VisualElement stopList = null!;
        /// <summary>The "Para en" checkboxes, top level first; userData is the level.</summary>
        readonly List<Toggle> stopToggles = new List<Toggle>();
        VisualElement carRows = null!;
        VisualElement addCarHolder = null!;
        Button addCar = null!;
        Label weekdays = null!;
        Label weekend = null!;
        Label dwellInvalid = null!;
        Label responseInvalid = null!;
        Button copy = null!;
        Label disabledNote = null!;
        Button apply = null!;
        Button discard = null!;
        Button enable = null!;
        Button demolish = null!;

        int shownVersion = -1;
        SlotStatus shownStatus = SlotStatus.Empty;
        int shownLayoutVersion = -1;
        bool filling;
        bool gone;
        bool enabled;
        string type = "";
        string endpointsType = "";
        string savedTitle = "";
        ElevatorTab tab = ElevatorTab.Route;
        DayType dayType = DayType.Weekday;
        bool dayTypeChosen;
        BandInForce? now;
        int nowMinute = int.MinValue;
        string? addCarTip;
        DialogSpec? asking;

        public ElevatorWindowPresenter(WindowEntry entry, UnitServices services) : base(entry)
        {
            this.services = services ?? throw new ArgumentNullException(nameof(services));
            strings = services.Strings;
            if (entry.Target == null) throw new ArgumentException("An elevator window needs its shaft id", nameof(entry));
            ShaftId = entry.Target;
            target = InspectTarget.Shaft(ShaftId);
        }

        public override float Width => WindowWidth;

        public string ShaftId { get; }

        /// <summary>The status of the slot last shown: Empty until the first build.</summary>
        public SlotStatus Status => shownStatus;

        /// <summary>The player's edits, as Aplicar would send them.</summary>
        public ElevatorDraft Draft => draft;

        public ElevatorTab Tab => tab;

        /// <summary>The day type the Horarios tab shows.</summary>
        public DayType DayType => dayType;

        public Button ApplyButton => apply;

        public Button DiscardButton => discard;

        public Button EnableButton => enable;

        public Button DemolishButton => demolish;

        public Button AddCarButton => addCar;

        public Button ResizeButton => resize;

        public DropdownField FromField => from;

        public DropdownField ToField => to;

        /// <summary>The Quitar button of the car at this position in the Cabinas list.</summary>
        public Button RemoveCarButton(int position) => carRows[position].Q<Button>();

        /// <summary>The number of car rows in the Cabinas tab.</summary>
        public int CarRowCount => carRows.childCount;

        /// <summary>The "Para en" checkbox of a level, or null when the shaft does not offer it.</summary>
        public Toggle? StopToggle(int level)
        {
            foreach (var toggle in stopToggles)
            {
                if (toggle.userData is int at && at == level) return toggle;
            }
            return null;
        }

        /// <summary>The dwell field of a band on the shown day type.</summary>
        public TextField DwellField(int band) => bandRows[band].Dwell;

        /// <summary>True when the dwell field of a band on the shown day type is marked red.</summary>
        public bool DwellInvalid(int band) => bandRows[band].Dwell.ClassListContains(FieldInvalidClass);

        /// <summary>True when the band row is marked as the one in force.</summary>
        public bool IsNowRow(int band) => bandRows[band].Row.ClassListContains(RowNowClass);

        /// <summary>The tab a shot token's rest names: "cars", "schedule", else Recorrido.</summary>
        public static ElevatorTab ParseTab(string? rest)
        {
            switch (rest)
            {
                case "cars": return ElevatorTab.Cars;
                case "schedule": return ElevatorTab.Schedule;
                default: return ElevatorTab.Route;
            }
        }

        public void SelectTab(ElevatorTab picked)
        {
            tab = picked;
            for (var index = 0; index < tabs.Length; index++)
            {
                tabs[index].EnableInClassList(TabSelectedClass, index == (int)picked);
                Show(panes[index], index == (int)picked);
            }
        }

        /// <summary>Días hábiles or Fin de semana in the Horarios tab.</summary>
        public void SelectDayType(DayType picked)
        {
            dayType = picked;
            dayTypeChosen = true;
            weekdays.EnableInClassList(SwitchSelectedClass, picked == DayType.Weekday);
            weekend.EnableInClassList(SwitchSelectedClass, picked == DayType.Weekend);
            copy.text = strings.Upper(picked == DayType.Weekday ? StringKeys.ElevatorCopyToWeekend : StringKeys.ElevatorCopyToWeekdays);
            FillBands();
            MarkInvalidFields();
            MarkNow();
        }

        protected override void Build(VisualElement body)
        {
            Template().CloneTree(body);
            root = Find<VisualElement>("tm-elevator");
            goneNote = Find<Label>("tm-elevator-gone");
            goneNote.text = strings.Get(StringKeys.GoneFromTower);
            live = Find<VisualElement>("tm-elevator-live");

            tabs = new[] { Find<Button>("tm-elevator-tab-route"), Find<Button>("tm-elevator-tab-cars"), Find<Button>("tm-elevator-tab-schedule") };
            tabs[0].text = strings.Upper(StringKeys.ShaftTabRoute);
            tabs[1].text = strings.Upper(StringKeys.ShaftTabCars);
            tabs[2].text = strings.Upper(StringKeys.ShaftTabSchedule);
            for (var index = 0; index < tabs.Length; index++)
            {
                var picked = (ElevatorTab)index;
                tabs[index].clicked += () => SelectTab(picked);
            }
            panes = new[] { Find<VisualElement>("tm-elevator-route"), Find<VisualElement>("tm-elevator-cars"), Find<VisualElement>("tm-elevator-schedule") };

            Find<Label>("tm-elevator-from-label").text = strings.Get(StringKeys.ShaftFrom);
            Find<Label>("tm-elevator-to-label").text = strings.Get(StringKeys.ShaftTo);
            from = Find<DropdownField>("tm-elevator-from");
            to = Find<DropdownField>("tm-elevator-to");
            from.RegisterValueChangedCallback(_ => { if (!filling && from.index >= 0 && from.index < endpointLevels.Count) draft.SetFrom(endpointLevels[from.index]); });
            to.RegisterValueChangedCallback(_ => { if (!filling && to.index >= 0 && to.index < endpointLevels.Count) draft.SetTo(endpointLevels[to.index]); });
            resize = Find<Button>("tm-elevator-resize");
            resize.text = strings.Upper(StringKeys.ShaftResize);
            resize.clicked += () => Send(draft.Resize(ShaftId), true);
            Find<Label>("tm-elevator-stops-title").text = strings.Get(StringKeys.ShaftStops);
            allStops = Find<Button>("tm-elevator-all-stops");
            allStops.text = strings.Upper(StringKeys.ShaftAllStops);
            allStops.clicked += () => EditDraft(draft.AllStops);
            noStops = Find<Button>("tm-elevator-no-stops");
            noStops.text = strings.Upper(StringKeys.ShaftNoStops);
            noStops.clicked += () => EditDraft(draft.NoStops);
            stopList = Find<ScrollView>("tm-elevator-stops").contentContainer;

            carRows = Find<VisualElement>("tm-elevator-car-rows");
            addCarHolder = Find<VisualElement>("tm-elevator-add-car-holder");
            addCar = Find<Button>("tm-elevator-add-car");
            addCar.clicked += AddCar;
            addCarHolder.RegisterCallback<PointerEnterEvent>(_ => { if (addCarTip != null) services.Tooltip.ShowAfterDelay(addCarHolder, addCarTip, true); });
            addCarHolder.RegisterCallback<PointerLeaveEvent>(_ => services.Tooltip.HideFor(addCarHolder));

            weekdays = Find<Label>("tm-elevator-weekdays");
            weekdays.text = strings.Upper(StringKeys.ElevatorWeekdays);
            weekdays.RegisterCallback<ClickEvent>(_ => SelectDayType(DayType.Weekday));
            weekend = Find<Label>("tm-elevator-weekend");
            weekend.text = strings.Upper(StringKeys.ElevatorWeekend);
            weekend.RegisterCallback<ClickEvent>(_ => SelectDayType(DayType.Weekend));
            Find<Label>("tm-elevator-head-band").text = strings.Upper(StringKeys.ElevatorBand);
            Find<Label>("tm-elevator-head-mode").text = strings.Upper(StringKeys.ElevatorMode);
            Find<Label>("tm-elevator-head-dwell").text = strings.Upper(StringKeys.ElevatorDwell);
            Find<Label>("tm-elevator-head-response").text = strings.Upper(StringKeys.ElevatorResponse);
            BuildBands(Find<VisualElement>("tm-elevator-bands"));
            dwellInvalid = Find<Label>("tm-elevator-dwell-invalid");
            dwellInvalid.text = strings.Get(StringKeys.ElevatorDwellInvalid);
            responseInvalid = Find<Label>("tm-elevator-response-invalid");
            responseInvalid.text = strings.Get(StringKeys.ElevatorResponseInvalid);
            copy = Find<Button>("tm-elevator-copy");
            copy.clicked += () => EditDraft(() => draft.Schedule.CopyDay(dayType));

            disabledNote = Find<Label>("tm-elevator-disabled");
            disabledNote.text = strings.Get(StringKeys.ShaftDisabledNote);
            apply = Find<Button>("tm-elevator-apply");
            apply.text = strings.Upper(StringKeys.Apply);
            apply.clicked += Apply;
            discard = Find<Button>("tm-elevator-discard");
            discard.text = strings.Upper(StringKeys.ShaftDiscard);
            discard.clicked += () => EditDraft(draft.Discard);
            enable = Find<Button>("tm-elevator-enable");
            enable.clicked += () => Send(new SetShaftEnabledCommand { ShaftId = ShaftId, Enabled = !enabled }, false);
            demolish = Find<Button>("tm-elevator-demolish");
            demolish.text = strings.Upper(StringKeys.ShaftDemolish);
            demolish.clicked += AskDemolish;

            controls.AddRange(new VisualElement[] { from, to, resize, allStops, noStops, addCar, copy, apply, discard, enable, demolish });
            foreach (var label in root.Query<Label>().ToList()) label.enableRichText = false;
            SelectTab(ElevatorTab.Route);
            SelectDayType(DayType.Weekday);
            dayTypeChosen = false;
            ShowNothing();
            SetTitle("");
        }

        public override void Refresh(RenderFrame frame)
        {
            if (frame.Phase != HostPhase.Running) return;
            UpdateNow(frame.Ui.Status.MinuteIndex);
            if (frame.Ui.Inspections.TryFind(target, out InspectionSlot<ShaftInspection> slot))
            {
                if (slot.Version == shownVersion && slot.Status == shownStatus) return;
                shownVersion = slot.Version;
                if (slot.Status == SlotStatus.Live) ShowLive(slot.View);
                else if (slot.Status == SlotStatus.Gone) ShowGone();
                shownStatus = slot.Status;
                return;
            }
            // Not built yet: a blank body under the layout's title, never "gone".
            if (shownStatus != SlotStatus.Empty || frame.LayoutVersion == shownLayoutVersion) return;
            shownLayoutVersion = frame.LayoutVersion;
            ShowBlank(frame);
        }

        public override void Closed()
        {
            CloseAsking();
            services.Tooltip.Hide();
        }

        // ---- Showing the slot ----

        void ShowNothing()
        {
            Show(goneNote, false);
            Show(live, false);
        }

        void ShowBlank(RenderFrame frame)
        {
            ShowNothing();
            var layout = frame.Layout;
            if (layout == null) return;
            foreach (var shaft in layout.Shafts)
            {
                if (shaft.Id != ShaftId) continue;
                SetTitle(TitleOf(Units.ShaftTypes[shaft.Type], shaft.Bottom, shaft.Top));
                return;
            }
        }

        void ShowGone()
        {
            gone = true;
            Show(goneNote, true);
            SetControlsEnabled(false);
            CloseAsking();
        }

        /// <summary>A new build of the slot. Allocates; called only when the slot's version moved.</summary>
        void ShowLive(ShaftInspection view)
        {
            gone = false;
            Show(goneNote, false);
            Show(live, true);
            SetControlsEnabled(true);
            type = view.Type;
            enabled = view.Enabled;
            cars.Clear();
            cars.AddRange(view.Cars);
            savedTitle = TitleOf(view.Type, view.Bottom, view.Top);
            var reset = draft.Sync(view);
            if (!dayTypeChosen) SelectDayType(now?.DayType ?? DayType.Weekday);
            filling = true;
            try
            {
                if (reset) FillRange();
                FillStops();
                FillCars();
                if (reset) FillDraftControls();
            }
            finally
            {
                filling = false;
            }
            Show(disabledNote, !enabled);
            var enableText = strings.Upper(enabled ? StringKeys.ShaftDisable : StringKeys.ShaftEnable);
            if (enable.text != enableText) enable.text = enableText;
            UpdateDraftState();
        }

        string TitleOf(string shaftType, int bottom, int top)
        {
            var typeKey = shaftType == "express" ? StringKeys.ShaftTypeExpress : shaftType == "service" ? StringKeys.ShaftTypeService : StringKeys.ShaftTypeStandard;
            return strings.Format(StringKeys.ShaftTitle,
                ("type", strings.Get(typeKey)),
                ("bottom", UiFormat.LevelLabel(strings, bottom)),
                ("top", UiFormat.LevelLabel(strings, top)));
        }

        /// <summary>Desde and Hasta: every level a shaft of this type can end at, top first.</summary>
        void FillRange()
        {
            if (endpointsType != type)
            {
                endpointsType = type;
                endpointLevels.Clear();
                endpointLevels.AddRange(ElevatorDraft.OfferedLevels(type, ElevatorDraft.LowestLevel, ElevatorDraft.HighestLevel));
                var labels = new List<string>(endpointLevels.Count);
                foreach (var level in endpointLevels) labels.Add(UiFormat.LevelLabel(strings, level));
                from.choices = labels;
                to.choices = new List<string>(labels);
            }
            from.SetValueWithoutNotify(UiFormat.LevelLabel(strings, draft.From));
            to.SetValueWithoutNotify(UiFormat.LevelLabel(strings, draft.To));
        }

        /// <summary>One "Para en" checkbox per level the shaft offers, top first; made again only when that set changes.</summary>
        void FillStops()
        {
            var offered = ElevatorDraft.OfferedLevels(type, draft.Bottom, draft.Top);
            if (SameLevels(offered, offeredStops)) return;
            offeredStops.Clear();
            offeredStops.AddRange(offered);
            stopList.Clear();
            stopToggles.Clear();
            VisualElement? line = null;
            foreach (var level in offered)
            {
                var stop = level;
                var toggle = new Toggle { text = strings.Format(StringKeys.ShaftStopAt, ("level", UiFormat.LevelLabel(strings, level))), userData = stop, name = "tm-elevator-stop-" + stop };
                toggle.AddToClassList("tm-checkbox");
                toggle.SetValueWithoutNotify(Contains(draft.Stops, stop));
                toggle.RegisterValueChangedCallback(_ => { if (!filling) EditDraft(() => draft.ToggleStop(stop)); });
                // Three to a line, so the list stays short and the footer in view.
                if (line == null || line.childCount == StopsPerLine)
                {
                    line = new VisualElement();
                    line.AddToClassList("tm-elevator__stop-line");
                    stopList.Add(line);
                }
                line.Add(toggle);
                stopToggles.Add(toggle);
            }
        }

        /// <summary>One row per car, keyed by the car's index: made again only when the cars change.</summary>
        void FillCars()
        {
            if (!SameCars())
            {
                carRows.Clear();
                for (var position = 0; position < cars.Count; position++)
                {
                    var at = position;
                    var carIndex = cars[position].Index;
                    var row = new VisualElement { userData = carIndex, name = "tm-elevator-car-" + carIndex };
                    row.AddToClassList("tm-elevator__car");
                    row.Add(Text(strings.Format(StringKeys.ShaftCar, ("k", (position + 1).ToString(System.Globalization.CultureInfo.InvariantCulture))), "tm-elevator__car-name"));
                    row.Add(Text(strings.Get(StringKeys.ShaftCarHome), "tm-elevator__car-home-label"));
                    var home = new DropdownField { name = "tm-elevator-car-home-" + carIndex };
                    home.AddToClassList("tm-dropdown");
                    home.AddToClassList("tm-elevator__level");
                    home.RegisterValueChangedCallback(_ =>
                    {
                        if (filling || home.index < 0 || home.index >= homeLevels.Count || at >= draft.Homes.Count) return;
                        var level = homeLevels[home.index];
                        EditDraft(() => draft.SetHome(at, level));
                    });
                    row.Add(home);
                    row.Add(Text("", "tm-elevator__car-load"));
                    var holder = new VisualElement();
                    holder.AddToClassList("tm-elevator__action");
                    var remove = new Button { name = "tm-elevator-remove-car-" + carIndex, text = strings.Upper(StringKeys.ShaftRemoveCar) };
                    remove.AddToClassList("tm-button");
                    remove.clicked += () => Send(new RemoveCarCommand { ShaftId = ShaftId, CarIndex = carIndex }, true);
                    holder.RegisterCallback<PointerEnterEvent>(_ =>
                    {
                        if (!ElevatorDraft.CanRemoveCar(cars.Count)) services.Tooltip.ShowAfterDelay(holder, strings.Error("LAST_CAR"), true);
                    });
                    holder.RegisterCallback<PointerLeaveEvent>(_ => services.Tooltip.HideFor(holder));
                    holder.Add(remove);
                    row.Add(holder);
                    carRows.Add(row);
                }
                FillHomes();
            }
            var canRemove = ElevatorDraft.CanRemoveCar(cars.Count);
            for (var position = 0; position < cars.Count; position++)
            {
                var row = carRows[position];
                SetText(row[3], strings.Format(StringKeys.ShaftCarLoad, ("n", cars[position].Load.ToString(System.Globalization.CultureInfo.InvariantCulture))));
                row.Q<Button>().SetEnabled(canRemove && !gone);
            }
            var price = UiFormat.Money(CarPrice(type));
            var addText = strings.UpperOf(strings.Format(StringKeys.ShaftAddCar, ("price", price)));
            if (addCar.text != addText) addCar.text = addText;
            var canAdd = ElevatorDraft.CanAddCar(cars.Count);
            addCar.SetEnabled(canAdd && !gone);
            addCarTip = canAdd ? null : strings.Error("CAR_LIMIT");
        }

        /// <summary>Each car's Base: the draft's stops, top first, and the draft's home.</summary>
        void FillHomes()
        {
            homeLevels.Clear();
            for (var index = draft.Stops.Count - 1; index >= 0; index--) homeLevels.Add(draft.Stops[index]);
            var same = homeChoices.Count == homeLevels.Count;
            for (var index = 0; same && index < homeLevels.Count; index++) same = homeChoices[index] == UiFormat.LevelLabel(strings, homeLevels[index]);
            if (!same)
            {
                homeChoices.Clear();
                foreach (var level in homeLevels) homeChoices.Add(UiFormat.LevelLabel(strings, level));
            }
            for (var position = 0; position < carRows.childCount; position++)
            {
                var home = (DropdownField)carRows[position][2];
                if (!same || home.choices == null || home.choices.Count != homeChoices.Count) home.choices = new List<string>(homeChoices);
                var level = position < draft.Homes.Count ? draft.Homes[position] : draft.Bottom;
                var label = UiFormat.LevelLabel(strings, level);
                if (home.value != label) home.SetValueWithoutNotify(label);
            }
        }

        void BuildBands(VisualElement table)
        {
            var modeLabels = new List<string>(ScheduleDraft.Modes.Length);
            foreach (var mode in ScheduleDraft.Modes) modeLabels.Add(strings.Get(ModeKeyPrefix + mode));
            for (var index = 0; index < Ranges.Length; index++)
            {
                var band = index;
                var row = new VisualElement { name = "tm-elevator-band-" + index };
                row.AddToClassList("tm-elevator-schedule__row");
                var rangeCell = new VisualElement();
                rangeCell.AddToClassList("tm-elevator-schedule__band");
                rangeCell.Add(Text(strings.Format(StringKeys.ElevatorBandRange, ("from", Ranges[index].From), ("to", Ranges[index].To)), "tm-elevator-schedule__range"));
                var nowMark = Text(strings.Get(StringKeys.ElevatorBandNow), "tm-elevator-schedule__now");
                rangeCell.Add(nowMark);
                row.Add(rangeCell);
                var mode = new DropdownField(new List<string>(modeLabels), 0) { name = "tm-elevator-mode-" + index };
                mode.AddToClassList("tm-dropdown");
                mode.AddToClassList("tm-elevator-schedule__mode");
                mode.RegisterValueChangedCallback(_ =>
                {
                    if (filling || mode.index < 0) return;
                    var picked = ScheduleDraft.Modes[mode.index];
                    EditDraft(() => draft.Schedule.SetMode(dayType, band, picked));
                });
                row.Add(mode);
                var dwellCell = new VisualElement();
                dwellCell.AddToClassList("tm-elevator-schedule__dwell");
                var dwell = NumberField("tm-elevator-dwell-" + index);
                dwell.RegisterValueChangedCallback(evt => { if (!filling) EditDraft(() => draft.Schedule.SetDwell(dayType, band, evt.newValue ?? "")); });
                dwellCell.Add(dwell);
                dwellCell.Add(Text(strings.Get(StringKeys.ElevatorSeconds), "tm-elevator-schedule__unit"));
                row.Add(dwellCell);
                var responseCell = new VisualElement();
                responseCell.AddToClassList("tm-elevator-schedule__response");
                var response = NumberField("tm-elevator-response-" + index);
                response.RegisterValueChangedCallback(evt => { if (!filling) EditDraft(() => draft.Schedule.SetResponse(dayType, band, evt.newValue ?? "")); });
                responseCell.Add(response);
                responseCell.Add(Text(strings.Get(StringKeys.ElevatorFloors), "tm-elevator-schedule__unit"));
                row.Add(responseCell);
                table.Add(row);
                bandRows.Add(new BandRow(row, nowMark, mode, dwell, response));
                controls.Add(mode);
                controls.Add(dwell);
                controls.Add(response);
            }
        }

        static TextField NumberField(string name)
        {
            var field = new TextField { name = name, maxLength = 3 };
            field.AddToClassList("tm-text-field");
            field.AddToClassList("tm-elevator-schedule__field");
            return field;
        }

        /// <summary>The bands of the shown day type, from the draft.</summary>
        void FillBands()
        {
            var bands = draft.Schedule.Bands(dayType);
            var was = filling;
            filling = true;
            try
            {
                for (var index = 0; index < bandRows.Count; index++)
                {
                    var row = bandRows[index];
                    if (index >= bands.Count)
                    {
                        row.Mode.SetValueWithoutNotify("");
                        row.Dwell.SetValueWithoutNotify("");
                        row.Response.SetValueWithoutNotify("");
                        continue;
                    }
                    var band = bands[index];
                    var modeIndex = Array.IndexOf(ScheduleDraft.Modes, band.Mode);
                    var modeLabel = modeIndex >= 0 ? row.Mode.choices[modeIndex] : band.Mode;
                    if (row.Mode.value != modeLabel) row.Mode.SetValueWithoutNotify(modeLabel);
                    if (row.Dwell.value != band.Dwell) row.Dwell.SetValueWithoutNotify(band.Dwell);
                    if (row.Response.value != band.Response) row.Response.SetValueWithoutNotify(band.Response);
                }
            }
            finally
            {
                filling = was;
            }
        }

        /// <summary>Every control bound to the draft: the stop checkboxes, the car homes, the bands.</summary>
        void FillDraftControls()
        {
            var was = filling;
            filling = true;
            try
            {
                foreach (var toggle in stopToggles)
                {
                    if (!(toggle.userData is int level)) continue;
                    var on = Contains(draft.Stops, level);
                    if (toggle.value != on) toggle.SetValueWithoutNotify(on);
                }
                FillHomes();
                FillBands();
            }
            finally
            {
                filling = was;
            }
        }

        /// <summary>The title's asterisk, Aplicar and Descartar, the problem lines and the red fields.</summary>
        void UpdateDraftState()
        {
            var dirty = draft.Dirty;
            SetTitle(dirty ? strings.Format(StringKeys.ElevatorTitleChanged, ("title", savedTitle)) : savedTitle);
            apply.SetEnabled(!gone && draft.CanApply);
            discard.SetEnabled(!gone && dirty);
            var schedule = draft.Schedule;
            Show(dwellInvalid, schedule.HasBadDwell());
            Show(responseInvalid, schedule.HasBadResponse());
            MarkInvalidFields();
        }

        /// <summary>The red marks of the shown day type's fields; run on every edit and every switch of day type.</summary>
        void MarkInvalidFields()
        {
            var bands = draft.Schedule.Bands(dayType);
            for (var index = 0; index < bandRows.Count; index++)
            {
                var shown = index < bands.Count;
                bandRows[index].Dwell.EnableInClassList(FieldInvalidClass, shown && !ScheduleDraft.ParseDwell(bands[index].Dwell).HasValue);
                bandRows[index].Response.EnableInClassList(FieldInvalidClass, shown && !ScheduleDraft.ParseResponse(bands[index].Response).HasValue);
            }
        }

        /// <summary>The band in force from the game minute; the rows are marked again only when it moves.</summary>
        void UpdateNow(int minuteIndex)
        {
            if (minuteIndex == nowMinute) return;
            nowMinute = minuteIndex;
            var next = ScheduleDraft.InForce(minuteIndex * CalendarText.StepsPerMinute);
            if (now.HasValue && now.Value.Equals(next)) return;
            now = next;
            MarkNow();
        }

        void MarkNow()
        {
            for (var index = 0; index < bandRows.Count; index++)
            {
                var isNow = now.HasValue && now.Value.DayType == dayType && now.Value.Index == index;
                bandRows[index].Row.EnableInClassList(RowNowClass, isNow);
                Show(bandRows[index].NowMark, isNow);
            }
        }

        // ---- Edits and commands ----

        /// <summary>A change to the draft: the draft's controls and state are written again.</summary>
        void EditDraft(Action edit)
        {
            if (gone) return;
            edit();
            FillDraftControls();
            UpdateDraftState();
        }

        void Apply()
        {
            if (gone) return;
            foreach (var command in draft.ToCommands(ShaftId)) services.Commands.Submit(command);
        }

        void AddCar()
        {
            var stops = draft.SavedStops;
            Send(new AddCarCommand { ShaftId = ShaftId, HomeLevel = stops.Count > 0 ? stops[0] : draft.Bottom }, false);
        }

        void Send(Command command, bool anchored)
        {
            if (gone || filling || shownStatus != SlotStatus.Live) return;
            var anchor = anchored ? CommandAnchor.Of(command, services.Frame()?.Layout) : null;
            services.Commands.Submit(command, anchor);
        }

        /// <summary>Eliminar ascensor asks first with the Topadora's shaft confirm; Demoler sends the demolish.</summary>
        void AskDemolish()
        {
            if (gone || shownStatus != SlotStatus.Live) return;
            var unitType = Units.ShaftUnitTypes[type];
            var id = ShaftId;
            DialogSpec? spec = null;
            spec = ToolInput.ConfirmSpec(strings, new Confirmation(ConfirmKind.Expensive, unitType, BuildPlan.BuildPrice(unitType), shaft: true),
                () => Answered(spec!, () =>
                {
                    var command = new DemolishCommand { Target = new DemolishShaft { Id = id } };
                    services.Commands.Submit(command, CommandAnchor.Of(command, services.Frame()?.Layout));
                }),
                null,
                () => Answered(spec!, null));
            CloseAsking();
            asking = spec;
            services.Dialogs.Show(spec);
        }

        void Answered(DialogSpec spec, Action? then)
        {
            if (asking == spec) asking = null;
            then?.Invoke();
        }

        void CloseAsking()
        {
            if (asking == null) return;
            services.Dialogs.Close(asking);
            asking = null;
        }

        void SetControlsEnabled(bool on)
        {
            foreach (var control in controls) control.SetEnabled(on);
            foreach (var toggle in stopToggles) toggle.SetEnabled(on);
            foreach (var row in carRows.Children())
            {
                row[2].SetEnabled(on);
                row.Q<Button>().SetEnabled(on && ElevatorDraft.CanRemoveCar(cars.Count));
            }
        }

        // ---- Helpers ----

        static double CarPrice(string shaftType)
        {
            if (!Units.ShaftUnitTypes.TryGetValue(shaftType, out var unitType)) return 0;
            return Balance.UnitCatalog.TryGetValue(unitType, out var definition) && definition.Cost is ShaftCost cost ? cost.PerCarAmount : 0;
        }

        bool SameCars()
        {
            if (carRows.childCount != cars.Count) return false;
            for (var position = 0; position < cars.Count; position++)
            {
                if (!(carRows[position].userData is int index) || index != cars[position].Index) return false;
            }
            return true;
        }

        static bool SameLevels(List<int> a, List<int> b)
        {
            if (a.Count != b.Count) return false;
            for (var index = 0; index < a.Count; index++)
            {
                if (a[index] != b[index]) return false;
            }
            return true;
        }

        static bool Contains(IReadOnlyList<int> list, int value)
        {
            for (var index = 0; index < list.Count; index++)
            {
                if (list[index] == value) return true;
            }
            return false;
        }

        static void Show(VisualElement element, bool shown) => element.EnableInClassList(HiddenClass, !shown);

        static Label Text(string text, string className)
        {
            var label = new Label(text) { enableRichText = false };
            label.AddToClassList(className);
            return label;
        }

        static void SetText(VisualElement label, string text)
        {
            var shown = (Label)label;
            if (shown.text != text) shown.text = text;
        }

        T Find<T>(string name) where T : VisualElement =>
            Body.Q<T>(name) ?? throw new InvalidOperationException(UxmlPath + " has no " + name);

        static VisualTreeAsset Template()
        {
            if (template == null) template = Resources.Load<VisualTreeAsset>(UxmlPath) ?? throw new InvalidOperationException("Resources/" + UxmlPath + ".uxml is missing");
            return template;
        }

        readonly struct BandRow
        {
            public readonly VisualElement Row;
            public readonly Label NowMark;
            public readonly DropdownField Mode;
            public readonly TextField Dwell;
            public readonly TextField Response;

            public BandRow(VisualElement row, Label nowMark, DropdownField mode, TextField dwell, TextField response)
            {
                Row = row;
                NowMark = nowMark;
                Mode = mode;
                Dwell = dwell;
                Response = response;
            }
        }
    }
}
