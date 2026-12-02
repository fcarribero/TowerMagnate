using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests.Events
{
    /// <summary>Port of events/view.test.ts. EventViewSchema checks become checks of the serialized keys.</summary>
    public class ViewTests
    {
        private static StepContext ContextOf(TowerState state) => new StepContext(state);

        private static string Json(object? value) => TestJson.Canonical(value);

        private static string[] KeysOf(EventView view) =>
            Newtonsoft.Json.Linq.JObject.Parse(JsonConvert.SerializeObject(view, Serialization.Settings))
                .Properties().Select(property => property.Name).OrderBy(name => name, System.StringComparer.Ordinal).ToArray();

        [Fact(DisplayName = "shows an open bomb decision with its ransom and without a cell")]
        public void BombDecision()
        {
            var tower = State.CreateTower(1);
            Decisions.OpenBombThreat(ContextOf(tower), 250_000, new BombCell { X = 0, Level = 2 });
            var view = View.BuildEventViews(tower)[0];
            Assert.Equal(
                Json(new
                {
                    kind = "decision",
                    id = "e1",
                    decision = "bomb",
                    deadlineStep = tower.ActiveEvents[0].Decision.DeadlineStep,
                    options = new[] { "pay", "refuse" },
                    ransom = 250_000,
                }),
                Json(view));
            Assert.Equal(new[] { "deadlineStep", "decision", "id", "kind", "options", "ransom" }, KeysOf(view));
            Assert.DoesNotMatch("cell|bomb\":", JsonConvert.SerializeObject(view, Serialization.Settings));
        }

        [Fact(DisplayName = "shows an open fire decision with its level")]
        public void FireDecision()
        {
            var tower = State.CreateTower(1);
            Decisions.OpenFire(ContextOf(tower), 12);
            var view = View.BuildEventViews(tower)[0];
            Assert.Equal("decision", view.Kind);
            Assert.Equal("fire", view.Decision);
            Assert.Equal(12, view.Level);
            Assert.Null(view.Ransom);
            Assert.DoesNotContain("ransom", KeysOf(view));
        }

        [Fact(DisplayName = "shows a fire as a disaster once its decision is closed")]
        public void FireDisaster()
        {
            var tower = State.CreateTower(1);
            var fire = Decisions.OpenFire(ContextOf(tower), 5);
            Decisions.AnswerDecision(tower, fire?.Id ?? "", "burn");
            Assert.Equal(
                Json(new[] { new { kind = "disaster", id = "e1", disaster = "fire", cells = new object[0], spans = new object[0] } }),
                Json(View.BuildEventViews(tower)));
        }

        [Fact(DisplayName = "is empty without events")]
        public void EmptyWithoutEvents() => Assert.Empty(View.BuildEventViews(State.CreateTower(1)));

        private static BurningLevel Burning(double column, double left, double right) => new BurningLevel
        {
            IgnitionStep = 0,
            IgnitionColumn = column,
            Left = new FireFront { X = left, Progress = 0, Out = false },
            Right = new FireFront { X = right, Progress = 0, Out = false },
        };

        private static (TowerState Tower, Shared.Fire Fire) BurningThreeLevels()
        {
            var tower = State.CreateTower(1);
            var fire = Decisions.OpenFire(ContextOf(tower), 5)!;
            Decisions.AnswerDecision(tower, fire.Id, "burn");
            fire.Levels = new JsRecord<BurningLevel>();
            fire.Levels.Set("5", Burning(20, 17, 24));
            fire.Levels.Set("6", Burning(21, 21, 23));
            fire.Levels.Set("7", Burning(22, 22, 22));
            return (tower, fire);
        }

        [Fact(DisplayName = "has one span per burning level, from the left front to the right front")]
        public void OneSpanPerLevel()
        {
            var (tower, _) = BurningThreeLevels();
            var view = View.BuildEventViews(tower)[0];
            Assert.Equal(
                Json(new[]
                {
                    new { level = 5, x0 = 17, x1 = 24, @out = false },
                    new { level = 6, x0 = 21, x1 = 23, @out = false },
                    new { level = 7, x0 = 22, x1 = 22, @out = false },
                }),
                Json(view.Spans));
        }

        [Fact(DisplayName = "marks a level out only when both fronts are out")]
        public void OutWhenBothFronts()
        {
            var (tower, fire) = BurningThreeLevels();
            fire.Levels["5"].Left.Out = true;
            fire.Levels["6"].Left.Out = true;
            fire.Levels["6"].Right.Out = true;
            var view = View.BuildEventViews(tower)[0];
            Assert.Equal(new[] { false, true, false }, view.Spans!.Select(span => span.Out).ToArray());
        }

        [Fact(DisplayName = "is gone with the fire")]
        public void GoneWithFire()
        {
            var (tower, fire) = BurningThreeLevels();
            tower.ActiveEvents = tower.ActiveEvents.Where(active => active.Id != fire.Id).ToList();
            Assert.Empty(View.BuildEventViews(tower));
        }

        [Fact(DisplayName = "is the same after a save and reload")]
        public void SameAfterReload()
        {
            var (tower, _) = BurningThreeLevels();
            Assert.Equal(
                Json(View.BuildEventViews(tower)),
                Json(View.BuildEventViews(Serialization.DeserializeState(Serialization.SerializeState(tower)))));
        }

        [Fact(DisplayName = "keeps the deadline of an open decision and lets the player answer after restore")]
        public void DeadlineAfterRestore()
        {
            var tower = State.CreateTower(1);
            Decisions.OpenBombThreat(ContextOf(tower), 250_000, new BombCell { X = 0, Level = 2 });
            var deadline = tower.ActiveEvents[0].Decision.DeadlineStep;
            var restored = Serialization.DeserializeState(Serialization.SerializeState(tower));
            Assert.Equal(deadline, restored.ActiveEvents[0].Decision.DeadlineStep);
            Assert.Equal(Json(View.BuildEventViews(tower)), Json(View.BuildEventViews(restored)));
            var answer = Decisions.AnswerDecision(restored, "e1", "refuse");
            Assert.True(answer.Ok);
            Assert.Equal(0, answer.Cost);
        }

        [Fact(DisplayName = "keeps the same closed decision ids")]
        public void ClosedIdsAfterRestore()
        {
            var tower = State.CreateTower(1);
            tower.ClosedDecisions = Enumerable.Range(1, (int)Balance.ClosedDecisionsKept).Select(i => "e" + i).ToList();
            tower.TreasureLevels = new List<double> { -2, -5 };
            var restored = Serialization.DeserializeState(Serialization.SerializeState(tower));
            Assert.Equal(tower.ClosedDecisions, restored.ClosedDecisions);
            Assert.Equal(new List<double> { -2, -5 }, restored.TreasureLevels);
        }

        [Fact(DisplayName = "keeps a restored decision expiring on time")]
        public void ExpiresOnTime()
        {
            var tower = State.CreateTower(1);
            Decisions.OpenFire(ContextOf(tower), 5);
            var restored = Serialization.DeserializeState(Serialization.SerializeState(tower));
            restored.Step = restored.ActiveEvents[0].Decision.DeadlineStep;
            var answer = Decisions.AnswerDecision(restored, "e1", "helicopter");
            Assert.False(answer.Ok);
            Assert.Equal("EVENT_EXPIRED", answer.Error);
        }
    }
}
