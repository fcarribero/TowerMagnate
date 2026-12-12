using System;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// The level of the rain sound, 0 to 1. It rises over FadeInSeconds while the tower on screen has
    /// rain and falls over FadeOutSeconds once the rain stops or the tower goes away. Real seconds, so
    /// the game speed does not change the fades. The rain clip loops on its own source, apart from the
    /// effects and the music.
    /// </summary>
    public sealed class RainFade
    {
        public const double FadeInSeconds = 4;
        public const double FadeOutSeconds = 5;

        /// <summary>Raining is true for a running frame of a tower with RenderFrame.Weather Rainy.</summary>
        public static bool IsRaining(RenderFrame frame) => frame.Phase == HostPhase.Running && frame.Weather == WeatherLook.Rainy;

        public bool Raining { get; set; }
        public float Level { get; private set; }

        /// <summary>Moves the level toward the target; gives true while the sound must play (level above 0).</summary>
        public bool Advance(double seconds)
        {
            if (seconds > 0)
            {
                var level = Raining ? Level + seconds / FadeInSeconds : Level - seconds / FadeOutSeconds;
                Level = (float)Math.Max(0, Math.Min(1, level));
            }
            return Level > 0;
        }
    }
}
