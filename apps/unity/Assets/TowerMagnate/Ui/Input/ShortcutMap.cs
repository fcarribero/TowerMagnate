using System;
using System.Collections.Generic;
using TowerMagnate.Client.Core.Ui;
using UnityEngine.InputSystem;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// The game's key shortcuts: reads the Input System keyboard by key code once a frame, maps
    /// each key pressed through ShortcutKeys and handles the speed keys on the speed row and L, T
    /// and H on the build bar (through PickTool), M and F on the Mapa and Finanzas windows (through
    /// ToggleWindow), Shift with 1 to 6 on the overlay selector (through PickOverlay). Every other
    /// action but Esc goes to the Action
    /// event, for the task that owns it. Esc first closes an open Menú, which is drawn over
    /// everything; otherwise it runs the Esc chain: EscChain.Next picks the
    /// one step whose state holds (each part of the UI registers a step with SetEscapeStep), and
    /// only that step runs, so one press does one thing. No key does anything while a start screen
    /// covers the game (Enabled), while a UI text field has focus (the key, the backquote too, goes
    /// to the field) or while the dev console has focus.
    /// </summary>
    public sealed class ShortcutMap
    {
        /// <summary>The Input System key of each UiKey, in UiKey order.</summary>
        static readonly Key[] Keys =
        {
            Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6,
            Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4, Key.Numpad5, Key.Numpad6,
            Key.Space, Key.Escape, Key.L, Key.T, Key.H, Key.M, Key.F, Key.Digit7, Key.Numpad7,
        };

        sealed class EscapeStep
        {
            public Func<bool> Applies = null!;
            public Action Run = null!;
        }

        readonly SpeedRowPresenter speed;
        readonly Func<bool> textFocused;
        readonly Func<bool> consoleFocused;
        readonly Dictionary<EscStep, EscapeStep> escapeSteps = new Dictionary<EscStep, EscapeStep>();

        public ShortcutMap(SpeedRowPresenter speed, Func<bool> textFocused, Func<bool> consoleFocused)
        {
            this.speed = speed ?? throw new ArgumentNullException(nameof(speed));
            this.textFocused = textFocused ?? throw new ArgumentNullException(nameof(textFocused));
            this.consoleFocused = consoleFocused ?? throw new ArgumentNullException(nameof(consoleFocused));
        }

        /// <summary>False while a start screen covers the game: no key does anything.</summary>
        public bool Enabled { get; set; } = true;

        /// <summary>Picks a tool by id; L, T and H call it with the Lupa, the Topadora and the Manito.</summary>
        public Action<string>? PickTool { get; set; }

        /// <summary>Opens or closes a window without target; M calls it with Mapa de la torre and F with Finanzas.</summary>
        public Action<WindowKind>? ToggleWindow { get; set; }

        /// <summary>Turns an overlay on; Shift with 1 to 6 calls it with the overlays in the selector's order.</summary>
        public Action<OverlayKind>? PickOverlay { get; set; }

        /// <summary>
        /// The key that picks a fixed tool, as the letter drawn on its button (<c>L</c>), from the
        /// same table the shortcuts use; empty for a tool with no key.
        /// </summary>
        public static string KeyLabel(string toolId)
        {
            var action = ToolAction(toolId);
            if (action == UiAction.None) return "";
            for (var index = 0; index < Keys.Length; index++)
            {
                if (ShortcutKeys.Map((UiKey)index, false, false, false, false, false, false) == action) return Keys[index].ToString();
            }
            return "";
        }

        static UiAction ToolAction(string toolId)
        {
            switch (toolId)
            {
                case ToolIds.Inspect:
                    return UiAction.ToolInspect;
                case ToolIds.Bulldozer:
                    return UiAction.ToolBulldozer;
                case ToolIds.Hand:
                    return UiAction.ToolHand;
                default:
                    return UiAction.None;
            }
        }

        /// <summary>Raised for each action a key asks for, except Esc (see AddEscapeStep). Speed and tool actions are already handled.</summary>
        public event Action<UiAction>? Action;

        /// <summary>
        /// Sets the Esc chain's step: applies says whether its state holds now (a drag in progress, a
        /// dialog open, ...), run does it. For SelectLupa, applies is "a tool other than the Lupa is
        /// in use". A step that nothing set never applies. Setting a step again replaces it.
        /// </summary>
        public void SetEscapeStep(EscStep step, Func<bool> applies, Action run)
        {
            if (step == EscStep.None) throw new ArgumentException("None is not a step", nameof(step));
            escapeSteps[step] = new EscapeStep
            {
                Applies = applies ?? throw new ArgumentNullException(nameof(applies)),
                Run = run ?? throw new ArgumentNullException(nameof(run)),
            };
        }

        /// <summary>The step one Esc press would run now.</summary>
        public EscStep NextEscape() => EscChain.Next(
            Applies(EscStep.CancelDrag),
            Applies(EscStep.CloseDialog),
            Applies(EscStep.CloseMenu),
            Applies(EscStep.CancelWindowDrag),
            Applies(EscStep.CloseWindow),
            Applies(EscStep.CloseFixedPanel),
            !Applies(EscStep.SelectLupa));

        bool Applies(EscStep step) => escapeSteps.TryGetValue(step, out var found) && found.Applies();

        /// <summary>Reads the keys pressed this frame. UiRoot calls it once a frame.</summary>
        public void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || !Enabled) return;
            var shift = keyboard.shiftKey.isPressed;
            var ctrl = keyboard.ctrlKey.isPressed;
            var alt = keyboard.altKey.isPressed;
            var win = keyboard.leftMetaKey.isPressed || keyboard.rightMetaKey.isPressed;
            bool? text = null;
            bool? console = null;
            for (var index = 0; index < Keys.Length; index++)
            {
                if (!keyboard[Keys[index]].wasPressedThisFrame) continue;
                // The focus checks run only on a frame with a key down.
                text ??= textFocused();
                console ??= consoleFocused();
                Dispatch(ShortcutKeys.Map((UiKey)index, shift, ctrl, alt, win, text.Value, console.Value));
            }
        }

        /// <summary>Runs an action as if its key was pressed (tests and Update).</summary>
        public void Dispatch(UiAction action)
        {
            switch (action)
            {
                case UiAction.None:
                    return;
                case UiAction.Escape:
                    RunEscape();
                    return;
                case UiAction.Pause:
                    speed.TogglePause();
                    break;
                case UiAction.ToolInspect:
                    PickTool?.Invoke(ToolIds.Inspect);
                    break;
                case UiAction.ToolBulldozer:
                    PickTool?.Invoke(ToolIds.Bulldozer);
                    break;
                case UiAction.ToolHand:
                    PickTool?.Invoke(ToolIds.Hand);
                    break;
                case UiAction.Map:
                    ToggleWindow?.Invoke(WindowKind.Map);
                    break;
                case UiAction.Finance:
                    ToggleWindow?.Invoke(WindowKind.Finance);
                    break;
                case UiAction.Overlay1:
                case UiAction.Overlay2:
                case UiAction.Overlay3:
                case UiAction.Overlay4:
                case UiAction.Overlay5:
                case UiAction.Overlay6:
                case UiAction.Overlay7:
                    PickOverlay?.Invoke(OverlayModel.ForAction(action)!.Value);
                    break;
                default:
                    var picked = ShortcutKeys.SpeedOf(action);
                    if (picked > 0) speed.Pick(picked);
                    break;
            }
            Action?.Invoke(action);
        }

        /// <summary>The Menú, which Esc closes before anything else, being drawn over the windows and the dialogs.</summary>
        public MenuPresenter? Menu { get; set; }

        /// <summary>
        /// Closes an open Menú (MenuPresenter.CloseIfOpen); else runs the step EscChain.Next picks
        /// from every step's state now. False when there is nothing to do.
        /// </summary>
        public bool RunEscape()
        {
            if (Menu != null && Menu.CloseIfOpen()) return true;
            var step = NextEscape();
            if (step == EscStep.None) return false;
            escapeSteps[step].Run();
            return true;
        }
    }
}
