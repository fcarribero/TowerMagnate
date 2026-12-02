using System.Collections.Generic;
using System.Linq;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests.Events
{
    /// <summary>Port of events/fire-end.test.ts.</summary>
    public class FireEndTests
    {
        private const double Wednesday = 2;

        private static TowerState OfficeTower()
        {
            var plan = TowerBuilder.PlainTowerPlan(50, 100, 259);
            plan.Units.Add(new PlannedUnit { Type = "office", Level = 45, X = 150 });
            var state = TowerBuilder.BuildTower(plan).State;
            state.Stars = 3;
            state.Step = Wednesday * Clock.StepsPerDay + 15 * Calendar.StepsPerHour;
            return state;
        }

        private static List<Shared.Fire> Fires(TowerState state) => state.ActiveEvents.OfType<Shared.Fire>().ToList();

        private static TowerState Run(TowerState state, double steps) => Step.Run(state, new QueuedCommand[0], (int)steps).State;

        [Fact(DisplayName = "leaves no active fire after the helicopter answers a forced fire")]
        public void HelicopterEndsFire()
        {
            var state = OfficeTower();
            var fire = TowerMagnate.Engine.Fire.OpenRandomFire(new StepContext(state))!;
            Assert.Equal(45, fire.Level);
            var after = Run(state, 60);
            Assert.True(Decisions.AnswerDecision(after, fire.Id, "helicopter").Ok);
            Assert.Empty(Fires(Run(after, 1)));
        }

        [Fact(DisplayName = "ends a fire that never lit a level once its time is up")]
        public void EndsUnlitFire()
        {
            var state = OfficeTower();
            Decisions.OpenFire(new StepContext(state), 45);
            Assert.Equal(0, Fires(state)[0].Levels.Count);
            Assert.Empty(Fires(Run(state, Clock.StepsPerDay)));
        }

        [Fact(DisplayName = "ends a fire left to burn by the next day")]
        public void EndsByNextDay()
        {
            var state = OfficeTower();
            TowerMagnate.Engine.Fire.OpenRandomFire(new StepContext(state));
            Assert.Empty(Fires(Run(state, Clock.StepsPerDay)));
        }
    }
}
