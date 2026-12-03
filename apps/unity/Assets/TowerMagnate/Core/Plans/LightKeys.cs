namespace TowerMagnate.Client.Core
{
    /// <summary>The light of a sky phase: the sun's color (0 to 255) and intensity, and the ambient (0 to 255).</summary>
    public readonly struct LightState
    {
        public readonly Rgb Color;
        public readonly float Intensity;
        public readonly Rgb Ambient;

        public LightState(Rgb color, float intensity, Rgb ambient)
        {
            Color = color;
            Intensity = intensity;
            Ambient = ambient;
        }
    }

    /// <summary>
    /// The light by sky key: day #ffffff at 1.0, dusk #ffb070 at 0.8, night #5a6fa8 at 0.35, mixed as
    /// the phase mixes its looks. The ambient is the sky's horizon color (altitude 0) times 0.35.
    /// </summary>
    public static class LightKeys
    {
        public const double AmbientShare = 0.35;

        static Rgb ColorOf(SkyTime time) =>
            time == SkyTime.Day ? new Rgb(0xff, 0xff, 0xff) : time == SkyTime.Dusk ? new Rgb(0xff, 0xb0, 0x70) : new Rgb(0x5a, 0x6f, 0xa8);

        static double IntensityOf(SkyTime time) => time == SkyTime.Day ? 1.0 : time == SkyTime.Dusk ? 0.8 : 0.35;

        public static LightState At(SkyPhase phase)
        {
            var color = ColorOf(phase.From).Lerp(ColorOf(phase.To), phase.Mix);
            var from = IntensityOf(phase.From);
            var intensity = from + (IntensityOf(phase.To) - from) * phase.Mix;
            return new LightState(color, (float)intensity, SkyColors.Blend(phase, 0).Scale(AmbientShare));
        }
    }
}
