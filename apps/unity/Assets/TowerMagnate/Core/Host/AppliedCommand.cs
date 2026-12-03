namespace TowerMagnate.Client.Core
{
    /// <summary>A command the host passed to the engine, with the step it ran at. Kept in memory, never saved.</summary>
    public readonly struct AppliedCommand
    {
        public readonly string Id;
        public readonly double Step;
        public readonly string Json;

        public AppliedCommand(string id, double step, string json)
        {
            Id = id;
            Step = step;
            Json = json;
        }
    }
}
