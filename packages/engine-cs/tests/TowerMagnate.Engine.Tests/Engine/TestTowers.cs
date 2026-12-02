using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine.Tests
{
    /// <summary>
    /// A small stand-in for the TS testing helpers (`buildTower`, Task 15) that places units and
    /// floors straight into a state. It does not build people, transports or shafts.
    /// </summary>
    internal static class TestTowers
    {
        public static TowerState Empty() => new TowerState();

        public static Unit AddUnit(TowerState state, string id, string type, double x, double level)
        {
            var unit = Units.NewUnit(id, type, x, level);
            state.Units.Set(id, unit);
            return unit;
        }

        public static void Floor(TowerState state, double from, double to, double x0, double x1)
        {
            for (var level = from; level <= to; level++) Grid.SetStructure(state.Grid, level, x0, x1, "floor");
        }

        public static void Lobby(TowerState state, double x0, double x1) =>
            Grid.SetStructure(state.Grid, 1, x0, x1, "lobby");
    }
}
