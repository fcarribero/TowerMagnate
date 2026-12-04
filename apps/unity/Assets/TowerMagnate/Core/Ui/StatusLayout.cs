namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>
    /// What the top bar has room for. The web measures its blocks (statusLayout.ts statusFits);
    /// here each block counts at a set width, so the answer depends only on the panel width and the
    /// number of blocks, and no layout pass has to run before it. When the bar is too narrow the
    /// window buttons move into the Menú first, then the overlay selector shows the digits 1 to 6
    /// in place of its names (the web's FU-3 answer). At 853 UI pixels (1280 x 720) the buttons
    /// move; at 1067 (1600 wide at scale 1.5) they fit.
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
        /// What one block counts for. The six base blocks measure about 590 UI pixels together at
        /// 1080 with a seven-digit amount; this leaves a little room for larger amounts.
        /// </summary>
        public const float BlockWidth = 96f;

        /// <summary>The overlay selector with the six names, and with the six digits.</summary>
        public const float OverlayNamesWidth = 240f;
        public const float OverlayDigitsWidth = 90f;

        public const float WindowButtonWidth = 32f;
        public const int WindowButtonCount = 5;

        /// <summary>The window buttons and the gap before them.</summary>
        public const float WindowsWidth = WindowButtonCount * WindowButtonWidth + WindowButtonCount * Gap;

        /// <summary>statusFits: the window buttons stay on the bar when everything fits.</summary>
        public static bool Fits(float available, float fixedWidth, float windowsWidth) => fixedWidth + windowsWidth <= available;

        /// <summary>True when the window buttons fit on the bar with the overlay names; false moves them into the Menú.</summary>
        public static bool WindowButtonsFit(float widthUi, int blockCount) =>
            Fits(Available(widthUi), Blocks(blockCount) + Gap + OverlayNamesWidth, WindowsWidth);

        /// <summary>True when the overlay selector can show its names once the window buttons left the bar.</summary>
        public static bool OverlayNamesFit(float widthUi, int blockCount = BaseBlockCount) =>
            Fits(Available(widthUi), Blocks(blockCount), Gap + OverlayNamesWidth);

        static float Available(float widthUi) => widthUi - 2f * Inset;

        static float Blocks(int count) => count <= 0 ? 0f : count * BlockWidth + (count - 1) * Gap;
    }
}
