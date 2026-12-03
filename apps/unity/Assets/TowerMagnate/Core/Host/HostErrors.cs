namespace TowerMagnate.Client.Core
{
    /// <summary>
    /// Reasons the host itself gives for a command it never passed to the engine, and the message
    /// of a query or dev request it could not run. The engine's own codes are in ErrorCodes.
    /// </summary>
    public static class HostErrors
    {
        /// <summary>No tower was loaded when the request arrived.</summary>
        public const string NoTower = "NO_TOWER";

        /// <summary>The tower failed to load or an engine call threw; the host is in the Failed phase.</summary>
        public const string HostFailed = "HOST_FAILED";

        /// <summary>The host was shut down before it ran the request.</summary>
        public const string HostStopped = "HOST_STOPPED";
    }
}
