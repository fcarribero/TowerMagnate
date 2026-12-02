using System.Collections.Generic;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Engine
{
    /// <summary>
    /// The entry points of index.ts that a host needs to run a tower: a new tower, the engine and its
    /// parts, saving and loading, and the state hash. Every engine module is also public on its own,
    /// as index.ts re-exports them.
    /// </summary>
    public static class EngineApi
    {
        /// <summary>An empty tower at step 0 (TS `createTower`).</summary>
        public static TowerState NewTower(uint seed) => State.CreateTower(seed);

        public static Engine CreateEngine(EngineRules rules) => global::TowerMagnate.Engine.Step.CreateEngine(rules);

        public static IReadOnlyDictionary<string, CommandHandler> TowerCommandHandlers => Commands.TowerCommandHandlers;

        /// <summary>The tower's systems in run order.</summary>
        public static IReadOnlyList<SimulationSystem> TowerSystems => global::TowerMagnate.Engine.Step.TowerSystems;

        /// <summary>Applies the queued commands in order, then runs `steps` steps of the tower engine (TS `step`).</summary>
        public static StepResult Step(TowerState state, IReadOnlyList<QueuedCommand> commands, int steps) =>
            global::TowerMagnate.Engine.Step.Run(state, commands, steps);

        public static StepResult RunDays(TowerState state, int days) => global::TowerMagnate.Engine.Step.RunDays(state, days);

        public static string SerializeState(TowerState state) => Serialization.SerializeState(state);

        public static TowerState DeserializeState(string text) => Serialization.DeserializeState(text);

        public static byte[] ToGzip(TowerState state) => Serialization.ToGzip(state);

        public static TowerState FromGzip(byte[] data) => Serialization.FromGzip(data);

        public static string HashState(TowerState state) => Hash.HashState(state);
    }
}
