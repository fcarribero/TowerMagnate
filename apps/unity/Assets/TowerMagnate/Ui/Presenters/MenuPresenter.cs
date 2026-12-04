using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// The Menú (the web's GameMenu): a list 120 wide under the logo block, opened and closed by the
    /// logo. Rows come from AddRow, ordered by group, with a rule above the first row of each group
    /// after the first. A click on a row closes the list and runs the row. A press anywhere outside
    /// the list and the logo closes it, on the panel or on the tower; Esc closes it through
    /// CloseIfOpen. The list sits on the toasts layer, so windows and dialogs never cover it.
    /// </summary>
    public sealed class MenuPresenter
    {
        public const string UssClassName = "tm-menu";
        public const string ClosedUssClassName = "tm-menu--closed";
        public const string RowUssClassName = "tm-menu__row";
        public const string SeparatedUssClassName = "tm-menu__row--separated";
        public const string HiddenUssClassName = "tm-menu__row--hidden";

        const string UxmlPath = "Uxml/Menu";
        const string ShadowToken = "--shadow-window";

        static VisualTreeAsset? template;

        sealed class Row
        {
            public string Id = "";
            public int Group;
            public bool Shown = true;
            public Label Element = null!;
        }

        readonly Shadowed frame;
        readonly List<Row> rows = new List<Row>();
        VisualElement? anchor;
        bool open;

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
            if (Find(id) != null) throw new ArgumentException("The Menú already has a row " + id, nameof(id));
            if (onClick == null) throw new ArgumentNullException(nameof(onClick));
            var element = new Label(label) { name = "tm-menu-row-" + id };
            element.AddToClassList(RowUssClassName);
            element.AddManipulator(new Clickable(() =>
            {
                SetOpen(false);
                onClick();
            }));
            var row = new Row { Id = id, Group = group, Element = element };
            var index = rows.Count;
            while (index > 0 && rows[index - 1].Group > group) index--;
            rows.Insert(index, row);
            List.Insert(index, element);
            UpdateRules();
        }

        public void SetRowEnabled(string id, bool enabled) => Get(id).Element.SetEnabled(enabled);

        /// <summary>Changes a row's text, such as "Cerrar sesión" saying "Guardando..." while the logout saves.</summary>
        public void SetRowText(string id, string label)
        {
            var element = Get(id).Element;
            if (element.text != label) element.text = label;
        }

        /// <summary>Shows or hides a row; the rules between groups follow the rows shown.</summary>
        public void SetRowShown(string id, bool shown)
        {
            var row = Get(id);
            if (row.Shown == shown) return;
            row.Shown = shown;
            row.Element.EnableInClassList(HiddenUssClassName, !shown);
            UpdateRules();
        }

        public bool IsRowShown(string id) => Get(id).Shown;

        /// <summary>The row's element (tests).</summary>
        internal VisualElement RowElement(string id) => Get(id).Element;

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
    }
}
