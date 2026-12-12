using System;
using System.Globalization;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using TowerMagnate.Engine.Shared;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// The docks of the control-room layout (ConsoleLayout), on the HUD layer:
    /// the side panel on the right (Inspector: the window of what the Lupa picked,
    /// docked by WindowHost, or a hint while nothing is picked), the bottom dock with the tabs
    /// Construcción (the build bar), Eventos (the notices), Ascensores (the shafts) and Inquilinos
    /// (the units that take tenants or guests), and the status bar under it (the news line, the save
    /// state). The lists are built again only when their data changed.
    /// </summary>
    public sealed class ConsoleDocksPresenter
    {
        public const string DockUssClassName = "tm-dock";
        public const string RightDockUssClassName = "tm-dock--right";
        public const string BottomDockUssClassName = "tm-dock--bottom";
        public const string StatusUssClassName = "tm-statusbar";
        public const string RowUssClassName = "tm-dock__row";
        public const string RowSelectedUssClassName = "tm-dock__row--selected";
        public const string TabUssClassName = "tm-dock__tab";
        public const string TabOpenUssClassName = "tm-dock__tab--open";
        public const string RightShownRootClassName = "tm-root--right-dock";
        public const string CompactRootClassName = "tm-root--compact";

        enum Page { Build, Events, Elevators, Tenants }

        readonly StringTable strings;
        readonly WindowHost windows;
        readonly NoticeStore notices;
        readonly Func<Vector2> sizeUi;
        readonly VisualElement root;

        readonly VisualElement hud;
        readonly Label inspectorTarget;
        readonly Label inspectorEmpty;
        readonly VisualElement[] pages = new VisualElement[4];
        readonly Button[] tabs = new Button[4];
        readonly ScrollView eventList;
        readonly ScrollView elevatorList;
        readonly ScrollView tenantList;
        readonly Label eventsTabCount;
        readonly Label saveCell;

        Page page = Page.Build;
        int tenantsLayout = -1;
        int elevatorsLayout = -1;
        int eventsVersion = -1;
        int unread = -1;
        int epoch = int.MinValue;
        bool? docking;
        bool? compact;
        bool rightShown;
        SaveStatus? save;
        string? shownTitle;

        /// <param name="layer">The HUD layer.</param>
        /// <param name="root">The UI root, which takes RightShownRootClassName while the side panel shows.</param>
        /// <param name="bottom">The bottom chrome, whose build bar and news line slots move into the bottom dock and the status bar.</param>
        public ConsoleDocksPresenter(VisualElement layer, VisualElement root, StringTable strings, WindowHost windows, BottomChromePresenter bottom,
            NoticeStore notices, Func<Vector2> sizeUi)
        {
            hud = layer ?? throw new ArgumentNullException(nameof(layer));
            if (bottom == null) throw new ArgumentNullException(nameof(bottom));
            this.root = root ?? throw new ArgumentNullException(nameof(root));
            this.strings = strings ?? throw new ArgumentNullException(nameof(strings));
            this.windows = windows ?? throw new ArgumentNullException(nameof(windows));
            this.notices = notices ?? throw new ArgumentNullException(nameof(notices));
            this.sizeUi = sizeUi ?? throw new ArgumentNullException(nameof(sizeUi));

            // Side panel.
            RightDock = Dock("tm-dock-inspector", RightDockUssClassName);
            var inspectorHead = Head(RightDock, strings.Get(StringKeys.DockInspector));
            inspectorTarget = HeadNote(inspectorHead);
            InspectorSlot = new VisualElement { name = "tm-dock-inspector-slot" };
            InspectorSlot.AddToClassList("tm-dock__slot");
            RightDock.Add(InspectorSlot);
            inspectorEmpty = new Label(strings.Get(StringKeys.DockInspectorEmpty)) { name = "tm-dock-inspector-empty", pickingMode = PickingMode.Ignore };
            inspectorEmpty.AddToClassList("tm-dock__empty");
            InspectorSlot.Add(inspectorEmpty);

            // Bottom dock: tabs over pages.
            BottomDock = Dock("tm-dock-bottom", BottomDockUssClassName);
            var tabRow = new VisualElement { name = "tm-dock-tabs", pickingMode = PickingMode.Ignore };
            tabRow.AddToClassList("tm-dock__tabs");
            BottomDock.Add(tabRow);
            var pageBox = new VisualElement { name = "tm-dock-pages" };
            pageBox.AddToClassList("tm-dock__pages");
            BottomDock.Add(pageBox);
            string[] tabKeys = { StringKeys.DockBuild, StringKeys.DockEvents, StringKeys.DockElevators, StringKeys.DockTenants };
            for (var index = 0; index < tabs.Length; index++)
            {
                var chosen = (Page)index;
                // The name is a child label, so Eventos can add its count beside it.
                var tab = new Button(() => Show(chosen)) { name = "tm-dock-tab-" + index };
                tab.AddToClassList(TabUssClassName);
                var tabName = new Label(strings.Get(tabKeys[index])) { pickingMode = PickingMode.Ignore };
                tabName.AddToClassList("tm-dock__tab-name");
                tab.Add(tabName);
                tabs[index] = tab;
                tabRow.Add(tab);
                var pageElement = new VisualElement { name = "tm-dock-page-" + index };
                pageElement.AddToClassList("tm-dock__page");
                pages[index] = pageElement;
                pageBox.Add(pageElement);
            }
            eventsTabCount = new Label { name = "tm-dock-events-count", pickingMode = PickingMode.Ignore, enableRichText = false };
            eventsTabCount.AddToClassList("tm-dock__tab-count");
            tabs[(int)Page.Events].Add(eventsTabCount);

            bottom.SoilStrip.style.display = DisplayStyle.None;
            bottom.BuildBarSlot.AddToClassList("tm-dock__build");
            pages[(int)Page.Build].Add(bottom.BuildBarSlot);
            eventList = List(pages[(int)Page.Events], "tm-dock-event-list");
            elevatorList = List(pages[(int)Page.Elevators], "tm-dock-elevator-list");
            tenantList = List(pages[(int)Page.Tenants], "tm-dock-tenant-list");

            // Status bar: the news line, then the save state.
            StatusBar = new VisualElement { name = "tm-statusbar", pickingMode = PickingMode.Position };
            StatusBar.AddToClassList(StatusUssClassName);
            bottom.NewsLineSlot.AddToClassList("tm-statusbar__news");
            StatusBar.Add(bottom.NewsLineSlot);
            saveCell = new Label { name = "tm-statusbar-save", pickingMode = PickingMode.Ignore, enableRichText = false };
            saveCell.AddToClassList("tm-statusbar__cell");
            StatusBar.Add(saveCell);

            layer.Add(RightDock);
            layer.Add(BottomDock);
            layer.Add(StatusBar);

            windows.ChromeTop = ConsoleLayout.HeaderUi;
            windows.ChromeBottom = ConsoleLayout.BottomUi;
            windows.ChromeRight = () => rightShown ? ConsoleLayout.RightDockUi : 0f;
            windows.DockChanged += ShowInspector;

            Show(Page.Build);
            ShowInspector();
            UpdateFit();
        }

        public VisualElement RightDock { get; }

        public VisualElement BottomDock { get; }

        public VisualElement StatusBar { get; }

        /// <summary>Where WindowHost docks the inspection windows.</summary>
        public VisualElement InspectorSlot { get; }

        /// <summary>Opens a unit's window in the side panel (rows of Eventos and Inquilinos).</summary>
        public Action<string>? OpenUnit { get; set; }

        /// <summary>Opens a shaft's window in the side panel (rows of Ascensores).</summary>
        public Action<string>? OpenShaft { get; set; }

        /// <summary>
        /// Fits the layout to the panel: whether inspection windows dock in the side panel or float,
        /// and the compact header. UiRoot calls it when the scale or the size changes,
        /// before the floating windows are clamped.
        /// </summary>
        public void UpdateFit()
        {
            var size = sizeUi();
            var docks = ConsoleLayout.Docks(size.x);
            if (docks != docking)
            {
                docking = docks;
                // A narrower panel floats the inspection windows: the docked one closes first.
                if (!docks) windows.CloseDocked();
                windows.DockSlot = docks ? InspectorSlot : null;
                ShowInspector();
            }
            var isCompact = size.y < ConsoleLayout.CompactHeight;
            if (isCompact != compact)
            {
                compact = isCompact;
                root.EnableInClassList(CompactRootClassName, isCompact);
                windows.ChromeTop = ConsoleLayout.Header(size.y);
            }
        }

        /// <summary>Writes what changed since the last frame. UiRoot calls it once a frame.</summary>
        public void Refresh(RenderFrame frame)
        {
            if (frame.TowerEpoch != epoch)
            {
                epoch = frame.TowerEpoch;
                Reset();
            }
            ShowSave(frame.Save);
            if (notices.Unread != unread)
            {
                unread = notices.Unread;
                eventsTabCount.text = unread > 0 ? " (" + unread.ToString(CultureInfo.InvariantCulture) + ")" : "";
            }
            if (page == Page.Events && notices.Version != eventsVersion)
            {
                eventsVersion = notices.Version;
                FillEvents();
            }
            var docked = windows.Docked;
            var title = docked?.Title;
            if (title != shownTitle)
            {
                shownTitle = title;
                inspectorTarget.text = title ?? "";
            }
            if (frame.Phase != HostPhase.Running || frame.Layout == null) return;
            var layout = frame.Layout;
            if (page == Page.Tenants && frame.LayoutVersion != tenantsLayout)
            {
                tenantsLayout = frame.LayoutVersion;
                FillTenants(layout);
            }
            if (page == Page.Elevators && frame.LayoutVersion != elevatorsLayout)
            {
                elevatorsLayout = frame.LayoutVersion;
                FillElevators(layout);
            }
        }

        /// <summary>Forgets the lists of the last tower (a new tower).</summary>
        public void Reset()
        {
            tenantsLayout = -1;
            elevatorsLayout = -1;
            eventsVersion = -1;
            tenantList.Clear();
            elevatorList.Clear();
            eventList.Clear();
        }

        /// <summary>
        /// Puts the build bar's zoom buttons in the tower view's top right corner, left of the level
        /// ruler, as bare "+" and "−" glyphs with a dark outline (the drawn bars are hidden there).
        /// </summary>
        public void HostZoom(VisualElement zoom)
        {
            zoom.AddToClassList("tm-viewport-zoom");
            AddGlyph(zoom.Q("tm-buildbar-zoom-in"), "+");
            AddGlyph(zoom.Q("tm-buildbar-zoom-out"), "\u2212");
            hud.Add(zoom);
        }

        static void AddGlyph(VisualElement? button, string glyph)
        {
            if (button == null) return;
            var label = new Label(glyph) { pickingMode = PickingMode.Ignore, enableRichText = false };
            label.AddToClassList("tm-viewport-zoom__glyph");
            button.Add(label);
        }

        /// <summary>The bottom dock's page by its index: 0 Construcción, 1 Eventos, 2 Ascensores, 3 Inquilinos (the shot driver).</summary>
        public void ShowPage(int index) => Show((Page)Math.Max(0, Math.Min(index, pages.Length - 1)));

        void Show(Page chosen)
        {
            page = chosen;
            for (var index = 0; index < pages.Length; index++)
            {
                var open = index == (int)chosen;
                pages[index].style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
                tabs[index].EnableInClassList(TabOpenUssClassName, open);
            }
            // A page shown again is filled on the next frame.
            if (chosen == Page.Events) eventsVersion = -1;
            if (chosen == Page.Tenants) tenantsLayout = -1;
            if (chosen == Page.Elevators) elevatorsLayout = -1;
        }

        /// <summary>The side panel shows only while it holds a window: an empty one gives its width back to the tower.</summary>
        void ShowInspector()
        {
            var docked = windows.Docked != null;
            inspectorEmpty.style.display = docked ? DisplayStyle.None : DisplayStyle.Flex;
            var shown = docked && docking == true;
            var changed = shown != rightShown;
            rightShown = shown;
            RightDock.style.display = rightShown ? DisplayStyle.Flex : DisplayStyle.None;
            root.EnableInClassList(RightShownRootClassName, rightShown);
            if (changed) windows.ClampAll();
        }

        void ShowSave(SaveStatus status)
        {
            if (save == status) return;
            save = status;
            var offline = status == SaveStatus.Offline;
            var failing = status == SaveStatus.Failing;
            saveCell.text = offline ? strings.Get(StringKeys.Offline) : failing ? strings.Get(StringKeys.SaveFailing) : strings.Get(StringKeys.StatusOnline);
            saveCell.EnableInClassList("tm-statusbar__cell--ok", !offline && !failing);
            saveCell.EnableInClassList("tm-statusbar__cell--alert", offline || failing);
        }

        void FillEvents()
        {
            eventList.Clear();
            var items = notices.Items;
            if (items.Count == 0)
            {
                Empty(eventList, StringKeys.DockEventsEmpty);
                return;
            }
            foreach (var notice in items)
            {
                var row = Row(eventList);
                row.Add(Lamp(notice.Alert ? "tm-lamp--red" : "tm-lamp--green"));
                Cell(row, notice.Stamp, "tm-dock__cell--stamp").AddToClassList(notice.Alert ? "tm-dock__text--alert" : "tm-dock__text--ok");
                Cell(row, notice.Text, "tm-dock__cell--grow");
                var unitId = notice.UnitId;
                if (unitId != null) row.AddManipulator(new Clickable(() => OpenUnit?.Invoke(unitId)));
            }
        }

        void FillElevators(LayoutSnapshot layout)
        {
            elevatorList.Clear();
            if (layout.Shafts.Length == 0)
            {
                Empty(elevatorList, StringKeys.DockElevatorsEmpty);
                return;
            }
            Header(elevatorList, strings.Get(StringKeys.DockColumnElevator), strings.Get(StringKeys.DockColumnStops));
            foreach (var shaft in layout.Shafts)
            {
                var row = Row(elevatorList);
                var type = Units.ShaftTypes[shaft.Type];
                var typeKey = type == "express" ? StringKeys.ShaftTypeExpress : type == "service" ? StringKeys.ShaftTypeService : StringKeys.ShaftTypeStandard;
                Cell(row, strings.Format(StringKeys.ShaftTitle,
                    ("type", strings.Get(typeKey)),
                    ("bottom", UiFormat.LevelLabel(strings, shaft.Bottom)),
                    ("top", UiFormat.LevelLabel(strings, shaft.Top))), "tm-dock__cell--grow");
                Cell(row, (shaft.Stops?.Length ?? 0).ToString(CultureInfo.InvariantCulture), "tm-dock__cell--number").AddToClassList("tm-dock__mono");
                var id = shaft.Id;
                row.AddManipulator(new Clickable(() => OpenShaft?.Invoke(id)));
            }
        }

        void FillTenants(LayoutSnapshot layout)
        {
            tenantList.Clear();
            var any = false;
            foreach (var unit in layout.Units)
            {
                if (unit.Category < 2 || unit.Category > 4) continue;
                if (!any)
                {
                    Header(tenantList, strings.Get(StringKeys.DockColumnUnit), strings.Get(StringKeys.DockColumnState));
                    any = true;
                }
                var row = Row(tenantList);
                var taken = unit.Occupied || unit.Leased;
                row.Add(Lamp(taken ? "tm-lamp--green" : "tm-lamp--red"));
                Cell(row, UnitWindowModel.TypeName(strings, unit.Type) + " · " + UiFormat.LevelLabel(strings, unit.Level), "tm-dock__cell--grow");
                Cell(row, strings.Get(taken ? StringKeys.DockTaken : StringKeys.DockVacant), "tm-dock__cell--state")
                    .AddToClassList(taken ? "tm-dock__text--ok" : "tm-dock__text--alert");
                var id = unit.Id;
                row.AddManipulator(new Clickable(() => OpenUnit?.Invoke(id)));
            }
            if (!any) Empty(tenantList, StringKeys.DockTenantsEmpty);
        }

        void Empty(ScrollView list, string key)
        {
            var label = new Label(strings.Get(key)) { pickingMode = PickingMode.Ignore };
            label.AddToClassList("tm-dock__empty");
            list.Add(label);
        }

        static void Header(ScrollView list, string first, string second)
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.AddToClassList("tm-dock__header");
            var a = new Label(first) { pickingMode = PickingMode.Ignore };
            a.AddToClassList("tm-dock__cell--grow");
            row.Add(a);
            row.Add(new Label(second) { pickingMode = PickingMode.Ignore });
            list.Add(row);
        }

        static VisualElement Dock(string name, string side)
        {
            var dock = new VisualElement { name = name, pickingMode = PickingMode.Position };
            dock.AddToClassList(DockUssClassName);
            dock.AddToClassList(side);
            return dock;
        }

        static VisualElement Head(VisualElement dock, string title)
        {
            var head = new VisualElement { pickingMode = PickingMode.Ignore };
            head.AddToClassList("tm-dock__head");
            var label = new Label(title) { pickingMode = PickingMode.Ignore };
            label.AddToClassList("tm-dock__title");
            head.Add(label);
            dock.Add(head);
            return head;
        }

        static Label HeadNote(VisualElement head)
        {
            var label = new Label { pickingMode = PickingMode.Ignore, enableRichText = false };
            label.AddToClassList("tm-dock__note");
            head.Add(label);
            return label;
        }

        static ScrollView List(VisualElement parent, string name)
        {
            var list = new ScrollView(ScrollViewMode.Vertical) { name = name, horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            list.AddToClassList("tm-dock__list");
            list.AddToClassList("tm-scroll");
            parent.Add(list);
            return list;
        }

        static VisualElement Row(ScrollView list)
        {
            var row = new VisualElement();
            row.AddToClassList(RowUssClassName);
            list.Add(row);
            return row;
        }

        static Label Cell(VisualElement row, string text, string cls)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore, enableRichText = false };
            label.AddToClassList("tm-dock__cell");
            label.AddToClassList(cls);
            row.Add(label);
            return label;
        }

        static VisualElement Lamp(string color)
        {
            var lamp = new VisualElement { pickingMode = PickingMode.Ignore };
            lamp.AddToClassList("tm-lamp");
            lamp.AddToClassList(color);
            return lamp;
        }
    }
}
