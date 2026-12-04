using System;
using System.Collections.Generic;
using TowerMagnate.Client.Core.Ui;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// The finance table of Finanzas and of a unit window (the web's FinanceWeeksTable.tsx): a
    /// header with "Esta semana" and "Semana anterior", one row per category with the two weeks,
    /// then total income, total expenses and Resultado. Show updates the rows in place, keyed by
    /// row id, and writes a cell only when its amount changed; a new set of rows rebuilds them.
    /// </summary>
    public sealed class FinanceWeeksTable : VisualElement
    {
        public const string UssClassName = "tm-finance-table";
        public const string HeaderUssClassName = "tm-finance-table__header";
        public const string RowUssClassName = "tm-finance-table__row";
        public const string LabelUssClassName = "tm-finance-table__label";
        public const string AmountUssClassName = "tm-finance-table__amount";
        public const string NegativeUssClassName = "tm-finance-table__amount--negative";
        public const string TotalUssClassName = "tm-finance-table__total";
        public const string ResultUssClassName = "tm-finance-table__result";
        public const string PositiveUssClassName = "tm-finance-table--positive";
        public const string LossUssClassName = "tm-finance-table--loss";
        public const string ZeroUssClassName = "tm-finance-table--zero";

        readonly StringTable strings;
        readonly VisualElement body;
        readonly List<Row> rows = new List<Row>();

        sealed class Row
        {
            public string Id = "";
            public VisualElement Root = null!;
            public Label Label = null!;
            public Label This = null!;
            public Label Last = null!;
            public double ShownThis = double.NaN;
            public double ShownLast = double.NaN;
        }

        public FinanceWeeksTable(StringTable strings)
        {
            this.strings = strings ?? throw new ArgumentNullException(nameof(strings));
            AddToClassList(UssClassName);
            var header = new VisualElement();
            header.AddToClassList(HeaderUssClassName);
            header.Add(Cell("", LabelUssClassName));
            header.Add(Cell(strings.Upper(StringKeys.FinanceThisWeek), AmountUssClassName));
            header.Add(Cell(strings.Upper(StringKeys.FinanceLastWeek), AmountUssClassName));
            Add(header);
            body = new VisualElement();
            Add(body);
        }

        /// <summary>The rows shown, by id (tests).</summary>
        public int RowCount => rows.Count;

        /// <summary>The label and the two amounts of a row, or null (tests).</summary>
        public (string Label, string This, string Last)? TextOf(string id)
        {
            foreach (var row in rows)
            {
                if (row.Id == id) return (row.Label.text, row.This.text, row.Last.text);
            }
            return null;
        }

        /// <summary>The ids of the rows in order (tests).</summary>
        public IEnumerable<string> RowIds()
        {
            foreach (var row in rows) yield return row.Id;
        }

        /// <summary>The row element of an id, or null (tests).</summary>
        public VisualElement? RowOf(string id)
        {
            foreach (var row in rows)
            {
                if (row.Id == id) return row.Root;
            }
            return null;
        }

        public void Show(IReadOnlyList<FinanceRow> shown)
        {
            if (shown == null) throw new ArgumentNullException(nameof(shown));
            if (!SameShape(shown)) Rebuild(shown);
            for (var index = 0; index < shown.Count; index++)
            {
                var source = shown[index];
                var row = rows[index];
                if (!source.This.Equals(row.ShownThis))
                {
                    row.ShownThis = source.This;
                    SetAmount(row.This, source.This, source.Result);
                    if (source.Result) Tone(row.Label, source.This);
                }
                if (!source.Last.Equals(row.ShownLast))
                {
                    row.ShownLast = source.Last;
                    SetAmount(row.Last, source.Last, source.Result);
                }
            }
        }

        bool SameShape(IReadOnlyList<FinanceRow> shown)
        {
            if (shown.Count != rows.Count) return false;
            for (var index = 0; index < shown.Count; index++)
            {
                if (shown[index].Id != rows[index].Id) return false;
            }
            return true;
        }

        void Rebuild(IReadOnlyList<FinanceRow> shown)
        {
            body.Clear();
            rows.Clear();
            foreach (var source in shown)
            {
                var row = new Row { Id = source.Id, Root = new VisualElement { name = "tm-finance-row-" + source.Id } };
                row.Root.AddToClassList(RowUssClassName);
                // The first of the three total lines carries the rule above the totals, as the web's tfoot.
                if (source.Id == FinanceTable.TotalIncomeId) row.Root.AddToClassList(TotalUssClassName);
                if (source.Result) row.Root.AddToClassList(ResultUssClassName);
                row.Label = Cell(strings.Get(source.LabelKey), LabelUssClassName);
                row.This = Cell("", AmountUssClassName);
                row.Last = Cell("", AmountUssClassName);
                row.Root.Add(row.Label);
                row.Root.Add(row.This);
                row.Root.Add(row.Last);
                body.Add(row.Root);
                rows.Add(row);
            }
        }

        static Label Cell(string text, string className)
        {
            var label = new Label(text) { enableRichText = false, pickingMode = PickingMode.Ignore };
            label.AddToClassList(className);
            return label;
        }

        static void SetAmount(Label label, double amount, bool result)
        {
            var text = UiFormat.Money(amount);
            if (label.text != text) label.text = text;
            if (result) Tone(label, amount);
            else label.EnableInClassList(NegativeUssClassName, amount < 0);
        }

        /// <summary>resultTone: green when positive, red when a loss, paper at zero.</summary>
        static void Tone(VisualElement element, double amount)
        {
            element.EnableInClassList(PositiveUssClassName, amount > 0);
            element.EnableInClassList(LossUssClassName, amount < 0);
            element.EnableInClassList(ZeroUssClassName, amount == 0);
        }
    }
}
