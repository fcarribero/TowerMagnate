using System;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>
    /// The UI scale: screen pixels per UI pixel. It follows the display's height (UiRoot passes the
    /// monitor's, so resizing the window leaves the UI's size on screen alone), with 1.5 at 1080 lines,
    /// in steps of 0.5, times the "Tamaño de la interfaz" setting:
    /// <c>autoScale = max(1.5, round(1.5 × height / 1080 / 0.5) × 0.5)</c>,
    /// <c>uiScale = clamp(round(autoScale × sizeSetting / 0.5) × 0.5, 1.5, 4.5) × 0.6</c>.
    /// The last factor (BaseFactor) makes the whole UI 40 % smaller than the steps it is rounded to.
    /// Every round takes halves away from zero, as JavaScript's Math.round does for positive values.
    /// </summary>
    public static class UiScale
    {
        public const float Min = 1.5f;
        public const float Max = 4.5f;
        public const float Step = 0.5f;

        /// <summary>The UI's base size: 0.6 of the rounded scale, so 1.5 at 1080 lines draws at 0.9.</summary>
        public const decimal BaseFactor = 0.6m;

        /// <summary>The screen height that gives the anchor scale of 1.5.</summary>
        public const int AnchorHeight = 1080;

        /// <summary>The smallest screen the UI is shown on; below it only ui.windowTooSmall shows.</summary>
        public const int MinWidth = 1280;
        public const int MinHeight = 720;

        /// <summary>UI pixels at the bottom covered by the bottom dock and the status bar (ConsoleLayout.BottomUi).</summary>
        public const float BottomChromeUi = ConsoleLayout.BottomUi;

        /// <summary>The "Tamaño de la interfaz" settings, smallest first. 1.0 is the default.</summary>
        public static readonly float[] SizeSettings = { 0.85f, 1.0f, 1.15f, 1.3f };

        /// <summary>The scale at size setting 1.0.</summary>
        public static float Auto(int screenHeight)
        {
            var steps = Round(1.5 * screenHeight / AnchorHeight / Step);
            return (float)Math.Max(Min, steps * Step);
        }

        public static float Compute(int screenHeight, float sizeSetting)
        {
            // Through decimal, so 1.3f is 1.3 and not 1.29999995: 2.5 x 1.3 / 0.5 must land on 6.5 and round up.
            var steps = Round(Auto(screenHeight) * (double)(decimal)sizeSetting / Step);
            var rounded = Math.Min(Max, Math.Max(Min, steps * Step));
            return (float)((decimal)rounded * BaseFactor);
        }

        /// <summary>True for 1.5, 2.5, 3.5 and 4.5, where odd borders and shadows land on half screen pixels.</summary>
        public static bool IsHalf(float scale) => Math.Abs(scale % 1f - 0.5f) < 0.001f;

        public static bool TooSmall(int width, int height) => width < MinWidth || height < MinHeight;

        /// <summary>A screen length in whole UI pixels: 1280 at 1.5 is 853, 1366 at 1.5 is 911.</summary>
        public static int UiPixels(int screenPixels, float scale) => (int)Round(screenPixels / (double)scale);

        /// <summary>Screen pixels per art pixel of the person window's portrait and vehicle: floor(2 × uiScale + 0.5), 2/3 of the 8 px art's 3.</summary>
        public static int PortraitFactor(float scale) => (int)Math.Floor(2.0 * scale + 0.5);

        /// <summary>Screen pixels per art pixel of the people rows in unit windows: max(1, floor(8/9 × uiScale + 0.5)), 2/3 of the 8 px art's 4/3.</summary>
        public static int RowFactor(float scale) => Math.Max(1, (int)Math.Floor(8.0 / 9.0 * scale + 0.5));

        static double Round(double value) => Math.Round(value, MidpointRounding.AwayFromZero);
    }
}
