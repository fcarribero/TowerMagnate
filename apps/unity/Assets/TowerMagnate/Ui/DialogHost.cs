using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>What a dialog is for; it decides the scrim, the close button, the title color and what Esc does.</summary>
    public enum DialogKind
    {
        /// <summary>An event to answer (bomb, fire): no scrim, no close button, Esc does nothing, red title, the default option last.</summary>
        Decision,

        /// <summary>A message (stars, welcome): ink title, a close button, Esc picks the safe button.</summary>
        Information,

        /// <summary>A question before an action: the scrim, red title, no close button, the safe button on the right with focus.</summary>
        Confirm,
    }

    /// <summary>One button of a dialog's button row.</summary>
    public sealed class DialogButton
    {
        public DialogButton(string label, Action onClick, bool isDefault = false)
        {
            Label = label ?? throw new ArgumentNullException(nameof(label));
            OnClick = onClick ?? throw new ArgumentNullException(nameof(onClick));
            Default = isDefault;
        }

        /// <summary>The text as shown; callers pass StringTable.Upper texts, as the web's buttons are upper case.</summary>
        public string Label { get; }

        /// <summary>Drawn red with paper text, as the web's default button.</summary>
        public bool Default { get; }

        public Action OnClick { get; }
    }

    /// <summary>A dialog to show: its id (one dialog per id), kind, texts and buttons, left to right.</summary>
    public sealed class DialogSpec
    {
        public DialogSpec(string id, DialogKind kind, string title, string body, IReadOnlyList<DialogButton> buttons, int safeIndex, string? deadline = null)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Kind = kind;
            Title = title ?? throw new ArgumentNullException(nameof(title));
            Body = body ?? throw new ArgumentNullException(nameof(body));
            Buttons = buttons ?? throw new ArgumentNullException(nameof(buttons));
            if (buttons.Count == 0) throw new ArgumentException("a dialog needs at least one button", nameof(buttons));
            if (safeIndex < 0 || safeIndex >= buttons.Count) throw new ArgumentOutOfRangeException(nameof(safeIndex));
            if (kind == DialogKind.Confirm && safeIndex != buttons.Count - 1) throw new ArgumentException("a confirm dialog's safe button is the last one, on the right", nameof(safeIndex));
            if (kind == DialogKind.Decision)
            {
                for (var index = 0; index < buttons.Count - 1; index++)
                {
                    if (buttons[index].Default) throw new ArgumentException("a decision's default option is the last one, on the right", nameof(buttons));
                }
            }
            SafeIndex = safeIndex;
            Deadline = deadline;
            Scrim = kind == DialogKind.Confirm;
        }

        public string Id { get; }

        public DialogKind Kind { get; }

        /// <summary>The title as shown; callers pass upper case texts, as the web's dialog titles are.</summary>
        public string Title { get; }

        public string Body { get; }

        /// <summary>The worded deadline line of a decision ("Respondé antes de las 13:00"), or null.</summary>
        public string? Deadline { get; }

        public IReadOnlyList<DialogButton> Buttons { get; }

        /// <summary>Dims the tower view behind the dialog and catches clicks. On for confirm dialogs; never for decisions.</summary>
        public bool Scrim { get; set; }

        /// <summary>The button Esc and the close button choose.</summary>
        public int SafeIndex { get; }

        /// <summary>
        /// False for an information message that must be acted on (the web's closable=false, the new
        /// stars): no close button, and Esc leaves it open as it does a decision.
        /// </summary>
        public bool Closable { get; set; } = true;
    }

    /// <summary>
    /// The dialogs on the dialogs layer, centered in the tower view, the newest in front. Each is
    /// the frame of Uxml/Dialog on a Shadowed with the dialog shadow: the hazard stripe, the title
    /// (red, or ink for information), the body, the deadline line of a decision, and the button
    /// row sharing the width. A button runs its action and closes the dialog.
    /// </summary>
    public sealed class DialogHost
    {
        public const string HolderUssClassName = "tm-dialog-holder";
        public const string ScrimUssClassName = "tm-dialog-holder--scrim";
        public const string UssClassName = "tm-dialog";
        public const string FrameUssClassName = "tm-dialog__frame";
        public const string InformationUssClassName = "tm-dialog--information";
        public const string ButtonUssClassName = "tm-dialog__button";
        public const string DefaultButtonUssClassName = "tm-dialog__button--default";
        public const string FirstButtonUssClassName = "tm-dialog__button--first";
        public const string CloseButtonName = "tm-dialog-close";

        const string UxmlPath = "Uxml/Dialog";
        const string ShadowToken = "--shadow-dialog";

        static VisualTreeAsset? template;

        readonly VisualElement layer;
        readonly List<Open> open = new List<Open>();

        sealed class Open
        {
            public DialogSpec Spec = null!;
            public VisualElement Holder = null!;
        }

        public DialogHost(VisualElement layer)
        {
            this.layer = layer ?? throw new ArgumentNullException(nameof(layer));
        }

        /// <summary>The number of open dialogs.</summary>
        public int Count => open.Count;

        /// <summary>
        /// Shows a dialog in front of the others; one with the same id is replaced. The default
        /// button (the safe one for confirm dialogs) takes the focus.
        /// </summary>
        public void Show(DialogSpec spec)
        {
            if (spec == null) throw new ArgumentNullException(nameof(spec));
            Remove(spec.Id);
            var holder = new VisualElement { name = "tm-dialog-holder-" + spec.Id };
            holder.AddToClassList(HolderUssClassName);
            var scrim = spec.Scrim && spec.Kind != DialogKind.Decision;
            holder.EnableInClassList(ScrimUssClassName, scrim);
            holder.pickingMode = scrim ? PickingMode.Position : PickingMode.Ignore;
            var frame = CreateFrame(spec, index => Choose(spec, index), () => Choose(spec, spec.SafeIndex));
            frame.RegisterCallback<PointerDownEvent>(_ => BringToFront(spec.Id), TrickleDown.TrickleDown);
            holder.Add(frame);
            layer.Add(holder);
            open.Add(new Open { Spec = spec, Holder = holder });
            var focused = frame.Q<Button>(FocusName);
            focused?.schedule.Execute(() => { if (focused.panel != null) focused.Focus(); });
        }

        /// <summary>Closes the dialog with the spec's id without running any button.</summary>
        public void Close(DialogSpec spec)
        {
            if (spec == null) throw new ArgumentNullException(nameof(spec));
            Remove(spec.Id);
        }

        /// <summary>Closes the dialog with this id, if one is open, without running any button.</summary>
        public void Close(string id)
        {
            if (id == null) throw new ArgumentNullException(nameof(id));
            Remove(id);
        }

        /// <summary>
        /// Esc: picks the safe button of the front dialog and returns true. With a decision (or a
        /// message that is not Closable) in front Esc does nothing more, as on the web: it stays
        /// open, nothing behind it is answered or closed, and the result is still true so the
        /// caller stops there. False when no dialog is open.
        /// </summary>
        public bool CloseFrontWithSafeChoice()
        {
            if (open.Count == 0) return false;
            var spec = open[open.Count - 1].Spec;
            if (spec.Kind != DialogKind.Decision && spec.Closable) Choose(spec, spec.SafeIndex);
            return true;
        }

        public bool IsOpen(string id) => IndexOf(id) >= 0;

        /// <summary>The spec of the front dialog, or null.</summary>
        public DialogSpec? Front => open.Count == 0 ? null : open[open.Count - 1].Spec;

        /// <summary>Closes every dialog without running any button (a new tower).</summary>
        public void CloseAll()
        {
            for (var index = open.Count - 1; index >= 0; index--) open[index].Holder.RemoveFromHierarchy();
            open.Clear();
        }

        const string FocusName = "tm-dialog-focus";

        /// <summary>
        /// The dialog frame alone, for the gallery or a host: choose gets the index of a clicked
        /// button, close is the close button's action (information dialogs only).
        /// </summary>
        public static Shadowed CreateFrame(DialogSpec spec, Action<int>? choose = null, Action? close = null)
        {
            if (spec == null) throw new ArgumentNullException(nameof(spec));
            var frame = new Shadowed { ShadowToken = ShadowToken, name = "tm-dialog-" + spec.Id };
            frame.AddToClassList(UssClassName);
            frame.EnableInClassList(InformationUssClassName, spec.Kind == DialogKind.Information);
            frame.Face.AddToClassList(FrameUssClassName);
            var stripe = new StripeFill { StripeWidth = StripeFill.HazardWidth, name = "tm-dialog-stripe" };
            stripe.AddToClassList("tm-stripe--hazard");
            stripe.AddToClassList("tm-dialog__stripe");
            frame.Add(stripe);
            Template().CloneTree(frame.Face);

            Find<Label>(frame, "tm-dialog-title").text = spec.Title;
            Find<Label>(frame, "tm-dialog-body").text = spec.Body;
            var deadline = Find<Label>(frame, "tm-dialog-deadline");
            deadline.text = spec.Deadline ?? "";
            deadline.style.display = spec.Deadline == null ? DisplayStyle.None : DisplayStyle.Flex;
            var closeButton = Find<Button>(frame, CloseButtonName);
            if (spec.Kind == DialogKind.Information && spec.Closable) closeButton.clicked += () => (close ?? (() => choose?.Invoke(spec.SafeIndex)))();
            else closeButton.RemoveFromHierarchy();

            var row = Find<VisualElement>(frame, "tm-dialog-buttons");
            var focusIndex = FocusIndex(spec);
            for (var index = 0; index < spec.Buttons.Count; index++)
            {
                var data = spec.Buttons[index];
                var chosen = index;
                var button = new Button(() => choose?.Invoke(chosen)) { text = data.Label };
                button.AddToClassList(ButtonUssClassName);
                button.EnableInClassList(DefaultButtonUssClassName, data.Default);
                button.EnableInClassList(FirstButtonUssClassName, index == 0);
                if (index == focusIndex) button.name = FocusName;
                row.Add(button);
            }
            return frame;
        }

        /// <summary>Confirm dialogs focus the safe button; the others their default button, else the safe one.</summary>
        static int FocusIndex(DialogSpec spec)
        {
            if (spec.Kind == DialogKind.Confirm) return spec.SafeIndex;
            for (var index = 0; index < spec.Buttons.Count; index++)
            {
                if (spec.Buttons[index].Default) return index;
            }
            return spec.SafeIndex;
        }

        void Choose(DialogSpec spec, int index)
        {
            if (!IsOpen(spec.Id) || Front == null) return;
            var current = open[IndexOf(spec.Id)].Spec;
            if (current != spec) return;
            Remove(spec.Id);
            spec.Buttons[index].OnClick();
        }

        /// <summary>
        /// Rewords the deadline line of an open dialog in place: its place in the stack and the focus
        /// stay as they are. Does nothing when no dialog with this id is open.
        /// </summary>
        public void SetDeadline(string id, string deadline)
        {
            if (id == null) throw new ArgumentNullException(nameof(id));
            var index = IndexOf(id);
            if (index < 0) return;
            var label = open[index].Holder.Q<Label>("tm-dialog-deadline");
            if (label != null && label.text != deadline) label.text = deadline;
        }

        /// <summary>Puts an open dialog in front of the others. Does nothing when it is not open or already in front.</summary>
        public void BringToFront(string id)
        {
            var index = IndexOf(id);
            if (index < 0 || index == open.Count - 1) return;
            var item = open[index];
            open.RemoveAt(index);
            open.Add(item);
            item.Holder.BringToFront();
        }

        void Remove(string id)
        {
            var index = IndexOf(id);
            if (index < 0) return;
            open[index].Holder.RemoveFromHierarchy();
            open.RemoveAt(index);
        }

        int IndexOf(string id)
        {
            for (var index = 0; index < open.Count; index++)
            {
                if (open[index].Spec.Id == id) return index;
            }
            return -1;
        }

        static T Find<T>(VisualElement root, string name) where T : VisualElement
        {
            return root.Q<T>(name) ?? throw new InvalidOperationException("Uxml/Dialog has no " + name);
        }

        static VisualTreeAsset Template()
        {
            if (template == null) template = Resources.Load<VisualTreeAsset>(UxmlPath) ?? throw new InvalidOperationException("Resources/" + UxmlPath + ".uxml is missing");
            return template;
        }
    }
}
