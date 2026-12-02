using System.Linq;
using Newtonsoft.Json;
using Xunit;

namespace TowerMagnate.Engine.Tests.Scenarios
{
    public sealed class LongRunFixture
    {
        public LongRunFixture()
        {
            First = LongRun.PlayLongRun(LongRun.LongRunTower(), 0);
            Second = LongRun.PlayLongRun(LongRun.LongRunTower(), 0);
        }

        internal LongRunResult First { get; }
        internal LongRunResult Second { get; }
    }

    /// <summary>Port of scenarios/long-run-determinism.test.ts.</summary>
    [Trait("Category", "Slow")]
    public class LongRunDeterminismTests : IClassFixture<LongRunFixture>
    {
        private readonly LongRunResult _first;
        private readonly LongRunResult _second;

        public LongRunDeterminismTests(LongRunFixture fixture)
        {
            _first = fixture.First;
            _second = fixture.Second;
        }

        private static string Json(object value) => JsonConvert.SerializeObject(value, Serialization.Settings);

        [Fact(DisplayName = "plays 35 days and accepts every scripted command")]
        public void PlaysAndAccepts()
        {
            Assert.Equal(LongRun.LongRunDays, _first.DailyHashes.Count);
            Assert.NotEmpty(_first.Results);
            Assert.Equal("[]", Json(_first.Results.Where(result => !result.Ok).ToList()));
        }

        [Fact(DisplayName = "grows a tower that changes every day")]
        public void ChangesEveryDay()
        {
            Assert.Equal(LongRun.LongRunDays, _first.DailyHashes.Distinct().Count());
            // The run accepts each new rating at once, so the clock never holds on a star check.
            Assert.True(Population.PopulationOf(_first.State).Total > 250);
        }

        [Fact(DisplayName = "gives the same state hash at the end of every day for the same seed")]
        public void SameHashes()
        {
            Assert.Equal(_first.DailyHashes, _second.DailyHashes);
            Assert.Equal(Hash.HashState(_first.State), Hash.HashState(_second.State));
        }

        [Fact(DisplayName = "restores the week 2 snapshot to the same hash")]
        public void RestoresSnapshot()
        {
            var snapshot = _first.Snapshot ?? "";
            Assert.NotEqual("", snapshot);
            Assert.Equal(_first.DailyHashes[LongRun.LongRunSnapshotDay - 1], Hash.HashState(Serialization.DeserializeState(snapshot)));
        }

        [Fact(DisplayName = "plays on from the restored snapshot to the same daily hashes")]
        public void PlaysOnFromSnapshot()
        {
            var resumed = LongRun.ResumeLongRun(_first.Snapshot ?? "");
            Assert.Equal(_first.DailyHashes.Skip(LongRun.LongRunSnapshotDay), resumed.DailyHashes);
            var resumedFrom = Serialization.DeserializeState(_first.Snapshot ?? "").Step;
            Assert.Equal(Json(_first.Results.Where(result => result.Step >= resumedFrom).ToList()), Json(resumed.Results));
        }

        [Fact(DisplayName = "gives a different hash for another seed")]
        public void OtherSeed()
        {
            var otherSeed = LongRun.PlayLongRun(LongRun.LongRunTower(LongRun.LongRunSeed + 1), 0, 1);
            Assert.NotEqual(_first.DailyHashes[0], otherSeed.DailyHashes[0]);
        }
    }
}
