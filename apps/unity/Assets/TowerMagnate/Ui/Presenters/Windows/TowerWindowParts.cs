using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// Pieces the Estrellas, Pronóstico and Objetivos windows share (towerwindows.uss): text labels
    /// with rich text off, a progress bar, and a list of rows kept by id and updated in place.
    /// </summary>
    static class TowerWindowParts
    {
        public const string TextClass = "tm-towerwin__text";
        public const string StrongClass = "tm-towerwin__strong";
        public const string HeadingClass = "tm-towerwin__heading";
        public const string HiddenClass = "tm-towerwin--hidden";

        /// <summary>A body text label (text.body) with the given extra classes.</summary>
        public static Label Text(params string[] classes)
        {
            var label = new Label { enableRichText = false, pickingMode = PickingMode.Ignore };
            label.AddToClassList(TextClass);
            foreach (var name in classes) label.AddToClassList(name);
            return label;
        }

        /// <summary>A label whose text never changes.</summary>
        public static Label Fixed(string text, params string[] classes)
        {
            var label = Text(classes);
            label.text = text;
            return label;
        }

        public static void SetText(Label label, string text)
        {
            if (label.text != text) label.text = text;
        }

        public static void SetShown(VisualElement element, bool shown) => element.EnableInClassList(HiddenClass, !shown);
    }

    /// <summary>
    /// A bar filled with obra.green up to a share (the web's stars and goals bars): a field-colored
    /// track in a control border and a fill whose width is the share in percent, written only when
    /// it moves.
    /// </summary>
    sealed class TowerWindowBar : VisualElement
    {
        public const string UssClassName = "tm-towerwin__bar";
        public const string FillUssClassName = "tm-towerwin__fill";

        readonly VisualElement fill = new VisualElement { pickingMode = PickingMode.Ignore };
        float shown = -1f;

        public TowerWindowBar(params string[] classes)
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList(UssClassName);
            foreach (var name in classes) AddToClassList(name);
            fill.AddToClassList(FillUssClassName);
            Add(fill);
            Value = 0;
        }

        /// <summary>The share filled, 0 to 1.</summary>
        public double Value
        {
            get => shown / 100f;
            set
            {
                var percent = (float)(Math.Max(0, Math.Min(1, value)) * 100);
                if (percent.Equals(shown)) return;
                shown = percent;
                fill.style.width = Length.Percent(percent);
            }
        }
    }

    /// <summary>
    /// Rows under a parent kept by id: a refresh with the same ids in the same order only updates
    /// each row (the update writes only what changed); otherwise the rows are put in the new order,
    /// reusing the ones whose id stays and making the new ones.
    /// </summary>
    sealed class KeyedRows<TItem, TRow> where TRow : class
    {
        readonly VisualElement parent;
        readonly Func<TItem, string> idOf;
        readonly Func<TItem, TRow> make;
        readonly Action<TRow, TItem> update;
        readonly Func<TRow, VisualElement> rootOf;
        readonly List<string> ids = new List<string>();
        readonly Dictionary<string, TRow> byId = new Dictionary<string, TRow>();

        public KeyedRows(VisualElement parent, Func<TItem, string> idOf, Func<TItem, TRow> make, Action<TRow, TItem> update, Func<TRow, VisualElement> rootOf)
        {
            this.parent = parent;
            this.idOf = idOf;
            this.make = make;
            this.update = update;
            this.rootOf = rootOf;
        }

        public int Count => ids.Count;

        /// <summary>The row of an id, or null (tests).</summary>
        public TRow? Find(string id) => byId.TryGetValue(id, out var row) ? row : null;

        public void Show(IReadOnlyList<TItem> items)
        {
            var same = ids.Count == items.Count;
            for (var index = 0; same && index < items.Count; index++) same = ids[index] == idOf(items[index]);
            if (!same)
            {
                var old = new Dictionary<string, TRow>(byId);
                ids.Clear();
                byId.Clear();
                parent.Clear();
                foreach (var item in items)
                {
                    var id = idOf(item);
                    if (!old.TryGetValue(id, out var row)) row = make(item);
                    ids.Add(id);
                    byId[id] = row;
                    parent.Add(rootOf(row));
                }
            }
            for (var index = 0; index < items.Count; index++) update(byId[ids[index]], items[index]);
        }
    }
}
