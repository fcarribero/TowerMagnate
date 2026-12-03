namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// Which texels of a night sprite glow, mirrored by NightEmission in TowerCommon.hlsl. A texel is lit
    /// when its night color is not darker than its day color at the same place (each sRGB channel within
    /// one step of 255) and its night sRGB luminance is over 0.6. The lights-on night sprites are their
    /// day sprites unchanged, so their bright texels glow; a night sprite drawn darker gets no glow. A lit
    /// texel adds its night color times _NightWeight times Gain, past 1 in the HDR target for bloom.
    /// </summary>
    public static class NightGlow
    {
        public const double Gain = 1.5;
        public const double LuminanceThreshold = 0.6;

        /// <summary>How much darker than the day texel a night texel may be and still count as not darker, 0 to 255.</summary>
        public const double Tolerance = 1.0;

        /// <summary>Colors and alphas 0 to 255 (sRGB). A transparent night texel never glows; a transparent day texel counts as black.</summary>
        public static bool IsLit(Rgb day, double dayAlpha, Rgb night, double nightAlpha)
        {
            if (nightAlpha < 127.5) return false;
            if (dayAlpha < 127.5) day = new Rgb(0, 0, 0);
            var luminance = (0.2126 * night.R + 0.7152 * night.G + 0.0722 * night.B) / 255.0;
            return luminance > LuminanceThreshold
                && night.R >= day.R - Tolerance && night.G >= day.G - Tolerance && night.B >= day.B - Tolerance;
        }
    }
}
