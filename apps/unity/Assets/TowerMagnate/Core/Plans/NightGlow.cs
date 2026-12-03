namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// Which texels of a night sprite are lit, mirrored by NightLit and NightEmission in TowerCommon.hlsl.
    /// A texel is lit when its sprite has night art of its own (the night sprite index differs from the
    /// day one), its night color is not darker than its day color at the same place (each sRGB channel
    /// within one step of 255) and its night sRGB luminance is over 0.6. The lights-on night sprites are
    /// their day sprites redrawn unchanged, so their bright texels are lit; a night sprite drawn darker
    /// is not. A lit texel shows its art color with no light applied, and the brightest of them (night
    /// luminance over EmissionLuminance: lamps, glass) add their color times _NightWeight times
    /// EmissionGain, past the bloom threshold in the HDR target.
    /// </summary>
    public static class NightGlow
    {
        public const double LuminanceThreshold = 0.6;
        public const double EmissionLuminance = 0.85;
        /// <summary>At 3 the emission alone of a texel over EmissionLuminance passes the bloom threshold (2 linear) at full night.</summary>
        public const double EmissionGain = 3.0;
        /// <summary>
        /// EffectEmission in TowerCommon.hlsl: an unlit event effect's texel (fire, flames) with sRGB
        /// luminance over EffectGlowLuminance has its brightest linear channel lifted to EffectGlowLevel,
        /// past the bloom threshold, at any hour (a fire is a light by day too). The other channels stay,
        /// so the drawn flame keeps its hue.
        /// </summary>
        public const double EffectGlowLuminance = 0.6;
        public const double EffectGlowLevel = 3.0;

        /// <summary>How much darker than the day texel a night texel may be and still count as not darker, 0 to 255.</summary>
        public const double Tolerance = 1.0;

        /// <summary>A sprite with no night art uses its day sprite for night, and never glows.</summary>
        public static bool HasNightArt(uint daySprite, uint nightSprite) => daySprite != nightSprite;

        /// <summary>IsLit for a texel of the sprite pair daySprite, nightSprite.</summary>
        public static bool IsLit(uint daySprite, uint nightSprite, Rgb day, double dayAlpha, Rgb night, double nightAlpha) =>
            HasNightArt(daySprite, nightSprite) && IsLit(day, dayAlpha, night, nightAlpha);

        /// <summary>Colors and alphas 0 to 255 (sRGB). A transparent night texel never glows; a transparent day texel counts as black.</summary>
        public static bool IsLit(Rgb day, double dayAlpha, Rgb night, double nightAlpha)
        {
            if (nightAlpha < 127.5) return false;
            if (dayAlpha < 127.5) day = new Rgb(0, 0, 0);
            return Luminance(night) > LuminanceThreshold
                && night.R >= day.R - Tolerance && night.G >= day.G - Tolerance && night.B >= day.B - Tolerance;
        }

        /// <summary>Whether a lit texel also adds light: its night sRGB color (0 to 255) is brighter than EmissionLuminance.</summary>
        public static bool Emits(Rgb night) => Luminance(night) > EmissionLuminance;

        static double Luminance(Rgb color) => (0.2126 * color.R + 0.7152 * color.G + 0.0722 * color.B) / 255.0;
    }
}
