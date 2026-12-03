using System;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// The weather part of skyRows.ts: skyWeatherOf, setSkyWeather and updateWeather. The condition
    /// (RenderFrame.Weather, or the dev console's forced look) sets what the look eases toward: the rain
    /// over RainFadeSeconds and the cloud cover over CoverFadeSeconds, both in game seconds.
    /// Rain is the web's weather.intensity and CloudDensity its weather.cover. Overcast is the alpha of
    /// the gray layer over the sky: OVERCAST_ALPHA times the rain, as the web, and in cloudy weather
    /// CloudyOvercastShare of it, so cloudy grays the sky and the light too (the client spec's weather
    /// line). The storm bank of the web is folded into the cloud tint: in rain the clouds take STORM_TINT.
    /// </summary>
    public sealed class WeatherLook
    {
        /// <summary>RenderFrame.Weather codes (SimHost.WeatherCode).</summary>
        public const byte Sunny = 0;
        public const byte Cloudy = 1;
        public const byte Rainy = 2;

        public const double RainFadeSeconds = 6;
        public const double CoverFadeSeconds = 14;
        /// <summary>Art pixels a second the rain falls.</summary>
        public const double RainSpeed = 900;
        /// <summary>Sideways art pixels per pixel of fall: a streak leans left as it falls.</summary>
        public const double RainSlant = 0.18;
        public const double OvercastAlpha = 0.5;

        /// <summary>
        /// The share of the rain's overcast that cloudy weather keeps. Not in the web, which grays the sky
        /// only in rain; the client spec asks cloudy to darken and gray the sky and the light.
        /// </summary>
        public const double CloudyOvercastShare = 0.5;

        public static readonly Rgb OvercastTint = new Rgb(0x8d, 0x96, 0xa8);
        public static readonly Rgb OvercastColor = new Rgb(0x4a, 0x52, 0x68);
        public static readonly Rgb StormTint = new Rgb(0x6b, 0x73, 0x88);

        bool clear;
        bool raining;
        double rain;
        double cover = 1;

        /// <summary>0 when dry, 1 in full rain (weather.intensity).</summary>
        public float Rain => (float)rain;

        /// <summary>0 with a clear sky, 1 with the usual clouds (weather.cover): the clouds' alpha share.</summary>
        public float CloudDensity => (float)cover;

        /// <summary>The overcast's alpha over the sky, 0 to OvercastAlpha.</summary>
        public float Overcast => (float)(OvercastAlpha * Gloom);

        /// <summary>The web's intensity where the overcast uses it: the rain, or a share of the cover in cloudy weather.</summary>
        double Gloom => Math.Max(rain, CloudyOvercastShare * cover);

        /// <summary>applyCelestials: the stars', the moon's (and here the sun's) alpha share behind the overcast.</summary>
        public float CelestialCover => (float)(1 - Gloom * 0.95);

        /// <summary>The condition the look eases toward (setSkyWeather; skyWeatherOf maps sunny to clear).</summary>
        public void SetCondition(byte weather)
        {
            clear = weather == Sunny;
            raining = weather == Rainy;
        }

        /// <summary>Sets the condition and jumps to it, for a look forced by the console or a new tower.</summary>
        public void Snap(byte weather)
        {
            SetCondition(weather);
            rain = raining ? 1 : 0;
            cover = clear ? 0 : 1;
        }

        /// <summary>updateWeather: eases by the game seconds since the last update.</summary>
        public void Update(double gameSeconds)
        {
            if (!(gameSeconds > 0)) return;
            rain = Approach(rain, raining ? 1 : 0, gameSeconds / RainFadeSeconds);
            cover = Approach(cover, clear ? 0 : 1, gameSeconds / CoverFadeSeconds);
        }

        static double Approach(double value, double target, double step) =>
            value < target ? Math.Min(target, value + step) : Math.Max(target, value - step);

        /// <summary>The rain sheet's alpha: the rain times 0.35 plus 0.25 of the day's share.</summary>
        public float RainAlpha(double nightWeight) => (float)(rain * (0.35 + 0.25 * (1 - nightWeight)));

        /// <summary>
        /// tintClouds: the phase's cloud tint mixed toward OVERCAST_TINT by 0.7 of the overcast's share,
        /// then toward STORM_TINT by min(1, 1.4 x rain), the storm bank's alpha.
        /// </summary>
        public Rgb CloudTint(Rgb phaseTint)
        {
            var gloom = Gloom;
            var tint = gloom == 0 ? phaseTint : phaseTint.Lerp(OvercastTint, gloom * 0.7);
            return rain == 0 ? tint : tint.Lerp(StormTint, Math.Min(1, rain * 1.4));
        }

        /// <summary>
        /// How far the rain tile has moved after animationMs of game time, in art pixels inside a tile of
        /// tileSize: x to the left by RainSpeed x RainSlant a second, y down by RainSpeed a second
        /// (tilePosition of the web). Doubles, so nothing jumps where the shader's clock wraps.
        /// </summary>
        public static (double x, double y) RainOffsetPixels(double animationMs, int tileSize)
        {
            var seconds = animationMs / 1000.0;
            return (Wrap(-RainSpeed * RainSlant * seconds, tileSize), Wrap(RainSpeed * seconds, tileSize));
        }

        static double Wrap(double value, double size) => value - size * Math.Floor(value / size);
    }
}
