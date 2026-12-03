namespace TowerMagnate.Client.Core
{
    /// <summary>The sun and the moon on their arcs: t from 0 at rise to 1 at set, and their alpha.</summary>
    public readonly struct SkyBodies
    {
        public readonly double SunT, SunAlpha, MoonT, MoonAlpha;

        public SkyBodies(double sunT, double sunAlpha, double moonT, double moonAlpha)
        {
            SunT = sunT;
            SunAlpha = sunAlpha;
            MoonT = moonT;
            MoonAlpha = moonAlpha;
        }

        /// <summary>
        /// The sun's time is 06:00 to 20:00 and the moon's 20:00 to 06:00. Outside its time a body waits
        /// at the end of its arc, so the alphas alone decide what shows: the sun by 1 minus the night
        /// weight, the moon by the night weight. Over a phase mix they crossfade instead of popping.
        /// </summary>
        public static SkyBodies At(double hour, double nightWeight)
        {
            var moonHour = hour < 6 ? hour + 24 : hour;
            var night = Clamp(nightWeight);
            return new SkyBodies(Clamp((hour - 6) / 14), 1 - night, Clamp((moonHour - 20) / 10), night);
        }

        static double Clamp(double value) => value < 0 ? 0 : value > 1 ? 1 : value;
    }
}
