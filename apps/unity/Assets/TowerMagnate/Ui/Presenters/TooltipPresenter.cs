using System;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// The kit's tooltip (Tooltip.tsx): a paper box with the window border, at most 160 wide, that
    /// shows 0.5 s after the pointer rests on an element, 4 above or below it, pushed back inside
    /// the panel. An optional last line is red (the unlock line of a locked tool). The mouse passes
    /// through it. One tooltip shows at a time; showing another replaces it.
    /// </summary>
    public sealed class TooltipPresenter
    {
        public const string UssClassName = "tm-tooltip";
        public const string HiddenUssClassName = "tm-tooltip--hidden";
        public const string LineUssClassName = "tm-tooltip__line";
        public const string AlertUssClassName = "tm-tooltip__line--alert";

        /// <summary>Tooltip.tsx TOOLTIP_DELAY_MS.</summary>
        public const long DelayMs = 500;

        /// <summary>Tooltip.tsx GAP_UI_PIXELS.</summary>
        public const float Gap = 4f;

        readonly VisualElement layer;
        readonly Label text;
        readonly Label alert;
        IVisualElementScheduledItem? pending;
        VisualElement? anchor;
        bool above;

        public TooltipPresenter(VisualElement layer)
        {
            this.layer = layer ?? throw new ArgumentNullException(nameof(layer));
            Root = new VisualElement { name = "tm-tooltip", pickingMode = PickingMode.Ignore };
            Root.AddToClassList(UssClassName);
            Root.AddToClassList(HiddenUssClassName);
            text = new Label { name = "tm-tooltip-text", pickingMode = PickingMode.Ignore, enableRichText = false };
            text.AddToClassList(LineUssClassName);
            alert = new Label { name = "tm-tooltip-alert", pickingMode = PickingMode.Ignore, enableRichText = false };
            alert.AddToClassList(LineUssClassName);
            alert.AddToClassList(AlertUssClassName);
            Root.Add(text);
            Root.Add(alert);
            layer.Add(Root);
            Root.RegisterCallback<GeometryChangedEvent>(_ => Place());
        }

        public VisualElement Root { get; }

        /// <summary>True while the box shows.</summary>
        public bool Shown { get; private set; }

        /// <summary>The text on show (tests).</summary>
        internal string Text => text.text;

        /// <summary>Shows the text by the anchor after the delay, unless Hide or another show comes first.</summary>
        /// <param name="above">Above the anchor (the build bar has no room below), else below it.</param>
        /// <param name="alertLine">A last line in red, or null.</param>
        public void ShowAfterDelay(VisualElement anchor, string text, bool above, string? alertLine = null)
        {
            if (anchor == null) throw new ArgumentNullException(nameof(anchor));
            Hide();
            this.anchor = anchor;
            this.above = above;
            this.text.text = text ?? "";
            alert.text = alertLine ?? "";
            alert.style.display = alertLine != null ? DisplayStyle.Flex : DisplayStyle.None;
            pending = layer.schedule.Execute(Show).StartingIn(DelayMs);
        }

        public void Hide()
        {
            pending?.Pause();
            pending = null;
            anchor = null;
            if (!Shown) return;
            Shown = false;
            Root.AddToClassList(HiddenUssClassName);
        }

        void Show()
        {
            pending = null;
            if (anchor == null || anchor.panel == null) return;
            Shown = true;
            Root.RemoveFromClassList(HiddenUssClassName);
            Place();
        }

        /// <summary>Puts the box by the anchor once its size is known; GeometryChanged calls it again.</summary>
        void Place()
        {
            if (!Shown || anchor == null) return;
            var box = Root.layout;
            if (float.IsNaN(box.width) || float.IsNaN(box.height)) return;
            var target = anchor.worldBound;
            var area = layer.worldBound;
            var left = Math.Max(Math.Min(target.xMin, area.xMax - box.width), area.xMin) - area.xMin;
            var top = above ? target.yMin - Gap - box.height : target.yMax + Gap;
            top = Math.Max(Math.Min(top, area.yMax - box.height), area.yMin) - area.yMin;
            Root.style.left = left;
            Root.style.top = top;
        }
    }
}
