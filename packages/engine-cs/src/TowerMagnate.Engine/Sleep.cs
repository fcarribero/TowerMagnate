using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>A bed or wake window, and the longer one used after a Friday or Saturday night.</summary>
    public sealed class SleepWindows
    {
        public SleepWindows(IReadOnlyList<WindowPart> usual, IReadOnlyList<WindowPart> @long)
        {
            Usual = usual;
            Long = @long;
        }

        public IReadOnlyList<WindowPart> Usual { get; }
        public IReadOnlyList<WindowPart> Long { get; }
    }

    /// <summary>Port of sleep.ts.</summary>
    public static class Sleep
    {
        private const double NoonMinute = 12 * 60;

        private static double DayOf(double step) => System.Math.Floor(step / Clock.StepsPerDay);

        private static double MinuteOf(double step) => System.Math.Floor((step % Clock.StepsPerDay) / Calendar.StepsPerMinute);

        private static double WeekdayOf(double day) => Calendar.WeekdayOfDay(((day % 7) + 7) % 7);

        private static bool IsLongNight(double day)
        {
            var weekday = WeekdayOf(day);
            return weekday == Calendar.Weekdays.Friday || weekday == Calendar.Weekdays.Saturday;
        }

        /// <summary>
        /// Draws the step a person goes to bed, never before `now`. The night belongs to the day it began
        /// on, so just after midnight it still counts as the night before.
        /// </summary>
        public static double DrawBedStep(TowerState state, double now, SleepWindows windows)
        {
            var night = MinuteOf(now) < PeopleSchedules.NightPivotMinute ? DayOf(now) - 1 : DayOf(now);
            var minute = TimeWindows.DrawMinuteFromWindow(state.Rng, IsLongNight(night) ? windows.Long : windows.Usual);
            return JsMath.Max(now, night * Clock.StepsPerDay + minute * Calendar.StepsPerMinute);
        }

        /// <summary>
        /// Draws the step a person who goes to bed at `bedStep` wakes. A bed time before noon belongs to
        /// the morning of the same day, a later one to the next morning. The long window is used for
        /// Saturday and Sunday mornings.
        /// </summary>
        public static double DrawWakeStep(TowerState state, double bedStep, SleepWindows windows)
        {
            var wakeDay = MinuteOf(bedStep) < NoonMinute ? DayOf(bedStep) : DayOf(bedStep) + 1;
            var weekday = WeekdayOf(wakeDay);
            var weekend = weekday == Calendar.Weekdays.Saturday || weekday == Calendar.Weekdays.Sunday;
            var minute = TimeWindows.DrawMinuteFromWindow(state.Rng, weekend ? windows.Long : windows.Usual);
            return JsMath.Max(wakeDay * Clock.StepsPerDay + minute * Calendar.StepsPerMinute, bedStep + Calendar.StepsPerMinute);
        }

        /// <summary>Steps between waking and the first thing of the day.</summary>
        public static double DrawWakeDelay(TowerState state) =>
            Rng.NextInt(state.Rng, PeopleSchedules.WakeDelayMinutes.Min, PeopleSchedules.WakeDelayMinutes.Max) * Calendar.StepsPerMinute;
    }
}
