using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;
using static TowerMagnate.Engine.Tests.TrekTestKit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of planned-path.test.ts.</summary>
    public class PlannedPathTests
    {
        private const double ShaftColumn = 62;

        private static TowerState BuildRideTower()
        {
            var plan = TowerBuilder.PlainTowerPlan(6, 0, 99);
            plan.Shafts.Add(new PlannedShaft { Type = "standard", X = 60, Bottom = 1, Top = 6 });
            return TowerBuilder.BuildTower(plan).State;
        }

        private static int Send(TowerState state, TrekPlace from, TrekPlace to)
        {
            var id = People.AddPerson(state, new NewPerson { Kind = "officeWorker", HomeUnit = 0, Level = from.Level, Column = from.Column });
            var slot = People.SlotOfPerson(state.People, id);
            Trek.StartTrek(ContextOf(state), slot, to);
            return slot;
        }

        [Fact(DisplayName = "is empty for a person who is not on a trip")]
        public void EmptyWhenNotOnTrip()
        {
            var state = BuildRideTower();
            var id = People.AddPerson(state, new NewPerson { Kind = "officeWorker", HomeUnit = 0, Level = 1, Column = 10 });
            Assert.Empty(Trek.PlannedPath(state, People.SlotOfPerson(state.People, id)));
        }

        [Fact(DisplayName = "walks straight to a destination on the same floor")]
        public void WalksSameFloor()
        {
            var state = BuildRideTower();
            var slot = Send(state, new TrekPlace(2, 10), new TrekPlace(2, 40));
            Assert.Equal(new List<TrekPlace> { new TrekPlace(2, 10), new TrekPlace(2, 40) }, Trek.PlannedPath(state, slot));
        }

        [Fact(DisplayName = "goes to the shaft, rides up its column and walks on to the destination")]
        public void RidesShaftColumn()
        {
            var state = BuildRideTower();
            var slot = Send(state, new TrekPlace(1, 20), new TrekPlace(4, 30));
            var path = Trek.PlannedPath(state, slot);
            Assert.Equal(new TrekPlace(1, 20), path[0]);
            Assert.Equal(new TrekPlace(4, 30), path[path.Count - 1]);
            var atShaft = path.Where(place => place.Column == ShaftColumn).ToList();
            Assert.Equal(new[] { 1.0, 4.0 }, atShaft.Select(place => place.Level));
        }
    }
}
