using System;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// The weather part of skyRows.ts: skyWeatherOf, setSkyWeather and updateWeather. The condition
    /// (RenderFrame.Weather, or the dev console's forced look) sets what the look eases toward: the rain
    /// over RainFadeSeconds and the cloud cover over CoverFadeSeconds, both in game seconds.
    /// Rain is the web's weather.intensity and CloudDensity its weather.cover. As on the web, cloudy
    /// weather only brings the cloud cover; the overcast (the gray layer over the sky, OVERCAST_ALPHA
    /// times the rain), the clouds' gray and the dimming of the stars and the moon come from the rain
    /// alone. The storm bank of the web is folded into the cloud tint: in rain the clouds take STORM_TINT.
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

        public static readonly Rgb OvercastTint = new Rgb(0x8d, 0x96, 0xa8);
        public static readonly Rgb OvercastColor = new Rgb(0x4a, 0x52, 0x68);
        public static readonly Rgb StormTint = new Rgb(0x6b, 0x73, 0x88);

        bool clear;
        bool raining;
        double rain;
        double cover = 1;
        byte? forced;
        int epoch = -1;
        double lastMs = -1;

        /// <summary>The condition the dev console forces on the look, or null when it follows the frames.</summary>
        public byte? Forced => forced;

        /// <summary>
        /// Forces the look to a condition at once (the console's `weather` line); null follows the frames'
        /// weather again (`weather auto`) from the next Follow on, easing toward it.
        /// </summary>
        public void Force(byte? condition)
        {
            forced = condition;
            if (condition.HasValue) Snap(condition.Value);
        }

        /// <summary>
        /// One rendered frame: eases toward the frame's weather over the game seconds since the last call
        /// (nowMs is the animation clock, which stops while paused). A new tower epoch or a host that is not
        /// running snaps to the frame's weather; a forced look holds its condition.
        /// </summary>
        public void Follow(byte frameWeather, int towerEpoch, bool running, double nowMs)
        {
            if (forced.HasValue) SetCondition(forced.Value);
            else if (towerEpoch != epoch || !running) Snap(frameWeather);
            else SetCondition(frameWeather);
            epoch = towerEpoch;
            if (lastMs >= 0) Update((nowMs - lastMs) / 1000.0);
            lastMs = nowMs;
        }

        /// <summary>0 when dry, 1 in full rain (weather.intensity).</summary>
        public float Rain => (float)rain;

        /// <summary>0 with a clear sky, 1 with the usual clouds (weather.cover): the clouds' alpha share.</summary>
        public float CloudDensity => (float)cover;

        /// <summary>The overcast's alpha over the sky, 0 to OvercastAlpha.</summary>
        public float Overcast => (float)(OvercastAlpha * rain);

        /// <summary>applyCelestials: the stars' and the moon's alpha share behind the rain's overcast.</summary>
        public float CelestialCover => (float)(1 - rain * 0.95);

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
        /// tintClouds: the phase's cloud tint mixed toward OVERCAST_TINT by 0.7 of the rain, then toward
        /// STORM_TINT by min(1, 1.4 x rain), the storm bank's alpha. Cloudy weather keeps the phase's tint.
        /// </summary>
        public Rgb CloudTint(Rgb phaseTint)
        {
            if (rain == 0) return phaseTint;
            return phaseTint.Lerp(OvercastTint, rain * 0.7).Lerp(StormTint, Math.Min(1, rain * 1.4));
        }

        /// <summary>
        /// How many times faster than at x1 the rain falls at a game speed multiplier: 1 + log5 of it, so
        /// 1 at x1, 2 at x5, about 2.9 at x20 and 3.4 at x50, and 0 while paused. The rain does not follow
        /// the game speed itself: at x20 the tile would move more than its own size each frame and seem
        /// to stand still or rise.
        /// </summary>
        public static double RainPace(int multiplier) => multiplier <= 0 ? 0 : 1 + Math.Log(multiplier) / Math.Log(5);

        /// <summary>
        /// How far the rain tile has moved after rainMs on the rain's own clock, in art pixels inside a
        /// tile of tileSize: x to the left by RainSpeed x RainSlant a second, y down by RainSpeed a second
        /// (tilePosition of the web). Doubles, so nothing jumps where the shader's clock wraps.
        /// </summary>
        public static (double x, double y) RainOffsetPixels(double rainMs, int tileSize)
        {
            var seconds = rainMs / 1000.0;
            return (Wrap(-RainSpeed * RainSlant * seconds, tileSize), Wrap(RainSpeed * seconds, tileSize));
        }

        static double Wrap(double value, double size) => value - size * Math.Floor(value / size);
    }
}
