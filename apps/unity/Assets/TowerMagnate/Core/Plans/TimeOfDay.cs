using System;

namespace TowerMagnate.Client.Core
{
    /// <summary>The look of the sky (SkyTime in timeOfDay.ts).</summary>
    public enum SkyTime : byte
    {
        Day,
        Dusk,
        Night,
    }

    /// <summary>The sky between two looks (SkyPhase in timeOfDay.ts).</summary>
    public readonly struct SkyPhase
    {
        /// <summary>The look the sky is leaving.</summary>
        public readonly SkyTime From;
        /// <summary>The look it is heading to; the same as From while the sky holds still.</summary>
        public readonly SkyTime To;
        /// <summary>How far the sky is from From to To, in steps of 1/32.</summary>
        public readonly double Mix;

        public SkyPhase(SkyTime from, SkyTime to, double mix)
        {
            From = from;
            To = to;
            Mix = mix;
        }
    }

    /// <summary>
    /// Port of apps/web/src/render/timeOfDay.ts, and of phaseWeight from skyRows.ts. Step 0 is
    /// midnight; a day is 8,640 steps of 360 an hour.
    /// </summary>
    public static class TimeOfDay
    {
        const double StepsPerHour = 360;
        const double StepsPerDay = 24 * StepsPerHour;
        const double DawnHour = 6;
        const double DuskHour = 20;
        const double SunriseEndHour = 7;
        const double SunsetStartHour = 19;
        const double MixSteps = 32;

        /// <summary>Hours at which the sky has a full look (SKY_KEYS). Between two keys it fades from one to the next.</summary>
        static readonly (double hour, SkyTime time)[] SkyKeys =
        {
            (0, SkyTime.Night),
            (4, SkyTime.Night),
            (6, SkyTime.Dusk),
            (8, SkyTime.Day),
            (17, SkyTime.Day),
            (19, SkyTime.Dusk),
            (21, SkyTime.Night),
            (24, SkyTime.Night),
        };

        /// <summary>The hour of the day of a step, 0 to 24.</summary>
        public static double HourOf(double step) => (step % StepsPerDay) / StepsPerHour;

        /// <summary>Night runs from 20:00 to 06:00 (timeOfDayAt is 'night').</summary>
        public static bool IsNight(double step)
        {
            var hour = HourOf(step);
            return !(hour >= DawnHour && hour < DuskHour);
        }

        /// <summary>skyTimeAt: dusk for the hour after dawn and the hour before night.</summary>
        public static SkyTime TimeAt(double step)
        {
            var hour = HourOf(step);
            if (hour >= DuskHour || hour < DawnHour) return SkyTime.Night;
            return hour < SunriseEndHour || hour >= SunsetStartHour ? SkyTime.Dusk : SkyTime.Day;
        }

        /// <summary>skyPhaseAt: night turns to dusk and then day over two hours each, and back in the evening.</summary>
        public static SkyPhase PhaseAt(double step)
        {
            var hour = HourOf(step);
            for (var index = 1; index < SkyKeys.Length; index++)
            {
                var next = SkyKeys[index];
                var last = SkyKeys[index - 1];
                if (hour >= next.hour) continue;
                if (last.time == next.time) return new SkyPhase(last.time, last.time, 0);
                // Math.round of JavaScript: halves round up.
                var mix = Math.Floor((hour - last.hour) / (next.hour - last.hour) * MixSteps + 0.5) / MixSteps;
                return new SkyPhase(last.time, next.time, mix);
            }
            return new SkyPhase(SkyTime.Night, SkyTime.Night, 0);
        }

        /// <summary>How much of a look the phase shows, 0 to 1 (phaseWeight in skyRows.ts).</summary>
        public static double PhaseWeight(SkyPhase phase, SkyTime time) =>
            (phase.From == time ? 1 - phase.Mix : 0) + (phase.To == time ? phase.Mix : 0);
    }
}
