using System;
using System.Globalization;
using TowerMagnate.Client.Core;
using TowerMagnate.Client.Core.Ui;
using UnityEngine.UIElements;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// The overlay selector on the top bar (OverlaySelector.tsx): six buttons in one block,
    /// Normal, Evaluación, Precios, Hotel, Ruido and Suciedad, divided by control borders; exactly
    /// one is on, ink with yellow text. When the bar has no room for the names the buttons show
    /// the digits 1 to 6 and the name in the tooltip (FU-3). Picking one is view state of this
    /// client: it goes to SimHost.SetOverlay, never through UiCommands, and picking the one that is
    /// on does nothing. The button that is on follows the frame's layout once the host built it,
    /// so the console's overlay shows here too. A steady frame writes nothing.
    /// </summary>
    public sealed class OverlaySelectorPresenter
    {
        public const string UssClassName = "tm-overlay-selector";
        public const string ButtonUssClassName = "tm-overlay-selector__button";
        public const string OnUssClassName = "tm-overlay-selector__button--on";
        public const string FirstButtonUssClassName = "tm-overlay-selector__button--first";

        const string ShadowToken = "--shadow-control";

        readonly StringTable strings;
        readonly Func<SimHost?> host;
        readonly Func<RenderFrame?> frame;
        readonly TooltipPresenter tooltip;
        readonly Label[] buttons = new Label[OverlayModel.Order.Length];
        readonly string[] names = new string[OverlayModel.Order.Length];
        readonly string[] upperNames = new string[OverlayModel.Order.Length];
        readonly string[] digits = new string[OverlayModel.Order.Length];

        /// <summary>The overlay asked of the host and not yet seen in a layout, or null.</summary>
        OverlayKind? pending;
        // The host asked and the tower it ran then: another host or tower will never build the request.
        SimHost? pendingHost;
        int pendingEpoch;
        bool namesShown = true;

        /// <param name="slot">The top bar's overlay slot (TopBarPresenter.OverlaySlot).</param>
        /// <param name="host">The host, or null before it exists.</param>
        /// <param name="frame">The newest frame, or null.</param>
        public OverlaySelectorPresenter(VisualElement slot, StringTable strings, Func<SimHost?> host, Func<RenderFrame?> frame, TooltipPresenter tooltip)
        {
            if (slot == null) throw new ArgumentNullException(nameof(slot));
            this.strings = strings ?? throw new ArgumentNullException(nameof(strings));
            this.host = host ?? throw new ArgumentNullException(nameof(host));
            this.frame = frame ?? throw new ArgumentNullException(nameof(frame));
            this.tooltip = tooltip ?? throw new ArgumentNullException(nameof(tooltip));

            Block = new Shadowed { ShadowToken = ShadowToken, name = "tm-overlay-selector-block" };
            Face = Block.Face;
            Face.name = "tm-overlay-selector";
            Face.AddToClassList("tm-block");
            Face.AddToClassList(UssClassName);
            for (var index = 0; index < buttons.Length; index++)
            {
                var kind = OverlayModel.Order[index];
                names[index] = strings.Get(OverlayModel.NameKey(kind));
                upperNames[index] = strings.Upper(OverlayModel.NameKey(kind));
                digits[index] = (index + 1).ToString(CultureInfo.InvariantCulture);
                var button = new Label(upperNames[index]) { name = "tm-overlay-" + UiShotSpec.Overlays[index], enableRichText = false };
                button.AddToClassList(ButtonUssClassName);
                if (index == 0) button.AddToClassList(FirstButtonUssClassName);
                button.AddManipulator(new Clickable(() => Select(kind)));
                var at = index;
                button.RegisterCallback<PointerEnterEvent>(_ =>
                {
                    if (!namesShown) this.tooltip.ShowAfterDelay(buttons[at], names[at], false);
                });
                button.RegisterCallback<PointerLeaveEvent>(_ => this.tooltip.HideFor(buttons[at]));
                buttons[index] = button;
                Face.Add(button);
            }
            slot.Add(Block);
            Show(OverlayKind.Normal);
        }

        /// <summary>The selector's block on the bar.</summary>
        public Shadowed Block { get; }

        /// <summary>The block's face, which holds the six buttons.</summary>
        public VisualElement Face { get; }

        /// <summary>The overlay whose button is on.</summary>
        public OverlayKind Current { get; private set; }

        /// <summary>True while the buttons show the names; false while they show the digits.</summary>
        public bool NamesShown => namesShown;

        /// <summary>Raised when the button that is on changes, with the new overlay (the legend follows it).</summary>
        public event Action<OverlayKind>? Changed;

        /// <summary>True when the host's layout has the overlay this selector shows (a shot waits for it).</summary>
        public bool Settled
        {
            get
            {
                if (pending == null) return true;
                var current = frame();
                return current?.Phase != HostPhase.Running || current.Layout?.Overlay == pending || Abandoned(current);
            }
        }

        /// <summary>The button of an overlay (tests).</summary>
        internal Label ButtonOf(OverlayKind kind) => buttons[(int)kind];

        /// <summary>
        /// Turns an overlay on: its button lights, the legend follows and the host builds the
        /// layout with it. The overlay already on changes nothing.
        /// </summary>
        public void Select(OverlayKind kind)
        {
            if (kind < OverlayKind.Normal || kind > OverlayKind.Stress) throw new ArgumentOutOfRangeException(nameof(kind));
            if (kind == Current) return;
            var started = host();
            if (started == null) return;
            pending = kind;
            pendingHost = started;
            pendingEpoch = frame()?.TowerEpoch ?? 0;
            started.SetOverlay(kind);
            Show(kind);
        }

        /// <summary>The shot driver's <c>ui.overlay</c>.</summary>
        public void ApplyShot(string id)
        {
            var kind = OverlayModel.Parse(id) ?? throw new ArgumentException("unknown overlay " + id, nameof(id));
            Select(kind);
        }

        /// <summary>Names or digits on the buttons; TopBarPresenter decides from the bar's width.</summary>
        public void ShowNames(bool shown)
        {
            if (shown == namesShown) return;
            namesShown = shown;
            for (var index = 0; index < buttons.Length; index++) buttons[index].text = shown ? upperNames[index] : digits[index];
            if (shown)
            {
                foreach (var button in buttons) tooltip.HideFor(button);
            }
        }

        /// <summary>Follows the layout's overlay once the host built the one asked for. UiRoot calls it once a frame.</summary>
        public void Refresh(RenderFrame current)
        {
            if (current.Phase != HostPhase.Running) return;
            var layout = current.Layout;
            if (layout == null) return;
            var built = layout.Overlay;
            if (pending != null)
            {
                if (built != pending && !Abandoned(current)) return;
                pending = null;
                pendingHost = null;
            }
            if (built != Current) Show(built);
        }

        /// <summary>The request went to a host or tower that is gone, so no layout will carry it.</summary>
        bool Abandoned(RenderFrame current) => current.TowerEpoch != pendingEpoch || !ReferenceEquals(host(), pendingHost);

        void Show(OverlayKind kind)
        {
            for (var index = 0; index < buttons.Length; index++) buttons[index].EnableInClassList(OnUssClassName, index == (int)kind);
            var changed = kind != Current;
            Current = kind;
            if (changed) Changed?.Invoke(kind);
        }
    }
}
