using System;
using System.Collections.Generic;
using TowerMagnate.Client.Core.Ui;
using UnityEngine.InputSystem;

namespace TowerMagnate.Client.Ui
{
    /// <summary>
    /// The game's key shortcuts: reads the Input System keyboard by key code once a frame, maps
    /// each key pressed through ShortcutKeys and handles the speed keys on the speed row and L, T
    /// and H on the build bar (through PickTool). Every other action but Esc goes to the Action
    /// event, for the task that owns it. Esc runs the Esc chain instead: its steps run in order
    /// until one returns true, so one press closes one thing.
    /// </summary>
    public sealed class ShortcutMap
    {
        /// <summary>The Input System key of each UiKey, in UiKey order.</summary>
        static readonly Key[] Keys =
        {
            Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6,
            Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4, Key.Numpad5, Key.Numpad6,
            Key.Space, Key.Escape, Key.L, Key.T, Key.H, Key.M, Key.F,
        };

        /// <summary>The order of the Esc steps; steps of later tasks go between these.</summary>
        public const int EscapeToolDrag = 0;
        public const int EscapeDialog = 100;
        public const int EscapeMenu = 200;
        public const int EscapeWindowDrag = 300;
        public const int EscapeWindow = 400;
        public const int EscapeUnitPanel = 500;
        public const int EscapeTool = 600;

        readonly SpeedRowPresenter speed;
        readonly Func<bool> textFocused;
        readonly Func<bool> consoleFocused;
        readonly List<(int Order, Func<bool> Step)> escapeSteps = new List<(int, Func<bool>)>();

        public ShortcutMap(SpeedRowPresenter speed, Func<bool> textFocused, Func<bool> consoleFocused)
        {
            this.speed = speed ?? throw new ArgumentNullException(nameof(speed));
            this.textFocused = textFocused ?? throw new ArgumentNullException(nameof(textFocused));
            this.consoleFocused = consoleFocused ?? throw new ArgumentNullException(nameof(consoleFocused));
        }

        /// <summary>Picks a tool by id; L, T and H call it with the Lupa, the Topadora and the Manito.</summary>
        public Action<string>? PickTool { get; set; }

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
        /// Adds a step of the Esc chain at an order (the Escape* constants). A step returns true
        /// when it handled the press, which ends the chain; steps of the same order run in the
        /// order they were added.
        /// </summary>
        public void AddEscapeStep(int order, Func<bool> step)
        {
            if (step == null) throw new ArgumentNullException(nameof(step));
            var index = escapeSteps.Count;
            while (index > 0 && escapeSteps[index - 1].Order > order) index--;
            escapeSteps.Insert(index, (order, step));
        }

        /// <summary>Reads the keys pressed this frame. UiRoot calls it once a frame.</summary>
        public void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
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
                default:
                    var picked = ShortcutKeys.SpeedOf(action);
                    if (picked > 0) speed.Pick(picked);
                    break;
            }
            Action?.Invoke(action);
        }

        /// <summary>Runs the Esc steps in order until one handles the press; false when none did.</summary>
        public bool RunEscape()
        {
            for (var index = 0; index < escapeSteps.Count; index++)
            {
                if (escapeSteps[index].Step()) return true;
            }
            return false;
        }
    }
}
