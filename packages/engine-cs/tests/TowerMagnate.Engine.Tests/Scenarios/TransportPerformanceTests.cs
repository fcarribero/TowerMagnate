using Xunit;

namespace TowerMagnate.Engine.Tests.Scenarios
{
    /// <summary>
    /// Port of scenarios/transport-performance.test.ts. TS skips it unless TM_PERF is set; it times a
    /// weekday of testing/transport-scenario.ts, which the benchmarks port.
    /// </summary>
    public class TransportPerformanceTests
    {
        [Fact(
            DisplayName = "runs one weekday inside the step time budget and leaves nobody on the move at 03:00",
            Skip = "needs Task 17: the weekday transport bench (testing/transport-scenario.ts) is a timing run")]
        public void WeekdayBudget()
        {
        }
    }
}
