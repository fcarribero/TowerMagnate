using System;
using TowerMagnate.Engine;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// Where a tower comes from. Made on any thread; the host loads it on the simulation thread, so
    /// parsing a save never runs on the main thread.
    /// </summary>
    public abstract class TowerSource
    {
        private protected TowerSource(string label)
        {
            Label = label;
        }

        /// <summary>True for a session that never saves to the server, such as a dev tower.</summary>
        public bool LocalOnly { get; set; }

        /// <summary>A name for logs and messages.</summary>
        public string Label { get; set; }

        /// <summary>
        /// Null, or a step: every unit of a seeded-look type (Units.SeededLookTypes) gets the look the
        /// engine gives it when someone moves in on that step (Units.ReseedLook), as if each had a new
        /// occupant then. For dev shots: the dev towers were written with few or no looks.
        /// </summary>
        public double? LookStep { get; set; }

        /// <summary>Simulation thread only.</summary>
        internal abstract TowerState Load();

        /// <summary>The tower with LookStep applied. Simulation thread only.</summary>
        internal TowerState LoadWithLooks()
        {
            var state = Load();
            if (LookStep is double step)
            {
                foreach (var unit in state.Units.Values)
                {
                    TowerMagnate.Engine.Units.ReseedLook(unit, step);
                }
            }
            return state;
        }

        public static TowerSource New(uint seed) => new NewTower(seed);

        public static TowerSource FromGzip(byte[] bytes) =>
            new GzipSave(bytes ?? throw new ArgumentNullException(nameof(bytes)));

        public static TowerSource FromJson(string text) =>
            new JsonState(text ?? throw new ArgumentNullException(nameof(text)));

        sealed class NewTower : TowerSource
        {
            readonly uint seed;

            public NewTower(uint seed) : base("new tower (seed " + seed + ")")
            {
                this.seed = seed;
            }

            internal override TowerState Load() => EngineApi.NewTower(seed);
        }

        sealed class GzipSave : TowerSource
        {
            readonly byte[] bytes;

            public GzipSave(byte[] bytes) : base("gzip save (" + bytes.Length + " bytes)")
            {
                this.bytes = bytes;
            }

            internal override TowerState Load() => EngineApi.FromGzip(bytes);
        }

        sealed class JsonState : TowerSource
        {
            readonly string text;

            public JsonState(string text) : base("JSON state (" + text.Length + " characters)")
            {
                this.text = text;
            }

            internal override TowerState Load() => EngineApi.DeserializeState(text);
        }
    }
}
