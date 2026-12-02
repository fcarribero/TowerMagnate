using System;
using TowerMagnate.Engine.Shared;
using Xunit;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>Port of street-walk.test.ts.</summary>
    public class StreetWalkTests
    {
        private const double LobbyRight = 80;
        private static readonly double LastColumn = Levels.LastColumn;

        /// <summary>A lobby from column 0 to 80 on level 1 and a person standing at `column` on level 1.</summary>
        private static (TowerState State, double PersonId) WalkerAt(double column, double x0 = 0, double x1 = LobbyRight)
        {
            var state = TowerBuilder.BuildTower(TowerBuilder.PlainTowerPlan(1, x0, x1)).State;
            var personId = People.AddPerson(state, new NewPerson { Kind = "customer", HomeUnit = 0, Level = 1, Column = column });
            return (state, personId);
        }

        /// <summary>An engine that starts one trek at its first step, then walks everyone.</summary>
        private static Engine EngineStarting(double personId, TrekPlace to, double? streetColumn = null)
        {
            SimulationSystem starter = context =>
            {
                if (context.State.Step != 1) return;
                var slot = People.SlotOfPerson(context.State.People, personId);
                Assert.True(Trek.StartTrek(context, slot, to, streetColumn));
            };
            return Step.CreateEngine(new EngineRules(Commands.TowerCommandHandlers, new[] { starter, Trek.CreateTrekSystem() }));
        }

        private static (double Column, double Level, string Phase, double DueStep) ViewOf(TowerState state, double personId)
        {
            var slot = People.SlotOfPerson(state.People, personId);
            return (state.People.Column[slot], state.People.Level[slot], Trek.TrekPhaseAt(state.People, slot), state.People.DueStep[slot]);
        }

        private static TowerState Run(Engine engine, TowerState state, double steps) =>
            engine.Step(state, Array.Empty<QueuedCommand>(), (int)steps).State;

        // coming in from the street

        [Fact(DisplayName = "walks a person from the right map edge to the lobby end, then on to the destination")]
        public void WalksInFromRightEdge()
        {
            var (state, personId) = WalkerAt(LastColumn);
            var engine = EngineStarting(personId, new TrekPlace(1, 20));
            // The first step starts the trek and also takes the first step of the walk.
            var now = Run(engine, state, 1);
            Assert.Equal("approaching", ViewOf(now, personId).Phase);
            Assert.Equal(LastColumn - 1, ViewOf(now, personId).Column);
            // One column per step along the ground, where no structure exists.
            now = Run(engine, now, 10);
            Assert.Equal("approaching", ViewOf(now, personId).Phase);
            Assert.Equal(LastColumn - 11, ViewOf(now, personId).Column);
            Assert.Equal(1, ViewOf(now, personId).Level);
            now = Run(engine, now, LastColumn - 11 - LobbyRight - 1);
            Assert.Equal("approaching", ViewOf(now, personId).Phase);
            Assert.Equal(LobbyRight + 1, ViewOf(now, personId).Column);
            // At the lobby end the planned trip starts.
            now = Run(engine, now, 1);
            Assert.Equal("walkingToDestination", ViewOf(now, personId).Phase);
            Assert.Equal(LobbyRight, ViewOf(now, personId).Column);
            now = Run(engine, now, LobbyRight - 20);
            Assert.Equal("idle", ViewOf(now, personId).Phase);
            Assert.Equal(20, ViewOf(now, personId).Column);
        }

        [Fact(DisplayName = "starts walking at once when the lobby reaches the map edge")]
        public void StartsAtOnceAtEdge()
        {
            var (state, personId) = WalkerAt(0);
            var engine = EngineStarting(personId, new TrekPlace(1, 20));
            var now = Run(engine, state, 1);
            Assert.Equal("walkingToDestination", ViewOf(now, personId).Phase);
        }

        [Fact(DisplayName = "has no route, and no trek, when the tower has no lobby")]
        public void NoLobbyNoRoute()
        {
            var (state, personId) = WalkerAt(LastColumn);
            var slot = People.SlotOfPerson(state.People, personId);
            if (state.Grid.Levels.TryGetValue("1", out var row))
            {
                foreach (var span in row.Structure) span.Kind = "floor";
            }
            SimulationSystem starter = context =>
            {
                Assert.False(Trek.StartTrek(context, slot, new TrekPlace(1, 20)));
            };
            Step.CreateEngine(new EngineRules(Commands.TowerCommandHandlers, new[] { starter })).Step(state, Array.Empty<QueuedCommand>(), 1);
        }

        // leaving to the street

        [Fact(DisplayName = "walks on from the lobby end to the map edge before the trip is over")]
        public void WalksOutToEdge()
        {
            var (state, personId) = WalkerAt(60);
            var engine = EngineStarting(personId, new TrekPlace(1, LobbyRight), LastColumn);
            var now = Run(engine, state, 19);
            Assert.Equal("walkingToDestination", ViewOf(now, personId).Phase);
            Assert.Equal(79, ViewOf(now, personId).Column);
            now = Run(engine, now, 1);
            Assert.Equal("departing", ViewOf(now, personId).Phase);
            Assert.Equal(LobbyRight, ViewOf(now, personId).Column);
            now = Run(engine, now, LastColumn - LobbyRight - 1);
            Assert.Equal("departing", ViewOf(now, personId).Phase);
            Assert.Equal(LastColumn - 1, ViewOf(now, personId).Column);
            now = Run(engine, now, 1);
            Assert.Equal("idle", ViewOf(now, personId).Phase);
            Assert.Equal(LastColumn, ViewOf(now, personId).Column);
            // The trip finishes only at the edge, which is when the owner of the person hears of it.
            Assert.Equal(now.Step, ViewOf(now, personId).DueStep);
        }

        [Fact(DisplayName = "is finished at once at the lobby end when that is the map edge")]
        public void FinishedAtOnceAtEdge()
        {
            var (state, personId) = WalkerAt(10);
            var engine = EngineStarting(personId, new TrekPlace(1, 0), 0);
            var now = Run(engine, state, 10);
            Assert.Equal("idle", ViewOf(now, personId).Phase);
            Assert.Equal(0, ViewOf(now, personId).Column);
        }

        // a demolished lobby puts people back on the street

        private static QueuedCommand[] DemolishLobby(double x0, double x1) => new[]
        {
            new QueuedCommand { Id = "c1", Command = new DemolishCommand { Target = new DemolishLobby { Level = 1, X0 = x0, X1 = x1 } } },
        };

        [Fact(DisplayName = "sends a walker on a demolished cell to the nearest edge, and in again to the same place")]
        public void DemolishedCellSendsToEdge()
        {
            var (state, personId) = WalkerAt(30);
            var engine = EngineStarting(personId, new TrekPlace(1, 70));
            var now = Run(engine, state, 3);
            Assert.Equal(33, ViewOf(now, personId).Column);
            // The left end of the lobby, with the person standing on it.
            var result = engine.Step(now, DemolishLobby(0, 40), 1);
            Assert.True(result.Results[0].Ok);
            now = result.State;
            // Out of sight at the left edge for a step, then walking in toward the new lobby end at 41.
            Assert.True(ViewOf(now, personId).Column < 2);
            Assert.Equal("approaching", ViewOf(now, personId).Phase);
            now = Run(engine, now, 41);
            Assert.True(ViewOf(now, personId).Column >= 40);
            now = Run(engine, now, 40);
            Assert.Equal("idle", ViewOf(now, personId).Phase);
            Assert.Equal(70, ViewOf(now, personId).Column);
        }

        [Fact(DisplayName = "lets a person walking out finish the walk when the lobby goes")]
        public void WalkingOutFinishes()
        {
            var (state, personId) = WalkerAt(60);
            var engine = EngineStarting(personId, new TrekPlace(1, LobbyRight), LastColumn);
            var now = Run(engine, state, LobbyRight - 60);
            Assert.Equal("departing", ViewOf(now, personId).Phase);
            var result = engine.Step(now, DemolishLobby(50, LobbyRight), 1);
            Assert.True(result.Results[0].Ok);
            now = result.State;
            Assert.Equal("idle", ViewOf(now, personId).Phase);
            Assert.Equal(LastColumn, ViewOf(now, personId).Column);
        }
    }
}
