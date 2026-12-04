namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>
    /// What the top bar has room for (statusLayout.ts statusFits). The blocks left of the spacer
    /// (logo, date, money, population, stars, weather and the save-failing and offline tags) change
    /// width with their values, so the top bar measures them once they are laid out and passes the
    /// width to the *Blocks overloads; until then each block counts at a set width. The overlay
    /// selector and the window buttons have fixed texts, so they count at their measured widths.
    /// When the bar is too narrow the window buttons move into the Menú first, then the overlay
    /// selector shows the digits 1 to 6 in place of its names (the web's FU-3 answer).
    /// </summary>
    public static class StatusLayout
    {
        /// <summary>The bar's distance from each side of the panel.</summary>
        public const float Inset = 8f;

        /// <summary>The space between two blocks.</summary>
        public const float Gap = 6f;

        /// <summary>Logo, date, money, population, stars and weather; the save-failing and offline blocks add one each.</summary>
        public const int BaseBlockCount = 6;

        /// <summary>
        /// What one block counts for before the bar is laid out. The six base blocks of every-unit
        /// measure 573.3 UI pixels together (Task 22); 94 each gives 594, a little room for larger
        /// amounts, and keeps the window buttons on the bar at 1600 x 900.
        /// </summary>
        public const float BlockWidth = 94f;

        /// <summary>
        /// The overlay selector with the six names and with the six digits: measured at 259.3 and
        /// 112.7 UI pixels (Task 22), rounded up.
        /// </summary>
        public const float OverlayNamesWidth = 260f;
        public const float OverlayDigitsWidth = 113f;

        public const float WindowButtonWidth = 32f;
        public const int WindowButtonCount = 5;

        /// <summary>The window buttons and the gap before them (measured 184 plus the gap).</summary>
        public const float WindowsWidth = WindowButtonCount * WindowButtonWidth + WindowButtonCount * Gap;

        /// <summary>statusFits: the window buttons stay on the bar when everything fits.</summary>
        public static bool Fits(float available, float fixedWidth, float windowsWidth) => fixedWidth + windowsWidth <= available;

        /// <summary>True when the window buttons fit on the bar with the overlay names; false moves them into the Menú.</summary>
        public static bool WindowButtonsFit(float widthUi, int blockCount) => WindowButtonsFitBlocks(widthUi, NominalBlocks(blockCount));

        /// <summary>WindowButtonsFit with the measured width of the blocks left of the spacer.</summary>
        public static bool WindowButtonsFitBlocks(float widthUi, float blocksWidth) =>
            Fits(Available(widthUi), blocksWidth + Gap + OverlayNamesWidth, WindowsWidth);

        /// <summary>True when the overlay selector can show its names once the window buttons left the bar.</summary>
        public static bool OverlayNamesFit(float widthUi, int blockCount = BaseBlockCount) => OverlayNamesFitBlocks(widthUi, NominalBlocks(blockCount));

        /// <summary>OverlayNamesFit with the measured width of the blocks left of the spacer.</summary>
        public static bool OverlayNamesFitBlocks(float widthUi, float blocksWidth) =>
            Fits(Available(widthUi), blocksWidth, Gap + OverlayNamesWidth);

        /// <summary>The width the blocks count for before the bar is laid out, gaps between them included.</summary>
        public static float NominalBlocks(int count) => count <= 0 ? 0f : count * BlockWidth + (count - 1) * Gap;

        static float Available(float widthUi) => widthUi - 2f * Inset;
    }
}
