using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of planned-path.test.ts. Every test starts a trek, so they wait for trek (Task 10).</summary>
    public class PlannedPathTests
    {
        private const string NeedsTrek = "needs Task 10: trek.startTrek and trek.plannedPath";

        [Fact(DisplayName = "is empty for a person who is not on a trip", Skip = NeedsTrek)]
        public void EmptyWhenNotOnTrip()
        {
        }

        [Fact(DisplayName = "walks straight to a destination on the same floor", Skip = NeedsTrek)]
        public void WalksSameFloor()
        {
        }

        [Fact(DisplayName = "goes to the shaft, rides up its column and walks on to the destination", Skip = NeedsTrek)]
        public void RidesShaftColumn()
        {
        }
    }
}
