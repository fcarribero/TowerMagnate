using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using TowerMagnate.Engine;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>
    /// The state fixtures stepped by the C# engine to the step of their people-views fixture (the
    /// next 08:30), or to a step another fixture gives, once per name. Tests must not change the
    /// returned state.
    /// </summary>
    internal static class MorningStates
    {
        static readonly Dictionary<string, TowerState> states = new Dictionary<string, TowerState>();

        public static JObject Fixture(string name) =>
            JObject.Parse(File.ReadAllText(Path.Combine(FixturePaths.Client, "people-views-" + name + ".json")));

        public static TowerState Of(string name) => At(name, (double)Fixture(name)["step"]!);

        /// <summary>The state fixture stepped to `step`, for fixtures other than people-views that use the same next 08:30.</summary>
        public static TowerState At(string name, double step)
        {
            if (states.TryGetValue(name, out var cached))
            {
                if (cached.Step != step) throw new System.InvalidOperationException(name + " was stepped to " + cached.Step + ", not " + step);
                return cached;
            }
            var state = EngineApi.DeserializeState(File.ReadAllText(Path.Combine(FixturePaths.Root, "states", "state-" + name + ".json")));
            EngineApi.Step(state, new List<QueuedCommand>(), (int)(step - state.Step));
            states[name] = state;
            return state;
        }
    }
}
