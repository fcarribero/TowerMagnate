using System.Collections.Generic;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>
    /// The string keys that code names directly, and the placeholders code passes for each key it
    /// formats. Keys built from data (<c>unit.&lt;id&gt;</c>, <c>error.&lt;CODE&gt;</c>, news ids,
    /// <c>calendar.*</c>) are not listed here; StringTableTests checks them against the engine.
    /// Every task that names a key in code or adds a Format call adds its entries here.
    /// </summary>
    public static class StringKeys
    {
        public const string ErrorUnknown = "error.unknown";
        public const string Date = "ui.date";
        public const string LevelBasement = "ui.levelBasement";
        public const string LevelCathedral = "ui.levelCathedral";
        public const string StressScore = "window.stressScore";
        public const string WindowTooSmall = "ui.windowTooSmall";

        /// <summary>For each key code formats, the placeholder names it passes (or reads, for <see cref="Date"/>).</summary>
        public static readonly IReadOnlyDictionary<string, string[]> Params = new Dictionary<string, string[]>
        {
            [Date] = new[] { "weekday", "day", "month", "year" },
            [LevelBasement] = new[] { "n" },
            [StressScore] = new[] { "n" },
        };
    }
}
