namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>
    /// The game speeds of the speed row, after the web's gameSpeed.ts. A speed is an index into
    /// Multipliers: 0 is the pause, 1 to 5 are x1, x2, x5, x10 and x20.
    /// </summary>
    public static class GameSpeeds
    {
        /// <summary>The clock's multipliers by speed index, { 0, 1, 2, 5, 10, 20 } (GameClock.Multipliers).</summary>
        public static readonly int[] Multipliers = GameClock.Multipliers;

        public const int Paused = 0;
        public const int Slowest = 1;
        public const int Fastest = 5;

        /// <summary>The speed the keys 1 to 5 pick, on the row or the keypad (speedForKeyCode), or null.</summary>
        public static int? ForKey(UiKey key)
        {
            var digit = ShortcutKeys.Digit(key);
            return digit >= Slowest && digit <= Fastest ? digit : (int?)null;
        }
    }
}
