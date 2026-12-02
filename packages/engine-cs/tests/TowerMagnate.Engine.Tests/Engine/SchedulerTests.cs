using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    public class SchedulerTests
    {
        private sealed class Recorder
        {
            public ScheduledHook Hook = null!;
            public readonly List<HookOccurrence> Occurrences = new List<HookOccurrence>();
        }

        private static Recorder Record(string name, HookSchedule schedule, List<string> log)
        {
            var recorder = new Recorder();
            recorder.Hook = new ScheduledHook(name, schedule, (_, occurrence) =>
            {
                recorder.Occurrences.Add(occurrence);
                log.Add(name);
            });
            return recorder;
        }

        private static Engine EngineWith(params ScheduledHook[] hooks) =>
            Step.CreateEngine(new EngineRules(
                new Dictionary<string, CommandHandler>(),
                new[] { Scheduler.CreateScheduler(hooks) }));

        [Fact(DisplayName = "counts Monday 00:00 and weekday 17:00 firings over 14 days")]
        public void CountsFirings()
        {
            var log = new List<string>();
            var upkeep = Record("upkeep", HookSchedule.EveryWeek(Calendar.Weekdays.Monday, 0, 0), log);
            var stars = Record("stars", HookSchedule.EveryWeekday(17, 0), log);
            EngineWith(upkeep.Hook, stars.Hook).RunDays(State.CreateTower(1), 14);
            Assert.Equal(new double[] { 7, 14 }, upkeep.Occurrences.Select(o => o.DayNumber));
            Assert.Equal(10, stars.Occurrences.Count);
        }

        [Fact(DisplayName = "skips Saturday and Sunday for weekday hooks")]
        public void SkipsTheWeekend()
        {
            var stars = Record("stars", HookSchedule.EveryWeekday(17, 0), new List<string>());
            EngineWith(stars.Hook).RunDays(State.CreateTower(1), 7);
            Assert.Equal(new double[] { 0, 1, 2, 3, 4 }, stars.Occurrences.Select(o => o.Weekday));
        }

        [Fact(DisplayName = "fires a daily hook once per day at the exact step")]
        public void FiresDailyAtTheExactStep()
        {
            var noon = Record("noon", HookSchedule.EveryDay(12, 30), new List<string>());
            EngineWith(noon.Hook).RunDays(State.CreateTower(1), 3);
            Assert.Equal(
                new double[] { 0, 1, 2 }.Select(day => day * Clock.StepsPerDay + 12 * Calendar.StepsPerHour + 180),
                noon.Occurrences.Select(o => o.Step));
        }

        [Fact(DisplayName = "fires the same number of times however the steps are split across calls")]
        public void SameCountAcrossSplits()
        {
            var counts = new List<int>();
            foreach (var chunk in new[] { 1, 7, 997, (int)Clock.StepsPerDay, 3 * (int)Clock.StepsPerDay })
            {
                var daily = Record("daily", HookSchedule.EveryDay(6, 0), new List<string>());
                var engine = EngineWith(daily.Hook);
                var state = State.CreateTower(1);
                var remaining = 4 * (int)Clock.StepsPerDay;
                while (remaining > 0)
                {
                    var steps = Math.Min(chunk, remaining);
                    state = engine.Step(state, Array.Empty<QueuedCommand>(), steps).State;
                    remaining -= steps;
                }
                counts.Add(daily.Occurrences.Count);
            }
            Assert.Equal(new[] { 4, 4, 4, 4, 4 }, counts);
        }

        [Fact(DisplayName = "runs hooks due at the same step in listed order")]
        public void RunsInListedOrder()
        {
            var log = new List<string>();
            var hooks = new[] { "b", "a", "c" }.Select(name => Record(name, HookSchedule.EveryDay(0, 0), log).Hook).ToArray();
            EngineWith(hooks).RunDays(State.CreateTower(1), 2);
            Assert.Equal(new[] { "b", "a", "c", "b", "a", "c" }, log);
        }

        [Fact(DisplayName = "gives the hook the working state so it can change the tower")]
        public void GivesTheHookTheWorkingState()
        {
            var engine = EngineWith(new ScheduledHook("bump", HookSchedule.EveryDay(1, 0), (context, _) => context.State.NextId += 1));
            Assert.Equal(6, engine.RunDays(State.CreateTower(1), 5).State.NextId);
        }

        [Fact(DisplayName = "fires on the right calendar date")]
        public void FiresOnTheRightDate()
        {
            var monday = Record("monday", HookSchedule.EveryWeek(Calendar.Weekdays.Monday, 0, 0), new List<string>());
            EngineWith(monday.Hook).RunDays(State.CreateTower(1), 8);
            Assert.Equal(Calendar.StepOfDate(new CalendarDateTime { Year = 1, Month = 1, Day = 8 }), monday.Occurrences[0].Step);
        }

        private static void AssertRefused(HookSchedule schedule) =>
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                Scheduler.CreateScheduler(new[] { new ScheduledHook("bad", schedule, (_, __) => { }) }));

        [Fact(DisplayName = "refuses an hour of 24")]
        public void RefusesHour24() => AssertRefused(HookSchedule.EveryDay(24, 0));

        [Fact(DisplayName = "refuses a negative minute")]
        public void RefusesNegativeMinute() => AssertRefused(HookSchedule.EveryDay(1, -1));

        [Fact(DisplayName = "refuses a fractional minute")]
        public void RefusesFractionalMinute() => AssertRefused(HookSchedule.EveryDay(1, 0.5));

        [Fact(DisplayName = "refuses a weekday of 7")]
        public void RefusesWeekday7() => AssertRefused(HookSchedule.EveryWeek(7, 0, 0));

        [Fact(DisplayName = "refuses two hooks with the same name")]
        public void RefusesDuplicateNames()
        {
            var hook = new ScheduledHook("twice", HookSchedule.EveryDay(0, 0), (_, __) => { });
            var error = Assert.Throws<ArgumentException>(() => Scheduler.CreateScheduler(new[] { hook, hook }));
            Assert.Contains("twice", error.Message);
        }
    }
}
