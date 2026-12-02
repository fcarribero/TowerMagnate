using Xunit;

namespace TowerMagnate.Engine.Tests.Scenarios
{
    /// <summary>
    /// Port of scenarios/transport-performance.test.ts. TS skips it unless TM_PERF is set; it times a
    /// weekday of testing/transport-scenario.ts, which the bench program ports (TransportBench).
    /// </summary>
    public class TransportPerformanceTests
    {
        [Fact(
            DisplayName = "runs one weekday inside the step time budget and leaves nobody on the move at 03:00",
            Skip = "A weekday takes minutes, so TS skips it too unless TM_PERF is set; `pnpm engine-cs:bench transport` runs the same weekday and budget")]
        public void WeekdayBudget()
        {
        }
    }
}
