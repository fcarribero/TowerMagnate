namespace TowerMagnate.Client.Core
{
    /// <summary>Where the host writes what happened. Called from the simulation thread, so it must be thread-safe.</summary>
    public interface ILog
    {
        void Info(string message);
        void Warning(string message);
        void Error(string message);
    }
}
