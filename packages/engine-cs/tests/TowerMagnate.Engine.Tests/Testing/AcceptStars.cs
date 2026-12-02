using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine.Tests.Testing
{
    internal delegate StepResult StepFunction(TowerState state, IReadOnlyList<QueuedCommand> commands, int steps);

    /// <summary>Port of testing/accept-stars.ts.</summary>
    internal static class AcceptStars
    {
        /// <summary>
        /// Runs `steps` steps the way a player who accepts every new-rating message at once would: the
        /// clock holds at each promotion, and an `acceptStars` command lets the rest of the steps run.
        /// </summary>
        public static StepResult StepAcceptingStars(StepFunction step, TowerState state, IReadOnlyList<QueuedCommand> commands, int steps)
        {
            var target = state.Step + steps;
            var outcome = step(state, commands, steps);
            var results = new List<CommandResult>(outcome.Results);
            var events = new List<EngineEvent>(outcome.Events);
            var accepted = 0;
            while (outcome.State.StarsPending == true)
            {
                accepted += 1;
                var accept = new QueuedCommand { Id = "accept-stars-" + accepted, Command = new AcceptStarsCommand() };
                outcome = step(outcome.State, new[] { accept }, (int)(target - outcome.State.Step));
                events.AddRange(outcome.Events);
            }
            return new StepResult(outcome.State, results, events, outcome.Graph);
        }

        public static StepResult StepAcceptingStars(TowerState state, IReadOnlyList<QueuedCommand> commands, int steps) =>
            StepAcceptingStars((s, c, n) => Step.Run(s, c, n), state, commands, steps);
    }
}
