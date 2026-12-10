using System;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// Port of the colors and scatters of apps/web/src/render/skyRows.ts: SKY_STOPS, SKY_BACKGROUND,
    /// STAR_FLOOR, CLOUD_TINT, skyColorAt, makeStars and makeClouds. phaseWeight is TimeOfDay.PhaseWeight.
    /// The web sky spans the above-ground levels, from the floor of level 1 (altitude 0, world y 0) to
    /// the top of level 104 (altitude 1, world y 416); its pixels are art pixels with y down from the top.
    /// </summary>
    public static class SkyColors
    {
        /// <summary>World y of the top of the sky: the top of level 104.</summary>
        public const float SkyTopY = WorldMap.HighestLevel * WorldMap.FloorHeight;

        /// <summary>WORLD_WIDTH and SKY_HEIGHT in web pixels.</summary>
        public const double WorldWidthPixels = WorldMap.Columns * Metrics.TileWidth;
        public const double SkyHeightPixels = SkyTopY * Metrics.TileWidth;

        public const int StarCount = 700;
        public const int CloudCount = 46;
        const double CloudMaxAltitude = 0.55;

        /// <summary>The most stops a look has (the day and dusk looks have 7, night 6).</summary>
        public const int MaxStops = 7;

        // SKY_STOPS: at, r, g, b.
        static readonly double[][] DayStops =
        {
            new double[] { 0, 196, 224, 245 },
            new double[] { 0.06, 170, 208, 240 },
            new double[] { 0.2, 120, 176, 230 },
            new double[] { 0.42, 70, 128, 205 },
            new double[] { 0.65, 30, 68, 144 },
            new double[] { 0.85, 8, 20, 56 },
            new double[] { 1, 0, 0, 6 },
        };

        static readonly double[][] DuskStops =
        {
            new double[] { 0, 250, 196, 130 },
            new double[] { 0.05, 240, 150, 104 },
            new double[] { 0.18, 200, 110, 118 },
            new double[] { 0.38, 114, 84, 144 },
            new double[] { 0.62, 46, 48, 108 },
            new double[] { 0.85, 10, 14, 40 },
            new double[] { 1, 0, 0, 6 },
        };

        static readonly double[][] NightStops =
        {
            new double[] { 0, 58, 72, 116 },
            new double[] { 0.1, 40, 54, 98 },
            new double[] { 0.3, 24, 34, 74 },
            new double[] { 0.6, 12, 18, 46 },
            new double[] { 0.85, 5, 8, 26 },
            new double[] { 1, 0, 0, 5 },
        };

        static double[][] StopsOf(SkyTime time) => time == SkyTime.Day ? DayStops : time == SkyTime.Dusk ? DuskStops : NightStops;

        /// <summary>How many stops the look has.</summary>
        public static int StopCount(SkyTime time) => StopsOf(time).Length;

        /// <summary>One stop of a look: its altitude and color.</summary>
        public static (double at, Rgb color) Stop(SkyTime time, int index)
        {
            var stop = StopsOf(time)[index];
            return (stop[0], new Rgb(stop[1], stop[2], stop[3]));
        }

        /// <summary>SKY_BACKGROUND: the color behind the sky.</summary>
        public static Rgb Background(SkyTime time) =>
            time == SkyTime.Day ? new Rgb(0x6f, 0x9f, 0xd8) : time == SkyTime.Dusk ? new Rgb(0xe0, 0x87, 0x5a) : new Rgb(0x23, 0x30, 0x5e);

        /// <summary>STAR_FLOOR: the lowest altitude at which stars show.</summary>
        public static double StarFloor(SkyTime time) => time == SkyTime.Day ? 0.72 : time == SkyTime.Dusk ? 0.5 : 0.2;

        /// <summary>CLOUD_TINT.</summary>
        public static Rgb CloudTint(SkyTime time) =>
            time == SkyTime.Day ? new Rgb(0xff, 0xff, 0xff) : time == SkyTime.Dusk ? new Rgb(0xff, 0xb8, 0x8a) : new Rgb(0x5a, 0x67, 0x8f);

        /// <summary>skyColorAt: the color of a look at an altitude from 0 (ground) to 1 (top of the tower), rounded as Math.round.</summary>
        public static Rgb ColorAt(double altitude, SkyTime time)
        {
            var stops = StopsOf(time);
            var clamped = Math.Min(Math.Max(altitude, 0), 1);
            for (var i = 1; i < stops.Length; i++)
            {
                var upper = stops[i];
                var lower = stops[i - 1];
                if (clamped <= upper[0])
                {
                    var k = (clamped - lower[0]) / (upper[0] - lower[0]);
                    return new Rgb(Round(lower[1] + (upper[1] - lower[1]) * k), Round(lower[2] + (upper[2] - lower[2]) * k), Round(lower[3] + (upper[3] - lower[3]) * k));
                }
            }
            var last = stops[stops.Length - 1];
            return new Rgb(last[1], last[2], last[3]);
        }

        /// <summary>The sky of a phase at an altitude: the from look's color mixed toward the to look's.</summary>
        public static Rgb Blend(SkyPhase phase, double altitude) => ColorAt(altitude, phase.From).Lerp(ColorAt(altitude, phase.To), phase.Mix);

        /// <summary>skyBackgroundAt without the integer rounding of mixTint.</summary>
        public static Rgb BackgroundAt(SkyPhase phase) => Background(phase.From).Lerp(Background(phase.To), phase.Mix);

        /// <summary>The cloud tint of a phase (tintClouds without weather).</summary>
        public static Rgb CloudTintAt(SkyPhase phase) => CloudTint(phase.From).Lerp(CloudTint(phase.To), phase.Mix);

        /// <summary>The star floor of a phase, as drawStars mixes it.</summary>
        public static double StarFloorAt(SkyPhase phase) => StarFloor(phase.From) + (StarFloor(phase.To) - StarFloor(phase.From)) * phase.Mix;

        /// <summary>altitudeAtWorldY for a world y: 0 at the floor of level 1, 1 at the top of level 104, clamped.</summary>
        public static double AltitudeAtWorldY(float y) => Math.Min(Math.Max(y / (double)SkyTopY, 0), 1);

        /// <summary>World y of a web sky pixel row (y down from the top of the sky).</summary>
        public static float WorldYOfPixel(double pixelY) => (float)(SkyTopY - pixelY * WorldMap.ArtPixel);

        /// <summary>makeStars: a repeatable scatter of stars over the upper sky.</summary>
        public static Star[] MakeStars(int count = StarCount)
        {
            uint seed = 20240607;
            double Next()
            {
                seed = unchecked(seed * 1664525u + 1013904223u);
                return seed / 4294967296.0;
            }
            var stars = new Star[count];
            for (var i = 0; i < count; i++)
            {
                var altitude = 0.2 + Next() * 0.8;
                var x = Math.Floor(Next() * WorldWidthPixels);
                var y = Math.Floor((1 - altitude) * SkyHeightPixels);
                stars[i] = new Star(x, y, altitude, Next() < 0.12 ? 3 : 2);
            }
            return stars;
        }

        /// <summary>makeClouds: a repeatable scatter of clouds, thicker near the ground and gone before space.</summary>
        public static Cloud[] MakeClouds(int count = CloudCount)
        {
            uint seed = 7771337;
            double Next()
            {
                seed = unchecked(seed * 1664525u + 1013904223u);
                return seed / 4294967296.0;
            }
            var clouds = new Cloud[count];
            for (var i = 0; i < count; i++)
            {
                var altitude = Math.Pow(Next(), 1.6) * CloudMaxAltitude;
                var fade = 1 - altitude / CloudMaxAltitude;
                // Object literal order: x, y, altitude, scale, alpha, flip.
                var x = Math.Floor(Next() * WorldWidthPixels);
                var y = Math.Floor((1 - altitude) * SkyHeightPixels);
                var scale = 0.7 + Next() * 1.6;
                var alpha = 0.35 + fade * 0.5 * (0.6 + Next() * 0.4);
                var flip = Next() < 0.5;
                clouds[i] = new Cloud(x, y, altitude, scale, alpha, flip);
            }
            return clouds;
        }

        /// <summary>Math.round of JavaScript: halves round up.</summary>
        static double Round(double value) => Math.Floor(value + 0.5);
    }
}
