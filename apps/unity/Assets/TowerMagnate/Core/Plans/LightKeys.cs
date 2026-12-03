namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// The light of a sky phase: the sun's color (0 to 255) and intensity, the ambient (0 to 255), and the
    /// least light a camera-facing face gets (0 to 255, see LightKeys.BackWallTint).
    /// </summary>
    public readonly struct LightState
    {
        public readonly Rgb Color;
        public readonly float Intensity;
        public readonly Rgb Ambient;
        public readonly Rgb BackWall;

        public LightState(Rgb color, float intensity, Rgb ambient, Rgb backWall)
        {
            Color = color;
            Intensity = intensity;
            Ambient = ambient;
            BackWall = backWall;
        }
    }

    /// <summary>
    /// The light by sky key: day #ffffff at 1.0, dusk #ffb070 at 0.8, night #5a6fa8 at 0.35, mixed as
    /// the phase mixes its looks. The ambient is the sky's horizon color (altitude 0) times 0.35.
    /// </summary>
    public static class LightKeys
    {
        public const double AmbientShare = 0.35;

        /// <summary>
        /// The least share of the art's color a camera-facing face keeps at any phase. The night and dusk
        /// sprites already carry their darkening, so the back wall (and the quads and people drawn on it)
        /// takes only a mild tint from the key color; the key's intensity acts on the other faces.
        /// </summary>
        public const double BackWallLuminanceFloor = 0.85;

        static Rgb ColorOf(SkyTime time) =>
            time == SkyTime.Day ? new Rgb(0xff, 0xff, 0xff) : time == SkyTime.Dusk ? new Rgb(0xff, 0xb0, 0x70) : new Rgb(0x5a, 0x6f, 0xa8);

        static double IntensityOf(SkyTime time) => time == SkyTime.Day ? 1.0 : time == SkyTime.Dusk ? 0.8 : 0.35;

        public static LightState At(SkyPhase phase)
        {
            var color = ColorOf(phase.From).Lerp(ColorOf(phase.To), phase.Mix);
            var from = IntensityOf(phase.From);
            var intensity = from + (IntensityOf(phase.To) - from) * phase.Mix;
            return new LightState(color, (float)intensity, SkyColors.Blend(phase, 0).Scale(AmbientShare), BackWallTint(color));
        }

        /// <summary>
        /// The light under an overcast of the given alpha (WeatherLook.Overcast): the key color mixed
        /// toward OVERCAST_TINT by it, the ambient multiplied by the same mix of white and the tint, the
        /// intensity kept. The back-wall floor is the tint of the grayer key, so camera-facing faces keep
        /// BackWallLuminanceFloor of the art and only the other faces darken.
        /// </summary>
        public static LightState WithOvercast(LightState state, double overcast)
        {
            if (overcast <= 0) return state;
            var tint = WeatherLook.OvercastTint;
            var color = state.Color.Lerp(tint, overcast);
            var ambient = new Rgb(
                state.Ambient.R * (1 + (tint.R / 255 - 1) * overcast),
                state.Ambient.G * (1 + (tint.G / 255 - 1) * overcast),
                state.Ambient.B * (1 + (tint.B / 255 - 1) * overcast));
            return new LightState(color, state.Intensity, ambient, BackWallTint(color));
        }

        /// <summary>
        /// The back-wall floor when the dev `light` line sets the sun's intensity: the tint scaled by that
        /// intensity over the key's, each channel capped at 255. At the key's own intensity it is the tint;
        /// `light 0` takes it to black, so only the ambient lights the wall.
        /// </summary>
        public static Rgb BackWallFloor(Rgb tint, double keyIntensity, double intensity)
        {
            var k = keyIntensity <= 0 ? 1.0 : intensity / keyIntensity;
            return new Rgb(System.Math.Min(255, tint.R * k), System.Math.Min(255, tint.G * k), System.Math.Min(255, tint.B * k));
        }

        /// <summary>
        /// The key color brought to full brightness (its largest channel at 255), then mixed toward white
        /// until its smallest channel is BackWallLuminanceFloor: white stays white, and every channel, so
        /// the luminance of any art color too, keeps at least that share. 0 to 255 like the key.
        /// </summary>
        public static Rgb BackWallTint(Rgb key)
        {
            var max = System.Math.Max(key.R, System.Math.Max(key.G, key.B));
            if (max <= 0) return new Rgb(255, 255, 255);
            var r = key.R / max;
            var g = key.G / max;
            var b = key.B / max;
            var min = System.Math.Min(r, System.Math.Min(g, b));
            var t = min >= BackWallLuminanceFloor ? 1.0 : (1.0 - BackWallLuminanceFloor) / (1.0 - min);
            return new Rgb(255 * (1 + (r - 1) * t), 255 * (1 + (g - 1) * t), 255 * (1 + (b - 1) * t));
        }
    }
}
