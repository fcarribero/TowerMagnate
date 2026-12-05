using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// The Menú (the web's GameMenu): a list 120 wide under the logo block, opened and closed by the
    /// logo. Rows come from AddRow and AddSection, ordered by group, with a rule above the first row
    /// of each group after the first. A click on a row closes the list and runs the row. A click on
    /// a section row (Pausa automática, Debug) opens or closes the entries under it and keeps the
    /// list open; one section is open at a time, as on the web. A press anywhere outside the list
    /// and the logo closes it, on the panel or on the tower; Esc closes it through CloseIfOpen. The
    /// list sits on the toasts layer, so windows and dialogs never cover it.
    /// </summary>
    public sealed class MenuPresenter
    {
        public const string UssClassName = "tm-menu";
        public const string ClosedUssClassName = "tm-menu--closed";
        public const string RowUssClassName = "tm-menu__row";
        public const string SectionUssClassName = "tm-menu__section";
        public const string SectionTextUssClassName = "tm-menu__section-text";
        public const string ChildrenUssClassName = "tm-menu__children";
        public const string SeparatedUssClassName = "tm-menu__row--separated";
        public const string HiddenUssClassName = "tm-menu__row--hidden";
        public const string CheckUssClassName = "tm-menu__check";
        public const string NoteUssClassName = "tm-menu__note";
        public const string VolumeUssClassName = "tm-menu__volume";

        /// <summary>The sound rows UiRoot adds first, as GameMenu.tsx's SoundItems: Sonido, Efectos and Música.</summary>
        public const string SoundRowId = "sound";
        public const string EffectsRowId = "effects";
        public const string MusicRowId = "music";

        /// <summary>Element names of the sound rows.</summary>
        public const string SoundName = "tm-menu-sound";
        public const string EffectsName = "tm-menu-effects";
        public const string MusicName = "tm-menu-music";

        /// <summary>The rows UiRoot adds after the window rows (Task 29).</summary>
        public const string SettingsRowId = "settings";
        public const string AutoPauseRowId = "autoPause";
        public const string DebugRowId = "debug";

        /// <summary>Element names of the entries under Pausa automática and Debug.</summary>
        public const string AutoPauseNoteName = "tm-menu-autopause-note";
        public const string AutoPauseBombName = "tm-menu-autopause-bomb";
        public const string AutoPauseFireName = "tm-menu-autopause-fire";
        public const string AutoPauseVipName = "tm-menu-autopause-vip";
        public const string InfiniteMoneyName = "tm-menu-infinite-money";

        const string UxmlPath = "Uxml/Menu";
        const string ShadowToken = "--shadow-window";

        static VisualTreeAsset? template;

        sealed class Row
        {
            public string Id = "";
            public int Group;
            public bool Shown = true;
            public VisualElement Element = null!;
            public TextElement Text = null!;
            /// <summary>What a click runs; null for an entry that takes no click (a slider row).</summary>
            public Action? OnClick;
            /// <summary>The entries under a section row, or null for a plain row.</summary>
            public VisualElement? Children;
            public MenuArrow? Arrow;
        }

        readonly Shadowed frame;
        readonly List<Row> rows = new List<Row>();
        VisualElement? anchor;
        bool open;
        string? expanded;

        public MenuPresenter(VisualElement layer)
        {
            frame = new Shadowed { ShadowToken = ShadowToken, name = "tm-menu" };
            frame.AddToClassList(UssClassName);
            frame.AddToClassList(ClosedUssClassName);
            Template().CloneTree(frame.Face);
            List = frame.Q("tm-menu-list") ?? throw new InvalidOperationException(UxmlPath + " has no tm-menu-list");
            layer.Add(frame);
        }

        /// <summary>Raised with the new state each time the list opens or closes.</summary>
        public event Action<bool>? OpenChanged;

        /// <summary>The list with its shadow.</summary>
        public VisualElement Root => frame;

        /// <summary>The bordered list that holds the rows.</summary>
        public VisualElement List { get; }

        public bool IsOpen => open;

        /// <summary>The element that opens the list (the logo); a press on it is not outside.</summary>
        public void SetAnchor(VisualElement element) => anchor = element;

        public void Open() => SetOpen(true);

        public void Close() => SetOpen(false);

        public void Toggle() => SetOpen(!open);

        /// <summary>Closes the list for Esc; false when it was not open, so Esc goes on to the next step.</summary>
        public bool CloseIfOpen()
        {
            if (!open) return false;
            SetOpen(false);
            return true;
        }

        /// <summary>
        /// Adds a row after the rows of its group and the groups before it. A row with an id
        /// already added throws.
        /// </summary>
        public void AddRow(string id, string label, Action onClick, int group)
        {
            if (onClick == null) throw new ArgumentNullException(nameof(onClick));
            var element = new Label(label) { name = "tm-menu-row-" + id };
            element.AddToClassList(RowUssClassName);
            var row = new Row { Id = id, Group = group, Element = element, Text = element };
            row.OnClick = () =>
            {
                SetOpen(false);
                onClick();
            };
            Insert(row);
        }

        /// <summary>
        /// Adds a section row: its label with an arrow, and under it the entries (checkboxes, a note)
        /// that show while it is open. A click opens or closes it and keeps the list open.
        /// </summary>
        public void AddSection(string id, string label, VisualElement children, int group)
        {
            if (children == null) throw new ArgumentNullException(nameof(children));
            var element = new VisualElement { name = "tm-menu-row-" + id };
            element.AddToClassList(RowUssClassName);
            element.AddToClassList(SectionUssClassName);
            var text = new Label(label);
            text.AddToClassList(SectionTextUssClassName);
            element.Add(text);
            var arrow = new MenuArrow();
            element.Add(arrow);
            children.AddToClassList(ChildrenUssClassName);
            children.AddToClassList(HiddenUssClassName);
            var row = new Row { Id = id, Group = group, Element = element, Text = text, Children = children, Arrow = arrow };
            row.OnClick = () => Expand(expanded == id ? null : id);
            Insert(row);
        }

        /// <summary>
        /// Adds an entry that keeps its own element and name, after the rows of its group and the
        /// groups before it: a toggle row such as "Sonido: sí", whose click runs onClick and keeps
        /// the list open, or a slider row (onClick null) that takes no click of its own. The
        /// element's text, or its first label, is what SetRowText changes.
        /// </summary>
        public void AddEntry(string id, VisualElement element, int group, Action? onClick = null)
        {
            if (element == null) throw new ArgumentNullException(nameof(element));
            var text = element as TextElement ?? element.Q<Label>() ?? throw new ArgumentException("The entry " + id + " has no text", nameof(element));
            Insert(new Row { Id = id, Group = group, Element = element, Text = text, OnClick = onClick });
        }

        /// <summary>
        /// A volume row as the web's game-menu-volume: the label, then a kit slider (tm-slider) from
        /// 0 to 100 in steps of 1 that fills the rest of the row. changed gets the whole number.
        /// </summary>
        public static Slider SliderRow(string name, string label, int value, Action<int> changed)
        {
            if (changed == null) throw new ArgumentNullException(nameof(changed));
            var slider = new Slider(label, 0f, 100f) { name = name };
            slider.AddToClassList("tm-slider");
            slider.AddToClassList(VolumeUssClassName);
            slider.SetValueWithoutNotify(value);
            slider.RegisterValueChangedCallback(evt =>
            {
                var whole = Mathf.Clamp(Mathf.RoundToInt(evt.newValue), 0, 100);
                if (evt.newValue != whole) slider.SetValueWithoutNotify(whole);
                if (Mathf.RoundToInt(evt.previousValue) != whole) changed(whole);
            });
            return slider;
        }

        /// <summary>Opens the section with this id and closes the other one; null closes both.</summary>
        public void Expand(string? id)
        {
            if (id != null && Get(id).Children == null) throw new ArgumentException("The Menú row " + id + " is not a section", nameof(id));
            expanded = id;
            foreach (var row in rows)
            {
                if (row.Children == null) continue;
                var shown = row.Id == expanded;
                row.Children.EnableInClassList(HiddenUssClassName, !shown || !row.Shown);
                row.Arrow!.Expanded = shown;
            }
        }

        public bool IsExpanded(string id) => expanded == id;

        public void SetRowEnabled(string id, bool enabled) => Get(id).Element.SetEnabled(enabled);

        /// <summary>Changes a row's text, such as "Cerrar sesión" saying "Guardando..." while the logout saves.</summary>
        public void SetRowText(string id, string label)
        {
            var text = Get(id).Text;
            if (text.text != label) text.text = label;
        }

        /// <summary>Shows or hides a row (with its entries); the rules between groups follow the rows shown.</summary>
        public void SetRowShown(string id, bool shown)
        {
            var row = Get(id);
            if (row.Shown == shown) return;
            row.Shown = shown;
            row.Element.EnableInClassList(HiddenUssClassName, !shown);
            if (row.Children != null) Expand(!shown && expanded == id ? null : expanded);
            UpdateRules();
        }

        public bool IsRowShown(string id) => Get(id).Shown;

        /// <summary>The row's element (tests).</summary>
        internal VisualElement RowElement(string id) => Get(id).Element;

        /// <summary>Runs the row as a click on it does (tests).</summary>
        internal void Click(string id) => Get(id).OnClick?.Invoke();

        /// <summary>The ids of the rows shown, top to bottom (tests).</summary>
        internal List<string> ShownRowIds()
        {
            var ids = new List<string>();
            foreach (var row in rows)
            {
                if (row.Shown) ids.Add(row.Id);
            }
            return ids;
        }

        /// <summary>True when a rule is drawn above the row (tests).</summary>
        internal bool HasRuleAbove(string id) => Get(id).Element.ClassListContains(SeparatedUssClassName);

        /// <summary>A checkbox entry for a section's children, in the kit's look.</summary>
        public static Toggle Checkbox(string name, string label, bool value, Action<bool> changed)
        {
            var toggle = new Toggle { name = name, text = label };
            toggle.AddToClassList("tm-checkbox");
            toggle.AddToClassList(CheckUssClassName);
            toggle.SetValueWithoutNotify(value);
            toggle.RegisterValueChangedCallback(evt => changed(evt.newValue));
            return toggle;
        }

        /// <summary>Closes the list on a press outside it and outside the anchor. UiRoot calls it once a frame.</summary>
        public void Update()
        {
            if (!open) return;
            var pointer = Pointer.current;
            if (pointer == null || !pointer.press.wasPressedThisFrame) return;
            var panel = frame.panel;
            if (panel == null) return;
            var position = pointer.position.ReadValue();
            // Input System positions start at the bottom left of the screen; panel positions at the top left.
            var point = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(position.x, Screen.height - position.y));
            if (List.worldBound.Contains(point)) return;
            if (anchor != null && anchor.worldBound.Contains(point)) return;
            SetOpen(false);
        }

        void Insert(Row row)
        {
            if (Find(row.Id) != null) throw new ArgumentException("The Menú already has a row " + row.Id, nameof(row));
            var element = row.Element;
            if (row.OnClick != null) element.AddManipulator(new Clickable(row.OnClick));
            var index = rows.Count;
            while (index > 0 && rows[index - 1].Group > row.Group) index--;
            // The list holds each row's element, then a section's entries.
            var at = 0;
            for (var before = 0; before < index; before++) at += rows[before].Children != null ? 2 : 1;
            rows.Insert(index, row);
            List.Insert(at, element);
            if (row.Children != null) List.Insert(at + 1, row.Children);
            UpdateRules();
        }

        void SetOpen(bool value)
        {
            if (open == value) return;
            open = value;
            frame.EnableInClassList(ClosedUssClassName, !value);
            OpenChanged?.Invoke(value);
        }

        void UpdateRules()
        {
            var previousGroup = 0;
            var any = false;
            foreach (var row in rows)
            {
                if (!row.Shown) continue;
                row.Element.EnableInClassList(SeparatedUssClassName, any && row.Group != previousGroup);
                previousGroup = row.Group;
                any = true;
            }
        }

        Row? Find(string id)
        {
            foreach (var row in rows)
            {
                if (row.Id == id) return row;
            }
            return null;
        }

        Row Get(string id) => Find(id) ?? throw new ArgumentException("The Menú has no row " + id, nameof(id));

        static VisualTreeAsset Template()
        {
            if (template == null) template = Resources.Load<VisualTreeAsset>(UxmlPath) ?? throw new InvalidOperationException("Resources/" + UxmlPath + ".uxml is missing");
            return template;
        }

        /// <summary>The small triangle of a section row in the text color: right when closed, down when open (the web's ▸ and ▾).</summary>
        sealed class MenuArrow : VisualElement
        {
            bool expandedState;

            public MenuArrow()
            {
                AddToClassList("tm-menu__arrow");
                pickingMode = PickingMode.Ignore;
                generateVisualContent += Draw;
            }

            public bool Expanded
            {
                get => expandedState;
                set
                {
                    if (expandedState == value) return;
                    expandedState = value;
                    MarkDirtyRepaint();
                }
            }

            void Draw(MeshGenerationContext context)
            {
                var size = contentRect.size;
                if (size.x <= 0f || size.y <= 0f) return;
                var painter = context.painter2D;
                painter.fillColor = resolvedStyle.color;
                painter.BeginPath();
                if (expandedState)
                {
                    painter.MoveTo(new Vector2(0f, size.y * 0.25f));
                    painter.LineTo(new Vector2(size.x, size.y * 0.25f));
                    painter.LineTo(new Vector2(size.x * 0.5f, size.y * 0.75f));
                }
                else
                {
                    painter.MoveTo(new Vector2(size.x * 0.25f, 0f));
                    painter.LineTo(new Vector2(size.x * 0.75f, size.y * 0.5f));
                    painter.LineTo(new Vector2(size.x * 0.25f, size.y));
                }
                painter.ClosePath();
                painter.Fill();
            }
        }
    }
}
