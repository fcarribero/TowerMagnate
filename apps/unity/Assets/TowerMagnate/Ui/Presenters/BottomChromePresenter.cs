using System;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// The chrome under the tower view: the opaque soil strip (y H - 135, 108 tall), the build bar's
    /// slot on it (x 8, (W - 16) x 100, 8 above the news line) and the news line's slot (27 tall on
    /// the bottom edge). The slots start empty; the build bar (Task 11) and the news line (Task 24)
    /// fill them. The soil strip and the news line take the pointer, so a click under the bar never
    /// reaches the tower; the build bar's slot lets it through to the strip where it draws nothing.
    /// </summary>
    public sealed class BottomChromePresenter
    {
        public const string SoilUssClassName = "tm-soil";
        public const string BuildBarUssClassName = "tm-build-bar-slot";
        public const string NewsLineUssClassName = "tm-news-line-slot";

        public BottomChromePresenter(VisualElement layer)
        {
            if (layer == null) throw new ArgumentNullException(nameof(layer));
            SoilStrip = new VisualElement { name = "tm-soil", pickingMode = PickingMode.Position };
            SoilStrip.AddToClassList(SoilUssClassName);
            BuildBarSlot = new VisualElement { name = "tm-build-bar", pickingMode = PickingMode.Ignore };
            BuildBarSlot.AddToClassList(BuildBarUssClassName);
            NewsLineSlot = new VisualElement { name = "tm-news-line", pickingMode = PickingMode.Position };
            NewsLineSlot.AddToClassList(NewsLineUssClassName);
            layer.Add(SoilStrip);
            layer.Add(BuildBarSlot);
            layer.Add(NewsLineSlot);
        }

        /// <summary>The opaque strip behind the build bar, in the tower's soil color.</summary>
        public VisualElement SoilStrip { get; }

        /// <summary>Where the build bar goes, tabs included.</summary>
        public VisualElement BuildBarSlot { get; }

        /// <summary>Where the news line goes.</summary>
        public VisualElement NewsLineSlot { get; }
    }
}
