using System;
using TowerMagnate.Engine;
using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core
{
    public sealed class PopulationAndMoneyQuery : SimQuery<(int Population, double Money)>
    {
        internal override (int Population, double Money) Run(TowerState state) =>
            ((int)Population.PopulationOf(state).Total, state.Money);
    }

    /// <summary>The engine's state hash. Set speed 0 first when comparing hashes.</summary>
    public sealed class HashQuery : SimQuery<string>
    {
        internal override string Run(TowerState state) => EngineApi.HashState(state);
    }

    /// <summary>Every command passed to the engine since the tower was loaded, oldest first.</summary>
    public sealed class CommandLogQuery : SimQuery<AppliedCommand[]>
    {
        internal override AppliedCommand[] Run(TowerState state) =>
            throw new NotSupportedException("The command log lives in the host, not in the state");

        internal override AppliedCommand[] RunInHost(SimHost host, TowerState state) => host.CommandLogCopy();
    }
}
