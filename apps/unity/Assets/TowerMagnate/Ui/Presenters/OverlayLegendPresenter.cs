using System;
using TowerMagnate.Client.Core.Ui;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// The overlay legend (OverlayLegend.tsx, ui.md section 7): a paper box 96 wide with the window
    /// border and shadow, at the bottom left of the tower view 8 above the build bar. It shows the
    /// overlay's name and one row per label, each with its 6 x 6 color square. Hidden in Normal.
    /// The mouse passes through it. Rows are filled only when the overlay changes.
    /// </summary>
    public sealed class OverlayLegendPresenter
    {
        public const string UssClassName = "tm-overlay-legend";
        public const string HiddenUssClassName = "tm-overlay-legend--hidden";
        public const string TitleUssClassName = "tm-overlay-legend__title";
        public const string RowUssClassName = "tm-overlay-legend__row";
        public const string SwatchUssClassName = "tm-overlay-legend__swatch";
        public const string LabelUssClassName = "tm-overlay-legend__label";

        const string ShadowToken = "--shadow-window";
        const int MaxRows = 4;

        readonly StringTable strings;
        readonly Label title;
        readonly VisualElement[] rows = new VisualElement[MaxRows];
        readonly VisualElement[] swatches = new VisualElement[MaxRows];
        readonly Label[] labels = new Label[MaxRows];
        readonly OverlayLegendView?[] legends = new OverlayLegendView?[OverlayModel.Order.Length];

        public OverlayLegendPresenter(VisualElement layer, StringTable strings)
        {
            if (layer == null) throw new ArgumentNullException(nameof(layer));
            this.strings = strings ?? throw new ArgumentNullException(nameof(strings));
            Root = new Shadowed { ShadowToken = ShadowToken, name = "tm-overlay-legend", pickingMode = PickingMode.Ignore };
            Root.AddToClassList(UssClassName);
            Root.AddToClassList(HiddenUssClassName);
            Root.Face.pickingMode = PickingMode.Ignore;
            Root.Shadow.pickingMode = PickingMode.Ignore;
            Root.Face.AddToClassList(UssClassName + "__face");
            title = new Label { name = "tm-overlay-legend-title", pickingMode = PickingMode.Ignore, enableRichText = false };
            title.AddToClassList(TitleUssClassName);
            Root.Add(title);
            for (var index = 0; index < MaxRows; index++)
            {
                var row = new VisualElement { name = "tm-overlay-legend-row-" + index, pickingMode = PickingMode.Ignore };
                row.AddToClassList(RowUssClassName);
                var swatch = new VisualElement { pickingMode = PickingMode.Ignore };
                swatch.AddToClassList(SwatchUssClassName);
                var label = new Label { pickingMode = PickingMode.Ignore, enableRichText = false };
                label.AddToClassList(LabelUssClassName);
                row.Add(swatch);
                row.Add(label);
                Root.Add(row);
                rows[index] = row;
                swatches[index] = swatch;
                labels[index] = label;
            }
            layer.Add(Root);
        }

        public Shadowed Root { get; }

        /// <summary>True while the box shows (any overlay but Normal).</summary>
        public bool Shown { get; private set; }

        /// <summary>The overlay the box shows.</summary>
        public OverlayKind Overlay { get; private set; }

        /// <summary>The title and row texts on show (tests).</summary>
        internal string TitleText => title.text;

        internal Label LabelAt(int row) => labels[row];

        internal VisualElement SwatchAt(int row) => swatches[row];

        internal bool RowShown(int row) => rows[row].style.display != DisplayStyle.None;

        /// <summary>Shows the legend of an overlay, or hides the box in Normal.</summary>
        public void Show(OverlayKind kind)
        {
            Overlay = kind;
            var legend = legends[(int)kind] ??= OverlayModel.Legend(kind, strings);
            Shown = legend.Entries.Count > 0;
            Root.EnableInClassList(HiddenUssClassName, !Shown);
            if (!Shown) return;
            title.text = legend.Name;
            for (var index = 0; index < MaxRows; index++)
            {
                var used = index < legend.Entries.Count;
                rows[index].style.display = used ? DisplayStyle.Flex : DisplayStyle.None;
                if (!used) continue;
                var entry = legend.Entries[index];
                labels[index].text = entry.Label;
                swatches[index].style.backgroundColor = ColorOf(entry.Rgba);
            }
        }

        /// <summary>An RGBA8 palette color (OverlayPalette) as a Unity color.</summary>
        static Color ColorOf(uint rgba) =>
            new Color32((byte)(rgba & 0xFF), (byte)((rgba >> 8) & 0xFF), (byte)((rgba >> 16) & 0xFF), (byte)(rgba >> 24));
    }
}
