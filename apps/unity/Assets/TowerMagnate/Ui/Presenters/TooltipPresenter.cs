using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// The kit's tooltip (Tooltip.tsx): a paper box with the window border, at most 160 wide, that
    /// shows 0.5 s after the pointer rests on an element, 4 above or below it, pushed back inside
    /// the panel. An optional last line is red (the unlock line of a locked tool). The mouse passes
    /// through it. One tooltip shows at a time; showing another replaces it. Besides an element, the
    /// anchor may be a rectangle of the panel (the Lupa's name tooltip at the pointer), and the box
    /// may show a green first line over the red one (the evaluation reasons).
    /// </summary>
    public sealed class TooltipPresenter
    {
        public const string UssClassName = "tm-tooltip";
        public const string HiddenUssClassName = "tm-tooltip--hidden";
        public const string LineUssClassName = "tm-tooltip__line";
        public const string AlertUssClassName = "tm-tooltip__line--alert";
        public const string GoodUssClassName = "tm-tooltip__line--good";

        /// <summary>Tooltip.tsx TOOLTIP_DELAY_MS.</summary>
        public const long DelayMs = 500;

        /// <summary>Tooltip.tsx GAP_UI_PIXELS.</summary>
        public const float Gap = 4f;

        readonly VisualElement layer;
        readonly Label text;
        readonly Label alert;
        IVisualElementScheduledItem? pending;
        VisualElement? anchor;
        Rect? anchorRect;
        object? owner;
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
            owner = anchor;
            Fill(text ?? "", false, alertLine);
            this.above = above;
            pending = layer.schedule.Execute(Show).StartingIn(DelayMs);
        }

        /// <summary>
        /// Shows good lines in green over bad lines in red by the anchor after the delay (the
        /// evaluation reasons); either may be null.
        /// </summary>
        public void ShowLinesAfterDelay(VisualElement anchor, string? goodLines, string? badLines, bool above)
        {
            if (anchor == null) throw new ArgumentNullException(nameof(anchor));
            Hide();
            this.anchor = anchor;
            owner = anchor;
            Fill(goodLines ?? "", true, badLines);
            text.style.display = goodLines != null ? DisplayStyle.Flex : DisplayStyle.None;
            this.above = above;
            pending = layer.schedule.Execute(Show).StartingIn(DelayMs);
        }

        /// <summary>
        /// Shows the text under a rectangle of the panel (UI pixels) after the delay, for an owner
        /// that is not an element. HideFor with the same owner takes it away.
        /// </summary>
        public void ShowAtAfterDelay(object owner, Rect panelRect, string text)
        {
            if (owner == null) throw new ArgumentNullException(nameof(owner));
            Hide();
            anchorRect = panelRect;
            this.owner = owner;
            Fill(text ?? "", false, null);
            above = false;
            pending = layer.schedule.Execute(Show).StartingIn(DelayMs);
        }

        /// <summary>
        /// Shows the <c>tooltip</c> text of the elements under root in this box, below the element
        /// after the delay, as the web shows its title attributes and the status bar's kit tooltips.
        /// A runtime panel never draws <c>VisualElement.tooltip</c> by itself. The text is read when
        /// the pointer comes over the element, so a presenter may set it just before (on its own
        /// PointerOverEvent).
        /// </summary>
        public void ShowTitlesUnder(VisualElement root)
        {
            if (root == null) throw new ArgumentNullException(nameof(root));
            root.RegisterCallback<PointerOverEvent>(OnTitleOver);
            root.RegisterCallback<PointerLeaveEvent>(_ => LeaveTitled());
        }

        /// <summary>The element whose tooltip text shows or is about to, or null.</summary>
        VisualElement? titled;

        void OnTitleOver(PointerOverEvent evt)
        {
            var found = evt.target as VisualElement;
            while (found != null && string.IsNullOrEmpty(found.tooltip)) found = found.parent;
            if (found == titled) return;
            LeaveTitled();
            if (found == null) return;
            titled = found;
            ShowAfterDelay(found, found.tooltip, false);
        }

        void LeaveTitled()
        {
            if (titled == null) return;
            HideFor(titled);
            titled = null;
        }

        /// <summary>Hides the tooltip only when this owner showed it (or is about to).</summary>
        public void HideFor(object owner)
        {
            if (owner != null && ReferenceEquals(this.owner, owner)) Hide();
        }

        /// <summary>The owner of the tooltip on show or about to show, or null.</summary>
        public object? Owner => owner;

        void Fill(string first, bool good, string? alertLine)
        {
            text.text = first;
            text.style.display = DisplayStyle.Flex;
            text.EnableInClassList(GoodUssClassName, good);
            alert.text = alertLine ?? "";
            alert.style.display = alertLine != null ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public void Hide()
        {
            pending?.Pause();
            pending = null;
            anchor = null;
            anchorRect = null;
            owner = null;
            if (!Shown) return;
            Shown = false;
            Root.AddToClassList(HiddenUssClassName);
        }

        void Show()
        {
            pending = null;
            if ((anchor == null || anchor.panel == null) && !anchorRect.HasValue) return;
            Shown = true;
            Root.RemoveFromClassList(HiddenUssClassName);
            Place();
        }

        /// <summary>Puts the box by the anchor once its size is known; GeometryChanged calls it again.</summary>
        void Place()
        {
            if (!Shown || (anchor == null && !anchorRect.HasValue)) return;
            var box = Root.layout;
            if (float.IsNaN(box.width) || float.IsNaN(box.height)) return;
            var target = anchor != null ? anchor.worldBound : anchorRect!.Value;
            var area = layer.worldBound;
            var left = Math.Max(Math.Min(target.xMin, area.xMax - box.width), area.xMin) - area.xMin;
            var top = above ? target.yMin - Gap - box.height : target.yMax + Gap;
            top = Math.Max(Math.Min(top, area.yMax - box.height), area.yMin) - area.yMin;
            Root.style.left = left;
            Root.style.top = top;
        }
    }
}
