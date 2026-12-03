using TowerMagnate.Engine.Shared;

namespace TowerMagnate.Client.Core
{
    /// <summary>A question about the tower, answered on the simulation thread and delivered by SimHost.DrainResults.</summary>
    public abstract class SimQuery<T>
    {
        internal abstract T Run(TowerState state);

        /// <summary>What the host calls. A query that needs more than the state, such as the command log, overrides it.</summary>
        internal virtual T RunInHost(SimHost host, TowerState state) => Run(state);
    }
}
