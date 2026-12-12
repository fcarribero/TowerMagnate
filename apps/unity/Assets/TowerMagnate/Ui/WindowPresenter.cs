using System;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// One floating window: the frame of Uxml/Window (title bar, close button, scrolling body) on a
    /// Shadowed with the window shadow, and the body a subclass builds. WindowHost makes presenters
    /// through the factory registered for their kind, mounts them, refreshes them once a frame and
    /// calls Closed when the window goes. A subclass sets its title in Build and compares versions
    /// in Refresh, so a frame where nothing changed writes nothing.
    /// </summary>
    public abstract class WindowPresenter
    {
        public const string UssClassName = "tm-window";
        public const string FrameUssClassName = "tm-window__frame";
        public const string GreenUssClassName = "tm-window--green";
        public const string SubtitledUssClassName = "tm-window--subtitled";
        public const string TitleBarName = "tm-window-title";
        public const string CloseButtonName = "tm-window-close";
        public const string BodyName = "tm-window-body";
        public const string ScrollName = "tm-window-scroll";

        const string UxmlPath = "Uxml/Window";
        const string ShadowToken = "--shadow-window";

        static VisualTreeAsset? template;

        readonly Shadowed frame;
        readonly Label titleLabel;
        readonly Label subtitleLabel;
        bool greenTitle;
        bool mounted;

        protected WindowPresenter(WindowEntry entry)
        {
            Entry = entry ?? throw new ArgumentNullException(nameof(entry));
            frame = new Shadowed { ShadowToken = ShadowToken, name = "tm-window-" + entry.Kind };
            frame.AddToClassList(UssClassName);
            frame.Face.AddToClassList(FrameUssClassName);
            Template().CloneTree(frame.Face);
            TitleBar = Find<VisualElement>(TitleBarName);
            titleLabel = Find<Label>("tm-window-title-text");
            subtitleLabel = Find<Label>("tm-window-subtitle");
            CloseButton = Find<Button>(CloseButtonName);
            Scroll = Find<ScrollView>(ScrollName);
            Body = Find<VisualElement>(BodyName);
            subtitleLabel.style.display = DisplayStyle.None;
        }

        public WindowEntry Entry { get; }

        /// <summary>The whole window: the shadow and the frame. WindowHost positions it.</summary>
        public VisualElement Root => frame;

        /// <summary>The padded element inside the scrolling body that Build fills.</summary>
        public VisualElement Body { get; }

        public VisualElement TitleBar { get; }

        public Button CloseButton { get; }

        internal ScrollView Scroll { get; }

        /// <summary>The window width in UI pixels, from the spec's window table.</summary>
        public abstract float Width { get; }

        /// <summary>The title text, as last set.</summary>
        public string Title => titleLabel.text;

        /// <summary>The subtitle text, or null without one.</summary>
        public string? Subtitle => subtitleLabel.style.display == DisplayStyle.None ? null : subtitleLabel.text;

        /// <summary>Green title bar with ink text, for Finanzas; blue with paper text otherwise.</summary>
        protected bool GreenTitle
        {
            get => greenTitle;
            set
            {
                greenTitle = value;
                frame.EnableInClassList(GreenUssClassName, value);
            }
        }

        /// <summary>Set by WindowHost: closes this window through the stack.</summary>
        internal Action<WindowPresenter>? CloseRequested { get; set; }

        /// <summary>Fills the body; called once, when WindowHost mounts the window.</summary>
        protected abstract void Build(VisualElement body);

        /// <summary>Called by WindowHost once a frame while the window is open.</summary>
        public abstract void Refresh(RenderFrame frame);

        /// <summary>Called after the window left the panel.</summary>
        public virtual void Closed()
        {
        }

        /// <summary>Closes this window as its close button does.</summary>
        public void Close() => CloseRequested?.Invoke(this);

        /// <summary>Sets the title, and the small subtitle line above it (the bar grows to 28) or none.</summary>
        protected void SetTitle(string title, string? subtitle = null)
        {
            if (titleLabel.text != title) titleLabel.text = title;
            var hasSubtitle = subtitle != null;
            if (hasSubtitle && subtitleLabel.text != subtitle) subtitleLabel.text = subtitle;
            subtitleLabel.style.display = hasSubtitle ? DisplayStyle.Flex : DisplayStyle.None;
            frame.EnableInClassList(SubtitledUssClassName, hasSubtitle);
        }

        /// <summary>Sets the width and builds the body; a second call does nothing.</summary>
        internal void Mount()
        {
            if (mounted) return;
            mounted = true;
            frame.Face.style.width = Width;
            Build(Body);
        }

        /// <summary>Lets the window take its parent's width (docked in the side panel) instead of its own.</summary>
        internal void FitWidth()
        {
            frame.Face.style.width = StyleKeyword.Auto;
            frame.style.flexShrink = 1f;
        }

        T Find<T>(string name) where T : VisualElement
        {
            return frame.Q<T>(name) ?? throw new InvalidOperationException("Uxml/Window has no " + name);
        }

        static VisualTreeAsset Template()
        {
            if (template == null) template = Resources.Load<VisualTreeAsset>(UxmlPath) ?? throw new InvalidOperationException("Resources/" + UxmlPath + ".uxml is missing");
            return template;
        }
    }
}
