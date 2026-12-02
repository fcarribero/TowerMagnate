using System.Linq;
using Newtonsoft.Json.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of stress-causes.test.ts.</summary>
    public class StressCausesTests
    {
        private static void Fade(TowerState state) =>
            TripLedger.FadeStressCausesHook.Run(new StepContext(state), new HookOccurrence(0, 0, 0));

        private static (TowerState State, int Slot) World(string kind = "officeWorker")
        {
            var state = TowerBuilder.BuildTower(TowerBuilder.PlainTowerPlan(2, 0, 99)).State;
            var id = People.AddPerson(state, new NewPerson { Kind = kind, HomeUnit = 0, Level = 1, Column = 10 });
            return (state, People.SlotOfPerson(state.People, id));
        }

        [Fact(DisplayName = "starts every new person with no causes")]
        public void StartsWithNone()
        {
            var (state, slot) = World();
            Assert.True(TripLedger.StressCausesOf(state.People, slot).Values.All(value => value == 0));
        }

        [Fact(DisplayName = "files each stress part under its cause, and calm apart as a positive amount")]
        public void FilesEachPart()
        {
            var (state, slot) = World();
            var pool = state.People;
            TripLedger.AddFlight(pool, slot, "stairs");
            TripLedger.AddFullQueueEvent(pool, slot);
            TripLedger.AddFailedSearch(pool, slot);
            TripLedger.AddAmbient(pool, slot, 3);
            TripLedger.AddSurroundings(pool, slot, 4, (0.75, 0.25));
            TripLedger.AddAmbient(pool, slot, -4);
            var causes = TripLedger.StressCausesOf(pool, slot);
            Assert.Equal(Balance.StressStairFloor, causes["stairs"]);
            Assert.Equal(Balance.StressQueueFull, causes["queue"]);
            Assert.Equal(Balance.StressNoRoute, causes["noRoute"]);
            Assert.Equal(3, causes["walk"]);
            Assert.Equal(3, causes["noise"]);
            Assert.Equal(1, causes["dirt"]);
            Assert.Equal(4, causes["calm"]);
            Assert.Equal(0, causes["wait"]);
            Assert.Equal(0, causes["ride"]);
        }

        [Fact(DisplayName = "keeps no causes for workers who record no stress")]
        public void NoCausesForMaids()
        {
            var (state, slot) = World("maid");
            TripLedger.AddFlight(state.People, slot, "stairs");
            Assert.Equal(0, TripLedger.StressCausesOf(state.People, slot)["stairs"]);
        }

        [Fact(DisplayName = "fades every cause each day, down to zero")]
        public void FadesEachDay()
        {
            var (state, slot) = World();
            TripLedger.AddFailedSearch(state.People, slot);
            TripLedger.AddAmbient(state.People, slot, 1);
            Fade(state);
            Vitest.ToBeCloseTo(Balance.StressNoRoute * 0.82, TripLedger.StressCausesOf(state.People, slot)["noRoute"], 1);
            Vitest.ToBeCloseTo(0.82, TripLedger.StressCausesOf(state.People, slot)["walk"], 2);
            for (var day = 0; day < 5; day++) Fade(state);
            Assert.Equal(0, TripLedger.StressCausesOf(state.People, slot)["walk"]);
        }

        [Fact(DisplayName = "keeps the causes through a save and restore, and reads old saves as none")]
        public void SurvivesSaveAndRestore()
        {
            var (state, slot) = World();
            TripLedger.AddFailedSearch(state.People, slot);
            var restored = Serialization.DeserializeState(Serialization.SerializeState(state));
            Assert.Equal(Balance.StressNoRoute, TripLedger.StressCausesOf(restored.People, slot)["noRoute"]);
            // The TS half that reads a save without `causeNoRoute` as zero is the skipped test below.
        }

        [Fact(DisplayName = "reads old saves without cause totals as none", Skip = "n/a: the C# engine reads only the current save format and refuses a save with a field missing (SerializationTests)")]
        public void ReadsOldSavesAsNone()
        {
            var (state, slot) = World();
            TripLedger.AddFailedSearch(state.People, slot);
            var old = JObject.Parse(Serialization.SerializeState(state));
            ((JObject)old["people"]!).Remove("causeNoRoute");
            var fromOld = Serialization.DeserializeState(old.ToString());
            Assert.Equal(0, TripLedger.StressCausesOf(fromOld.People, slot)["noRoute"]);
        }
    }
}
