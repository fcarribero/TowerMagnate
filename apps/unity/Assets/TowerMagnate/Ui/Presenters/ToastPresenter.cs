using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// The toast slot (the web's ToastHost): one red box with paper text, the window border and
    /// shadow, centered 8 above the build bar, as wide as its text up to 480 and wrapping past that.
    /// It shows the reason of a refused command for 3 real seconds; a new toast replaces the one
    /// shown and starts the 3 seconds again. The mouse passes through it. A steady frame compares
    /// one number and writes nothing.
    /// </summary>
    public sealed class ToastPresenter
    {
        public const string HolderUssClassName = "tm-toast-holder";
        public const string HiddenUssClassName = "tm-toast-holder--hidden";
        public const string UssClassName = "tm-toast";
        public const string TextUssClassName = "tm-toast__text";

        /// <summary>TOAST_DURATION_MS of the web's Toast.tsx, in seconds.</summary>
        public const float DurationSeconds = 3f;

        readonly Func<float> clock;
        float shownAt = float.NegativeInfinity;
        bool visible;

        /// <param name="layer">The toasts layer.</param>
        /// <param name="clock">Real seconds; Time.realtimeSinceStartup when null.</param>
        public ToastPresenter(VisualElement layer, Func<float>? clock = null)
        {
            if (layer == null) throw new ArgumentNullException(nameof(layer));
            this.clock = clock ?? (() => Time.realtimeSinceStartup);
            Root = new VisualElement { name = "tm-toast-holder", pickingMode = PickingMode.Ignore };
            Root.AddToClassList(HolderUssClassName);
            Root.AddToClassList(HiddenUssClassName);
            Box = new Shadowed { ShadowToken = "--shadow-window", name = "tm-toast", pickingMode = PickingMode.Ignore };
            Box.AddToClassList(UssClassName);
            Box.Face.pickingMode = PickingMode.Ignore;
            // Rich text off, so a new text does not allocate in the text generation.
            Text = new Label { name = "tm-toast-text", pickingMode = PickingMode.Ignore, enableRichText = false };
            Text.AddToClassList(TextUssClassName);
            Box.Add(Text);
            Root.Add(Box);
            layer.Add(Root);
        }

        /// <summary>The full-width holder that centers the box.</summary>
        public VisualElement Root { get; }

        public Shadowed Box { get; }

        public Label Text { get; }

        /// <summary>True while a toast shows.</summary>
        public bool Visible => visible;

        /// <summary>Shows the text for 3 real seconds, in place of any toast shown.</summary>
        public void Show(string text)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            if (Text.text != text) Text.text = text;
            shownAt = clock();
            SetVisible(true);
        }

        /// <summary>Takes the toast away at once (a new tower).</summary>
        public void Clear() => SetVisible(false);

        /// <summary>Hides the toast once its 3 seconds are over. UiRoot calls it once a frame.</summary>
        public void Update()
        {
            if (visible && clock() - shownAt >= DurationSeconds) SetVisible(false);
        }

        void SetVisible(bool value)
        {
            if (value == visible) return;
            visible = value;
            Root.EnableInClassList(HiddenUssClassName, !value);
        }
    }
}
