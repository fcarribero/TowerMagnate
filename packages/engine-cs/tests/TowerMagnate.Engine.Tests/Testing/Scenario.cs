using System;
using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine.Tests
{
    internal sealed class ScriptedCommand
    {
        public ScriptedCommand(double day, Command command)
        {
            Day = day;
            Command = command;
        }

        /// <summary>Whole days after the start of the scenario.</summary>
        public double Day { get; }
        public Command Command { get; }
    }

    internal sealed class ScenarioSetup
    {
        /// <summary>Starting tower, for example from `BuildTower`. Defaults to an empty tower from `Seed`.</summary>
        public TowerState? Tower { get; set; }
        public double? Seed { get; set; }
        public IReadOnlyList<ScriptedCommand> Script { get; set; } = Array.Empty<ScriptedCommand>();
        public double Days { get; set; }
        public Engine? Engine { get; set; }
    }

    internal sealed class ScenarioRun
    {
        public ScenarioRun(TowerState state, List<CommandResult> results, List<EngineEvent> events)
        {
            State = state;
            Results = results;
            Events = events;
        }

        public TowerState State { get; }
        public List<CommandResult> Results { get; }
        public List<EngineEvent> Events { get; }
    }

    /// <summary>Port of testing/scenario.ts.</summary>
    internal static class Scenario
    {
        /// <summary>
        /// Plays a scripted tower: each day's commands go in at 00:00, then the day runs to the end.
        /// Days count from the starting tower's own step. The tower given is played in place.
        /// </summary>
        public static ScenarioRun RunScenario(ScenarioSetup scenario)
        {
            var engine = scenario.Engine ?? Step.TowerEngine;
            AssertScript(scenario.Script, scenario.Days);
            if (scenario.Tower != null && scenario.Seed != null)
            {
                throw new ArgumentException("Give a scenario either a starting tower or a seed, not both");
            }
            var state = scenario.Tower ?? State.CreateTower(scenario.Seed ?? 1);
            var results = new List<CommandResult>();
            var events = new List<EngineEvent>();
            var commandCount = 0;
            for (var day = 0; day < scenario.Days; day++)
            {
                var queued = scenario.Script
                    .Where(entry => entry.Day == day)
                    .Select(entry => new QueuedCommand { Id = "s" + (++commandCount), Command = entry.Command })
                    .ToList();
                var outcome = AcceptStars.StepAcceptingStars((s, c, n) => engine.Step(s, c, n), state, queued, (int)Clock.StepsPerDay);
                state = outcome.State;
                results.AddRange(outcome.Results);
                events.AddRange(outcome.Events);
            }
            return new ScenarioRun(state, results, events);
        }

        private static void AssertScript(IReadOnlyList<ScriptedCommand> script, double days)
        {
            if (days != Math.Floor(days) || days < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(days), "Scenario days must be a non-negative integer, got " + JsNumber.ToJsString(days));
            }
            foreach (var entry in script)
            {
                if (entry.Day != Math.Floor(entry.Day) || entry.Day < 0 || entry.Day >= days)
                {
                    throw new ArgumentOutOfRangeException(nameof(script), "Scripted command on day " + JsNumber.ToJsString(entry.Day) + " is outside 0.." + JsNumber.ToJsString(days - 1));
                }
            }
        }
    }
}
