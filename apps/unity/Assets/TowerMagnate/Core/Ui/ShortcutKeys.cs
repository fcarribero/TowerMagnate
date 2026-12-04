namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>The keys the UI reads, by key code, so any keyboard layout works.</summary>
    public enum UiKey
    {
        Digit1,
        Digit2,
        Digit3,
        Digit4,
        Digit5,
        Digit6,
        Numpad1,
        Numpad2,
        Numpad3,
        Numpad4,
        Numpad5,
        Numpad6,
        Space,
        Escape,
        L,
        T,
        H,
        M,
        F,
    }

    /// <summary>What a shortcut asks for. Speed1 to Speed5 are x1 to x20; Overlay1 to Overlay6 follow the overlay selector's order.</summary>
    public enum UiAction
    {
        None,
        Pause,
        Speed1,
        Speed2,
        Speed3,
        Speed4,
        Speed5,
        ToolInspect,
        ToolBulldozer,
        ToolHand,
        Overlay1,
        Overlay2,
        Overlay3,
        Overlay4,
        Overlay5,
        Overlay6,
        Map,
        Finance,
        Escape,
    }

    /// <summary>
    /// The game's key shortcuts, after the web's keys.ts (isPlainShortcut), gameSpeed.ts,
    /// overlayModel.ts and toolbarModel.ts: 1 to 5 pick the speed and Space pauses; Shift with 1
    /// to 6 picks the overlay; L, T and H pick the Lupa, the Topadora and the Manito; M and F
    /// open the map and the finances; Esc runs the Esc chain. Nothing fires with Ctrl, Alt or Win
    /// held, while the dev console has focus, or while a text field has focus (Esc then belongs to
    /// the field).
    /// </summary>
    public static class ShortcutKeys
    {
        public static UiAction Map(UiKey key, bool shift, bool ctrl, bool alt, bool win, bool textFocused, bool consoleFocused)
        {
            if (ctrl || alt || win || textFocused || consoleFocused) return UiAction.None;
            switch (key)
            {
                case UiKey.Escape:
                    return UiAction.Escape;
                case UiKey.Space:
                    return shift ? UiAction.None : UiAction.Pause;
                case UiKey.L:
                    return UiAction.ToolInspect;
                case UiKey.T:
                    return UiAction.ToolBulldozer;
                case UiKey.H:
                    return UiAction.ToolHand;
                case UiKey.M:
                    return UiAction.Map;
                case UiKey.F:
                    return UiAction.Finance;
            }
            var digit = Digit(key);
            if (digit == 0) return UiAction.None;
            if (shift) return UiAction.Overlay1 + (digit - 1);
            var speed = GameSpeeds.ForKey(key);
            return speed.HasValue ? UiAction.Speed1 + (speed.Value - 1) : UiAction.None;
        }

        /// <summary>The speed index (1 to 5) a speed action picks, else 0.</summary>
        public static int SpeedOf(UiAction action) =>
            action >= UiAction.Speed1 && action <= UiAction.Speed5 ? action - UiAction.Speed1 + 1 : 0;

        /// <summary>1 to 6 for the digit keys of the row and the keypad, else 0.</summary>
        internal static int Digit(UiKey key)
        {
            if (key >= UiKey.Digit1 && key <= UiKey.Digit6) return key - UiKey.Digit1 + 1;
            if (key >= UiKey.Numpad1 && key <= UiKey.Numpad6) return key - UiKey.Numpad1 + 1;
            return 0;
        }
    }
}
