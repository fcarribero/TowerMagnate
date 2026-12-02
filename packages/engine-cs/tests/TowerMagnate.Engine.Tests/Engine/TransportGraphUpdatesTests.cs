using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>
    /// Port of routing/transport-graph-updates.test.ts. Each test runs a demolish or configureShaft
    /// command through the tower engine, whose handlers come with Task 11. StepGraphTests covers the
    /// same graph changes with test handlers until then.
    /// </summary>
    public class TransportGraphUpdatesTests
    {
        private const string NeedsCommands = "needs Task 11: the demolish and configureShaft command handlers";

        [Fact(DisplayName = "drops the neighbours of a demolished stair", Skip = NeedsCommands)]
        public void DemolishedStair()
        {
        }

        [Fact(DisplayName = "drops the neighbours of a demolished escalator and keeps the stair beside it", Skip = NeedsCommands)]
        public void DemolishedEscalator()
        {
        }

        [Fact(DisplayName = "drops every stop of a demolished shaft", Skip = NeedsCommands)]
        public void DemolishedShaft()
        {
        }

        [Fact(DisplayName = "removes a stop switched off and brings it back when switched on", Skip = NeedsCommands)]
        public void StopOffAndOn()
        {
        }

        [Fact(DisplayName = "keeps two stops linked and leaves a single stop without links", Skip = NeedsCommands)]
        public void TwoStopsAndOne()
        {
        }

        [Fact(DisplayName = "uses the shaft stops when a graph is built from state", Skip = NeedsCommands)]
        public void StopsFromState()
        {
        }

        [Fact(DisplayName = "rebuilds the 100-floor tower in under 50 ms (median of 3)", Skip = "needs Task 17: timing is measured in the benchmark program, the only place Stopwatch is allowed")]
        public void RebuildTime()
        {
        }
    }
}
