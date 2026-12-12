namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>
    /// The game speeds of the speed row, after the web's gameSpeed.ts. A speed is an index into
    /// Multipliers: 0 is the pause, 1 to 4 are x1, x5, x20 and x50.
    /// </summary>
    public static class GameSpeeds
    {
        /// <summary>The clock's multipliers by speed index, { 0, 1, 5, 20, 50 } (GameClock.Multipliers).</summary>
        public static readonly int[] Multipliers = GameClock.Multipliers;

        public const int Paused = 0;
        public const int Slowest = 1;
        /// <summary>The x20 speed: skips run at it, and the perf budgets are measured at it.</summary>
        public const int X20 = 3;
        public const int Fastest = 4;

        /// <summary>The speed the keys 1 to 4 pick, on the row or the keypad (speedForKeyCode), or null.</summary>
        public static int? ForKey(UiKey key)
        {
            var digit = ShortcutKeys.Digit(key);
            return digit >= Slowest && digit <= Fastest ? digit : (int?)null;
        }
    }
}
