using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    public class ReputationTests
    {
        private static void RunDay(TowerState state) =>
            Reputation.ReputationHook.Run(new StepContext(state), new HookOccurrence(8640, 1, 1));

        [Fact(DisplayName = "starts at 50 and stays in 0 to 100")]
        public void StaysInRange()
        {
            var state = State.CreateTower(1);
            Assert.Equal(50, Reputation.ReputationOf(state, "hotel"));
            Reputation.AddReputation(state, "hotel", 80);
            Assert.Equal(100, Reputation.ReputationOf(state, "hotel"));
            Reputation.AddReputation(state, "hotel", -300);
            Assert.Equal(0, Reputation.ReputationOf(state, "hotel"));
        }

        [Fact(DisplayName = "points where the grades of a segment point")]
        public void PointsWhereGradesPoint()
        {
            var state = State.CreateTower(1);
            var good = Units.NewUnit("u1", "office", 10, 2);
            good.Evaluation = "good";
            var poor = Units.NewUnit("u2", "retail-shop", 30, 2);
            poor.Evaluation = "poor";
            var goodToo = Units.NewUnit("u3", "office", 50, 2);
            goodToo.Evaluation = "good";
            state.Units = new JsRecord<Unit>();
            state.Units.Set("u1", good);
            state.Units.Set("u2", poor);
            state.Units.Set("u3", goodToo);
            Assert.Equal(50 + 50.0 / 3, Reputation.ReputationTarget(state, "business"), 2);
            Assert.Equal(50, Reputation.ReputationTarget(state, "hotel"));
        }

        [Fact(DisplayName = "moves a share of the way each day")]
        public void MovesAShareEachDay()
        {
            var state = State.CreateTower(1);
            var good = Units.NewUnit("u1", "condo", 10, 2);
            good.Evaluation = "good";
            state.Units = new JsRecord<Unit>();
            state.Units.Set("u1", good);
            RunDay(state);
            Assert.Equal(60, Reputation.ReputationOf(state, "residential"));
            for (var day = 0; day < 30; day++) RunDay(state);
            Assert.Equal(100, Reputation.ReputationOf(state, "residential"));
        }

        [Fact(DisplayName = "scales how often interested people come")]
        public void ScalesDemand()
        {
            var state = State.CreateTower(1);
            Assert.Equal(1, Reputation.ReputationDemandFactor(state, "office"));
            Reputation.AddReputation(state, "business", 50);
            Assert.Equal(1.5, Reputation.ReputationDemandFactor(state, "retail-shop"));
            Assert.Equal(1, Reputation.ReputationDemandFactor(state, "fast-food"));
        }
    }
}
