using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using TowerMagnate.Engine;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Tests.EditMode
{
    /// <summary>
    /// The state fixtures stepped by the C# engine to the step of their people-views fixture (the
    /// next 08:30), once per name. Tests must not change the returned state.
    /// </summary>
    internal static class MorningStates
    {
        static readonly Dictionary<string, TowerState> states = new Dictionary<string, TowerState>();

        public static JObject Fixture(string name) =>
            JObject.Parse(File.ReadAllText(Path.Combine(FixturePaths.Client, "people-views-" + name + ".json")));

        public static TowerState Of(string name)
        {
            if (states.TryGetValue(name, out var cached)) return cached;
            var fixture = Fixture(name);
            var state = EngineApi.DeserializeState(File.ReadAllText(Path.Combine(FixturePaths.Root, "states", "state-" + name + ".json")));
            var target = (double)fixture["step"]!;
            EngineApi.Step(state, new List<QueuedCommand>(), (int)(target - state.Step));
            states[name] = state;
            return state;
        }
    }
}
