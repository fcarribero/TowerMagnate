using System;
using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>
    /// When a hook runs (TS `HookSchedule`): `Every` is "day", "weekday" or "week"; `Weekday` is only
    /// read for "week".
    /// </summary>
    public sealed class HookSchedule
    {
        public string Every { get; }
        public double Hour { get; }
        public double Minute { get; }
        public double Weekday { get; }

        private HookSchedule(string every, double hour, double minute, double weekday)
        {
            Every = every;
            Hour = hour;
            Minute = minute;
            Weekday = weekday;
        }

        public static HookSchedule EveryDay(double hour, double minute) => new HookSchedule("day", hour, minute, 0);

        public static HookSchedule EveryWeekday(double hour, double minute) => new HookSchedule("weekday", hour, minute, 0);

        public static HookSchedule EveryWeek(double weekday, double hour, double minute) =>
            new HookSchedule("week", hour, minute, weekday);
    }

    public sealed class HookOccurrence
    {
        public double Step { get; }
        public double DayNumber { get; }
        public double Weekday { get; }

        public HookOccurrence(double step, double dayNumber, double weekday)
        {
            Step = step;
            DayNumber = dayNumber;
            Weekday = weekday;
        }
    }

    public delegate void HookRun(StepContext context, HookOccurrence occurrence);

    public sealed class ScheduledHook
    {
        public string Name { get; }
        public HookSchedule Schedule { get; }
        public HookRun Run { get; }

        public ScheduledHook(string name, HookSchedule schedule, HookRun run)
        {
            Name = name;
            Schedule = schedule;
            Run = run;
        }
    }

    /// <summary>Port of scheduler.ts.</summary>
    public static class Scheduler
    {
        /// <summary>
        /// Builds a system that runs each hook at its scheduled game time. Hooks due at the same step
        /// run in the order they are listed.
        /// </summary>
        public static SimulationSystem CreateScheduler(IReadOnlyList<ScheduledHook> hooks)
        {
            AssertUniqueNames(hooks);
            // Only looked up by step of the day, never enumerated.
            var hooksByStepOfDay = new Dictionary<double, List<ScheduledHook>>();
            foreach (var hook in hooks)
            {
                var stepOfDay = StepOfTimeOfDay(hook.Schedule, hook.Name);
                if (!hooksByStepOfDay.TryGetValue(stepOfDay, out var due))
                {
                    due = new List<ScheduledHook>();
                    hooksByStepOfDay[stepOfDay] = due;
                }
                due.Add(hook);
            }

            return context =>
            {
                var step = context.State.Step;
                if (!hooksByStepOfDay.TryGetValue(step % Clock.StepsPerDay, out var due)) return;
                var dayNumber = Math.Floor(step / Clock.StepsPerDay);
                var weekday = Calendar.WeekdayOfDay(dayNumber);
                var occurrence = new HookOccurrence(step, dayNumber, weekday);
                foreach (var hook in due)
                {
                    if (RunsOn(hook.Schedule, weekday)) hook.Run(context, occurrence);
                }
            };
        }

        private static bool RunsOn(HookSchedule schedule, double weekday)
        {
            switch (schedule.Every)
            {
                case "day":
                    return true;
                case "weekday":
                    return !Calendar.IsWeekendDay(weekday);
                case "week":
                    return schedule.Weekday == weekday;
                default:
                    throw new InvalidOperationException("Unknown hook schedule " + schedule.Every);
            }
        }

        private static bool IsInteger(double value) => Math.Floor(value) == value && !double.IsInfinity(value);

        private static double StepOfTimeOfDay(HookSchedule schedule, string name)
        {
            var hour = schedule.Hour;
            var minute = schedule.Minute;
            var validTime = IsInteger(hour) && hour >= 0 && hour < 24 && IsInteger(minute) && minute >= 0 && minute < 60;
            if (!validTime)
            {
                throw new ArgumentOutOfRangeException(nameof(schedule),
                    "Hook " + name + " has an invalid time " + JsNumber.ToJsString(hour) + ":" + JsNumber.ToJsString(minute));
            }
            if (schedule.Every == "week" && !IsWeekday(schedule.Weekday))
            {
                throw new ArgumentOutOfRangeException(nameof(schedule),
                    "Hook " + name + " has an invalid weekday " + JsNumber.ToJsString(schedule.Weekday));
            }
            return hour * Calendar.StepsPerHour + minute * Calendar.StepsPerMinute;
        }

        private static bool IsWeekday(double value) => IsInteger(value) && value >= 0 && value <= 6;

        private static void AssertUniqueNames(IReadOnlyList<ScheduledHook> hooks)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var hook in hooks)
            {
                if (!seen.Add(hook.Name)) throw new ArgumentException("Hook " + hook.Name + " is scheduled twice", nameof(hooks));
            }
        }
    }
}
