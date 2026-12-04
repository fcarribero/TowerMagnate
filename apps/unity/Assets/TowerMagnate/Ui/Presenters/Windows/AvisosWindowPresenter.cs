using System;
using System.Collections.Generic;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using UnityEngine.UIElements;
using Notice = TowerMagnate.Client.Core.Ui.Notice;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// Avisos (the web's AvisosWindow.tsx): 280 wide, the last 50 notices newest first in a list
    /// that scrolls past 200, each with its stamp on an ink tag (red for an alert), its text and
    /// <c>Ver</c> when it is tied to a unit, which opens the unit's window. Opening it marks every
    /// notice read; while it is open new notices are not unread. It sends no command. The rows are
    /// made as the list grows and kept; a refresh runs only when the store's Version moved and
    /// writes only the texts that changed.
    /// </summary>
    public sealed class AvisosWindowPresenter : WindowPresenter
    {
        public const float WindowWidth = 280f;
        public const string ItemUssClassName = "tm-avisos__item";
        public const string AlertUssClassName = "tm-avisos__item--alert";
        public const string SeeHiddenUssClassName = "tm-avisos__see--hidden";

        readonly StringTable strings;
        readonly NoticeStore store;
        readonly Action<string> seeUnit;
        readonly List<Row> rows = new List<Row>();
        readonly Dictionary<string, string> upperStamps = new Dictionary<string, string>(StringComparer.Ordinal);
        Label empty = null!;
        ScrollView list = null!;
        int shownVersion = -1;

        sealed class Row
        {
            public VisualElement Root = null!;
            public Label Stamp = null!;
            public Label Text = null!;
            public Button See = null!;
            public Notice? Notice;
        }

        /// <param name="seeUnit">Ver: opens the window of the unit with this id.</param>
        public AvisosWindowPresenter(WindowEntry entry, StringTable strings, NoticeStore store, Action<string> seeUnit) : base(entry)
        {
            this.strings = strings ?? throw new ArgumentNullException(nameof(strings));
            this.store = store ?? throw new ArgumentNullException(nameof(store));
            this.seeUnit = seeUnit ?? throw new ArgumentNullException(nameof(seeUnit));
        }

        public override float Width => WindowWidth;

        /// <summary>The rows on show (tests).</summary>
        internal int RowCount => list.childCount;

        internal string TextAt(int index) => rows[index].Text.text;

        internal string StampAt(int index) => rows[index].Stamp.text;

        internal bool AlertAt(int index) => rows[index].Root.ClassListContains(AlertUssClassName);

        internal bool SeeShownAt(int index) => !rows[index].See.ClassListContains(SeeHiddenUssClassName);

        internal Button SeeButtonAt(int index) => rows[index].See;

        /// <summary>Presses Ver on a row (tests).</summary>
        internal void SeeAt(int index) => See(rows[index]);

        protected override void Build(VisualElement body)
        {
            SetTitle(strings.Get(StringKeys.NoticesTitle));
            empty = new Label(strings.Get(StringKeys.NoticesEmpty)) { name = "tm-avisos-empty", enableRichText = false, pickingMode = PickingMode.Ignore };
            empty.AddToClassList("tm-avisos__empty");
            body.Add(empty);
            list = new ScrollView(ScrollViewMode.Vertical) { name = "tm-avisos" };
            list.AddToClassList("tm-avisos");
            list.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            body.Add(list);
            store.SetOpen(true);
            store.MarkRead();
            Fill();
        }

        public override void Refresh(RenderFrame frame)
        {
            if (store.Version != shownVersion) Fill();
        }

        public override void Closed() => store.SetOpen(false);

        void Fill()
        {
            shownVersion = store.Version;
            var items = store.Items;
            empty.style.display = items.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            while (rows.Count < items.Count) rows.Add(NewRow(rows.Count));
            for (var index = 0; index < rows.Count; index++)
            {
                var row = rows[index];
                var shown = index < items.Count;
                if (shown && row.Root.parent == null) list.Add(row.Root);
                else if (!shown && row.Root.parent != null) row.Root.RemoveFromHierarchy();
                if (shown) Update(row, items[index]);
                else row.Notice = null;
            }
        }

        Row NewRow(int index)
        {
            var row = new Row { Root = new VisualElement { name = "tm-avisos-item-" + index } };
            row.Root.AddToClassList(ItemUssClassName);
            row.Stamp = new Label { enableRichText = false, pickingMode = PickingMode.Ignore };
            row.Stamp.AddToClassList("tm-avisos__stamp");
            row.Text = new Label { enableRichText = false, pickingMode = PickingMode.Ignore };
            row.Text.AddToClassList("tm-avisos__text");
            row.See = new Button { name = "tm-avisos-see-" + index, text = strings.Upper(StringKeys.See) };
            row.See.AddToClassList("tm-button");
            row.See.AddToClassList("tm-avisos__see");
            row.See.clicked += () => See(row);
            var rule = new VisualElement { pickingMode = PickingMode.Ignore };
            rule.AddToClassList("tm-avisos__rule");
            row.Root.Add(row.Stamp);
            row.Root.Add(row.Text);
            row.Root.Add(row.See);
            row.Root.Add(rule);
            return row;
        }

        void Update(Row row, Notice notice)
        {
            row.Notice = notice;
            var stamp = UpperStamp(notice.Stamp);
            if (row.Stamp.text != stamp) row.Stamp.text = stamp;
            if (row.Text.text != notice.Text) row.Text.text = notice.Text;
            row.Root.EnableInClassList(AlertUssClassName, notice.Alert);
            row.See.EnableInClassList(SeeHiddenUssClassName, notice.UnitId == null);
        }

        void See(Row row)
        {
            var unitId = row.Notice?.UnitId;
            if (unitId != null) seeUnit(unitId);
        }

        /// <summary>The stamp in upper case, as the web's tag shows it; made once per stamp.</summary>
        string UpperStamp(string stamp)
        {
            if (upperStamps.TryGetValue(stamp, out var upper)) return upper;
            upper = strings.UpperOf(stamp);
            upperStamps[stamp] = upper;
            return upper;
        }
    }
}
