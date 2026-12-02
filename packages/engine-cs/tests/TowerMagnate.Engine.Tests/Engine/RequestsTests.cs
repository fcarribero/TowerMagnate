using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of requests.test.ts.</summary>
    public class RequestsTests
    {
        private const double Eight = 8 * Calendar.StepsPerHour;

        private static List<EngineEvent> RunMorning(TowerState state, double day)
        {
            state.Step = day * Clock.StepsPerDay + Eight;
            var context = new StepContext(state);
            Requests.RequestsHook.Run(context, new HookOccurrence(state.Step, day, 0));
            return context.Events;
        }

        private static List<EngineEvent> RunHour(TowerState state)
        {
            state.Step = Math.Ceiling((state.Step + 1) / Calendar.StepsPerHour) * Calendar.StepsPerHour;
            var context = new StepContext(state);
            Requests.RequestSystem(context);
            return context.Events;
        }

        private static List<string> NewsKeys(IEnumerable<EngineEvent> events) =>
            events.OfType<NewsEvent>().Select(news => news.Key).ToList();

        private static void PutUnits(TowerState state, params Unit[] units)
        {
            state.Units = new JsRecord<Unit>();
            foreach (var unit in units) state.Units.Set(unit.Id, unit);
        }

        [Fact(DisplayName = "ask for what the tower lacks, at most two at a time")]
        public void AskForWhatTheTowerLacks()
        {
            var state = State.CreateTower(1);
            PutUnits(state,
                Units.NewUnit("u1", "condo", 10, 2),
                Units.NewUnit("u2", "condo", 30, 2),
                Units.NewUnit("u3", "office", 50, 2),
                Units.NewUnit("u4", "office", 60, 2),
                Units.NewUnit("u5", "office", 70, 2));
            Assert.Equal(new List<string> { "news.requestNew" }, NewsKeys(RunMorning(state, 1)));
            RunMorning(state, 2);
            RunMorning(state, 3);
            var wants = (state.Progress?.Requests ?? new List<PersonRequest>()).Select(request => request.Wants).ToList();
            JsArray.StableSort(wants, string.CompareOrdinal);
            Assert.Equal(new List<string> { "fast-food", "garden" }, wants);
        }

        [Fact(DisplayName = "ask for nothing in an empty tower")]
        public void NothingInAnEmptyTower()
        {
            var state = State.CreateTower(1);
            Assert.Empty(RunMorning(state, 1));
            Assert.Empty(state.Progress?.Requests ?? new List<PersonRequest>());
        }

        [Fact(DisplayName = "are met once the unit stands and add reputation")]
        public void MetOnceTheUnitStands()
        {
            var state = State.CreateTower(1);
            PutUnits(state, Units.NewUnit("u1", "condo", 10, 2), Units.NewUnit("u2", "condo", 30, 2));
            RunMorning(state, 1);
            Assert.Equal("garden", state.Progress?.Requests?[0].Wants);
            state.Units.Set("u3", Units.NewUnit("u3", "garden", 60, 2));
            Assert.Equal(new List<string> { "news.requestDone" }, NewsKeys(RunHour(state)));
            Assert.Empty(state.Progress!.Requests!);
            Assert.Equal(1, state.Progress.RequestsDone);
            Assert.Equal(55, Reputation.ReputationOf(state, "residential"));
        }

        [Fact(DisplayName = "end after five days unmet")]
        public void EndAfterFiveDays()
        {
            var state = State.CreateTower(1);
            PutUnits(state, Units.NewUnit("u1", "condo", 10, 2), Units.NewUnit("u2", "condo", 30, 2));
            RunMorning(state, 1);
            var id = state.Progress?.Requests?[0].Id;
            RunMorning(state, 6);
            Assert.NotEqual(id, state.Progress?.Requests?[0].Id);
        }
    }
}
