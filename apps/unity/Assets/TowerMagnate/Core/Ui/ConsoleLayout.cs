namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>
    /// The control-room layout's chrome in UI pixels: the header across the top, the side panel
    /// (Inspector) on the right, and the bottom dock with the status bar under it. The tower view is
    /// what is left between them. The side panel
    /// shows only while it holds a window and the panel is at least RightDockMinWidth wide; on a
    /// narrower panel the inspection windows float. Under CompactHeight the header drops the cards'
    /// captions and trend lines.
    /// </summary>
    public static class ConsoleLayout
    {
        public const float TitleUi = 22f;
        public const float HeaderUi = 96f;
        public const float CompactHeaderUi = 62f;
        public const float BottomDockUi = 134f;
        public const float StatusUi = 20f;
        public const float BottomUi = BottomDockUi + StatusUi;
        public const float RightDockUi = 280f;
        public const float RightDockMinWidth = 760f;
        public const float CompactHeight = 400f;

        /// <summary>True when the side panel can show at this panel width (it still needs a window to hold).</summary>
        public static bool Docks(float panelWidthUi) => panelWidthUi >= RightDockMinWidth;

        /// <summary>The header's height at this panel height.</summary>
        public static float Header(float panelHeightUi) => panelHeightUi < CompactHeight ? CompactHeaderUi : HeaderUi;
    }
}
